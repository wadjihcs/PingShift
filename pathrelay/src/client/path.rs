//! One path to the server: a port of its own, the thread that reads from it, and its measurements.

use super::{Shared, Status};
use crate::domain::measure::PathStats;
use crate::lock;
use crate::net::{self, PACKET};
use std::io;
use std::net::{SocketAddr, UdpSocket};
use std::sync::atomic::{AtomicBool, Ordering};
use std::sync::Arc;
use std::thread;
use std::time::Instant;

pub struct Path {
    /// The server, or the detour to it.
    pub to: SocketAddr,
    detour: bool,
    socket: Arc<UdpSocket>,
    retired: Arc<AtomicBool>,
    pub stats: PathStats,
    pub born: Instant,
}

impl Path {
    /// Opens a new port and starts reading from it.
    pub fn open(shared: &Arc<Shared>, to: SocketAddr) -> io::Result<Self> {
        let (socket, retired) = (Arc::new(net::connect(to)?), Arc::new(AtomicBool::new(false)));
        let path = Self {
            to,
            detour: to != shared.config.server,
            socket: socket.clone(),
            retired: retired.clone(),
            stats: PathStats::default(),
            born: Instant::now(),
        };
        let shared = shared.clone();
        thread::spawn(move || {
            let mut buf = [0; PACKET];
            while !shared.stop.load(Ordering::Relaxed) && !retired.load(Ordering::Relaxed) {
                // If the server can't be reached, the path just stays unanswered until it works.
                let Some((n, _)) = net::receive(&socket, &mut buf) else { continue };
                let answer = lock(&shared.state).receive(&shared.config.key, &socket, &mut buf[..n]);
                if let Some((body, door, game)) = answer {
                    if door.send_to(body, game).is_ok() {
                        shared.received.fetch_add(body.len() as u64, Ordering::Relaxed);
                    }
                }
            }
        });
        Ok(path)
    }

    /// Sends a packet. A lost one is what the copies on other paths are for.
    pub fn send(&self, packet: &[u8]) {
        let _ = self.socket.send(packet);
    }

    /// Whether this is the path with that socket.
    pub fn uses(&self, socket: &Arc<UdpSocket>) -> bool {
        Arc::ptr_eq(&self.socket, socket)
    }

    pub fn status(&self) -> Status {
        Status {
            port: self.socket.local_addr().map(|a| a.port()).unwrap_or(0),
            // A dead path keeps its last measurement, which must not be shown as if it still worked.
            rtt: self.stats.score(Instant::now()).and_then(|_| self.stats.rtt()),
            loss: self.stats.loss(),
            detour: self.detour,
        }
    }
}

impl Drop for Path {
    fn drop(&mut self) {
        self.retired.store(true, Ordering::Relaxed); // its thread ends by itself
    }
}
