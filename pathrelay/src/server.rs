//! Server end: decrypts what the PCs send, passes it to Riot from an ordinary socket, and sends the answers back.
//!
//! Every PC has its own key, connection, paths and sockets, so nothing of one PC can reach another. The server only ever
//! talks to Riot's networks: whoever stole a key could play through it, and nothing else.

use crate::crypto::{derive, random, Key};
use crate::lock;
use crate::proto::{id_of, parse_key, read_hello, welcome, Flow, Id, Message, Random, Session, Side, HELLO};
use std::collections::{HashMap, HashSet};
use std::io;
use std::net::{Ipv4Addr, SocketAddr, UdpSocket};
use std::sync::atomic::{AtomicBool, Ordering};
use std::sync::{Arc, Mutex};
use std::thread;
use std::time::{Duration, Instant};

const PEER_TTL: Duration = Duration::from_secs(3);
const MAX_PEERS: usize = 64;
const TICK: Duration = Duration::from_millis(200);
/// A conversation the game left. It sends several packets a second as long as it runs.
const FLOW_TTL: Duration = Duration::from_secs(60);
const MAX_FLOWS: usize = 32;
/// Hellos that were answered and not used yet.
const MAX_WAITING: usize = 16;

/// The networks Riot Games announces to the internet (AS6507, from RIPEstat on 2026-12-29), without the parts inside others.
const RIOT: [(Ipv4Addr, u8); 12] = [
    (Ipv4Addr::new(43, 229, 64, 0), 22),
    (Ipv4Addr::new(45, 7, 36, 0), 22),
    (Ipv4Addr::new(45, 250, 208, 0), 22),
    (Ipv4Addr::new(103, 219, 128, 0), 22),
    (Ipv4Addr::new(103, 240, 224, 0), 22),
    (Ipv4Addr::new(104, 160, 128, 0), 19),
    (Ipv4Addr::new(138, 0, 12, 0), 22),
    (Ipv4Addr::new(151, 106, 246, 0), 23),
    (Ipv4Addr::new(151, 106, 248, 0), 21),
    (Ipv4Addr::new(162, 249, 72, 0), 21),
    (Ipv4Addr::new(185, 40, 64, 0), 22),
    (Ipv4Addr::new(192, 64, 168, 0), 21),
];

/// What the server's config file says.
#[derive(Debug, Clone, PartialEq, Eq)]
pub struct Config {
    /// The address that faces the internet.
    pub listen: SocketAddr,
    /// The key of each PC.
    pub keys: Vec<Key>,
    /// The networks the PCs may reach, as address and length.
    pub allow: Vec<(Ipv4Addr, u8)>,
}

/// Reads a config: one `listen <ip:port>` line, and a `client <key>` line for each PC. `allow <network/length>` lines replace
/// Riot's networks, for tests. Empty lines and lines that start with # are skipped.
pub fn parse_config(text: &str) -> Result<Config, String> {
    let (mut listen, mut keys, mut allow) = (None, Vec::new(), Vec::new());
    for (i, line) in text.lines().enumerate() {
        // Never repeats the line itself: errors go to the log, and the line may hold a key.
        let bad = |why: &str| format!("line {}: {why}", i + 1);
        match line.split_whitespace().collect::<Vec<_>>().as_slice() {
            [] => {}
            [first, ..] if first.starts_with('#') => {}
            ["listen", at] if listen.is_none() => {
                listen = Some(at.parse().map_err(|_| bad("not an ip:port address"))?);
            }
            ["client", key] => {
                let key = parse_key(key).map_err(|e| bad(&e))?;
                // Two PCs on one key would keep throwing each other out.
                if keys.contains(&key) {
                    return Err(bad("another client already has this key"));
                }
                keys.push(key);
            }
            ["allow", network] => {
                let parts = network.split_once('/').and_then(|(ip, n)| Some((ip.parse().ok()?, n.parse().ok()?)));
                allow.push(parts.filter(|(_, n)| *n <= 32).ok_or_else(|| bad("not a network like 162.249.72.0/21"))?);
            }
            _ => return Err(bad("expected one \"listen <ip:port>\", \"client <key>\" or \"allow <network/length>\"")),
        }
    }
    if keys.is_empty() {
        return Err("there is no client line".into());
    }
    if allow.is_empty() {
        allow = RIOT.to_vec();
    }
    Ok(Config { listen: listen.ok_or("there is no listen line")?, keys, allow })
}

