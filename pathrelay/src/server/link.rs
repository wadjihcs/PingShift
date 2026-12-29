//! The way back to one PC: its connection, and the paths it asked for.

use crate::domain::protocol::{Flow, Message};
use crate::domain::session::Session;
use crate::lock;
use std::collections::HashMap;
use std::net::SocketAddr;
use std::sync::{Arc, Mutex};
use std::time::{Duration, Instant};

const PEER_TTL: Duration = Duration::from_secs(3);
const MAX_PEERS: usize = 64;

/// Shared with the threads that read Riot's answers.
#[derive(Clone, Default)]
pub struct Link(Arc<Mutex<Inner>>);

#[derive(Default)]
struct Inner {
    session: Option<Session>,
    peers: Peers,
}

impl Link {
    /// Moves to a new connection, whose paths are not known yet.
    pub fn start(&self, session: Session) {
        *lock(&self.0) = Inner { session: Some(session), peers: Peers::default() };
    }

    /// Decrypts a packet of the running connection.
    pub fn open<'a>(&self, packet: &'a mut [u8]) -> Option<Message<'a>> {
        lock(&self.0).session.as_mut()?.open(packet)
    }

    /// Writes the answer to a probe, and remembers the path it came over.
    pub fn acknowledge(&self, seq: u32, active: bool, from: SocketAddr, now: Instant, out: &mut Vec<u8>) {
        let mut link = lock(&self.0);
        if let Some(session) = &mut link.session {
            session.seal(&Message::Ack { seq }, out);
        }
        link.peers.note(from, active, now);
    }

    /// Writes one of Riot's packets for the PC, and returns where to send it. Nowhere if there is no connection.
    pub fn wrap(&self, flow: Flow, body: &[u8], out: &mut Vec<u8>) -> Vec<SocketAddr> {
        let mut link = lock(&self.0);
        let Some(session) = &mut link.session else { return Vec::new() };
        session.seal(&Message::Game(flow, body), out);
        link.peers.targets(Instant::now())
    }

    /// Tells later whether anybody still uses the link.
    #[cfg(test)]
    pub fn watch(&self) -> impl Fn() -> bool {
        let weak = Arc::downgrade(&self.0);
        move || weak.strong_count() > 0
    }
}

struct Peer {
    seen: Instant,
    active: bool,
}

/// The PC's addresses, one for each path. A path that stops sending probes is forgotten.
#[derive(Default)]
struct Peers(HashMap<SocketAddr, Peer>);

impl Peers {
    fn note(&mut self, from: SocketAddr, active: bool, now: Instant) {
        self.0.retain(|_, p| now.duration_since(p.seen) < PEER_TTL);
        if self.0.len() < MAX_PEERS || self.0.contains_key(&from) {
            self.0.insert(from, Peer { seen: now, active });
        }
    }

    /// The paths the PC asked for, or the most recent one if it asked for none.
    fn targets(&self, now: Instant) -> Vec<SocketAddr> {
        let fresh = || self.0.iter().filter(|(_, p)| now.duration_since(p.seen) < PEER_TTL);
        let active: Vec<_> = fresh().filter(|(_, p)| p.active).map(|(a, _)| *a).collect();
        if !active.is_empty() {
            return active;
        }
        fresh().max_by_key(|(_, p)| p.seen).map(|(a, _)| *a).into_iter().collect()
    }
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn replies_go_to_active_paths_only() {
        let now = Instant::now();
        let addr = |p: u16| SocketAddr::from(([127, 0, 0, 1], p));
        let mut peers = Peers::default();
        assert!(peers.targets(now).is_empty());
        peers.note(addr(1), false, now);
        assert_eq!(peers.targets(now), vec![addr(1)]);
        peers.note(addr(2), true, now);
        assert_eq!(peers.targets(now), vec![addr(2)]);
        assert!(peers.targets(now + PEER_TTL).is_empty());
    }
}
