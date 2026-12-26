//! PC end: WireGuard talks to a local port, and every packet leaves over the best few of many paths.

use crate::lock;
use crate::proto::{decode, encode, Packet, Token};
use crate::select::{PathStats, Selector};
use std::io;
use std::net::{SocketAddr, UdpSocket};
use std::sync::atomic::{AtomicBool, Ordering};
use std::sync::{Arc, Mutex};
use std::thread;
use std::time::{Duration, Instant};

const PROBE_EVERY: Duration = Duration::from_millis(250);
const REPLACE_EVERY: Duration = Duration::from_secs(5);
const REPLACE_MIN_AGE: Duration = Duration::from_secs(30);

/// Client settings.
#[derive(Debug, Clone)]
pub struct Config {
    /// Public address of the server.
    pub server: SocketAddr,
    /// Shared secret.
    pub token: Token,
    /// How many ports to keep open and measured.
    pub paths: usize,
    /// How many of them carry each packet.
    pub copies: usize,
}

struct Path {
    socket: Arc<UdpSocket>,
    retired: Arc<AtomicBool>,
    stats: PathStats,
    born: Instant,
}

struct State {
    paths: Vec<Path>,
    selector: Selector,
    wireguard: Option<SocketAddr>,
}

/// One line of status for a path in use.
#[derive(Debug, Clone, PartialEq)]
pub struct Status {
    /// Local port of the path.
    pub port: u16,
    /// Round trip in ms. None if the path is dead or not measured yet.
    pub rtt: Option<f64>,
    /// Share of probes lost, from 0 to 1.
    pub loss: f64,
}

/// A running client. Dropping it stops the threads.
pub struct Client {
    state: Arc<Mutex<State>>,
    stop: Arc<AtomicBool>,
}

impl Client {
    /// Starts forwarding between `local`, where WireGuard sends, and the server.
    pub fn start(local: UdpSocket, config: Config) -> io::Result<Self> {
        let stop = Arc::new(AtomicBool::new(false));
        let local = Arc::new(local);
        local.set_read_timeout(Some(Duration::from_millis(200)))?;
        let state = Arc::new(Mutex::new(State {
            paths: Vec::new(),
            selector: Selector::new(config.copies),
            wireguard: None,
        }));
        for _ in 0..config.paths.max(1) {
            let path = open_path(&config, &state, &local, &stop)?;
            lock(&state).paths.push(path);
        }
        spawn_outgoing(local.clone(), config.token, state.clone(), stop.clone());
        spawn_prober(local, config, state.clone(), stop.clone());
        Ok(Self { state, stop })
    }

    /// The paths that carry the game right now.
    pub fn active(&self) -> Vec<Status> {
        let s = lock(&self.state);
        s.selector.active().iter().filter_map(|i| s.paths.get(*i)).map(status).collect()
    }

    /// Every open path.
    pub fn all(&self) -> Vec<Status> {
        lock(&self.state).paths.iter().map(status).collect()
    }
}

impl Drop for Client {
    fn drop(&mut self) {
        self.stop.store(true, Ordering::Relaxed);
    }
}

fn status(p: &Path) -> Status {
    Status {
        port: p.socket.local_addr().map(|a| a.port()).unwrap_or(0),
        // A dead path keeps its last measurement, which must not be shown as if it still worked.
        rtt: p.stats.score(Instant::now()).and_then(|_| p.stats.rtt()),
        loss: p.stats.loss(),
    }
}

