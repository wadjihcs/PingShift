//! Server end: decrypts what the PCs send, passes it to Riot from an ordinary socket, and sends the answers back.
//!
//! Every PC has its own key, connection, paths and sockets, so nothing of one PC can reach another. The server only ever
//! talks to Riot's networks: whoever stole a key could play through it, and nothing else.

pub mod config;
mod flows;
mod link;
mod pc;

use crate::domain::key::Key;
use crate::domain::protocol::{id_of, read_hello, Message, HELLO};
use crate::net::{self, PACKET, TICK};
use crate::os::random::random;
use config::Config;
use pc::Pc;
use std::io;
use std::net::UdpSocket;
use std::sync::atomic::{AtomicBool, Ordering};
use std::sync::Arc;
use std::time::Instant;

/// Runs the server until `stop` is set. `public` faces the internet. `reload` is asked all the time, and answers with a new
/// config when there is one. PCs that are on both lists keep playing through the change.
pub fn run(public: UdpSocket, config: Config, stop: Arc<AtomicBool>, reload: impl Fn() -> Option<Config>) -> io::Result<()> {
    public.set_read_timeout(Some(TICK))?;
    let public = Arc::new(public);
    let secret: Key = random()?;
    let mut allow = config.allow;
    // Only this thread touches the list, so looking a PC up needs no lock.
    let mut pcs: Vec<Pc> = config.keys.into_iter().map(Pc::new).collect();
    let (mut buf, mut out, mut swept) = ([0; PACKET], Vec::with_capacity(64), Instant::now());
    while !stop.load(Ordering::Relaxed) {
        if let Some(new) = reload() {
            allow = new.allow;
            pcs.retain(|pc| new.keys.contains(pc.key()));
            for key in new.keys {
                if !pcs.iter().any(|pc| *pc.key() == key) {
                    pcs.push(Pc::new(key));
                }
            }
        }
        let received = net::receive(&public, &mut buf);
        let now = Instant::now();
        if now.duration_since(swept) >= flows::TTL / 10 {
            swept = now;
            pcs.iter_mut().for_each(|pc| pc.flows.sweep(now));
        }
        let Some((n, from)) = received else { continue };
        let packet = &mut buf[..n];
        if packet.first() == Some(&HELLO) {
            let answer = pcs.iter_mut().find_map(|pc| read_hello(pc.key(), packet).map(|theirs| pc.answer(&secret, theirs)));
            if let Some(Some(answer)) = answer {
                let _ = public.send_to(&answer, from);
            }
            continue;
        }
        let Some(id) = id_of(packet) else { continue };
        let Some(pc) = pcs.iter_mut().find(|pc| pc.knows(id)) else { continue };
        match pc.open(id, packet) {
            Some(Message::Game(flow, body)) => {
                if flow.server.port() != 0 && allow.iter().any(|n| n.contains(*flow.server.ip())) {
                    pc.flows.forward(&public, &pc.link, flow, body, now);
                }
            }
            Some(Message::Probe { seq, active }) => {
                pc.link.acknowledge(seq, active, from, now, &mut out);
                let _ = public.send_to(&out, from);
            }
            _ => {}
        }
    }
    Ok(())
}
