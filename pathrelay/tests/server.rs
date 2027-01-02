//! The whole server with real clients and sockets on this PC: what one player must never notice of another.

mod common;

use common::{addr, config, drain, one, serve, serve_on, socket, wait_for, HOME, TRIAL};
use pathrelay::client::door::Door;
use pathrelay::client::{Client, Config};
use pathrelay::domain::key::Key;
use pathrelay::domain::protocol::{hello, read_welcome, Flow, Message};
use pathrelay::domain::session::{Session, Side};
use pathrelay::lock;
use pathrelay::net::TICK;
use pathrelay::os::random::random;
use std::collections::HashSet;
use std::net::{Ipv4Addr, SocketAddr, SocketAddrV4, UdpSocket};
use std::sync::atomic::{AtomicU8, Ordering};
use std::thread;
use std::time::Duration;

const A: Key = [0xA; 32];
const B: Key = [0xB; 32];
const C: Key = [0xC; 32];

/// One player: a game, a real client, and the match server it talks to.
struct Player {
    name: u8,
    riot: UdpSocket,
    game: UdpSocket,
    door: SocketAddrV4,
    client: Option<Client>,
}

/// Each player listens on an own address, since Windows keeps a used port busy for a moment.
static NEXT: AtomicU8 = AtomicU8::new(10);

impl Player {
    fn new(name: u8, server: SocketAddr, key: Key, copies: usize) -> Self {
        let riot = socket();
        let door = SocketAddrV4::new(Ipv4Addr::new(127, 0, 77, NEXT.fetch_add(1, Ordering::Relaxed)), addr(&riot).port());
        let mut player = Self { name, riot, game: socket(), door, client: None };
        player.connect(server, key, copies);
        player
    }

    fn connect(&mut self, server: SocketAddr, key: Key, copies: usize) {
        let door = Door { at: *self.door.ip(), server: HOME, ports: one(self.door.port()) };
        self.client = Some(
            Client::start(Config { server, detours: vec![], key, paths: 8, copies, trial: TRIAL, doors: vec![door] }).unwrap(),
        );
    }

    /// Sends one numbered packet each way for each round, and returns how many different ones arrived up and down. Fails on
    /// anything that is not this player's own, and on anything that arrives twice.
    fn play(&self, rounds: u8) -> (usize, usize) {
        let (mut up, mut down) = (HashSet::new(), HashSet::new());
        for i in 0..rounds {
            self.game.send_to(&[self.name, b'u', i], self.door).unwrap();
            for (p, from) in drain(&self.riot) {
                assert_eq!(p[..2], [self.name, b'u'], "someone else's packet reached this player's match");
                self.riot.send_to(&[self.name, b'd', p[2]], from).unwrap();
                assert!(up.insert(p[2]), "a copy reached Riot");
            }
            for (p, from) in drain(&self.game) {
                assert_eq!(p[..2], [self.name, b'd'], "someone else's reply reached this player's PC");
                assert_eq!(from, self.door.into(), "the reply must seem to come from the match server");
                assert!(down.insert(p[2]), "a copy reached the game");
            }
        }
        (up.len(), down.len())
    }
}

fn two_players(copies: usize) {
    let server = serve(&[A, B]);
    let (a, mut b) = (Player::new(b'A', server.at, A, copies), Player::new(b'B', server.at, B, copies));
    thread::sleep(Duration::from_millis(900)); // until both are connected and have measured their paths
    let ((a_up, a_down), (b_up, b_down)) = thread::scope(|s| {
        let (a, b) = (s.spawn(|| a.play(50)), s.spawn(|| b.play(50))); // both at the same time
        (a.join().unwrap(), b.join().unwrap())
    });
    assert!(a_up > 45 && a_down > 45 && b_up > 45 && b_down > 45, "{a_up} {a_down} {b_up} {b_down}");

    // B's PC goes dark while its match server keeps talking. A must not notice, and must not get B's packets.
    b.game.send_to(b"Bu.", b.door).unwrap();
    let back = wait_for(&b.riot, 1)[0].1;
    b.client = None;
    let (up, down) = thread::scope(|s| {
        let noise = s.spawn(|| {
            for _ in 0..100 {
                b.riot.send_to(b"Bd!", back).unwrap();
                thread::sleep(Duration::from_millis(10));
            }
        });
        let got = a.play(50);
        noise.join().unwrap();
        got
    });
    assert!(up > 45 && down > 45, "{up} {down}");
}

