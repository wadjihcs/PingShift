//! One running connection: its keys, its packet numbers, and the packets that go through it.

use super::cipher::{derive, open, seal};
use super::key::Key;
use super::protocol::{id_of, name, root, Id, Message, Random, DATA};

const HEAD: usize = 1 + 8 + 8;

/// Which end of the connection this is.
#[derive(Debug, Clone, Copy, PartialEq, Eq)]
pub enum Side {
    /// The PC.
    Client,
    /// The server.
    Server,
}

/// One connection, as one side sees it.
pub struct Session {
    id: Id,
    sending: Key,
    receiving: Key,
    sent: u64,
    seen: Window,
}

impl Session {
    /// Makes the keys. Both sides get the same ones only if they hold the same secret and saw the same random parts.
    pub fn new(key: &Key, client: &Random, server: &Random, side: Side) -> Self {
        let root = root(key, client, server);
        let (up, down) = (derive(&root, b"pingshift up\0\0\0\0"), derive(&root, b"pingshift down\0\0"));
        let (sending, receiving) = if side == Side::Client { (up, down) } else { (down, up) };
        Self { id: name(client), sending, receiving, sent: 0, seen: Window::default() }
    }

    /// The connection's name.
    pub fn id(&self) -> Id {
        self.id
    }

    /// Encrypts a message into `out`, replacing its contents. Copies for other paths are the same bytes again.
    pub fn seal(&mut self, message: &Message, out: &mut Vec<u8>) {
        self.sent += 1; // 64 bits: never comes back to a number it used
        out.clear();
        out.push(DATA);
        out.extend_from_slice(&self.id);
        out.extend_from_slice(&self.sent.to_le_bytes());
        message.write(out);
        seal(&self.sending, self.sent, HEAD, out);
    }

    /// Decrypts a data packet in place. Returns `None` for anything forged, damaged, repeated or too old.
    pub fn open<'a>(&mut self, packet: &'a mut [u8]) -> Option<Message<'a>> {
        if id_of(packet)? != self.id {
            return None;
        }
        let number = u64::from_le_bytes(packet.get(9..HEAD)?.try_into().ok()?);
        if !self.seen.is_new(number) {
            return None; // before the costly part: every second packet is an extra copy
        }
        let body = open(&self.receiving, number, HEAD, packet)?;
        self.seen.add(number); // only now, or a forged number could shut out real packets
        Message::read(body)
    }
}

const WORDS: u64 = 32;
/// How far a packet may lag behind the newest one. Slow paths are a few hundred ms late, which is under 100 packets.
const REACH: u64 = (WORDS - 1) * 64;

/// The packet numbers seen so far: the newest, and one bit for each of the latest ones (RFC 6479).
#[derive(Default)]
struct Window {
    newest: u64,
    bits: [u64; WORDS as usize],
}

impl Window {
    fn is_new(&self, number: u64) -> bool {
        // Numbers start at 1.
        number > self.newest
            || (number > 0 && self.newest - number < REACH && self.bits[Self::word(number)] >> (number % 64) & 1 == 0)
    }

    fn add(&mut self, number: u64) {
        if number > self.newest {
            // The words between hold numbers from long ago.
            for word in (self.newest / 64 + 1..=number / 64).take(WORDS as usize) {
                self.bits[(word % WORDS) as usize] = 0;
            }
            self.newest = number;
        }
        self.bits[Self::word(number)] |= 1 << (number % 64);
    }

    fn word(number: u64) -> usize {
        (number / 64 % WORDS) as usize
    }
}

#[cfg(test)]
mod tests {
    use super::super::protocol::Flow;
    use super::*;

    const KEY: Key = [7; 32];

    fn pair() -> (Session, Session) {
        let (c, s) = ([1; 16], [2; 16]);
        (Session::new(&KEY, &c, &s, Side::Client), Session::new(&KEY, &c, &s, Side::Server))
    }

    fn sealed(from: &mut Session, message: &Message) -> Vec<u8> {
        let mut out = Vec::new();
        from.seal(message, &mut out);
        out
    }

    #[test]
    fn every_message_arrives_as_sent() {
        let (mut pc, mut server) = pair();
        let flow = Flow { port: 51234, server: "162.249.72.5:7167".parse().unwrap() };
        for m in [
            Message::Game(flow, b"hello"),
            Message::Game(flow, b""),
            Message::Probe { seq: 9, active: true },
            Message::Ack { seq: u32::MAX },
        ] {
            assert_eq!(server.open(&mut sealed(&mut pc, &m)), Some(m));
        }
        let ack = Message::Ack { seq: 5 };
        assert_eq!(pc.open(&mut sealed(&mut server, &ack)), Some(ack));
    }

    #[test]
    fn copies_replays_and_reflections_are_dropped() {
        let (mut pc, mut server) = pair();
        let packets: Vec<_> = (0..5000).map(|seq| sealed(&mut pc, &Message::Ack { seq })).collect();
        assert_eq!(pc.open(&mut packets[0].clone()), None, "its own packet, sent back");
        // Late but within reach, each exactly once.
        for i in [0, 3, 1, 2, 1900, 5, 1899, 64, 63] {
            assert!(server.open(&mut packets[i].clone()).is_some(), "{i}");
            assert!(server.open(&mut packets[i].clone()).is_none(), "{i} again");
        }
        assert!(server.open(&mut packets[4999].clone()).is_some());
        assert!(server.open(&mut packets[4999 - REACH as usize].clone()).is_none(), "too old");
        assert!(server.open(&mut packets[5000 - REACH as usize].clone()).is_some());
        for (i, p) in packets.iter().enumerate().skip(5000 - REACH as usize + 1).take(REACH as usize - 2) {
            assert!(server.open(&mut p.clone()).is_some(), "{i}");
        }
    }

    #[test]
    fn a_forged_number_shuts_nobody_out() {
        let (mut pc, mut server) = pair();
        let mut forged = sealed(&mut pc, &Message::Ack { seq: 1 });
        forged[9..17].copy_from_slice(&u64::MAX.to_le_bytes());
        assert_eq!(server.open(&mut forged), None);
        assert!(server.open(&mut sealed(&mut pc, &Message::Ack { seq: 2 })).is_some());
    }

    #[test]
    fn a_connection_needs_the_same_key_and_both_random_parts() {
        let (c, s) = ([1; 16], [2; 16]);
        let message = Message::Ack { seq: 1 };
        for (key, client, server) in [([8; 32], c, s), (KEY, c, [9; 16])] {
            let mut other = Session::new(&key, &client, &server, Side::Server);
            assert_eq!(other.open(&mut sealed(&mut pair().0, &message)), None);
        }
    }

    #[test]
    fn half_a_packet_is_refused_without_a_crash() {
        let (mut pc, mut server) = pair();
        let good = sealed(&mut pc, &Message::Probe { seq: 1, active: false });
        for n in 0..good.len() {
            assert_eq!(server.open(&mut good[..n].to_vec()), None);
        }
    }

    /// As for the hello: the server on the internet expects exactly these bytes.
    #[test]
    fn the_wire_format_stays_the_same() {
        let flow = Flow { port: 51234, server: "162.249.72.5:7167".parse().unwrap() };
        let packet = sealed(&mut pair().0, &Message::Game(flow, b"hello"));
        assert_eq!(
            packet.iter().map(|b| format!("{b:02x}")).collect::<String>(),
            "0301010101010101010100000000000000211df196139a66071bbd85ffbdf3e1e1b6ec22ee0878dde898abca58215c"
        );
    }
}
