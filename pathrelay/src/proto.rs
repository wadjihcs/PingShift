//! Packet format: 16-byte token, 1-byte type, then the body. Numbers are big-endian.
//!
//! The token keeps strangers from using the server or redirecting its replies. It is sent in the clear, so
//! someone on the route could read it; they would still see only WireGuard's encrypted packets.

/// Length of the shared token.
pub const TOKEN_LEN: usize = 16;
/// Bytes added in front of every WireGuard packet.
pub const HEADER_LEN: usize = TOKEN_LEN + 1;

/// Shared secret that both ends must hold.
pub type Token = [u8; TOKEN_LEN];

const DATA: u8 = 0;
const PROBE: u8 = 1;
const ACK: u8 = 2;

/// A decoded packet.
#[derive(Debug, PartialEq, Eq)]
pub enum Packet<'a> {
    /// One WireGuard packet.
    Data(&'a [u8]),
    /// Path measurement from the client. `active` asks the server to send its data over this path.
    Probe { seq: u32, active: bool },
    /// The server's answer to a probe.
    Ack { seq: u32 },
}

/// Encodes a packet into `out`, replacing its contents.
pub fn encode(token: &Token, packet: &Packet, out: &mut Vec<u8>) {
    out.clear();
    out.extend_from_slice(token);
    match packet {
        Packet::Data(body) => {
            out.push(DATA);
            out.extend_from_slice(body);
        }
        Packet::Probe { seq, active } => {
            out.push(PROBE);
            out.extend_from_slice(&seq.to_be_bytes());
            out.push(u8::from(*active));
        }
        Packet::Ack { seq } => {
            out.push(ACK);
            out.extend_from_slice(&seq.to_be_bytes());
        }
    }
}

/// The token a packet claims, before it is checked. The server needs it to know which client to decode for.
pub fn token_of(buf: &[u8]) -> Option<Token> {
    if buf.len() < HEADER_LEN {
        return None;
    }
    buf[..TOKEN_LEN].try_into().ok()
}

/// Decodes a packet. Returns `None` for a wrong token or anything malformed.
pub fn decode<'a>(token: &Token, buf: &'a [u8]) -> Option<Packet<'a>> {
    if buf.len() < HEADER_LEN {
        return None;
    }
    let (got, rest) = buf.split_at(TOKEN_LEN);
    // Compare every byte, so timing does not show how much of a guess was right.
    if got.iter().zip(token).fold(0u8, |d, (a, b)| d | (a ^ b)) != 0 {
        return None;
    }
    let (kind, body) = rest.split_first()?;
    match (*kind, body) {
        (DATA, b) if !b.is_empty() => Some(Packet::Data(b)),
        (PROBE, [a, b, c, d, active @ (0 | 1)]) => {
            Some(Packet::Probe { seq: u32::from_be_bytes([*a, *b, *c, *d]), active: *active == 1 })
        }
        (ACK, [a, b, c, d]) => Some(Packet::Ack { seq: u32::from_be_bytes([*a, *b, *c, *d]) }),
        _ => None,
    }
}

/// Reads a token written as 32 hexadecimal digits.
pub fn parse_token(text: &str) -> Result<Token, String> {
    let text = text.trim();
    if text.len() != 2 * TOKEN_LEN || !text.bytes().all(|b| b.is_ascii_hexdigit()) {
        return Err(format!("the key must be {} hexadecimal digits", 2 * TOKEN_LEN));
    }
    let mut token = [0; TOKEN_LEN];
    for (i, byte) in token.iter_mut().enumerate() {
        *byte = u8::from_str_radix(&text[2 * i..2 * i + 2], 16).map_err(|e| e.to_string())?;
    }
    Ok(token)
}

#[cfg(test)]
mod tests {
    use super::*;

    const T: Token = [7; TOKEN_LEN];

    #[test]
    fn round_trip() {
        let mut out = Vec::new();
        for p in [Packet::Data(b"hello"), Packet::Probe { seq: 9, active: true }, Packet::Ack { seq: u32::MAX }] {
            encode(&T, &p, &mut out);
            assert_eq!(decode(&T, &out), Some(p));
        }
    }

    #[test]
    fn rejects_wrong_token_and_malformed() {
        let mut out = Vec::new();
        encode(&T, &Packet::Probe { seq: 1, active: false }, &mut out);
        assert_eq!(decode(&[8; TOKEN_LEN], &out), None);
        for n in 0..out.len() {
            assert_eq!(decode(&T, &out[..n]), None);
        }
        out[TOKEN_LEN] = 99;
        assert_eq!(decode(&T, &out), None);
    }

    #[test]
    fn token_text() {
        assert_eq!(parse_token(" 07070707070707070707070707070707\n"), Ok(T));
        assert!(parse_token("07").is_err());
        assert!(parse_token("zz070707070707070707070707070707").is_err());
    }
}