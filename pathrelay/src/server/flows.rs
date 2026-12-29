//! One PC's conversations with match servers, each on a socket of its own.

use super::link::Link;
use crate::domain::protocol::Flow;
use crate::net::{self, PACKET};
use std::collections::HashMap;
use std::io;
use std::net::UdpSocket;
use std::sync::atomic::{AtomicBool, Ordering};
use std::sync::Arc;
use std::thread;
use std::time::{Duration, Instant};

/// A conversation the game left. It sends several packets a second as long as it runs.
pub const TTL: Duration = Duration::from_secs(60);
const MAX_FLOWS: usize = 32;

#[derive(Default)]
pub struct Flows(HashMap<Flow, Upstream>);

struct Upstream {
    socket: Arc<UdpSocket>,
    used: Instant,
    closed: Arc<AtomicBool>,
}

impl Drop for Upstream {
    fn drop(&mut self) {
        self.closed.store(true, Ordering::Relaxed); // its thread ends by itself
    }
}

impl Flows {
    /// Passes a packet of the game to Riot. The answers go back over `link`, out of the `public` socket.
    pub fn forward(&mut self, public: &Arc<UdpSocket>, link: &Link, flow: Flow, body: &[u8], now: Instant) {
        if !self.0.contains_key(&flow) {
            if self.0.len() >= MAX_FLOWS {
                let oldest = self.0.iter().min_by_key(|(_, u)| u.used).map(|(f, _)| *f);
                oldest.and_then(|f| self.0.remove(&f));
            }
            match Upstream::open(public, link, flow, now) {
                Ok(new) => drop(self.0.insert(flow, new)),
                Err(e) => return eprintln!("no socket for a match: {e}"),
            }
        }
        if let Some(u) = self.0.get_mut(&flow) {
            u.used = now;
            let _ = u.socket.send(body); // the game repeats what is lost
        }
    }

    /// Closes the conversations that ended.
    pub fn sweep(&mut self, now: Instant) {
        self.0.retain(|_, u| now.duration_since(u.used) < TTL);
    }
}

impl Upstream {
    /// Opens a socket to a match server, and a thread that sends everything from there back to the PC.
    fn open(public: &Arc<UdpSocket>, link: &Link, flow: Flow, now: Instant) -> io::Result<Self> {
        let (socket, closed) = (Arc::new(net::connect(flow.server.into())?), Arc::new(AtomicBool::new(false)));
        let (public, link, from, stop) = (public.clone(), link.clone(), socket.clone(), closed.clone());
        thread::Builder::new().spawn(move || {
            let (mut buf, mut out) = ([0; PACKET], Vec::with_capacity(PACKET));
            while !stop.load(Ordering::Relaxed) {
                let Some((n, _)) = net::receive(&from, &mut buf) else { continue };
                for path in link.wrap(flow, &buf[..n], &mut out) {
                    let _ = public.send_to(&out, path); // a lost copy is what the other copies are for
                }
            }
        })?;
        Ok(Self { socket, used: now, closed })
    }
}

#[cfg(test)]
mod tests {
    use super::*;
    use crate::net::TICK;

    #[test]
    fn a_match_that_ended_leaves_no_thread() {
        let riot = UdpSocket::bind("127.0.0.1:0").unwrap();
        riot.set_read_timeout(Some(Duration::from_millis(20))).unwrap();
        let std::net::SocketAddr::V4(server) = riot.local_addr().unwrap() else { unreachable!() };
        let (public, link, mut flows) = (Arc::new(UdpSocket::bind("127.0.0.1:0").unwrap()), Link::default(), Flows::default());
        for port in 0..MAX_FLOWS as u16 + 3 {
            flows.forward(&public, &link, Flow { port, server }, b"hi", Instant::now());
        }
        assert_eq!(flows.0.len(), MAX_FLOWS);
        assert_eq!(std::iter::from_fn(|| riot.recv_from(&mut [0; 9]).ok()).count(), MAX_FLOWS + 3);
        let used = link.watch();
        drop((flows, link));
        thread::sleep(TICK * 3);
        assert!(!used());
    }

    #[test]
    fn only_silent_conversations_are_closed() {
        let (public, link, mut flows) = (Arc::new(UdpSocket::bind("127.0.0.1:0").unwrap()), Link::default(), Flows::default());
        let (flow, start) = (|port| Flow { port, server: "127.0.0.1:9".parse().unwrap() }, Instant::now());
        flows.forward(&public, &link, flow(1), b"hi", start);
        flows.forward(&public, &link, flow(2), b"hi", start + TTL / 2);
        flows.sweep(start + TTL);
        assert_eq!(flows.0.keys().map(|f| f.port).collect::<Vec<_>>(), [2]);
    }
}
