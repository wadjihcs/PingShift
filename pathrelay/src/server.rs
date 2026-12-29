//! Server end: passes WireGuard packets between each client's paths and that client's own local WireGuard port.
//!
//! Every client has its own token, WireGuard interface and list of paths, so nothing of one client can reach another.

use crate::lock;
use crate::proto::{decode, encode, parse_token, token_of, Packet, Token};
use std::collections::{HashMap, HashSet};
use std::io;
use std::net::{IpAddr, SocketAddr, UdpSocket};
use std::sync::atomic::{AtomicBool, Ordering};
use std::sync::{Arc, Mutex};
use std::thread::{self, JoinHandle};
use std::time::{Duration, Instant};

const PEER_TTL: Duration = Duration::from_secs(3);
const MAX_PEERS: usize = 64;
const PIN_TTL: Duration = Duration::from_secs(60);
const TICK: Duration = Duration::from_millis(200);

/// What the server's config file says.
#[derive(Debug, Clone, PartialEq, Eq)]
pub struct Config {
    /// The address that faces the internet.
    pub listen: SocketAddr,
    /// Each client's token, and the local address of its own WireGuard interface.
    pub clients: Vec<(Token, SocketAddr)>,
}

/// Reads a config: one `listen <ip:port>` line, and a `client <token> <wireguard ip:port>` line for each client. Empty lines
/// and lines that start with # are skipped.
pub fn parse_config(text: &str) -> Result<Config, String> {
    let (mut listen, mut clients) = (None, Vec::new());
    let (mut tokens, mut ports) = (HashSet::new(), HashSet::new());
    for (i, line) in text.lines().enumerate() {
        // Never repeats the line itself: errors go to the log, and the line may hold a token.
        let bad = |why: &str| format!("line {}: {why}", i + 1);
        let address = |t: &str| t.parse::<SocketAddr>().map_err(|_| bad("not an ip:port address"));
        match line.split_whitespace().collect::<Vec<_>>().as_slice() {
            [] => {}
            [first, ..] if first.starts_with('#') => {}
            ["listen", at] if listen.is_none() => listen = Some(address(at)?),
            ["client", token, wireguard] => {
                let (token, wireguard) = (parse_token(token).map_err(|e| bad(&e))?, address(wireguard)?);
                // Two clients on one token or one interface would get each other's packets.
                if !tokens.insert(token) || !ports.insert(wireguard) {
                    return Err(bad("another client already has this token or address"));
                }
                clients.push((token, wireguard));
            }
            _ => return Err(bad("expected one \"listen <ip:port>\", or \"client <token> <ip:port>\"")),
        }
    }
    if clients.is_empty() {
        return Err("there is no client line".into());
    }
    Ok(Config { listen: listen.ok_or("there is no listen line")?, clients })
}

struct Peer {
    seen: Instant,
    active: bool,
}

type Peers = Arc<Mutex<HashMap<SocketAddr, Peer>>>;

/// The one address that may use a token.
struct Pin {
    ip: IpAddr,
    seen: Instant,
}

/// One client: its WireGuard interface, its paths, and the thread that carries its replies.
struct Client {
    wireguard: SocketAddr,
    socket: Arc<UdpSocket>,
    peers: Peers,
    retired: Arc<AtomicBool>,
    reader: JoinHandle<()>,
}

