//! What travels between the PC and the server.
//!
//! Both hold one secret key for each PC, and it is never sent. A connection starts with two packets:
//!
//! - hello, from the PC: kind, 16 random bytes, tag.
//! - welcome, from the server: kind, the first 8 of those bytes, 16 bytes of its own, tag.
//!
//! Both random parts and the secret key make the keys of this connection, a different one for each direction, so packets
//! recorded earlier are worth nothing. Everything else is a data packet: kind, connection (8 bytes), number (8 bytes), the
//! encrypted message, tag. The receiver takes each number once. That stops replays, and drops the extra copies that arrive
//! over other paths. Numbers are little-endian, as in the encryption's standard.

use crate::crypto::{derive, open, seal, Key, KEY_LEN, TAG_LEN};
use std::net::{Ipv4Addr, SocketAddrV4};

/// First byte of the packet that asks for a connection.
pub const HELLO: u8 = 1;
/// First byte of the server's answer to it.
pub const WELCOME: u8 = 2;
/// First byte of everything else.
pub const DATA: u8 = 3;

/// What one side adds to the keys of a connection.
pub type Random = [u8; 16];
/// Names a connection: the first half of the PC's random part.
pub type Id = [u8; 8];

const HEAD: usize = 1 + 8 + 8;
const GAME: u8 = 0;
const PROBE: u8 = 1;
const ACK: u8 = 2;

/// One conversation of the game: its port on the PC, and the match server it talks to.
#[derive(Debug, Clone, Copy, PartialEq, Eq, Hash)]
pub struct Flow {
    /// The game's own port.
    pub port: u16,
    /// Riot's server.
    pub server: SocketAddrV4,
}

/// The inside of a data packet.
#[derive(Debug, PartialEq, Eq)]
pub enum Message<'a> {
    /// One packet of the game, in either direction.
    Game(Flow, &'a [u8]),
    /// Path measurement from the PC. `active` asks the server to send the game's packets over this path.
    Probe { seq: u32, active: bool },
    /// The server's answer to a probe.
    Ack { seq: u32 },
}

/// Which end of the connection this is.
#[derive(Debug, Clone, Copy, PartialEq, Eq)]
pub enum Side {
    /// The PC.
    Client,
    /// The server.
    Server,
}

/// Every use of a key gets its own label, so no key ever does two jobs.
fn label(key: &Key, name: &[u8; 16]) -> Key {
    derive(key, name)
}

fn hello_key(key: &Key, client: &Random) -> Key {
    derive(&label(key, b"pingshift hello\0"), client)
}

fn root(key: &Key, client: &Random, server: &Random) -> Key {
    derive(&derive(&label(key, b"pingshift data\0\0"), client), server)
}

/// The packet that asks for a connection. `client` must be new and random each time.
pub fn hello(key: &Key, client: &Random) -> Vec<u8> {
    let mut packet = [&[HELLO], client.as_slice()].concat();
    let head = packet.len();
    seal(&hello_key(key, client), 0, head, &mut packet);
    packet
}

/// Checks a hello against one PC's key, and returns the PC's random part.
pub fn read_hello(key: &Key, packet: &[u8]) -> Option<Random> {
    let client: Random = packet.get(1..17)?.try_into().ok()?;
    if packet[0] != HELLO || packet.len() != 17 + TAG_LEN {
        return None;
    }
    open(&hello_key(key, &client), 0, 17, &mut packet.to_vec()).map(|_| client)
}

/// The server's answer to a hello.
pub fn welcome(key: &Key, client: &Random, server: &Random) -> Vec<u8> {
    let mut packet = [&[WELCOME], &client[..8], server.as_slice()].concat();
    let head = packet.len();
    seal(&label(&root(key, client, server), b"pingshift welcom"), 0, head, &mut packet);
    packet
}

/// Checks a welcome against the hello it should answer, and returns the server's random part.
pub fn read_welcome(key: &Key, client: &Random, packet: &[u8]) -> Option<Random> {
    let server: Random = packet.get(9..25)?.try_into().ok()?;
    if packet[0] != WELCOME || packet[1..9] != client[..8] || packet.len() != 25 + TAG_LEN {
        return None;
    }
    open(&label(&root(key, client, &server), b"pingshift welcom"), 0, 25, &mut packet.to_vec()).map(|_| server)
}

