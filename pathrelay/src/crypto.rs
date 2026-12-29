//! Encryption: ChaCha20-Poly1305 (RFC 8439) and HChaCha20, which makes new keys from old ones.
//!
//! Written here because the project takes no packages. The design is the published standard, and the tests hold its vectors.
//! Nothing below branches on a secret or uses one as an index, so timing shows nothing about the keys.

use std::io;

/// Length of every key.
pub const KEY_LEN: usize = 32;
/// Bytes that prove a packet is genuine, at its end.
pub const TAG_LEN: usize = 16;

/// A secret key.
pub type Key = [u8; KEY_LEN];

const CONSTANTS: [u32; 4] = [0x6170_7865, 0x3320_646e, 0x7962_2d32, 0x6b20_6574];

/// The ChaCha input: constants, key, and the last four words.
fn state(key: &Key, last: [u32; 4]) -> [u32; 16] {
    let mut s = [0; 16];
    s[..4].copy_from_slice(&CONSTANTS);
    for (word, bytes) in s[4..12].iter_mut().zip(key.chunks_exact(4)) {
        *word = le32(bytes);
    }
    s[12..].copy_from_slice(&last);
    s
}

/// Reads four bytes, the lowest first.
fn le32(b: &[u8]) -> u32 {
    u32::from_le_bytes([b[0], b[1], b[2], b[3]])
}

fn quarter(s: &mut [u32; 16], a: usize, b: usize, c: usize, d: usize) {
    s[a] = s[a].wrapping_add(s[b]);
    s[d] = (s[d] ^ s[a]).rotate_left(16);
    s[c] = s[c].wrapping_add(s[d]);
    s[b] = (s[b] ^ s[c]).rotate_left(12);
    s[a] = s[a].wrapping_add(s[b]);
    s[d] = (s[d] ^ s[a]).rotate_left(8);
    s[c] = s[c].wrapping_add(s[d]);
    s[b] = (s[b] ^ s[c]).rotate_left(7);
}

/// The 20 rounds.
fn rounds(s: &mut [u32; 16]) {
    for _ in 0..10 {
        quarter(s, 0, 4, 8, 12);
        quarter(s, 1, 5, 9, 13);
        quarter(s, 2, 6, 10, 14);
        quarter(s, 3, 7, 11, 15);
        quarter(s, 0, 5, 10, 15);
        quarter(s, 1, 6, 11, 12);
        quarter(s, 2, 7, 8, 13);
        quarter(s, 3, 4, 9, 14);
    }
}

fn block(key: &Key, counter: u32, nonce: &[u8; 12]) -> [u8; 64] {
    let start = state(key, [counter, le32(&nonce[..4]), le32(&nonce[4..8]), le32(&nonce[8..])]);
    let mut s = start;
    rounds(&mut s);
    let mut out = [0; 64];
    for (i, bytes) in out.chunks_exact_mut(4).enumerate() {
        bytes.copy_from_slice(&s[i].wrapping_add(start[i]).to_le_bytes());
    }
    out
}

/// Encrypts or decrypts in place. Block 0 belongs to the tag, so the data starts at block 1.
fn xor(key: &Key, nonce: &[u8; 12], data: &mut [u8]) {
    for (counter, chunk) in (1..).zip(data.chunks_mut(64)) {
        for (byte, k) in chunk.iter_mut().zip(block(key, counter, nonce)) {
            *byte ^= k;
        }
    }
}

/// HChaCha20: a new key from a key and 16 bytes. Without the key the result looks random, and it says nothing about the key.
pub fn derive(key: &Key, input: &[u8; 16]) -> Key {
    let mut s = state(key, [le32(&input[..4]), le32(&input[4..8]), le32(&input[8..12]), le32(&input[12..])]);
    rounds(&mut s);
    let mut out = [0; KEY_LEN];
    for (bytes, word) in out.chunks_exact_mut(4).zip(s[..4].iter().chain(&s[12..])) {
        bytes.copy_from_slice(&word.to_le_bytes());
    }
    out
}

const LOW26: u32 = 0x3ff_ffff;

/// Poly1305 over 26-bit pieces.
struct Poly {
    r: [u32; 5],
    h: [u32; 5],
    pad: [u32; 4],
}

