//! One PC on the server, from its first hello to the match it plays.

use super::flows::Flows;
use super::link::Link;
use crate::domain::cipher::derive;
use crate::domain::key::Key;
use crate::domain::protocol::{welcome, Id, Message, Random};
use crate::domain::session::{Session, Side};
use std::collections::HashSet;

/// Hellos that were answered and not used yet.
const MAX_WAITING: usize = 16;

pub struct Pc {
    key: Key,
    pub link: Link,
    /// Its conversations with Riot.
    pub flows: Flows,
    /// The running connection's name, kept here too, so that looking it up needs no lock.
    current: Option<Id>,
    /// Connections that were answered. The first genuine packet on one makes it the running one, so a recorded hello,
    /// which can't be followed by a genuine packet, changes nothing.
    waiting: Vec<(Random, Session)>,
    /// Hellos of all connections that ever ran. Their packets could be played back, so they never start again.
    used: HashSet<Random>,
}

impl Pc {
    pub fn new(key: Key) -> Self {
        Self { key, link: Link::default(), flows: Flows::default(), current: None, waiting: Vec::new(), used: HashSet::new() }
    }

    pub fn key(&self) -> &Key {
        &self.key
    }

    /// Answers a hello. The server's random part comes from its own secret and the PC's part, so a hello that arrives over 16
    /// paths gets the same answer 16 times.
    pub fn answer(&mut self, secret: &Key, theirs: Random) -> Option<Vec<u8>> {
        if self.used.contains(&theirs) {
            return None;
        }
        let mut ours = Random::default();
        ours.copy_from_slice(&derive(secret, &theirs)[..16]);
        if !self.waiting.iter().any(|(r, _)| *r == theirs) {
            if self.waiting.len() >= MAX_WAITING {
                self.waiting.remove(0);
            }
            self.waiting.push((theirs, Session::new(&self.key, &theirs, &ours, Side::Server)));
        }
        Some(welcome(&self.key, &theirs, &ours))
    }

    /// Whether a packet names one of this PC's connections.
    pub fn knows(&self, id: Id) -> bool {
        self.current == Some(id) || self.waiting.iter().any(|(_, s)| s.id() == id)
    }

    /// Opens a packet of the running connection, or moves to a waiting one if the packet proves that the PC uses it.
    pub fn open<'a>(&mut self, id: Id, packet: &'a mut [u8]) -> Option<Message<'a>> {
        if self.current == Some(id) {
            return self.link.open(packet);
        }
        let i = self.waiting.iter().position(|(_, s)| s.id() == id)?;
        let message = self.waiting[i].1.open(packet)?;
        let (theirs, session) = self.waiting.swap_remove(i);
        self.used.insert(theirs);
        self.current = Some(id);
        // The conversations with Riot stay, so a match goes on even if the PC's end was restarted.
        self.link.start(session);
        Some(message)
    }
}
