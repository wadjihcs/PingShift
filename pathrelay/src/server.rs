//! Server end: passes WireGuard packets between the client's paths and the local WireGuard port.

use crate::lock;
use crate::proto::{decode, encode, Packet, Token};
use std::collections::HashMap;
use std::io;
use std::net::{IpAddr, SocketAddr, UdpSocket};
use std::sync::atomic::{AtomicBool, Ordering};
use std::sync::{Arc, Mutex};
use std::thread;
use std::time::{Duration, Instant};

const PEER_TTL: Duration = Duration::from_secs(3);
const MAX_PEERS: usize = 64;
const PIN_TTL: Duration = Duration::from_secs(60);

struct Peer {
    seen: Instant,
    active: bool,
}

/// The one address that may use a token.
struct Pin {
    ip: IpAddr,
    seen: Instant,
}

/// Runs the server until `stop` is set. `public` faces the internet and `wireguard` is WireGuard's local address.
pub fn run(public: UdpSocket, wireguard: SocketAddr, token: Token, stop: Arc<AtomicBool>) -> io::Result<()> {
    let local = UdpSocket::bind(if wireguard.is_ipv4() { "127.0.0.1:0" } else { "[::1]:0" })?;
    local.connect(wireguard)?;
    let tick = Some(Duration::from_millis(200));
    local.set_read_timeout(tick)?;
    public.set_read_timeout(tick)?;
    let peers: Arc<Mutex<HashMap<SocketAddr, Peer>>> = Arc::default();

    let back = {
        let (public, local, peers, stop) = (public.try_clone()?, local.try_clone()?, peers.clone(), stop.clone());
        thread::spawn(move || {
            let (mut buf, mut out) = ([0u8; 2048], Vec::with_capacity(2048));
            while !stop.load(Ordering::Relaxed) {
                // Errors here are timeouts, or WireGuard not running yet. Both pass.
                let Ok(n) = local.recv(&mut buf) else {
                    thread::sleep(Duration::from_millis(1));
                    continue;
                };
                encode(&token, &Packet::Data(&buf[..n]), &mut out);
                for addr in targets(&lock(&peers), Instant::now()) {
                    let _ = public.send_to(&out, addr); // a lost copy is what the other copies are for
                }
            }
        })
    };

    let mut pins = HashMap::new();
    let (mut buf, mut out) = ([0u8; 2048], Vec::with_capacity(64));
    while !stop.load(Ordering::Relaxed) {
        let Ok((n, from)) = public.recv_from(&mut buf) else {
            thread::sleep(Duration::from_millis(1));
            continue;
        };
        let Some(packet) = decode(&token, &buf[..n]) else { continue };
        if !admit(&mut pins, token, from.ip(), Instant::now()) {
            continue;
        }
        match packet {
            Packet::Data(body) => {
                let _ = local.send(body);
            }
            Packet::Probe { seq, active } => {
                encode(&token, &Packet::Ack { seq }, &mut out);
                let _ = public.send_to(&out, from);
                let (mut peers, now) = (lock(&peers), Instant::now());
                peers.retain(|_, p| now.duration_since(p.seen) < PEER_TTL);
                if peers.len() < MAX_PEERS || peers.contains_key(&from) {
                    peers.insert(from, Peer { seen: now, active });
                }
            }
            Packet::Ack { .. } => {}
        }
    }
    let _ = back.join();
    Ok(())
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