impl Client {
    fn start(public: &Arc<UdpSocket>, token: Token, wireguard: SocketAddr) -> io::Result<Self> {
        let socket = Arc::new(UdpSocket::bind(if wireguard.is_ipv4() { "127.0.0.1:0" } else { "[::1]:0" })?);
        socket.connect(wireguard)?;
        socket.set_read_timeout(Some(TICK))?;
        let (peers, retired) = (Peers::default(), Arc::new(AtomicBool::new(false)));
        let reader = {
            let (public, socket, peers, retired) = (public.clone(), socket.clone(), peers.clone(), retired.clone());
            thread::spawn(move || {
                let (mut buf, mut out) = ([0u8; 2048], Vec::with_capacity(2048));
                while !retired.load(Ordering::Relaxed) {
                    // Errors here are timeouts, or WireGuard not running yet. Both pass.
                    let Ok(n) = socket.recv(&mut buf) else {
                        thread::sleep(Duration::from_millis(1));
                        continue;
                    };
                    encode(&token, &Packet::Data(&buf[..n]), &mut out);
                    let to = targets(&lock(&peers), Instant::now());
                    for addr in to {
                        let _ = public.send_to(&out, addr); // a lost copy is what the other copies are for
                    }
                }
            })
        };
        Ok(Self { wireguard, socket, peers, retired, reader })
    }
}

/// Runs the server until `stop` is set. `public` faces the internet. `reload` is asked all the time, and answers with a new
/// client list when there is one. Clients that are on both lists keep playing through the change.
pub fn run(
    public: UdpSocket,
    clients: &[(Token, SocketAddr)],
    stop: Arc<AtomicBool>,
    reload: impl Fn() -> Option<Vec<(Token, SocketAddr)>>,
) -> io::Result<()> {
    public.set_read_timeout(Some(TICK))?;
    let public = Arc::new(public);
    // Only this thread touches the client list, so looking a client up needs no lock.
    let mut running = HashMap::new();
    for (token, wireguard) in clients {
        running.insert(*token, Client::start(&public, *token, *wireguard)?);
    }
    let mut pins = HashMap::new();
    let (mut buf, mut out) = ([0u8; 2048], Vec::with_capacity(64));
    while !stop.load(Ordering::Relaxed) {
        if let Some(list) = reload() {
            apply(&public, &mut running, &list);
        }
        let Ok((n, from)) = public.recv_from(&mut buf) else {
            thread::sleep(Duration::from_millis(1));
            continue;
        };
        let Some(token) = token_of(&buf[..n]) else { continue };
        let Some(client) = running.get(&token) else { continue };
        let Some(packet) = decode(&token, &buf[..n]) else { continue };
        if !admit(&mut pins, token, from.ip(), Instant::now()) {
            continue;
        }
        match packet {
            Packet::Data(body) => {
                let _ = client.socket.send(body);
            }
            Packet::Probe { seq, active } => {
                encode(&token, &Packet::Ack { seq }, &mut out);
                let _ = public.send_to(&out, from);
                let (mut peers, now) = (lock(&client.peers), Instant::now());
                peers.retain(|_, p| now.duration_since(p.seen) < PEER_TTL);
                if peers.len() < MAX_PEERS || peers.contains_key(&from) {
                    peers.insert(from, Peer { seen: now, active });
                }
            }
            Packet::Ack { .. } => {}
        }
    }
    for client in running.values() {
        client.retired.store(true, Ordering::Relaxed);
    }
    for (_, client) in running {
        let _ = client.reader.join();
    }
    Ok(())
}

/// Moves to a new client list. A client that is gone or got another interface stops, and its thread ends by itself: waiting
/// for it here would hold up everybody else's game.
fn apply(public: &Arc<UdpSocket>, running: &mut HashMap<Token, Client>, list: &[(Token, SocketAddr)]) {
    running.retain(|token, client| {
        let stays = list.contains(&(*token, client.wireguard));
        client.retired.store(!stays, Ordering::Relaxed);
        stays
    });
    for (token, wireguard) in list {
        if !running.contains_key(token) {
            match Client::start(public, *token, *wireguard) {
                Ok(client) => drop(running.insert(*token, client)),
                Err(e) => eprintln!("the client for {wireguard} could not start: {e}"),
            }
        }
    }
}