fn allowed(networks: &[(Ipv4Addr, u8)], ip: Ipv4Addr) -> bool {
    networks.iter().any(|(net, n)| (u32::from(*net) ^ u32::from(ip)).checked_shr(32 - u32::from(*n)).unwrap_or(0) == 0)
}

struct Peer {
    seen: Instant,
    active: bool,
}

/// The way back to one PC, which the threads that read Riot's answers share.
#[derive(Default)]
struct Link {
    session: Option<Session>,
    peers: HashMap<SocketAddr, Peer>,
}

/// One conversation with a match server.
struct Upstream {
    socket: Arc<UdpSocket>,
    used: Instant,
    closed: Arc<AtomicBool>,
}

impl Drop for Upstream {
    fn drop(&mut self) {
        self.closed.store(true, Ordering::Relaxed); // its thread ends by itself
    }
}

/// One PC.
struct Client {
    key: Key,
    link: Arc<Mutex<Link>>,
    /// The running connection's name, kept here too, so that looking it up needs no lock.
    current: Option<Id>,
    /// Connections that were answered. The first genuine packet on one makes it the running one, so a recorded hello,
    /// which can't be followed by a genuine packet, changes nothing.
    waiting: Vec<(Random, Session)>,
    /// Hellos of all connections that ever ran. Their packets could be played back, so they never start again.
    used: HashSet<Random>,
    flows: HashMap<Flow, Upstream>,
}

impl Client {
    fn new(key: Key) -> Self {
        Self { key, link: Arc::default(), current: None, waiting: Vec::new(), used: HashSet::new(), flows: HashMap::new() }
    }

    /// Answers a hello. The server's random part comes from its own secret and the PC's part, so a hello that arrives over 16
    /// paths gets the same answer 16 times.
    fn answer(&mut self, secret: &Key, ours: Random) -> Option<Vec<u8>> {
        if self.used.contains(&ours) {
            return None;
        }
        let mut theirs = Random::default();
        theirs.copy_from_slice(&derive(secret, &ours)[..16]);
        if !self.waiting.iter().any(|(r, _)| *r == ours) {
            if self.waiting.len() >= MAX_WAITING {
                self.waiting.remove(0);
            }
            self.waiting.push((ours, Session::new(&self.key, &ours, &theirs, Side::Server)));
        }
        Some(welcome(&self.key, &ours, &theirs))
    }

    /// Whether a packet names one of this PC's connections.
    fn knows(&self, id: Id) -> bool {
        self.current == Some(id) || self.waiting.iter().any(|(_, s)| s.id() == id)
    }

    /// Opens a packet of the running connection, or moves to a waiting one if the packet proves that the PC uses it.
    fn open<'a>(&mut self, id: Id, packet: &'a mut [u8]) -> Option<Message<'a>> {
        if self.current == Some(id) {
            return lock(&self.link).session.as_mut()?.open(packet);
        }
        let i = self.waiting.iter().position(|(_, s)| s.id() == id)?;
        let message = self.waiting[i].1.open(packet)?;
        let (ours, session) = self.waiting.swap_remove(i);
        self.used.insert(ours);
        self.current = Some(id);
        // The conversations with Riot stay, so a match goes on even if the PC's end was restarted.
        *lock(&self.link) = Link { session: Some(session), peers: HashMap::new() };
        Some(message)
    }

    /// Passes a packet of the game to Riot.
    fn forward(&mut self, public: &Arc<UdpSocket>, flow: Flow, body: &[u8], now: Instant) {
        if !self.flows.contains_key(&flow) {
            if self.flows.len() >= MAX_FLOWS {
                let oldest = self.flows.iter().min_by_key(|(_, u)| u.used).map(|(f, _)| *f);
                oldest.and_then(|f| self.flows.remove(&f));
            }
            match upstream(public, flow, &self.link, now) {
                Ok(new) => drop(self.flows.insert(flow, new)),
                Err(e) => return eprintln!("no socket for a match: {e}"),
            }
        }
        if let Some(u) = self.flows.get_mut(&flow) {
            u.used = now;
            let _ = u.socket.send(body); // the game repeats what is lost
        }
    }
}

