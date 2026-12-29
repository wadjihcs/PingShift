//! Where the game's packets come in on the PC.
//!
//! While the relay is on, this PC holds the address of Riot's match server itself (PingShift's Windows service gives it one).
//! Windows then hands the game's packets to whatever program listens there, and that is this one. No driver, no capture and
//! nothing inside the game: only sockets, like in any other program.

use crate::net::{self, PACKET, TICK};
use crate::os::poll;
use std::io;
use std::net::{Ipv4Addr, SocketAddr, SocketAddrV4, UdpSocket};
use std::ops::RangeInclusive;
use std::sync::atomic::{AtomicBool, AtomicUsize, Ordering};
use std::sync::Arc;
use std::thread;
use std::time::Duration;

/// The ports of League's match servers. All 40 matches in the user's logs used 7002 to 7497, and Riot's help page names the others.
pub const LEAGUE_PORTS: [RangeInclusive<u16>; 2] = [7000..=7500, 5000..=5500];

/// One address to listen on, and the match server it stands for. They only differ in tests, which can't take Riot's address.
#[derive(Debug, Clone, PartialEq, Eq)]
pub struct Door {
    /// The address on this PC.
    pub at: Ipv4Addr,
    /// Riot's address.
    pub server: Ipv4Addr,
    /// The ports to listen on.
    pub ports: RangeInclusive<u16>,
}

/// Starts listening as soon as this PC has the address, and hands every packet to `take`: the socket it came in on, who sent
/// it, the server it was meant for, and its contents. `open` counts the ports that are listened on.
pub fn listen(
    door: Door,
    stop: Arc<AtomicBool>,
    open: Arc<AtomicUsize>,
    mut take: impl FnMut(&Arc<UdpSocket>, SocketAddr, SocketAddrV4, &[u8]) + Send + 'static,
) {
    thread::spawn(move || {
        while !stop.load(Ordering::Relaxed) && UdpSocket::bind((door.at, 0)).is_err() {
            thread::sleep(Duration::from_millis(20));
        }
        // Another program can hold a port. The match is most likely on one of the hundreds of others.
        let bound = |port| {
            let socket = UdpSocket::bind((door.at, port)).ok()?;
            socket.set_nonblocking(true).ok()?;
            Some((Arc::new(socket), SocketAddrV4::new(door.server, port)))
        };
        let sockets: Vec<_> = door.ports.clone().filter_map(bound).collect();
        if sockets.is_empty() {
            return;
        }
        open.fetch_add(sockets.len(), Ordering::Relaxed);
        let mut waiting: Vec<_> = sockets.iter().map(|(s, _)| poll::Entry::new(s)).collect();
        let mut buf = [0; PACKET];
        while !stop.load(Ordering::Relaxed) {
            if poll::wait(&mut waiting, TICK).is_err() {
                net::pause();
                continue;
            }
            for ((socket, server), _) in sockets.iter().zip(&waiting).filter(|(_, w)| w.ready()) {
                loop {
                    match socket.recv_from(&mut buf) {
                        Ok((n, from)) => take(socket, from, *server, &buf[..n]),
                        Err(e) if e.kind() == io::ErrorKind::WouldBlock => break,
                        Err(_) => {
                            // Windows reports here that a game that ended didn't get its last packets.
                            net::pause();
                            break;
                        }
                    }
                }
            }
        }
    });
}