/// Opens a new port and starts reading from it.
fn open_path(
    config: &Config,
    state: &Arc<Mutex<State>>,
    local: &Arc<UdpSocket>,
    stop: &Arc<AtomicBool>,
) -> io::Result<Path> {
    let socket = UdpSocket::bind(if config.server.is_ipv4() { "0.0.0.0:0" } else { "[::]:0" })?;
    socket.connect(config.server)?;
    socket.set_read_timeout(Some(Duration::from_millis(200)))?;
    let (socket, retired) = (Arc::new(socket), Arc::new(AtomicBool::new(false)));
    let path = Path { socket: socket.clone(), retired: retired.clone(), stats: PathStats::default(), born: Instant::now() };
    let (token, state, local, stop) = (config.token, state.clone(), local.clone(), stop.clone());
    thread::spawn(move || {
        let mut buf = [0u8; 2048];
        while !stop.load(Ordering::Relaxed) && !retired.load(Ordering::Relaxed) {
            // Windows also reports "port unreachable" here. The path just stays unanswered until it works.
            let Ok(n) = socket.recv(&mut buf) else {
                thread::sleep(Duration::from_millis(1));
                continue;
            };
            match decode(&token, &buf[..n]) {
                Some(Packet::Data(body)) => {
                    let to = lock(&state).wireguard;
                    if let Some(to) = to {
                        let _ = local.send_to(body, to);
                    }
                }
                Some(Packet::Ack { seq }) => {
                    let now = Instant::now();
                    if let Some(p) = lock(&state).paths.iter_mut().find(|p| Arc::ptr_eq(&p.socket, &socket)) {
                        p.stats.on_ack(seq, now);
                    }
                }
                _ => {}
            }
        }
    });
    Ok(path)
}

/// WireGuard to server: one copy over every path in use.
fn spawn_outgoing(local: Arc<UdpSocket>, token: Token, state: Arc<Mutex<State>>, stop: Arc<AtomicBool>) {
    thread::spawn(move || {
        let (mut buf, mut out) = ([0u8; 2048], Vec::with_capacity(2048));
        while !stop.load(Ordering::Relaxed) {
            let Ok((n, from)) = local.recv_from(&mut buf) else {
                thread::sleep(Duration::from_millis(1));
                continue;
            };
            encode(&token, &Packet::Data(&buf[..n]), &mut out);
            let mut s = lock(&state);
            s.wireguard = Some(from);
            for p in s.selector.active().iter().filter_map(|i| s.paths.get(*i)) {
                let _ = p.socket.send(&out);
            }
        }
    });
}

/// Measures every path, updates the choice, and swaps lasting bad ports for new ones.
fn spawn_prober(local: Arc<UdpSocket>, config: Config, state: Arc<Mutex<State>>, stop: Arc<AtomicBool>) {
    thread::spawn(move || {
        let (mut seq, mut out, mut replaced) = (0u32, Vec::with_capacity(64), Instant::now());
        while !stop.load(Ordering::Relaxed) {
            let started = Instant::now();
            {
                let mut guard = lock(&state);
                let s = &mut *guard;
                let scores: Vec<_> = s.paths.iter().map(|p| p.stats.score(started)).collect();
                s.selector.update(&scores, started);
                for (i, p) in s.paths.iter_mut().enumerate() {
                    seq = seq.wrapping_add(1);
                    encode(&config.token, &Packet::Probe { seq, active: s.selector.active().contains(&i) }, &mut out);
                    p.stats.on_probe(seq, Instant::now());
                    let _ = p.socket.send(&out);
                }
            }
            if started.duration_since(replaced) >= REPLACE_EVERY {
                replaced = started;
                replace_worst(&config, &state, &local, &stop);
            }
            thread::sleep(PROBE_EVERY.saturating_sub(started.elapsed()));
        }
    });
}

/// Trades the worst unused port for a new one if it is far slower than the best, in the hope of a better path.
fn replace_worst(config: &Config, state: &Arc<Mutex<State>>, local: &Arc<UdpSocket>, stop: &Arc<AtomicBool>) {
    let now = Instant::now();
    let worst = {
        let s = lock(state);
        let score = |p: &Path| p.stats.score(now).unwrap_or(f64::INFINITY);
        let best = s.paths.iter().map(score).fold(f64::INFINITY, f64::min);
        s.paths
            .iter()
            .enumerate()
            .filter(|(i, p)| {
                !s.selector.active().contains(i)
                    && now.duration_since(p.born) >= REPLACE_MIN_AGE
                    && best.is_finite()
                    && score(p) > best * 1.5
            })
            .max_by(|a, b| score(a.1).total_cmp(&score(b.1)))
            .map(|(i, _)| i)
    };
    let Some(i) = worst else { return };
    let Ok(new) = open_path(config, state, local, stop) else { return };
    let mut s = lock(state);
    s.selector.forget(i);
    if let Some(old) = s.paths.get_mut(i) {
        old.retired.store(true, Ordering::Relaxed);
        *old = new;
    }
}