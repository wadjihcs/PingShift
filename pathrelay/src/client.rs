//! PC end: takes the game's packets at the door, and sends each one encrypted over the best few of many paths.

use crate::crypto::{random, Key};
use crate::door::{self, Door};
use crate::lock;
use crate::proto::{hello, id_of, read_welcome, Flow, Message, Random, Session, Side};
use crate::select::{PathStats, Selector};
use std::collections::HashMap;
use std::io;
use std::net::{SocketAddr, SocketAddrV4, UdpSocket};
use std::sync::atomic::{AtomicBool, AtomicU64, AtomicUsize, Ordering};
use std::sync::{Arc, Mutex};
use std::thread;
use std::time::{Duration, Instant};

const PROBE_EVERY: Duration = Duration::from_millis(250);
const REPLACE_EVERY: Duration = Duration::from_secs(5);
const REPLACE_MIN_AGE: Duration = Duration::from_secs(30);
/// After this much silence a new connection is asked for. The old one goes on if it comes back first.
const RECONNECT_AFTER: Duration = Duration::from_secs(1);
/// How long one hello is repeated. A lost one is sent again with the next probes.
const HELLO_FOR: Duration = Duration::from_secs(3);
const MAX_GAMES: usize = 256;

/// Client settings.
#[derive(Debug, Clone)]
pub struct Config {
    /// Public address of the server.
    pub server: SocketAddr,
    /// This PC's secret key.
    pub key: Key,
    /// How many ports to keep open and measured.
    pub paths: usize,
    /// How many of them carry each packet.
    pub copies: usize,
    /// Where the game's packets come in.
    pub doors: Vec<Door>,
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
    /// The connection to the server, and the one before it, whose last packets may still arrive.
    sessions: Vec<Session>,
    /// The hello that waits for an answer, and when it was made.
    asked: Option<(Random, Instant)>,
    /// When the server was last heard. Starts with the start, so that silence can be counted from there.
    heard: Instant,
    /// Where the answers for each conversation go: the socket it came in on, and the game's address.
    games: HashMap<Flow, (Arc<UdpSocket>, SocketAddr)>,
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
    open: Arc<AtomicUsize>,
    received: Arc<AtomicU64>,
}