/// Whether this address may use the token. The first one to present it keeps it until it has been silent for a minute.
/// A connected client sends several packets a second, so only a client that left or got a new address loses its pin.
///
/// The token is sent in the clear, so whoever reads one packet could otherwise have every reply copied to them. Old pins go
/// before the check: a new address is turned away here, so nothing after this point would ever get to clear them.
fn admit(pins: &mut HashMap<Token, Pin>, token: Token, ip: IpAddr, now: Instant) -> bool {
    pins.retain(|_, p| now.duration_since(p.seen) < PIN_TTL);
    let pin = pins.entry(token).or_insert(Pin { ip, seen: now });
    if pin.ip != ip {
        return false; // and the pin stays as it was, so a stranger cannot keep it alive
    }
    pin.seen = now;
    true
}

/// The paths the client asked for, or the most recent one if it asked for none.
fn targets(peers: &HashMap<SocketAddr, Peer>, now: Instant) -> Vec<SocketAddr> {
    let fresh = || peers.iter().filter(|(_, p)| now.duration_since(p.seen) < PEER_TTL);
    let active: Vec<_> = fresh().filter(|(_, p)| p.active).map(|(a, _)| *a).collect();
    if !active.is_empty() {
        return active;
    }
    fresh().max_by_key(|(_, p)| p.seen).map(|(a, _)| *a).into_iter().collect()
}

#[cfg(test)]
mod tests {
    use super::*;
    use crate::client;

    const A: Token = [0xA; 16];
    const B: Token = [0xB; 16];
    const C: Token = [0xC; 16];

    fn socket() -> UdpSocket {
        let s = UdpSocket::bind("127.0.0.1:0").unwrap();
        s.set_read_timeout(Some(Duration::from_millis(20))).unwrap();
        s
    }

    fn addr(s: &UdpSocket) -> SocketAddr {
        s.local_addr().unwrap()
    }

    /// Everything that is waiting on a socket, and where it came from.
    fn drain(s: &UdpSocket) -> Vec<(Vec<u8>, SocketAddr)> {
        let mut buf = [0u8; 2048];
        std::iter::from_fn(|| s.recv_from(&mut buf).ok().map(|(n, from)| (buf[..n].to_vec(), from))).collect()
    }

    /// One player: the stand-ins for WireGuard on the server and on the PC, and a real client between them.
    struct Player {
        name: u8,
        server_wg: UdpSocket,
        pc_wg: UdpSocket,
        relay: SocketAddr,
        client: Option<client::Client>,
    }

    impl Player {
        fn new(name: u8, server: SocketAddr, server_wg: UdpSocket, token: Token, copies: usize) -> Self {
            let local = socket();
            let relay = addr(&local);
            let config = client::Config { server, token, paths: 8, copies };
            Self { name, server_wg, pc_wg: socket(), relay, client: Some(client::Client::start(local, config).unwrap()) }
        }

        /// Sends one numbered packet each way for each round, and returns how many different ones arrived up and down. Fails on
        /// anything that is not this player's own.
        fn play(&self, rounds: u8) -> (usize, usize) {
            let (mut up, mut down) = (HashSet::new(), HashSet::new());
            for i in 0..rounds {
                self.pc_wg.send_to(&[self.name, b'u', i], self.relay).unwrap();
                for (p, from) in drain(&self.server_wg) {
                    assert_eq!(p[..2], [self.name, b'u'], "someone else's packet reached this player's interface");
                    self.server_wg.send_to(&[self.name, b'd', p[2]], from).unwrap();
                    up.insert(p[2]);
                }
                for (p, _) in drain(&self.pc_wg) {
                    assert_eq!(p[..2], [self.name, b'd'], "someone else's reply reached this player's PC");
                    down.insert(p[2]);
                }
            }
            (up.len(), down.len())
        }
    }

    /// Starts a server and returns its address, how to stop it, and where to leave a new client list.
    #[allow(clippy::type_complexity)]
    fn serve(list: Vec<(Token, SocketAddr)>) -> (SocketAddr, impl FnOnce(), Arc<Mutex<Option<Vec<(Token, SocketAddr)>>>>) {
        let (public, stop, next) = (socket(), Arc::new(AtomicBool::new(false)), Arc::new(Mutex::new(None)));
        let server = addr(&public);
        let running = {
            let (stop, next) = (stop.clone(), next.clone());
            thread::spawn(move || run(public, &list, stop, || lock(&next).take()).unwrap())
        };
        let end = move || {
            stop.store(true, Ordering::Relaxed);
            running.join().unwrap();
        };
        (server, end, next)
    }

