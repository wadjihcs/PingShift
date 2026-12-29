//! End to end over a simulated network that gives every client port its own fast or slow path.

use pathrelay::client::{Client, Config};
use pathrelay::door::Door;
use pathrelay::server;
use std::cmp::Reverse;
use std::collections::{BinaryHeap, HashMap, HashSet};
use std::net::{Ipv4Addr, SocketAddr, UdpSocket};
use std::sync::atomic::{AtomicBool, AtomicU8, Ordering};
use std::sync::{Arc, Mutex};
use std::thread;
use std::time::{Duration, Instant};

const KEY: [u8; 32] = [3; 32];

/// One-way delay in ms and loss in percent for the nth port, at a time since the start.
type Plan = fn(usize, Duration) -> (u64, u64);
/// The client address and the socket towards the server, for each port.
type Links = Arc<Mutex<Vec<(SocketAddr, Arc<UdpSocket>)>>>;
type Queue = Arc<Mutex<BinaryHeap<Reverse<(Instant, u64, usize, bool, Vec<u8>)>>>>;

fn any() -> UdpSocket {
    let s = UdpSocket::bind("127.0.0.1:0").unwrap();
    s.set_read_timeout(Some(Duration::from_millis(100))).unwrap();
    s
}

fn start_server(public: UdpSocket, stop: Arc<AtomicBool>) -> thread::JoinHandle<()> {
    let config = server::Config { listen: public.local_addr().unwrap(), keys: vec![KEY], allow: vec![(Ipv4Addr::LOCALHOST, 32)] };
    thread::spawn(move || server::run(public, config, stop, || None).unwrap())
}

/// Stands between client and server. Each client port gets its own socket towards the server, like a NAT.
fn network(server: SocketAddr, plan: Plan, stop: Arc<AtomicBool>) -> SocketAddr {
    let front = Arc::new(any());
    let addr = front.local_addr().unwrap();
    let start = Instant::now();
    let queue: Queue = Arc::default();
    let links: Links = Arc::default();
    let counter = Arc::new(Mutex::new(0u64));

    let push = {
        let (queue, counter) = (queue.clone(), counter.clone());
        move |i: usize, up: bool, data: &[u8]| {
            let mut n = counter.lock().unwrap();
            *n += 1;
            let (delay, loss) = plan(i, start.elapsed());
            // The same losses in every run.
            let roll = (n.wrapping_mul(0x9E37_79B9_7F4A_7C15) >> 40) % 100;
            if roll >= loss {
                let due = Instant::now() + Duration::from_millis(delay);
                queue.lock().unwrap().push(Reverse((due, *n, i, up, data.to_vec())));
            }
        }
    };
    {
        let (front, links, stop, push) = (front.clone(), links.clone(), stop.clone(), push.clone());
        thread::spawn(move || {
            let (mut buf, mut index) = ([0u8; 2048], HashMap::new());
            while !stop.load(Ordering::Relaxed) {
                let Ok((n, from)) = front.recv_from(&mut buf) else { continue };
                let i = *index.entry(from).or_insert_with(|| {
                    let s = any();
                    s.connect(server).unwrap();
                    let s = Arc::new(s);
                    let mut l = links.lock().unwrap();
                    l.push((from, s.clone()));
                    let (i, stop, push) = (l.len() - 1, stop.clone(), push.clone());
                    thread::spawn(move || {
                        let mut buf = [0u8; 2048];
                        while !stop.load(Ordering::Relaxed) {
                            if let Ok(n) = s.recv(&mut buf) {
                                push(i, false, &buf[..n]);
                            }
                        }
                    });
                    i
                });
                push(i, true, &buf[..n]);
            }
        });
    }
    thread::spawn(move || {
        while !stop.load(Ordering::Relaxed) {
            let due = {
                let mut q = queue.lock().unwrap();
                if q.peek().is_some_and(|Reverse(x)| x.0 <= Instant::now()) { q.pop() } else { None }
            };
            match due {
                Some(Reverse((_, _, i, up, data))) => {
                    let (client, link) = links.lock().unwrap()[i].clone();
                    let _ = if up { link.send(&data) } else { front.send_to(&data, client) };
                }
                None => thread::sleep(Duration::from_micros(500)),
            }
        }
    });
    addr
}