#[test]
fn two_players_never_get_each_others_packets() {
    two_players(1);
}

#[test]
fn two_players_never_get_each_others_packets_with_copies() {
    two_players(2);
}

/// A PC without the rest of the client, to look at single packets.
struct Wire {
    socket: UdpSocket,
    session: Session,
    hello: Vec<u8>,
    sent: Vec<Vec<u8>>,
}

impl Wire {
    fn connect(server: SocketAddr, key: &Key) -> Self {
        let (socket, ours) = (socket(), random().unwrap());
        let hello = hello(key, &ours);
        socket.send_to(&hello, server).unwrap();
        let theirs = read_welcome(key, &ours, &wait_for(&socket, 1)[0].0).unwrap();
        let session = Session::new(key, &ours, &theirs, Side::Client);
        Self { socket, session, hello, sent: Vec::new() }
    }

    fn send(&mut self, server: SocketAddr, message: &Message) {
        let mut out = Vec::new();
        self.session.seal(message, &mut out);
        self.socket.send_to(&out, server).unwrap();
        self.sent.push(out);
    }

    /// Waits for `n` packets. Returns the contents of the game packets among all that arrived, and the number of answers to probes.
    fn got(&mut self, n: usize) -> (Vec<Vec<u8>>, usize) {
        let (mut game, mut acks) = (Vec::new(), 0);
        for (mut p, _) in wait_for(&self.socket, n) {
            match self.session.open(&mut p) {
                Some(Message::Game(_, body)) => game.push(body.to_vec()),
                Some(Message::Ack { .. }) => acks += 1,
                other => panic!("{other:?}"),
            }
        }
        (game, acks)
    }
}

const PROBE: Message = Message::Probe { seq: 1, active: true };

/// A real client throws away what it can't decrypt, so only looking at the wire shows replies sent to everybody.
#[test]
fn replies_are_not_even_sent_to_another_player() {
    let server = serve(&[A, B]);
    let mut pcs = [A, B].map(|key| (Wire::connect(server.at, &key), socket()));
    for (pc, riot) in &mut pcs {
        pc.send(server.at, &PROBE);
        pc.send(server.at, &Message::Game(Flow { port: 1, server: addr(riot) }, b"hello"));
    }
    let back = [wait_for(&pcs[0].1, 1)[0].1, wait_for(&pcs[1].1, 1)[0].1];
    assert!(pcs.iter_mut().all(|(pc, _)| pc.got(1) == (vec![], 1)));
    for (own, other) in [(0, 1), (1, 0)] {
        pcs[own].1.send_to(b"reply", back[own]).unwrap();
        assert_eq!(pcs[own].0.got(1), (vec![b"reply".to_vec()], 0));
        assert!(drain(&pcs[other].0.socket).is_empty());
    }
}