/// Opens a socket to a match server, and a thread that sends everything from there back to the PC.
fn upstream(public: &Arc<UdpSocket>, flow: Flow, link: &Arc<Mutex<Link>>, now: Instant) -> io::Result<Upstream> {
    let socket = Arc::new(UdpSocket::bind("0.0.0.0:0")?);
    socket.connect(flow.server)?;
    socket.set_read_timeout(Some(TICK))?;
    let closed = Arc::new(AtomicBool::new(false));
    let (public, link, from, stop) = (public.clone(), link.clone(), socket.clone(), closed.clone());
    thread::Builder::new().spawn(move || {
        let (mut buf, mut out) = ([0; 2048], Vec::with_capacity(2048));
        while !stop.load(Ordering::Relaxed) {
            // Errors here are timeouts, or a match server that is gone. Both pass.
            let Ok(n) = from.recv(&mut buf) else {
                thread::sleep(Duration::from_millis(1));
                continue;
            };
            let to = {
                let mut link = lock(&link);
                let Some(session) = &mut link.session else { continue };
                session.seal(&Message::Game(flow, &buf[..n]), &mut out);
                targets(&link.peers, Instant::now())
            };
            for addr in to {
                let _ = public.send_to(&out, addr); // a lost copy is what the other copies are for
            }
        }
    })?;
    Ok(Upstream { socket, used: now, closed })
}

/// Runs the server until `stop` is set. `public` faces the internet. `reload` is asked all the time, and answers with a new
/// config when there is one. PCs that are on both lists keep playing through the change.
pub fn run(public: UdpSocket, config: Config, stop: Arc<AtomicBool>, reload: impl Fn() -> Option<Config>) -> io::Result<()> {
    public.set_read_timeout(Some(TICK))?;
    let public = Arc::new(public);
    let secret: Key = random()?;
    let mut allow = config.allow;
    // Only this thread touches the list, so looking a PC up needs no lock.
    let mut clients: Vec<Client> = config.keys.into_iter().map(Client::new).collect();
    let (mut buf, mut out, mut swept) = ([0; 2048], Vec::with_capacity(64), Instant::now());
    while !stop.load(Ordering::Relaxed) {
        if let Some(new) = reload() {
            allow = new.allow;
            clients.retain(|c| new.keys.contains(&c.key));
            for key in new.keys {
                if !clients.iter().any(|c| c.key == key) {
                    clients.push(Client::new(key));
                }
            }
        }
        let received = public.recv_from(&mut buf);
        let now = Instant::now();
        if now.duration_since(swept) >= FLOW_TTL / 10 {
            swept = now;
            clients.iter_mut().for_each(|c| c.flows.retain(|_, u| now.duration_since(u.used) < FLOW_TTL));
        }
        let Ok((n, from)) = received else {
            thread::sleep(Duration::from_millis(1));
            continue;
        };
        let packet = &mut buf[..n];
        if packet.first() == Some(&HELLO) {
            let answer = clients.iter_mut().find_map(|c| read_hello(&c.key, packet).map(|ours| c.answer(&secret, ours)));
            if let Some(Some(answer)) = answer {
                let _ = public.send_to(&answer, from);
            }
            continue;
        }
        let Some(id) = id_of(packet) else { continue };
        let Some(client) = clients.iter_mut().find(|c| c.knows(id)) else { continue };
        match client.open(id, packet) {
            Some(Message::Game(flow, body)) => {
                if flow.server.port() != 0 && allowed(&allow, *flow.server.ip()) {
                    client.forward(&public, flow, body, now);
                }
            }
            Some(Message::Probe { seq, active }) => {
                let mut link = lock(&client.link);
                if let Some(session) = &mut link.session {
                    session.seal(&Message::Ack { seq }, &mut out);
                }
                link.peers.retain(|_, p| now.duration_since(p.seen) < PEER_TTL);
                if link.peers.len() < MAX_PEERS || link.peers.contains_key(&from) {
                    link.peers.insert(from, Peer { seen: now, active });
                }
                drop(link);
                let _ = public.send_to(&out, from);
            }
            _ => {}
        }
    }
    Ok(())
}

