//! Which parts of the internet the relay may reach.

use std::net::Ipv4Addr;

/// A part of the internet, written like 162.249.72.0/21.
#[derive(Debug, Clone, Copy, PartialEq, Eq)]
pub struct Network {
    address: Ipv4Addr,
    bits: u8,
}

impl Network {
    /// Reads an address and the number of its bits that count.
    pub fn parse(text: &str) -> Option<Self> {
        let (address, bits) = text.split_once('/')?;
        let network = Self { address: address.parse().ok()?, bits: bits.parse().ok()? };
        (network.bits <= 32).then_some(network)
    }

    /// Whether an address is in it.
    pub fn contains(&self, ip: Ipv4Addr) -> bool {
        (u32::from(self.address) ^ u32::from(ip)).checked_shr(32 - u32::from(self.bits)).unwrap_or(0) == 0
    }
}

/// The networks Riot Games announces to the internet (AS6507, from RIPEstat on 2026-12-29), without the parts inside others.
/// The app is built with the same file.
pub fn riot() -> Vec<Network> {
    include_str!("riot.txt").lines().filter_map(Network::parse).collect()
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn network_text() {
        assert_eq!(Network::parse("10.1.0.0/16"), Some(Network { address: Ipv4Addr::new(10, 1, 0, 0), bits: 16 }));
        for bad in ["", "1.2.3.4", "1.2.3.4/33", "1.2.3/8", "1.2.3.4/x"] {
            assert_eq!(Network::parse(bad), None, "{bad}");
        }
    }

    #[test]
    fn only_riot_is_riot() {
        assert_eq!(riot().len(), include_str!("riot.txt").lines().count());
        let is_riot = |ip: &str| riot().iter().any(|n| n.contains(ip.parse().unwrap()));
        for ip in ["162.249.72.5", "162.249.79.255", "104.160.141.3", "185.40.64.65", "151.106.255.1"] {
            assert!(is_riot(ip), "{ip}");
        }
        for ip in ["162.249.80.0", "162.249.71.255", "10.0.0.4", "168.63.129.16", "169.254.169.254", "127.0.0.1", "1.1.1.1"] {
            assert!(!is_riot(ip), "{ip}");
        }
        assert!(Network::parse("127.0.0.1/0").unwrap().contains(Ipv4Addr::new(9, 9, 9, 9)));
    }
}