/// Plays a game at 50 packets a second and returns (time sent, round trip in ms or None if lost).
fn play(plan: Plan, paths: usize, copies: usize, seconds: u64) -> Vec<(f64, Option<f64>)> {
    let stop = Arc::new(AtomicBool::new(false));
    // Riot's match server: sends everything back, and never sees a packet twice.
    let riot = any();
    let port = riot.local_addr().unwrap().port();
    {
        let stop = stop.clone();
        thread::spawn(move || {
            let (mut buf, mut seen) = ([0u8; 2048], HashSet::new());
            while !stop.load(Ordering::Relaxed) {
                if let Ok((n, from)) = riot.recv_from(&mut buf) {
                    assert!(seen.insert(buf[..n].to_vec()), "a copy reached Riot");
                    let _ = riot.send_to(&buf[..n], from);
                }
            }
        });
    }
    let public = any();
    let net = network(public.local_addr().unwrap(), plan, stop.clone());
    start_server(public, stop.clone());
    static NEXT: AtomicU8 = AtomicU8::new(1);
    let at = Ipv4Addr::new(127, 0, 78, NEXT.fetch_add(1, Ordering::Relaxed));
    let doors = vec![Door { at, server: Ipv4Addr::LOCALHOST, ports: port..=port }];
    let client = Client::start(Config { server: net, key: KEY, paths, copies, doors }).unwrap();
    thread::sleep(Duration::from_millis(500));

    let game = Arc::new(any());
    game.connect((at, port)).unwrap();
    let start = Instant::now();
    let got: Arc<Mutex<HashMap<u32, Instant>>> = Arc::default();
    let reader = {
        let (game, got, stop) = (game.clone(), got.clone(), stop.clone());
        thread::spawn(move || {
            let mut buf = [0u8; 2048];
            while !stop.load(Ordering::Relaxed) {
                if let Ok(4) = game.recv(&mut buf) {
                    let id = u32::from_be_bytes([buf[0], buf[1], buf[2], buf[3]]);
                    got.lock().unwrap().entry(id).or_insert_with(Instant::now);
                }
            }
        })
    };
    let mut sent = Vec::new();
    for id in 0..(seconds * 50) as u32 {
        thread::sleep((start + Duration::from_millis(20 * id as u64)).saturating_duration_since(Instant::now()));
        sent.push(Instant::now());
        let _ = game.send(&id.to_be_bytes());
    }
    thread::sleep(Duration::from_millis(700));
    drop(client);
    stop.store(true, Ordering::Relaxed);
    reader.join().unwrap();
    let got = got.lock().unwrap();
    sent.iter()
        .enumerate()
        .map(|(id, t)| {
            let rtt = got.get(&(id as u32)).map(|g| g.duration_since(*t).as_secs_f64() * 1000.0);
            (t.duration_since(start).as_secs_f64(), rtt)
        })
        .collect()
}

/// (median, p95, lost %) of the packets sent between two times.
fn summary(run: &[(f64, Option<f64>)], from: f64, to: f64) -> (f64, f64, f64) {
    let part: Vec<_> = run.iter().filter(|(t, _)| (from..to).contains(t)).collect();
    let mut ok: Vec<f64> = part.iter().filter_map(|(_, r)| *r).collect();
    ok.sort_by(f64::total_cmp);
    assert!(!ok.is_empty(), "nothing arrived between {from} and {to}");
    let lost = 100.0 * (part.len() - ok.len()) as f64 / part.len() as f64;
    (ok[ok.len() / 2], ok[ok.len() * 95 / 100], lost)
}

/// Like the real line: one port in four is fast, the rest are slow. Path 0 is slow.
fn mixed(i: usize, _: Duration) -> (u64, u64) {
    (if i % 4 == 1 { 20 } else { 75 + (i as u64 % 5) * 15 }, 2)
}

/// Fast and slow ports trade places after 6 s, like the jumps in the middle of a match.
fn jumping(i: usize, t: Duration) -> (u64, u64) {
    (if (i % 4 == 1) == (t < Duration::from_secs(6)) { 20 } else { 75 }, 0)
}

/// Every port that starts fast goes silent after 6 s.
fn dying(i: usize, t: Duration) -> (u64, u64) {
    if i % 4 == 1 && t >= Duration::from_secs(6) { (20, 100) } else if i % 4 == 1 { (20, 0) } else { (30, 0) }
}

#[test]
fn finds_the_fast_paths_and_hides_loss() {
    let one = thread::spawn(|| play(mixed, 1, 1, 14));
    let many = play(mixed, 16, 2, 14);
    let (one, many) = (summary(&one.join().unwrap(), 2.0, 14.0), summary(&many, 2.0, 14.0));
    println!("one path:  median {:.0} p95 {:.0} lost {:.2}%", one.0, one.1, one.2);
    println!("16 paths:  median {:.0} p95 {:.0} lost {:.2}%", many.0, many.1, many.2);
    assert!(one.0 > 145.0);
    assert!(many.1 < 60.0);
    assert!(many.2 < 0.7 && many.2 < one.2);
}

#[test]
fn recovers_when_paths_jump() {
    let run = play(jumping, 16, 2, 12);
    let (before, after) = (summary(&run, 2.0, 5.5), summary(&run, 8.0, 12.0));
    println!("before {before:?}, after {after:?}");
    assert!(before.1 < 60.0 && after.1 < 60.0);
}

#[test]
fn survives_dead_paths() {
    let run = play(dying, 16, 2, 12);
    let gap = run.iter().filter(|(t, r)| *t > 5.0 && r.is_none()).count() as f64 / 50.0;
    println!("silent for {gap:.2} s, then {:?}", summary(&run, 9.0, 12.0));
    assert!(gap < 2.3);
    assert_eq!(summary(&run, 9.0, 12.0).2, 0.0);
}

#[test]
fn reports_no_ping_once_the_server_is_gone() {
    let stop = Arc::new(AtomicBool::new(false));
    let public = any();
    let server = public.local_addr().unwrap();
    let running = start_server(public, stop.clone());
    let client = Client::start(Config { server, key: KEY, paths: 4, copies: 2, doors: vec![] }).unwrap();
    thread::sleep(Duration::from_secs(1));
    assert!(client.all().iter().all(|s| s.rtt.is_some()));
    stop.store(true, Ordering::Relaxed);
    running.join().unwrap();
    thread::sleep(Duration::from_millis(2800));
    assert!(client.all().iter().all(|s| s.rtt.is_none()));
}
