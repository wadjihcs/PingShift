//! PC end: takes the game's packets at the door, and sends each one encrypted over the best few of many paths.

pub mod door;
mod path;
mod prober;
pub mod report;
mod state;

use crate::domain::key::Key;
use crate::lock;
use crate::net::PACKET;
use crate::os::random::random;
use door::Door;
use path::Path;
use state::State;
use std::io;
use std::net::SocketAddr;
use std::sync::atomic::{AtomicBool, AtomicU64, AtomicUsize, Ordering};
use std::sync::{Arc, Mutex};
use std::time::{Duration, Instant};

/// Client settings.
#[derive(Debug, Clone)]
pub struct Config {
    /// Public address of the server.
    pub server: SocketAddr,
    /// Other ways to the same server: programs on this PC that pass every packet on and back. Each one is one more path.
    pub detours: Vec<SocketAddr>,
    /// This PC's secret key.
    pub key: Key,
    /// How many ports to keep open and measured on the direct way.
    pub paths: usize,
    /// How many of them carry each packet.
    pub copies: usize,
    /// How long a port is measured before it can be traded for a new one.
    pub trial: Duration,
    /// Where the game's packets come in.
    pub doors: Vec<Door>,
}

/// One line of status for a path.
#[derive(Debug, Clone, PartialEq)]
pub struct Status {
    /// Local port of the path.
    pub port: u16,
    /// Round trip in ms. None if the path is dead or not measured yet.
    pub rtt: Option<f64>,
    /// Share of probes lost, from 0 to 1.
    pub loss: f64,
    /// Whether it goes over a detour.
    pub detour: bool,
}

/// What all threads of a client use.
struct Shared {
    config: Config,
    state: Mutex<State>,
    stop: Arc<AtomicBool>,
    open: Arc<AtomicUsize>,
    received: AtomicU64,
}

/// A running client. Dropping it stops the threads.
pub struct Client {
    shared: Arc<Shared>,
}

impl Client {
    /// Connects to the server, and starts carrying what comes in at the doors.
    pub fn start(config: Config) -> io::Result<Self> {
        random::<1>()?; // without random numbers no connection could ever start, so say so now
        let state = Mutex::new(State::new(config.copies, Instant::now()));
        // Made first, so that an error below stops the threads that already run.
        let client = Self {
            shared: Arc::new(Shared { config, state, stop: Arc::default(), open: Arc::default(), received: AtomicU64::new(0) }),
        };
        let shared = &client.shared;
        let direct = std::iter::repeat(&shared.config.server).take(shared.config.paths.max(1));
        for to in direct.chain(&shared.config.detours) {
            let path = Path::open(shared, *to)?;
            lock(&shared.state).paths.push(path);
        }
        for door in &shared.config.doors {
            let (shared, mut out) = (Arc::clone(shared), Vec::with_capacity(PACKET));
            door::listen(
                door.clone(),
                client.shared.stop.clone(),
                client.shared.open.clone(),
                move |door, from, server, body| {
                    lock(&shared.state).send(door, from, server, body, &mut out);
                },
            );
        }
        prober::spawn(Arc::clone(shared));
        Ok(client)
    }

    /// The paths that carry the game right now.
    pub fn active(&self) -> Vec<Status> {
        lock(&self.shared.state).active().map(Path::status).collect()
    }

    /// Every open path.
    pub fn all(&self) -> Vec<Status> {
        lock(&self.shared.state).paths.iter().map(Path::status).collect()
    }

    /// How many ports are open for the game. 0 while this PC doesn't have the match server's address.
    pub fn open(&self) -> usize {
        self.shared.open.load(Ordering::Relaxed)
    }

    /// Bytes from Riot that were handed to the game.
    pub fn received(&self) -> u64 {
        self.shared.received.load(Ordering::Relaxed)
    }

    /// How long the server has been silent.
    pub fn silent(&self) -> Duration {
        lock(&self.shared.state).heard.elapsed()
    }
}

impl Drop for Client {
    fn drop(&mut self) {
        self.shared.stop.store(true, Ordering::Relaxed);
    }
}