impl Poly {
    fn new(key: &[u8]) -> Self {
        let r = [
            le32(&key[0..]) & 0x3ff_ffff,
            (le32(&key[3..]) >> 2) & 0x3ff_ff03,
            (le32(&key[6..]) >> 4) & 0x3ff_c0ff,
            (le32(&key[9..]) >> 6) & 0x3f0_3fff,
            (le32(&key[12..]) >> 8) & 0x00f_ffff,
        ];
        Self { r, h: [0; 5], pad: [le32(&key[16..]), le32(&key[20..]), le32(&key[24..]), le32(&key[28..])] }
    }

    /// Adds data, filled up with zeros to whole blocks as the standard asks for.
    fn padded(&mut self, data: &[u8]) {
        for chunk in data.chunks(16) {
            let mut b = [0; 16];
            b[..chunk.len()].copy_from_slice(chunk);
            self.block(&b, 1 << 24);
        }
    }

    fn block(&mut self, b: &[u8; 16], top: u32) {
        let (h, r) = (&mut self.h, &self.r);
        h[0] += le32(&b[0..]) & LOW26;
        h[1] += (le32(&b[3..]) >> 2) & LOW26;
        h[2] += (le32(&b[6..]) >> 4) & LOW26;
        h[3] += (le32(&b[9..]) >> 6) & LOW26;
        h[4] += (le32(&b[12..]) >> 8) | top;
        // h * r, where whatever passes 2^130 comes back in at the bottom times 5.
        let mut d = [0u64; 5];
        for (i, sum) in d.iter_mut().enumerate() {
            for (j, limb) in h.iter().enumerate() {
                let factor = if j <= i { r[i - j] } else { 5 * r[5 + i - j] };
                *sum += u64::from(*limb) * u64::from(factor);
            }
        }
        let mut carry = 0;
        for (limb, sum) in h.iter_mut().zip(d) {
            let sum = sum + carry;
            *limb = sum as u32 & LOW26;
            carry = sum >> 26;
        }
        let low = u64::from(h[0]) + 5 * carry;
        h[0] = low as u32 & LOW26;
        h[1] += (low >> 26) as u32;
    }

    fn tag(mut self) -> [u8; TAG_LEN] {
        let h = &mut self.h;
        let mut carry = 0;
        // Twice around, so that every piece ends below 2^26.
        for i in [0, 1, 2, 3, 4, 0, 1, 2, 3, 4] {
            h[i] += carry;
            carry = h[i] >> 26;
            h[i] &= LOW26;
            if i == 4 {
                carry *= 5;
            }
        }
        h[0] += carry;
        // h - (2^130 - 5) is the answer if it isn't negative. Both are worked out, and a mask picks one.
        let mut g = [0u32; 5];
        let mut carry = 5;
        for (g, h) in g.iter_mut().zip(h.iter()) {
            let sum = h + carry;
            *g = sum & LOW26;
            carry = sum >> 26;
        }
        let mask = carry.wrapping_neg(); // all ones if h reached 2^130 - 5
        for (h, g) in h.iter_mut().zip(g) {
            *h = (*h & !mask) | (g & mask);
        }
        let words = [h[0] | h[1] << 26, h[1] >> 6 | h[2] << 20, h[2] >> 12 | h[3] << 14, h[3] >> 18 | h[4] << 8];
        let (mut out, mut carry) = ([0; TAG_LEN], 0u64);
        for ((bytes, word), pad) in out.chunks_exact_mut(4).zip(words).zip(self.pad) {
            let sum = u64::from(word) + u64::from(pad) + carry;
            bytes.copy_from_slice(&(sum as u32).to_le_bytes());
            carry = sum >> 32;
        }
        out
    }
}

fn tag(key: &Key, nonce: &[u8; 12], head: &[u8], body: &[u8]) -> [u8; TAG_LEN] {
    let mut poly = Poly::new(&block(key, 0, nonce)[..32]);
    poly.padded(head);
    poly.padded(body);
    let mut lengths = [0; 16];
    lengths[..8].copy_from_slice(&(head.len() as u64).to_le_bytes());
    lengths[8..].copy_from_slice(&(body.len() as u64).to_le_bytes());
    poly.padded(&lengths);
    poly.tag()
}

