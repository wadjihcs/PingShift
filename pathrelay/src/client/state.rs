//! What the client knows: its paths, its connection to the server, and the conversations of the game.

use super::path::Path;
use crate::domain::key::Key;
use crate::domain::protocol::{hello, id_of, read_welcome, Flow, Message, Random};
use crate::domain::select::Selector;
use crate::domain::session::{Session, Side};
use crate::os::random::random;
use std::collections::HashMap;
use std::net::{SocketAddr, SocketAddrV4, UdpSocket};
use std::sync::Arc;
use std::time::{Duration, Instant};

/// After this much silence a new connection is asked for. The old one goes on if it comes back first.
const RECONNECT_AFTER: Duration = Duration::from_secs(1);
/// How long one hello is repeated. A lost one is sent again with the next probes.
const HELLO_FOR: Duration = Duration::from_secs(3);
const MAX_GAMES: usize = 256;

pub struct State {
    pub paths: Vec<Path>,
    pub selector: Selector,
    /// The connection to the server, and the one before it, whose last packets may still arrive.
    sessions: Vec<Session>,
    /// The hello that waits for an answer, and when it was made.
    asked: Option<(Random, Instant)>,
    /// When the server was last heard. Starts with the start, so that silence can be counted from there.
    pub heard: Instant,
    /// Where the answers for each conversation go: the socket it came in on, and the game's address.
    games: HashMap<Flow, (Arc<UdpSocket>, SocketAddr)>,
}

impl State {
    pub fn new(copies: usize, now: Instant) -> Self {
        Self {
            paths: Vec::new(),
            selector: Selector::new(copies),
            sessions: Vec::new(),
            asked: None,
            heard: now,
            games: HashMap::new(),
        }
    }

    /// The paths in use.
    pub fn active(&self) -> impl Iterator<Item = &Path> {
        self.selector.active().iter().filter_map(|i| self.paths.get(*i))
    }

    /// What to choose the paths by, one score for each.
    pub fn scores(&self, now: Instant) -> Vec<Option<f64>> {
        self.paths.iter().map(|p| p.stats.score(now)).collect()
    }

    /// Sends a hello over every path, if there is no connection or the server has gone silent.
    pub fn connect(&mut self, key: &Key, now: Instant) {
        if !self.sessions.is_empty() && now.duration_since(self.heard) < RECONNECT_AFTER {
            return;
        }
        if !matches!(self.asked, Some((_, since)) if now.duration_since(since) < HELLO_FOR) {
            self.asked = random().ok().map(|ours| (ours, now));
        }
        if let Some((ours, _)) = &self.asked {
            let packet = hello(key, ours);
            self.paths.iter().for_each(|p| p.send(&packet));
        }
    }

    /// Measures every path, each with a probe of its own.
    pub fn probe(&mut self, seq: &mut u32, out: &mut Vec<u8>) {
        let Some(session) = self.sessions.first_mut() else { return };
        for (i, p) in self.paths.iter_mut().enumerate() {
            *seq = seq.wrapping_add(1);
            session.seal(&Message::Probe { seq: *seq, active: self.selector.active().contains(&i) }, out);
            p.stats.on_probe(*seq, Instant::now());
            p.send(out);
        }
    }

    /// Game to server: encrypts a packet once, and sends the same bytes over every path in use.
    pub fn send(&mut self, door: &Arc<UdpSocket>, from: SocketAddr, server: SocketAddrV4, body: &[u8], out: &mut Vec<u8>) {
        let Some(session) = self.sessions.first_mut() else { return };
        let flow = Flow { port: from.port(), server };
        if !self.games.contains_key(&flow) {
            if self.games.len() >= MAX_GAMES {
                self.games.clear(); // whoever still plays is back with the next packet
            }
            self.games.insert(flow, (door.clone(), from));
        }
        session.seal(&Message::Game(flow, body), out);
        self.active().for_each(|p| p.send(out));
    }

    /// Server to game: takes in what came over a path. Returns a packet of the game, and where it goes.
    pub fn receive<'a>(
        &mut self,
        key: &Key,
        over: &Arc<UdpSocket>,
        packet: &'a mut [u8],
    ) -> Option<(&'a [u8], Arc<UdpSocket>, SocketAddr)> {
        let now = Instant::now();
        let Some(id) = id_of(packet) else {
            // Not data, so perhaps the answer to a hello. The first one counts; it comes over every path.
            let (ours, _) = self.asked?;
            let theirs = read_welcome(key, &ours, packet)?;
            self.sessions.insert(0, Session::new(key, &ours, &theirs, Side::Client));
            self.sessions.truncate(2);
            (self.asked, self.heard) = (None, now);
            return None;
        };
        match self.sessions.iter_mut().find(|s| s.id() == id)?.open(packet)? {
            Message::Game(flow, body) => {
                self.heard = now;
                let (door, game) = self.games.get(&flow).cloned()?;
                Some((body, door, game))
            }
            Message::Ack { seq } => {
                self.heard = now;
                if let Some(p) = self.paths.iter_mut().find(|p| p.uses(over)) {
                    p.stats.on_ack(seq, now);
                }
                None
            }
            Message::Probe { .. } => None,
        }
    }
}