/// The connection a data packet claims to belong to, before it is checked.
pub fn id_of(packet: &[u8]) -> Option<Id> {
    packet.get(1..9)?.try_into().ok().filter(|_| packet[0] == DATA)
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
        let (up, down) = (label(&root, b"pingshift up\0\0\0\0"), label(&root, b"pingshift down\0\0"));
        let (sending, receiving) = if side == Side::Client { (up, down) } else { (down, up) };
        let mut id = [0; 8];
        id.copy_from_slice(&client[..8]);
        Self { id, sending, receiving, sent: 0, seen: Window::default() }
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
        match message {
            Message::Game(flow, body) => {
                out.push(GAME);
                out.extend_from_slice(&flow.port.to_le_bytes());
                out.extend_from_slice(&flow.server.ip().octets());
                out.extend_from_slice(&flow.server.port().to_le_bytes());
                out.extend_from_slice(body);
            }
            Message::Probe { seq, active } => {
                out.push(PROBE);
                out.extend_from_slice(&seq.to_le_bytes());
                out.push(u8::from(*active));
            }
            Message::Ack { seq } => {
                out.push(ACK);
                out.extend_from_slice(&seq.to_le_bytes());
            }
        }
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
        read(body)
    }
}

fn read(body: &[u8]) -> Option<Message<'_>> {
    let (kind, rest) = body.split_first()?;
    match (*kind, rest) {
        (GAME, [p, q, a, b, c, d, s, t, game @ ..]) => {
            let server = SocketAddrV4::new(Ipv4Addr::new(*a, *b, *c, *d), u16::from_le_bytes([*s, *t]));
            Some(Message::Game(Flow { port: u16::from_le_bytes([*p, *q]), server }, game))
        }
        (PROBE, [a, b, c, d, active @ (0 | 1)]) => {
            Some(Message::Probe { seq: u32::from_le_bytes([*a, *b, *c, *d]), active: *active == 1 })
        }
        (ACK, [a, b, c, d]) => Some(Message::Ack { seq: u32::from_le_bytes([*a, *b, *c, *d]) }),
        _ => None,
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

/// Reads a key written as 64 hexadecimal digits.
pub fn parse_key(text: &str) -> Result<Key, String> {
    let text = text.trim();
    if text.len() != 2 * KEY_LEN || !text.bytes().all(|b| b.is_ascii_hexdigit()) {
        return Err(format!("the key must be {} hexadecimal digits", 2 * KEY_LEN));
    }
    let mut key = [0; KEY_LEN];
    for (i, byte) in key.iter_mut().enumerate() {
        *byte = u8::from_str_radix(&text[2 * i..2 * i + 2], 16).map_err(|e| e.to_string())?;
    }
    Ok(key)
}

#[cfg(test)]
mod tests {
    use super::*;

    const KEY: Key = [7; KEY_LEN];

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
        assert_eq!(read_hello(&KEY, &hello(&KEY, &c)), Some(c));
        assert_eq!(read_hello(&[8; 32], &hello(&KEY, &c)), None);
        assert_eq!(read_welcome(&KEY, &c, &welcome(&KEY, &c, &s)), Some(s));
        assert_eq!(read_welcome(&KEY, &[3; 16], &welcome(&KEY, &c, &s)), None);
        assert_eq!(read_welcome(&[8; 32], &c, &welcome(&KEY, &c, &s)), None);
        for packet in [hello(&KEY, &c), welcome(&KEY, &c, &s)] {
            for i in 0..packet.len() {
                let mut bad = packet.clone();
                bad[i] ^= 1;
                assert_eq!((read_hello(&KEY, &bad), read_welcome(&KEY, &c, &bad)), (None, None));
                assert_eq!((read_hello(&KEY, &packet[..i]), read_welcome(&KEY, &c, &packet[..i])), (None, None));
            }
        }
        let message = Message::Ack { seq: 1 };
        for (key, client, server) in [([8; 32], c, s), (KEY, c, [9; 16])] {
            let mut other = Session::new(&key, &client, &server, Side::Server);
            assert_eq!(other.open(&mut sealed(&mut pair().0, &message)), None);
        }
    }

    #[test]
    fn junk_is_refused_without_a_crash() {
        let (mut pc, mut server) = pair();
        let good = sealed(&mut pc, &Message::Probe { seq: 1, active: false });
        for n in 0..good.len() {
            assert_eq!(server.open(&mut good[..n].to_vec()), None);
        }
        for body in [&[][..], &[GAME, 1, 2], &[PROBE, 0, 0, 0, 1, 2], &[ACK, 1], &[99]] {
            assert_eq!(read(body), None);
        }
    }

    #[test]
    fn key_text() {
        assert_eq!(parse_key(&format!(" {}\n", "07".repeat(32))), Ok(KEY));
        assert!(parse_key("07").is_err());
        assert!(parse_key(&"zz".repeat(32)).is_err());
        assert!(parse_key(&"é".repeat(32)).is_err());
    }
}
