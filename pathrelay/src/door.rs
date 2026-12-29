//! Where the game's packets come in on the PC.
//!
//! While the relay is on, this PC holds the address of Riot's match server itself (PingShift's Windows service gives it one).
//! Windows then hands the game's packets to whatever program listens there, and that is this one. No driver, no capture and
//! nothing inside the game: only sockets, like in any other program.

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
        let mut buf = [0; 2048];
        while !stop.load(Ordering::Relaxed) {
            if poll::wait(&mut waiting, 200).is_err() {
                thread::sleep(Duration::from_millis(1));
                continue;
            }
            for ((socket, server), _) in sockets.iter().zip(&waiting).filter(|(_, w)| w.ready()) {
                loop {
                    match socket.recv_from(&mut buf) {
                        Ok((n, from)) => take(socket, from, *server, &buf[..n]),
                        Err(e) if e.kind() == io::ErrorKind::WouldBlock => break,
                        Err(_) => {
                            // Windows reports here that a game that ended didn't get its last packets.
                            thread::sleep(Duration::from_millis(1));
                            break;
                        }
                    }
                }
            }
        }
    });
}

/// Waits for many sockets at once. Rust's own library can't, but every system can, so declaring its function is enough.
mod poll {
    use std::io;
    use std::net::UdpSocket;

    #[cfg(windows)]
    type Handle = std::os::windows::io::RawSocket;
    #[cfg(unix)]
    type Handle = std::os::fd::RawFd;

    #[cfg(windows)]
    const READ: i16 = 0x100; // POLLRDNORM
    #[cfg(unix)]
    const READ: i16 = 1; // POLLIN

    /// One socket to wait for, in the form both Windows and Linux use.
    #[repr(C)]
    pub struct Entry {
        socket: Handle,
        wanted: i16,
        got: i16,
    }

    impl Entry {
        /// Stands for a socket that must stay open as long as this is used.
        pub fn new(socket: &UdpSocket) -> Self {
            #[cfg(windows)]
            let socket = std::os::windows::io::AsRawSocket::as_raw_socket(socket);
            #[cfg(unix)]
            let socket = std::os::fd::AsRawFd::as_raw_fd(socket);
            Self { socket, wanted: READ, got: 0 }
        }

        /// Whether the last wait found something here.
        pub fn ready(&self) -> bool {
            self.got != 0
        }
    }

    /// Waits until something arrives or the time is over.
    pub fn wait(entries: &mut [Entry], milliseconds: i32) -> io::Result<()> {
        #[cfg(windows)]
        #[link(name = "ws2_32", kind = "raw-dylib")]
        extern "system" {
            #[link_name = "WSAPoll"]
            fn poll(entries: *mut Entry, count: u32, milliseconds: i32) -> i32;
        }
        #[cfg(unix)]
        extern "C" {
            fn poll(entries: *mut Entry, count: std::ffi::c_ulong, milliseconds: i32) -> i32;
        }
        let count = entries.len().try_into().map_err(io::Error::other)?;
        // Safe: the system only writes `got`, inside a list of exactly this length.
        if unsafe { poll(entries.as_mut_ptr(), count, milliseconds) } < 0 {
            return Err(io::Error::last_os_error());
        }
        Ok(())
    }
}
