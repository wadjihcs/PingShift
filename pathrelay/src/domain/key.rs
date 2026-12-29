//! Secret keys, and how they are written down.

/// Length of every key.
pub const KEY_LEN: usize = 32;

/// A secret key.
pub type Key = [u8; KEY_LEN];

/// Reads a key written as 64 hexadecimal digits.
pub fn parse(text: &str) -> Result<Key, String> {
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

    #[test]
    fn key_text() {
        assert_eq!(parse(&format!(" {}\n", "07".repeat(32))), Ok([7; KEY_LEN]));
        assert!(parse("07").is_err());
        assert!(parse(&"zz".repeat(32)).is_err());
        assert!(parse(&"é".repeat(32)).is_err());
    }
}
