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

use super::cipher::{derive, open, seal, TAG_LEN};
use super::key::Key;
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

const HELLO_HEAD: usize = 1 + 16;
const WELCOME_HEAD: usize = 1 + 8 + 16;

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

const GAME: u8 = 0;
const PROBE: u8 = 1;
const ACK: u8 = 2;

impl<'a> Message<'a> {
    /// Adds the message to a packet.
    pub fn write(&self, out: &mut Vec<u8>) {
        match self {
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
    }

    /// Reads what `write` wrote. `None` for anything else.
    pub fn read(body: &'a [u8]) -> Option<Self> {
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
}

/// The key a connection's other keys are made from.
pub(super) fn root(key: &Key, client: &Random, server: &Random) -> Key {
    derive(&derive(&derive(key, b"pingshift data\0\0"), client), server)
}

// Every use of a key gets its own label, so no key ever does two jobs. The labels keep the name the app had before Skippr: PC and
// server have to use the same ones, and nobody sees them.

fn hello_key(key: &Key, client: &Random) -> Key {
    derive(&derive(key, b"pingshift hello\0"), client)
}

fn welcome_key(key: &Key, client: &Random, server: &Random) -> Key {
    derive(&root(key, client, server), b"pingshift welcom")
}

/// Adds the tag that proves who made a packet. Nothing in it is hidden.
fn signed(key: &Key, mut packet: Vec<u8>) -> Vec<u8> {
    let head = packet.len();
    seal(key, 0, head, &mut packet);
    packet
}

fn is_signed(key: &Key, packet: &[u8], head: usize) -> bool {
    packet.len() == head + TAG_LEN && open(key, 0, head, &mut packet.to_vec()).is_some()
}

/// The connection's name, from the PC's random part.
pub(super) fn name(client: &Random) -> Id {
    let mut id = Id::default();
    id.copy_from_slice(&client[..8]);
    id
}

/// The packet that asks for a connection. `client` must be new and random each time.
pub fn hello(key: &Key, client: &Random) -> Vec<u8> {
    signed(&hello_key(key, client), [&[HELLO], client.as_slice()].concat())
}

/// Checks a hello against one PC's key, and returns the PC's random part.
pub fn read_hello(key: &Key, packet: &[u8]) -> Option<Random> {
    let client: Random = packet.get(1..HELLO_HEAD)?.try_into().ok()?;
    (packet[0] == HELLO && is_signed(&hello_key(key, &client), packet, HELLO_HEAD)).then_some(client)
}

/// The server's answer to a hello.
pub fn welcome(key: &Key, client: &Random, server: &Random) -> Vec<u8> {
    signed(&welcome_key(key, client, server), [&[WELCOME], name(client).as_slice(), server.as_slice()].concat())
}

/// Checks a welcome against the hello it should answer, and returns the server's random part.
pub fn read_welcome(key: &Key, client: &Random, packet: &[u8]) -> Option<Random> {
    let server: Random = packet.get(9..WELCOME_HEAD)?.try_into().ok()?;
    let fits = packet[0] == WELCOME && packet[1..9] == name(client);
    (fits && is_signed(&welcome_key(key, client, &server), packet, WELCOME_HEAD)).then_some(server)
}

/// The connection a data packet claims to belong to, before it is checked.
pub fn id_of(packet: &[u8]) -> Option<Id> {
    packet.get(1..9)?.try_into().ok().filter(|_| packet[0] == DATA)
}

#[cfg(test)]
mod tests {
    use super::*;

    const KEY: Key = [7; 32];

    #[test]
    fn hello_and_welcome_need_the_same_key() {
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
    }

    /// The server on the internet speaks this protocol, so these bytes may never change.
    #[test]
    fn the_wire_format_stays_the_same() {
        let hex = |b: Vec<u8>| b.iter().map(|b| format!("{b:02x}")).collect::<String>();
        assert_eq!(hex(hello(&KEY, &[1; 16])), "01010101010101010101010101010101017c95521ddb63c30814db67ba7dffd050");
        assert_eq!(
            hex(welcome(&KEY, &[1; 16], &[2; 16])),
            "0201010101010101010202020202020202020202020202020262ae8885c897c1873c038a6aa77bb390"
        );
    }

    #[test]
    fn junk_messages_are_refused() {
        for body in [&[][..], &[GAME, 1, 2], &[PROBE, 0, 0, 0, 1, 2], &[ACK, 1], &[99]] {
            assert_eq!(Message::read(body), None);
        }
    }
}
