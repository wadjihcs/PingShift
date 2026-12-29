//! Waits for many sockets at once.

use std::io;
use std::net::UdpSocket;
use std::time::Duration;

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
pub fn wait(entries: &mut [Entry], most: Duration) -> io::Result<()> {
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
    let milliseconds = most.as_millis().try_into().map_err(io::Error::other)?;
    // Safe: the system only writes `got`, inside a list of exactly this length.
    if unsafe { poll(entries.as_mut_ptr(), count, milliseconds) } < 0 {
        return Err(io::Error::last_os_error());
    }
    Ok(())
}