    fn two_players(copies: usize) {
        let (wg_a, wg_b) = (socket(), socket());
        let (server, end, _) = serve(vec![(A, addr(&wg_a)), (B, addr(&wg_b))]);
        let a = Player::new(b'A', server, wg_a, A, copies);
        let mut b = Player::new(b'B', server, wg_b, B, copies);
        thread::sleep(Duration::from_millis(600)); // until both have measured their paths
        let ((a_up, a_down), (b_up, b_down)) = thread::scope(|s| {
            let (a, b) = (s.spawn(|| a.play(50)), s.spawn(|| b.play(50))); // both at the same time
            (a.join().unwrap(), b.join().unwrap())
        });
        assert!(a_up > 45 && a_down > 45 && b_up > 45 && b_down > 45, "{a_up} {a_down} {b_up} {b_down}");

        // B's PC goes dark while its game server keeps talking. A must not notice, and must not get B's packets.
        let relay_b = {
            b.pc_wg.send_to(b"Bu.", b.relay).unwrap();
            thread::sleep(Duration::from_millis(50));
            drain(&b.server_wg)[0].1
        };
        b.client = None;
        let (up, down) = thread::scope(|s| {
            let noise = s.spawn(|| {
                for _ in 0..100 {
                    b.server_wg.send_to(b"Bd!", relay_b).unwrap();
                    thread::sleep(Duration::from_millis(10));
                }
            });
            let got = a.play(50);
            noise.join().unwrap();
            got
        });
        assert!(up > 45 && down > 45, "{up} {down}");
        drop(a);
        end();
    }

    #[test]
    fn two_players_never_get_each_others_packets() {
        two_players(1);
    }

    #[test]
    fn two_players_never_get_each_others_packets_with_copies() {
        two_players(2);
    }

    /// A real client throws away packets with another token, so only looking at the wire shows replies sent to everybody.
    #[test]
    fn replies_are_not_even_sent_to_another_player() {
        let (wg_a, wg_b, pc_a, pc_b) = (socket(), socket(), socket(), socket());
        let (server, end, _) = serve(vec![(A, addr(&wg_a)), (B, addr(&wg_b))]);
        let mut out = Vec::new();
        for (pc, token) in [(&pc_a, A), (&pc_b, B)] {
            for packet in [Packet::Probe { seq: 1, active: true }, Packet::Data(b"hello")] {
                encode(&token, &packet, &mut out);
                pc.send_to(&out, server).unwrap();
            }
        }
        thread::sleep(Duration::from_millis(100));
        drain(&pc_a);
        drain(&pc_b); // the answers to the probes
        for (wg, own, other, token) in [(&wg_a, &pc_a, &pc_b, A), (&wg_b, &pc_b, &pc_a, B)] {
            let relay = drain(wg)[0].1;
            wg.send_to(b"reply", relay).unwrap();
            thread::sleep(Duration::from_millis(50));
            encode(&token, &Packet::Data(b"reply"), &mut out);
            assert_eq!(drain(own), [(out.clone(), server)]);
            assert_eq!(drain(other), []);
        }
        end();
    }