/// The nonce for a packet number. One key must never see the same number twice.
fn nonce(number: u64) -> [u8; 12] {
    let mut n = [0; 12];
    n[4..].copy_from_slice(&number.to_le_bytes());
    n
}

/// Encrypts everything in `packet` after `head` bytes, and adds the tag. The head stays readable but can't be changed.
pub fn seal(key: &Key, number: u64, head: usize, packet: &mut Vec<u8>) {
    let n = nonce(number);
    let (open, body) = packet.split_at_mut(head);
    xor(key, &n, body);
    let t = tag(key, &n, open, body);
    packet.extend_from_slice(&t);
}

/// Checks a packet and decrypts it in place. Returns the part after the head, or `None`, with nothing decrypted, if a
/// single bit is wrong.
pub fn open<'a>(key: &Key, number: u64, head: usize, packet: &'a mut [u8]) -> Option<&'a mut [u8]> {
    let end = packet.len().checked_sub(TAG_LEN).filter(|end| *end >= head)?;
    let n = nonce(number);
    let (data, got) = packet.split_at_mut(end);
    let (open, body) = data.split_at_mut(head);
    // Every byte is compared, so timing does not show how much of a guess was right.
    if tag(key, &n, open, body).iter().zip(got.iter()).fold(0, |d, (a, b)| d | (a ^ b)) != 0 {
        return None;
    }
    xor(key, &n, body);
    Some(body)
}

/// Fills an array from the operating system's own random source.
pub fn random<const N: usize>() -> io::Result<[u8; N]> {
    let mut out = [0; N];
    fill(&mut out)?;
    Ok(out)
}

#[cfg(windows)]
fn fill(out: &mut [u8]) -> io::Result<()> {
    #[link(name = "bcrypt", kind = "raw-dylib")]
    extern "system" {
        fn BCryptGenRandom(algorithm: *mut std::ffi::c_void, buffer: *mut u8, length: u32, flags: u32) -> i32;
    }
    const USE_SYSTEM_PREFERRED_RNG: u32 = 2;
    let length = u32::try_from(out.len()).map_err(io::Error::other)?;
    // Safe: Windows writes exactly `length` bytes into a buffer of that length.
    match unsafe { BCryptGenRandom(std::ptr::null_mut(), out.as_mut_ptr(), length, USE_SYSTEM_PREFERRED_RNG) } {
        0 => Ok(()),
        code => Err(io::Error::other(format!("Windows gave no random numbers ({code:#x})"))),
    }
}

#[cfg(not(windows))]
fn fill(out: &mut [u8]) -> io::Result<()> {
    io::Read::read_exact(&mut std::fs::File::open("/dev/urandom")?, out)
}

#[cfg(test)]
mod tests {
    use super::*;

    fn hex(text: &str) -> Vec<u8> {
        let digits: Vec<u8> = text.bytes().filter(u8::is_ascii_hexdigit).collect();
        digits.chunks(2).map(|c| u8::from_str_radix(std::str::from_utf8(c).unwrap(), 16).unwrap()).collect()
    }

    fn poly(key: &str, data: &[u8]) -> Vec<u8> {
        let mut p = Poly::new(&hex(key));
        for chunk in data.chunks(16) {
            // The bare function marks the end of the data instead of filling it up.
            let mut b = [0; 16];
            b[..chunk.len()].copy_from_slice(chunk);
            if let Some(end) = b.get_mut(chunk.len()) {
                *end = 1;
            }
            p.block(&b, if chunk.len() == 16 { 1 << 24 } else { 0 });
        }
        p.tag().to_vec()
    }

    #[test]
    fn rfc_8439_block() {
        // Section 2.3.2.
        let key: Key = std::array::from_fn(|i| i as u8);
        let nonce = hex("000000090000004a00000000").try_into().unwrap();
        let want = "10f1e7e4d13b5915500fdd1fa32071c4c7d1f4c733c068030422aa9ac3d46c4e\
                    d2826446079faa0914c2d705d98b02a2b5129cd1de164eb9cbd083e8a2503c4e";
        assert_eq!(block(&key, 1, &nonce).to_vec(), hex(want));
    }