/// The paths the PC asked for, or the most recent one if it asked for none.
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
    use crate::door::Door;
    use crate::proto::{hello, read_welcome};
    use std::net::SocketAddrV4;
    use std::sync::atomic::AtomicU8;

    const A: Key = [0xA; 32];
    const B: Key = [0xB; 32];
    const C: Key = [0xC; 32];
    const HOME: Ipv4Addr = Ipv4Addr::LOCALHOST;

    fn socket() -> UdpSocket {
        let s = UdpSocket::bind("127.0.0.1:0").unwrap();
        s.set_read_timeout(Some(Duration::from_millis(20))).unwrap();
        s
    }

    fn addr(s: &UdpSocket) -> SocketAddrV4 {
        match s.local_addr().unwrap() {
            SocketAddr::V4(a) => a,
            SocketAddr::V6(_) => unreachable!(),
        }
    }

    /// Everything that is waiting on a socket, and where it came from.
    fn drain(s: &UdpSocket) -> Vec<(Vec<u8>, SocketAddr)> {
        let mut buf = [0u8; 2048];
        std::iter::from_fn(|| s.recv_from(&mut buf).ok().map(|(n, from)| (buf[..n].to_vec(), from))).collect()
    }

    fn config(keys: &[Key]) -> Config {
        Config { listen: "127.0.0.1:0".parse().unwrap(), keys: keys.to_vec(), allow: vec![(HOME, 32)] }
    }

    struct Running {
        at: SocketAddr,
        next: Arc<Mutex<Option<Config>>>,
        stop: Arc<AtomicBool>,
        thread: Option<thread::JoinHandle<()>>,
    }

    impl Drop for Running {
        fn drop(&mut self) {
            self.stop.store(true, Ordering::Relaxed);
            let ended = self.thread.take().unwrap().join();
            assert!(ended.is_ok() || thread::panicking());
        }
    }

    fn serve_on(public: UdpSocket, keys: &[Key]) -> Running {
        let (at, stop, next) = (public.local_addr().unwrap(), Arc::new(AtomicBool::new(false)), Arc::new(Mutex::new(None)));
        let (config, s, n) = (config(keys), stop.clone(), next.clone());
        let thread = Some(thread::spawn(move || run(public, config, s, || lock(&n).take()).unwrap()));
        Running { at, next, stop, thread }
    }

    fn serve(keys: &[Key]) -> Running {
        serve_on(socket(), keys)
    }

    /// One player: a game, a real client, and the match server it talks to.
    struct Player {
        name: u8,
        riot: UdpSocket,
        game: UdpSocket,
        door: SocketAddrV4,
        client: Option<client::Client>,
    }

    /// Each player listens on an own address, since Windows keeps a used port busy for a moment.
    static NEXT: AtomicU8 = AtomicU8::new(10);

    impl Player {
        fn new(name: u8, server: SocketAddr, key: Key, copies: usize) -> Self {
            let riot = socket();
            let door = SocketAddrV4::new(Ipv4Addr::new(127, 0, 77, NEXT.fetch_add(1, Ordering::Relaxed)), addr(&riot).port());
            let mut player = Self { name, riot, game: socket(), door, client: None };
            player.connect(server, key, copies);
            player
        }

        fn connect(&mut self, server: SocketAddr, key: Key, copies: usize) {
            let door = Door { at: *self.door.ip(), server: HOME, ports: self.door.port()..=self.door.port() };
            self.client = Some(client::Client::start(client::Config { server, key, paths: 8, copies, doors: vec![door] }).unwrap());
        }

        /// Sends one numbered packet each way for each round, and returns how many different ones arrived up and down. Fails on
        /// anything that is not this player's own, and on anything that arrives twice.
        fn play(&self, rounds: u8) -> (usize, usize) {
            let (mut up, mut down) = (HashSet::new(), HashSet::new());
            for i in 0..rounds {
                self.game.send_to(&[self.name, b'u', i], self.door).unwrap();
                for (p, from) in drain(&self.riot) {
                    assert_eq!(p[..2], [self.name, b'u'], "someone else's packet reached this player's match");
                    self.riot.send_to(&[self.name, b'd', p[2]], from).unwrap();
                    assert!(up.insert(p[2]), "a copy reached Riot");
                }
                for (p, from) in drain(&self.game) {
                    assert_eq!(p[..2], [self.name, b'd'], "someone else's reply reached this player's PC");
                    assert_eq!(from, self.door.into(), "the reply must seem to come from the match server");
                    assert!(down.insert(p[2]), "a copy reached the game");
                }
            }
            (up.len(), down.len())
        }
    }

    fn two_players(copies: usize) {
        let server = serve(&[A, B]);
        let (a, mut b) = (Player::new(b'A', server.at, A, copies), Player::new(b'B', server.at, B, copies));
        thread::sleep(Duration::from_millis(900)); // until both are connected and have measured their paths
        let ((a_up, a_down), (b_up, b_down)) = thread::scope(|s| {
            let (a, b) = (s.spawn(|| a.play(50)), s.spawn(|| b.play(50))); // both at the same time
            (a.join().unwrap(), b.join().unwrap())
        });
        assert!(a_up > 45 && a_down > 45 && b_up > 45 && b_down > 45, "{a_up} {a_down} {b_up} {b_down}");

        // B's PC goes dark while its match server keeps talking. A must not notice, and must not get B's packets.
        b.game.send_to(b"Bu.", b.door).unwrap();
        thread::sleep(Duration::from_millis(50));
        let back = drain(&b.riot)[0].1;
        b.client = None;
        let (up, down) = thread::scope(|s| {
            let noise = s.spawn(|| {
                for _ in 0..100 {
                    b.riot.send_to(b"Bd!", back).unwrap();
                    thread::sleep(Duration::from_millis(10));
                }
            });
            let got = a.play(50);
            noise.join().unwrap();
            got
        });
        assert!(up > 45 && down > 45, "{up} {down}");
    }

    #[test]
    fn two_players_never_get_each_others_packets() {
        two_players(1);
    }

    #[test]
    fn two_players_never_get_each_others_packets_with_copies() {
        two_players(2);
    }

    /// A PC without the rest of the client, to look at single packets.
    struct Wire {
        socket: UdpSocket,
        session: Session,
        hello: Vec<u8>,
        sent: Vec<Vec<u8>>,
    }

    impl Wire {
        fn connect(server: SocketAddr, key: &Key) -> Option<Self> {
            let (socket, ours) = (socket(), random().unwrap());
            let hello = hello(key, &ours);
            socket.send_to(&hello, server).unwrap();
            let mut buf = [0; 100];
            let n = socket.recv(&mut buf).ok()?;
            let session = Session::new(key, &ours, &read_welcome(key, &ours, &buf[..n])?, Side::Client);
            Some(Self { socket, session, hello, sent: Vec::new() })
        }

        fn send(&mut self, server: SocketAddr, message: &Message) {
            let mut out = Vec::new();
            self.session.seal(message, &mut out);
            self.socket.send_to(&out, server).unwrap();
            self.sent.push(out);
        }

        /// The contents of the game packets that arrived, and the number of answers to probes.
        fn got(&mut self) -> (Vec<Vec<u8>>, usize) {
            let (mut game, mut acks) = (Vec::new(), 0);
            for (mut p, _) in drain(&self.socket) {
                match self.session.open(&mut p) {
                    Some(Message::Game(_, body)) => game.push(body.to_vec()),
                    Some(Message::Ack { .. }) => acks += 1,
                    other => panic!("{other:?}"),
                }
            }
            (game, acks)
        }
    }

    const PROBE: Message = Message::Probe { seq: 1, active: true };

    /// A real client throws away what it can't decrypt, so only looking at the wire shows replies sent to everybody.
    #[test]
    fn replies_are_not_even_sent_to_another_player() {
        let server = serve(&[A, B]);
        let mut pcs = [A, B].map(|key| (Wire::connect(server.at, &key).unwrap(), socket()));
        for (pc, riot) in &mut pcs {
            pc.send(server.at, &PROBE);
            pc.send(server.at, &Message::Game(Flow { port: 1, server: addr(riot) }, b"hello"));
        }
        let back = [drain(&pcs[0].1)[0].1, drain(&pcs[1].1)[0].1];
        assert!(pcs.iter_mut().all(|(pc, _)| pc.got() == (vec![], 1)));
        for (own, other) in [(0, 1), (1, 0)] {
            pcs[own].1.send_to(b"reply", back[own]).unwrap();
            thread::sleep(Duration::from_millis(50));
            assert_eq!(pcs[own].0.got(), (vec![b"reply".to_vec()], 0));
            assert!(drain(&pcs[other].0.socket).is_empty());
        }
    }

    #[test]
    fn recorded_packets_are_worth_nothing() {
        let server = serve(&[A]);
        let (riot, thief) = (socket(), UdpSocket::bind("127.0.0.2:0").unwrap());
        thief.set_read_timeout(Some(Duration::from_millis(100))).unwrap();
        let mut old = Wire::connect(server.at, &A).unwrap();
        let flow = Flow { port: 1, server: addr(&riot) };
        old.send(server.at, &PROBE);
        old.send(server.at, &Message::Game(flow, b"one"));
        let back = drain(&riot)[0].1;
        let replay = |wire: &Wire| {
            for packet in std::iter::once(&wire.hello).chain(&wire.sent) {
                thief.send_to(packet, server.at).unwrap();
            }
            assert!(drain(&thief).is_empty(), "the thief got an answer");
            assert!(drain(&riot).is_empty(), "the thief reached Riot");
        };
        replay(&old); // while the connection runs
        let mut new = Wire::connect(server.at, &A).unwrap();
        new.send(server.at, &PROBE);
        assert_eq!(new.got(), (vec![], 1));
        replay(&old); // after the PC moved to another one
        riot.send_to(b"reply", back).unwrap();
        thread::sleep(Duration::from_millis(50));
        assert_eq!(new.got(), (vec![b"reply".to_vec()], 0)); // and the match went on over the new connection
        assert!(drain(&thief).is_empty());
    }

    /// A hello can be recorded and sent again before the PC uses its answer. That must not end the running connection.
    #[test]
    fn a_hello_alone_changes_nothing() {
        let server = serve(&[A]);
        let mut pc = Wire::connect(server.at, &A).unwrap();
        pc.send(server.at, &PROBE);
        for _ in 0..3 * MAX_WAITING {
            assert!(Wire::connect(server.at, &A).is_some());
        }
        pc.send(server.at, &PROBE);
        assert_eq!(pc.got().1, 2);
        assert!(Wire::connect(server.at, &B).is_none(), "a key that isn't on the list");
    }

    #[test]
    fn only_riot_can_be_reached() {
        let server = serve(&[A]);
        let mut pc = Wire::connect(server.at, &A).unwrap();
        let (riot, other) = (socket(), UdpSocket::bind("127.0.0.3:0").unwrap());
        other.set_read_timeout(Some(Duration::from_millis(100))).unwrap();
        for to in [&other, &riot] {
            pc.send(server.at, &Message::Game(Flow { port: 1, server: addr(to) }, b"hello"));
        }
        assert_eq!(drain(&riot).len(), 1);
        assert!(drain(&other).is_empty());

        let real = parse_config(&format!("listen 0.0.0.0:51900\nclient {}", "0a".repeat(32))).unwrap().allow;
        for ip in ["162.249.72.5", "162.249.79.255", "104.160.141.3", "185.40.64.65", "151.106.255.1"] {
            assert!(allowed(&real, ip.parse().unwrap()), "{ip}");
        }
        for ip in ["162.249.80.0", "162.249.71.255", "10.0.0.4", "168.63.129.16", "169.254.169.254", "127.0.0.1", "1.1.1.1"] {
            assert!(!allowed(&real, ip.parse().unwrap()), "{ip}");
        }
        assert!(allowed(&[(HOME, 0)], "9.9.9.9".parse().unwrap()));
    }

    #[test]
    fn a_new_list_does_not_disturb_who_stays() {
        let server = serve(&[A, B]);
        let (a, b, c) =
            (Player::new(b'A', server.at, A, 2), Player::new(b'B', server.at, B, 2), Player::new(b'C', server.at, C, 2));
        thread::sleep(Duration::from_millis(900));
        assert!(b.play(10).0 > 5);
        assert_eq!(c.play(5), (0, 0)); // not on the list yet
        let (up, down) = thread::scope(|s| {
            let game = s.spawn(|| a.play(60));
            thread::sleep(Duration::from_millis(500));
            *lock(&server.next) = Some(config(&[A, C]));
            game.join().unwrap()
        });
        assert!(up > 55 && down > 55, "{up} {down}");
        drain(&b.riot);
        assert_eq!(b.play(10).0, 0);
        assert!(c.play(10).0 > 5);
    }

    #[test]
    fn the_client_comes_back_after_either_end_restarts() {
        let server = serve(&[A]);
        let at = server.at;
        let mut a = Player::new(b'A', at, A, 2);
        thread::sleep(Duration::from_millis(900));
        assert!(a.play(10).1 > 5);
        a.client = None;
        thread::sleep(Duration::from_millis(400));
        a.connect(at, A, 2);
        thread::sleep(Duration::from_millis(900));
        assert!(a.play(10).1 > 5);
        drop(server);
        thread::sleep(TICK * 2); // until its last threads let go of the port
        let _again = serve_on(UdpSocket::bind(at).unwrap(), &[A]);
        thread::sleep(Duration::from_millis(2500));
        drain(&a.riot);
        assert!(a.play(10).1 > 5);
        assert!(a.client.as_ref().unwrap().silent() < Duration::from_millis(600));
        assert!(a.client.as_ref().unwrap().received() > 0 && a.client.as_ref().unwrap().open() == 1);
    }

    #[test]
    fn a_match_that_ended_leaves_no_thread() {
        let (public, riot, mut client) = (Arc::new(socket()), socket(), Client::new(A));
        for port in 0..MAX_FLOWS as u16 + 3 {
            client.forward(&public, Flow { port, server: addr(&riot) }, b"hi", Instant::now());
        }
        assert_eq!(client.flows.len(), MAX_FLOWS);
        assert_eq!(drain(&riot).len(), MAX_FLOWS + 3);
        let left = Arc::downgrade(&client.link);
        drop(client);
        thread::sleep(TICK * 3);
        assert!(left.upgrade().is_none());
    }

    #[test]
    fn config_text() {
        let (a, b) = ("0a".repeat(32), "0b".repeat(32));
        let good = format!("# relay\n\nlisten 0.0.0.0:51900\r\nclient {a}\nclient {b}\n");
        let config = parse_config(&good).unwrap();
        assert_eq!((config.listen.port(), config.keys, config.allow), (51900, vec![A, B], RIOT.to_vec()));
        assert_eq!(parse_config(&format!("{good}allow 10.1.0.0/16")).unwrap().allow, [(Ipv4Addr::new(10, 1, 0, 0), 16)]);
        for bad in [
            String::new(),
            "listen 0.0.0.0:51900".into(),
            format!("client {a}"),
            format!("{good}listen 0.0.0.0:1"),
            format!("{good}client {a}"),
            format!("{good}client 0c"),
            format!("{good}client {} 127.0.0.1:1", "0c".repeat(32)),
            format!("{good}allow 1.2.3.4"),
            format!("{good}allow 1.2.3.4/33"),
            format!("{good}hello"),
        ] {
            let e = parse_config(&bad).unwrap_err();
            assert!(!e.contains(&a), "{e}");
        }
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
