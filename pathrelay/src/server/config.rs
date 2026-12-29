//! What the server's config file says.

use crate::domain::key::{self, Key};
use crate::domain::network::{riot, Network};
use std::net::SocketAddr;

/// The settings of a server.
#[derive(Debug, Clone, PartialEq, Eq)]
pub struct Config {
    /// The address that faces the internet.
    pub listen: SocketAddr,
    /// The key of each PC.
    pub keys: Vec<Key>,
    /// The networks the PCs may reach.
    pub allow: Vec<Network>,
}

/// Reads a config: one `listen <ip:port>` line, and a `client <key>` line for each PC. `allow <network/length>` lines replace
/// Riot's networks, for tests. Empty lines and lines that start with # are skipped.
pub fn parse(text: &str) -> Result<Config, String> {
    let (mut listen, mut keys, mut allow) = (None, Vec::new(), Vec::new());
    for (i, line) in text.lines().enumerate() {
        // Never repeats the line itself: errors go to the log, and the line may hold a key.
        let bad = |why: &str| format!("line {}: {why}", i + 1);
        match line.split_whitespace().collect::<Vec<_>>().as_slice() {
            [] => {}
            [first, ..] if first.starts_with('#') => {}
            ["listen", at] if listen.is_none() => {
                listen = Some(at.parse().map_err(|_| bad("not an ip:port address"))?);
            }
            ["client", key] => {
                let key = key::parse(key).map_err(|e| bad(&e))?;
                // Two PCs on one key would keep throwing each other out.
                if keys.contains(&key) {
                    return Err(bad("another client already has this key"));
                }
                keys.push(key);
            }
            ["allow", network] => allow.push(Network::parse(network).ok_or_else(|| bad("not a network like 162.249.72.0/21"))?),
            _ => return Err(bad("expected one \"listen <ip:port>\", \"client <key>\" or \"allow <network/length>\"")),
        }
    }
    if keys.is_empty() {
        return Err("there is no client line".into());
    }
    if allow.is_empty() {
        allow = riot();
    }
    Ok(Config { listen: listen.ok_or("there is no listen line")?, keys, allow })
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn config_text() {
        let (a, b) = ("0a".repeat(32), "0b".repeat(32));
        let good = format!("# relay\n\nlisten 0.0.0.0:51900\r\nclient {a}\nclient {b}\n");
        let config = parse(&good).unwrap();
        assert_eq!((config.listen.port(), config.keys, config.allow), (51900, vec![[0xA; 32], [0xB; 32]], riot()));
        assert_eq!(parse(&format!("{good}allow 10.1.0.0/16")).unwrap().allow, [Network::parse("10.1.0.0/16").unwrap()]);
        for bad in [
            String::new(),
            "listen 0.0.0.0:51900".into(),
            format!("client {a}"),
            format!("{good}listen 0.0.0.0:1"),
            format!("{good}client {a}"),
            format!("{good}client 0c"),
            format!("{good}client {} 127.0.0.1:1", "0c".repeat(32)),
            format!("{good}allow 1.2.3.4"),
            format!("{good}allow 1.2.3.4/33"),
            format!("{good}hello"),
        ] {
            let e = parse(&bad).unwrap_err();
            assert!(!e.contains(&a), "{e}");
        }
    }
}