#[test]
fn recorded_packets_are_worth_nothing() {
    let server = serve(&[A]);
    let (riot, thief) = (socket(), UdpSocket::bind("127.0.0.2:0").unwrap());
    thief.set_read_timeout(Some(Duration::from_millis(100))).unwrap();
    let mut old = Wire::connect(server.at, &A);
    let flow = Flow { port: 1, server: addr(&riot) };
    old.send(server.at, &PROBE);
    old.send(server.at, &Message::Game(flow, b"one"));
    let back = wait_for(&riot, 1)[0].1;
    let replay = |wire: &Wire| {
        for packet in std::iter::once(&wire.hello).chain(&wire.sent) {
            thief.send_to(packet, server.at).unwrap();
        }
        assert!(drain(&thief).is_empty(), "the thief got an answer");
        assert!(drain(&riot).is_empty(), "the thief reached Riot");
    };
    replay(&old); // while the connection runs
    let mut new = Wire::connect(server.at, &A);
    new.send(server.at, &PROBE);
    assert_eq!(new.got(1), (vec![], 1));
    replay(&old); // after the PC moved to another one
    riot.send_to(b"reply", back).unwrap();
    assert_eq!(new.got(1), (vec![b"reply".to_vec()], 0)); // and the match went on over the new connection
    assert!(drain(&thief).is_empty());
}

/// A hello can be recorded and sent again before the PC uses its answer. That must not end the running connection.
#[test]
fn a_hello_alone_changes_nothing() {
    let server = serve(&[A]);
    let mut pc = Wire::connect(server.at, &A);
    pc.send(server.at, &PROBE);
    for _ in 0..48 {
        Wire::connect(server.at, &A);
    }
    pc.send(server.at, &PROBE);
    assert_eq!(pc.got(2).1, 2);
    let stranger = socket();
    stranger.send_to(&hello(&B, &random().unwrap()), server.at).unwrap();
    Wire::connect(server.at, &A); // its answer shows that the server has read the stranger's hello before
    assert!(drain(&stranger).is_empty(), "a key that isn't on the list");
}

#[test]
fn only_riot_can_be_reached() {
    let server = serve(&[A]);
    let mut pc = Wire::connect(server.at, &A);
    let (riot, other) = (socket(), UdpSocket::bind("127.0.0.3:0").unwrap());
    other.set_read_timeout(Some(Duration::from_millis(100))).unwrap();
    for to in [&other, &riot] {
        pc.send(server.at, &Message::Game(Flow { port: 1, server: addr(to) }, b"hello"));
    }
    assert_eq!(wait_for(&riot, 1).len(), 1);
    assert!(drain(&other).is_empty());
}

#[test]
fn a_new_list_does_not_disturb_who_stays() {
    let server = serve(&[A, B]);
    let (a, b, c) = (Player::new(b'A', server.at, A, 2), Player::new(b'B', server.at, B, 2), Player::new(b'C', server.at, C, 2));
    thread::sleep(Duration::from_millis(900));
    assert!(b.play(10).0 > 5);
    assert_eq!(c.play(5), (0, 0)); // not on the list yet
    let (up, down) = thread::scope(|s| {
        let game = s.spawn(|| a.play(60));
        thread::sleep(Duration::from_millis(500));
        *lock(&server.next) = Some(config(&[A, C]));
        game.join().unwrap()
    });
    assert!(up > 55 && down > 55, "{up} {down}");
    drain(&b.riot);
    assert_eq!(b.play(10).0, 0);
    assert!(c.play(10).0 > 5);
}

#[test]
fn the_client_comes_back_after_either_end_restarts() {
    let server = serve(&[A]);
    let at = server.at;
    let mut a = Player::new(b'A', at, A, 2);
    thread::sleep(Duration::from_millis(900));
    assert!(a.play(10).1 > 5);
    a.client = None;
    thread::sleep(Duration::from_millis(400));
    a.connect(at, A, 2);
    thread::sleep(Duration::from_millis(900));
    assert!(a.play(10).1 > 5);
    drop(server);
    thread::sleep(TICK * 2); // until its last threads let go of the port
    let _again = serve_on(UdpSocket::bind(at).unwrap(), &[A]);
    thread::sleep(Duration::from_millis(2500));
    drain(&a.riot);
    assert!(a.play(10).1 > 5);
    assert!(a.client.as_ref().unwrap().silent() < Duration::from_millis(600));
    assert!(a.client.as_ref().unwrap().received() > 0 && a.client.as_ref().unwrap().open() == 1);
}