    #[test]
    fn rfc_8439_poly1305() {
        // Section 2.5.2, then the edge cases of appendix A.3, where the arithmetic wraps around.
        let key = "85d6be7857556d337f4452fe42d506a80103808afb0db2fd4abff6af4149f51b";
        assert_eq!(poly(key, b"Cryptographic Forum Research Group"), hex("a8061dc1305136c6c22b8baf0c0127a9"));
        let (two, ones) = ("02".to_string() + &"00".repeat(31), "ff".repeat(16));
        let one = "01".to_string() + &"00".repeat(31);
        for (key, data, want) in [
            (two.clone(), ones.clone(), "03000000000000000000000000000000"),
            ("02".to_string() + &"00".repeat(15) + &ones, "02".to_string() + &"00".repeat(15), "03000000000000000000000000000000"),
            (one.clone(), format!("{ones}f0{}11{}", "ff".repeat(15), "00".repeat(15)), "05000000000000000000000000000000"),
            (one, format!("{ones}fb{}{}", "fe".repeat(15), "01".repeat(16)), "00000000000000000000000000000000"),
            (two, format!("fd{}", "ff".repeat(15)), "faffffffffffffffffffffffffffffff"),
        ] {
            assert_eq!(poly(&key, &hex(&data)), hex(want), "{key} {data}");
        }
    }

    #[test]
    fn rfc_8439_whole_packet() {
        // Section 2.8.2. Its nonce doesn't have the shape of a packet number, so the parts are called one by one.
        let key: Key = std::array::from_fn(|i| 0x80 + i as u8);
        let nonce = hex("070000004041424344454647").try_into().unwrap();
        let mut data = b"Ladies and Gentlemen of the class of '99: If I could offer you only one tip for the future, \
                         sunscreen would be it."
            .to_vec();
        xor(&key, &nonce, &mut data);
        assert_eq!(data[..16], hex("d31a8d34648e60db7b86afbc53ef7ec2"));
        assert_eq!(data[112..], hex("6116"));
        assert_eq!(tag(&key, &nonce, &hex("50515253c0c1c2c3c4c5c6c7"), &data).to_vec(), hex("1ae10b594f09e26a7e902ecbd0600691"));
    }

    #[test]
    fn hchacha20() {
        // From the XChaCha20 draft, section 2.2.1.
        let key: Key = std::array::from_fn(|i| i as u8);
        let input = hex("000000090000004a0000000031415927").try_into().unwrap();
        assert_eq!(derive(&key, &input).to_vec(), hex("82413b4227b27bfed30e42508a877d73a0f9e4d58a74a853c12ec41326d3ecdc"));
    }

    #[test]
    fn a_packet_opens_only_unchanged() {
        let key = [9; 32];
        for size in [0, 1, 15, 16, 17, 63, 64, 65, 1400] {
            let mut sealed = vec![7; 5 + size];
            seal(&key, 3, 5, &mut sealed);
            assert_eq!(sealed.len(), 5 + size + TAG_LEN);
            assert_eq!(open(&key, 3, 5, &mut sealed.clone()).unwrap(), vec![7; size]);
            assert!(open(&key, 4, 5, &mut sealed.clone()).is_none());
            assert!(open(&[8; 32], 3, 5, &mut sealed.clone()).is_none());
            for i in 0..sealed.len() {
                let mut bad = sealed.clone();
                bad[i] ^= 0x10;
                assert!(open(&key, 3, 5, &mut bad).is_none(), "byte {i} of {size}");
            }
            for short in 0..sealed.len() {
                assert!(open(&key, 3, 5, &mut sealed[..short].to_vec()).is_none());
            }
        }
    }

    /// Prints packets for a second program to check: docs/diag/scripts/cryptocheck.py runs this and compares.
    #[test]
    fn samples() {
        for size in (0..200).chain([1000, 1399, 1400, 1500]) {
            let key: Key = random().unwrap();
            let number = u64::from_le_bytes(random().unwrap());
            let mut packet: Vec<u8> = (0..size + size % 40).map(|i| key[i % 32] ^ i as u8).collect();
            let plain = packet.clone();
            seal(&key, number, size % 40, &mut packet);
            let show = |b: &[u8]| b.iter().map(|b| format!("{b:02x}")).collect::<String>();
            println!("sample {} {number} {} {} {}", show(&key), size % 40, show(&plain), show(&packet));
        }
    }

    #[test]
    fn random_numbers_differ() {
        assert_ne!(random::<32>().unwrap(), random::<32>().unwrap());
    }
}
