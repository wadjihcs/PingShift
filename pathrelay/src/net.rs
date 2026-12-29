//! The few things both ends do with their sockets.

use std::io;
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
pub fn receive(socket: &UdpSocket, buf: &mut [u8]) -> Option<(usize, SocketAddr)> {
    let got = socket.recv_from(buf).ok();
    if got.is_none() {
        pause();
    }
    got
}

/// Keeps a loop from spinning when a socket reports one error after the other.
pub fn pause() {
    thread::sleep(Duration::from_millis(1));
}