    #[test]
    fn a_new_list_does_not_disturb_who_stays() {
        let (wg_a, wg_b, wg_c) = (socket(), socket(), socket());
        let (at_a, at_b, at_c) = (addr(&wg_a), addr(&wg_b), addr(&wg_c));
        let (server, end, next) = serve(vec![(A, at_a), (B, at_b)]);
        let (a, b) = (Player::new(b'A', server, wg_a, A, 2), Player::new(b'B', server, wg_b, B, 2));
        let c = Player::new(b'C', server, wg_c, C, 2);
        thread::sleep(Duration::from_millis(600));
        assert!(b.play(10).0 > 5);
        assert_eq!(c.play(5), (0, 0)); // not on the list yet
        let (up, down) = thread::scope(|s| {
            let game = s.spawn(|| a.play(60));
            thread::sleep(Duration::from_millis(500));
            *lock(&next) = Some(vec![(A, at_a), (C, at_c)]);
            game.join().unwrap()
        });
        assert!(up > 55 && down > 55, "{up} {down}");
        drain(&b.server_wg);
        assert_eq!(b.play(10).0, 0);
        assert!(c.play(10).0 > 5);
        end();
    }

    #[test]
    fn a_retired_client_leaves_no_thread() {
        let (public, wg) = (Arc::new(socket()), socket());
        let mut running = HashMap::new();
        apply(&public, &mut running, &[(A, addr(&wg))]);
        let left = Arc::downgrade(&running[&A].peers);
        apply(&public, &mut running, &[(B, addr(&wg))]);
        thread::sleep(TICK * 3);
        assert!(left.upgrade().is_none());
        running[&B].retired.store(true, Ordering::Relaxed);
    }

    #[test]
    fn config_text() {
        let (a, b) = ("0a".repeat(16), "0b".repeat(16));
        let good = format!("# relay\n\nlisten 0.0.0.0:51900\r\nclient {a} 127.0.0.1:51820\nclient {b} 127.0.0.1:51821\n");
        let config = parse_config(&good).unwrap();
        assert_eq!(config.listen.port(), 51900);
        assert_eq!(config.clients, [(A, "127.0.0.1:51820".parse().unwrap()), (B, "127.0.0.1:51821".parse().unwrap())]);
        for bad in [
            String::new(),
            "listen 0.0.0.0:51900".into(),
            format!("client {a} 127.0.0.1:51820"),
            format!("{good}listen 0.0.0.0:1"),
            format!("{good}client {a} 127.0.0.1:51822"),
            format!("{good}client {} 127.0.0.1:51820", "0c".repeat(16)),
            format!("{good}client 0c 127.0.0.1:51822"),
            format!("{good}client {} wg2", "0c".repeat(16)),
            format!("{good}hello"),
        ] {
            let e = parse_config(&bad).unwrap_err();
            assert!(!e.contains(&a), "{e}");
        }
    }

    #[test]
    fn a_token_belongs_to_one_address_until_it_goes_silent() {
        let (start, mut pins) = (Instant::now(), HashMap::new());
        let ip = |n: u8| IpAddr::from([192, 0, 2, n]);
        let at = |s: u64| start + Duration::from_secs(s);
        assert!(admit(&mut pins, [1; 16], ip(1), start));
        assert!(!admit(&mut pins, [1; 16], ip(2), start));
        assert!(admit(&mut pins, [2; 16], ip(2), start)); // another token has its own pin
        // Every packet from the owner starts the minute again, and a stranger's packets do not.
        assert!(admit(&mut pins, [1; 16], ip(1), at(50)));
        assert!(!admit(&mut pins, [1; 16], ip(2), at(100)));
        assert!(!admit(&mut pins, [1; 16], ip(2), at(109)));
        assert!(admit(&mut pins, [1; 16], ip(2), at(110)));
        assert!(!admit(&mut pins, [1; 16], ip(1), at(111)));
    }

    #[test]
    fn replies_go_to_active_paths_only() {
        let now = Instant::now();
        let addr = |p: u16| SocketAddr::from(([127, 0, 0, 1], p));
        let mut peers = HashMap::new();
        assert!(targets(&peers, now).is_empty());
        peers.insert(addr(1), Peer { seen: now, active: false });
        assert_eq!(targets(&peers, now), vec![addr(1)]);
        peers.insert(addr(2), Peer { seen: now, active: true });
        assert_eq!(targets(&peers, now), vec![addr(2)]);
        assert!(targets(&peers, now + PEER_TTL).is_empty());
    }
}