impl Client {
    /// Connects to the server, and starts carrying what comes in at the doors.
    pub fn start(config: Config) -> io::Result<Self> {
        random::<1>()?; // without random numbers no connection could ever start, so say so now
        let (stop, open, received) = (Arc::new(AtomicBool::new(false)), Arc::default(), Arc::default());
        let state = Arc::new(Mutex::new(State {
            paths: Vec::new(),
            selector: Selector::new(config.copies),
            sessions: Vec::new(),
            asked: None,
            heard: Instant::now(),
            games: HashMap::new(),
        }));
        for _ in 0..config.paths.max(1) {
            let path = open_path(&config, &state, &received, &stop)?;
            lock(&state).paths.push(path);
        }
        for door in &config.doors {
            door::listen(door.clone(), stop.clone(), Arc::clone(&open), outgoing(state.clone()));
        }
        spawn_prober(config, state.clone(), Arc::clone(&received), stop.clone());
        Ok(Self { state, stop, open, received })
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

    /// How many ports are open for the game. 0 while this PC doesn't have the match server's address.
    pub fn open(&self) -> usize {
        self.open.load(Ordering::Relaxed)
    }

    /// Bytes from Riot that were handed to the game.
    pub fn received(&self) -> u64 {
        self.received.load(Ordering::Relaxed)
    }

    /// How long the server has been silent.
    pub fn silent(&self) -> Duration {
        lock(&self.state).heard.elapsed()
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
    received: &Arc<AtomicU64>,
    stop: &Arc<AtomicBool>,
) -> io::Result<Path> {
    let socket = UdpSocket::bind(if config.server.is_ipv4() { "0.0.0.0:0" } else { "[::]:0" })?;
    socket.connect(config.server)?;
    socket.set_read_timeout(Some(Duration::from_millis(200)))?;
    let (socket, retired) = (Arc::new(socket), Arc::new(AtomicBool::new(false)));
    let path = Path { socket: socket.clone(), retired: retired.clone(), stats: PathStats::default(), born: Instant::now() };
    let (key, state, received, stop) = (config.key, state.clone(), received.clone(), stop.clone());
    thread::spawn(move || {
        let mut buf = [0u8; 2048];
        while !stop.load(Ordering::Relaxed) && !retired.load(Ordering::Relaxed) {
            // Windows also reports "port unreachable" here. The path just stays unanswered until it works.
            let Ok(n) = socket.recv(&mut buf) else {
                thread::sleep(Duration::from_millis(1));
                continue;
            };
            let (mut guard, now) = (lock(&state), Instant::now());
            let s = &mut *guard;
            let Some(id) = id_of(&buf[..n]) else {
                // Not data, so perhaps the answer to a hello. The first one counts; it comes over every path.
                let answer = s.asked.and_then(|(ours, _)| Some((ours, read_welcome(&key, &ours, &buf[..n])?)));
                if let Some((ours, theirs)) = answer {
                    s.sessions.insert(0, Session::new(&key, &ours, &theirs, Side::Client));
                    s.sessions.truncate(2);
                    (s.asked, s.heard) = (None, now);
                }
                continue;
            };
            let Some(session) = s.sessions.iter_mut().find(|x| x.id() == id) else { continue };
            match session.open(&mut buf[..n]) {
                Some(Message::Game(flow, body)) => {
                    s.heard = now;
                    let to = s.games.get(&flow).cloned();
                    drop(guard);
                    if let Some((door, game)) = to {
                        if door.send_to(body, game).is_ok() {
                            received.fetch_add(body.len() as u64, Ordering::Relaxed);
                        }
                    }
                }
                Some(Message::Ack { seq }) => {
                    s.heard = now;
                    if let Some(p) = s.paths.iter_mut().find(|p| Arc::ptr_eq(&p.socket, &socket)) {
                        p.stats.on_ack(seq, now);
                    }
                }
                _ => {}
            }
        }
    });
    Ok(path)
}

/// Game to server: encrypts a packet once, and sends the same bytes over every path in use.
fn outgoing(state: Arc<Mutex<State>>) -> impl FnMut(&Arc<UdpSocket>, SocketAddr, SocketAddrV4, &[u8]) + Send + 'static {
    let mut out = Vec::with_capacity(2048);
    move |door, from, server, body| {
        let mut guard = lock(&state);
        let s = &mut *guard;
        let Some(session) = s.sessions.first_mut() else { return };
        let flow = Flow { port: from.port(), server };
        if !s.games.contains_key(&flow) {
            if s.games.len() >= MAX_GAMES {
                s.games.clear(); // whoever still plays is back with the next packet
            }
            s.games.insert(flow, (door.clone(), from));
        }
        session.seal(&Message::Game(flow, body), &mut out);
        for p in s.selector.active().iter().filter_map(|i| s.paths.get(*i)) {
            let _ = p.socket.send(&out); // a lost copy is what the other copies are for
        }
    }
}

/// Keeps the connection, measures every path, updates the choice, and swaps lasting bad ports for new ones.
fn spawn_prober(config: Config, state: Arc<Mutex<State>>, received: Arc<AtomicU64>, stop: Arc<AtomicBool>) {
    thread::spawn(move || {
        let (mut seq, mut out, mut replaced) = (0u32, Vec::with_capacity(64), Instant::now());
        while !stop.load(Ordering::Relaxed) {
            let started = Instant::now();
            {
                let mut guard = lock(&state);
                let s = &mut *guard;
                if s.sessions.is_empty() || started.duration_since(s.heard) >= RECONNECT_AFTER {
                    ask(&config, s, started);
                }
                let scores: Vec<_> = s.paths.iter().map(|p| p.stats.score(started)).collect();
                s.selector.update(&scores, started);
                if let Some(session) = s.sessions.first_mut() {
                    for (i, p) in s.paths.iter_mut().enumerate() {
                        seq = seq.wrapping_add(1);
                        session.seal(&Message::Probe { seq, active: s.selector.active().contains(&i) }, &mut out);
                        p.stats.on_probe(seq, Instant::now());
                        let _ = p.socket.send(&out);
                    }
                }
            }
            if started.duration_since(replaced) >= REPLACE_EVERY {
                replaced = started;
                replace_worst(&config, &state, &received, &stop);
            }
            thread::sleep(PROBE_EVERY.saturating_sub(started.elapsed()));
        }
    });
}

/// Sends a hello over every path.
fn ask(config: &Config, s: &mut State, now: Instant) {
    if !matches!(s.asked, Some((_, since)) if now.duration_since(since) < HELLO_FOR) {
        s.asked = random().ok().map(|ours| (ours, now));
    }
    if let Some((ours, _)) = &s.asked {
        let packet = hello(&config.key, ours);
        for p in &s.paths {
            let _ = p.socket.send(&packet);
        }
    }
}

/// Trades the worst unused port for a new one if it is far slower than the best, in the hope of a better path.
fn replace_worst(config: &Config, state: &Arc<Mutex<State>>, received: &Arc<AtomicU64>, stop: &Arc<AtomicBool>) {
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
    let Ok(new) = open_path(config, state, received, stop) else { return };
    let mut s = lock(state);
    s.selector.forget(i);
    if let Some(old) = s.paths.get_mut(i) {
        old.retired.store(true, Ordering::Relaxed);
        *old = new;
    }
}