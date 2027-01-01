//! The few things both ends do with their sockets.

use std::io::{self, ErrorKind};
use std::net::{SocketAddr, UdpSocket};
use std::thread;
use std::time::Duration;

/// How often a thread that waits for packets looks whether it should stop.
pub const TICK: Duration = Duration::from_millis(200);
/// Room for any packet that fits through the internet.
pub const PACKET: usize = 2048;

/// Opens a new port that only talks to one address.
pub fn connect(to: SocketAddr) -> io::Result<UdpSocket> {
    let socket = UdpSocket::bind(if to.is_ipv4() { "0.0.0.0:0" } else { "[::]:0" })?;
    socket.connect(to)?;
    socket.set_read_timeout(Some(TICK))?;
    Ok(socket)
}

/// Waits for a packet until the socket's own time is up. `None` also stands for errors: Windows reports here that an earlier
/// packet reached nobody, which passes.
///
/// On Windows, a wait that runs out takes a packet with it that comes at that very moment. So there it only looks first, and
/// takes the packet once it is there.
pub fn receive(socket: &UdpSocket, buf: &mut [u8]) -> Option<(usize, SocketAddr)> {
    let nothing = |e: io::Error| matches!(e.kind(), ErrorKind::TimedOut | ErrorKind::WouldBlock);
    // Any other error has to be taken off the socket too, or a packet that doesn't fit would block it for good.
    let waited_in_vain = cfg!(windows) && socket.peek_from(buf).is_err_and(nothing);
    let got = if waited_in_vain { None } else { socket.recv_from(buf).ok() };
    if got.is_none() {
        pause();
    }
    got
}

/// Keeps a loop from spinning when a socket reports one error after the other.
pub fn pause() {
    thread::sleep(Duration::from_millis(1));
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn a_packet_that_does_not_fit_blocks_nothing() {
        let (from, to) = (UdpSocket::bind("127.0.0.1:0").unwrap(), UdpSocket::bind("127.0.0.1:0").unwrap());
        to.set_read_timeout(Some(TICK)).unwrap();
        for size in [PACKET + 1, 5] {
            from.send_to(&vec![7; size], to.local_addr().unwrap()).unwrap();
        }
        let mut buf = [0; PACKET];
        let sizes: Vec<_> = (0..3).map(|_| receive(&to, &mut buf).map(|(n, _)| n)).collect();
        assert!(sizes.contains(&Some(5)), "{sizes:?}");
        assert_eq!(receive(&to, &mut buf), None);
    }
}
