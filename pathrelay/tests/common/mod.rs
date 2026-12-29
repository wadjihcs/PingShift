//! What the end-to-end tests share.
#![allow(dead_code)] // each of them uses a part of it

use pathrelay::domain::key::Key;
use pathrelay::domain::network::Network;
use pathrelay::lock;
use pathrelay::server::{self, config::Config};
use std::net::{Ipv4Addr, SocketAddr, SocketAddrV4, UdpSocket};
use std::ops::RangeInclusive;
use std::sync::atomic::{AtomicBool, Ordering};
use std::sync::{Arc, Mutex};
use std::thread;
use std::time::Duration;

pub const HOME: Ipv4Addr = Ipv4Addr::LOCALHOST;

/// A port on this PC that waits a moment for packets.
pub fn socket() -> UdpSocket {
    let s = UdpSocket::bind("127.0.0.1:0").unwrap();
    s.set_read_timeout(Some(Duration::from_millis(20))).unwrap();
    s
}

pub fn addr(s: &UdpSocket) -> SocketAddrV4 {
    match s.local_addr().unwrap() {
        SocketAddr::V4(a) => a,
        SocketAddr::V6(_) => unreachable!(),
    }
}

/// A door's range with a single port.
pub fn one(port: u16) -> RangeInclusive<u16> {
    port..=port
}

/// Everything that is waiting on a socket, and where it came from.
pub fn drain(s: &UdpSocket) -> Vec<(Vec<u8>, SocketAddr)> {
    let mut buf = [0u8; 2048];
    std::iter::from_fn(|| s.recv_from(&mut buf).ok().map(|(n, from)| (buf[..n].to_vec(), from))).collect()
}

/// A server for these PCs, whose match servers are on this PC.
pub fn config(keys: &[Key]) -> Config {
    Config { listen: "127.0.0.1:0".parse().unwrap(), keys: keys.to_vec(), allow: vec![Network::parse("127.0.0.1/32").unwrap()] }
}

/// A running server. Dropping it ends it, and fails the test if it crashed.
pub struct Running {
    pub at: SocketAddr,
    /// A new config for it to take over.
    pub next: Arc<Mutex<Option<Config>>>,
    stop: Arc<AtomicBool>,
    thread: Option<thread::JoinHandle<()>>,
}

impl Drop for Running {
    fn drop(&mut self) {
        self.stop.store(true, Ordering::Relaxed);
        let ended = self.thread.take().unwrap().join();
        assert!(ended.is_ok() || thread::panicking());
    }
}

pub fn serve_on(public: UdpSocket, keys: &[Key]) -> Running {
    let (at, stop, next) = (public.local_addr().unwrap(), Arc::new(AtomicBool::new(false)), Arc::new(Mutex::new(None)));
    let (config, s, n) = (config(keys), stop.clone(), next.clone());
    let thread = Some(thread::spawn(move || server::run(public, config, s, || lock(&n).take()).unwrap()));
    Running { at, next, stop, thread }
}

pub fn serve(keys: &[Key]) -> Running {
    serve_on(socket(), keys)
}
