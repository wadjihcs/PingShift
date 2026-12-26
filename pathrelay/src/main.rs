//! Command line for both ends.

use pathrelay::client::{Client, Config};
use pathrelay::proto::parse_token;
use pathrelay::server;
use std::net::{SocketAddr, UdpSocket};
use std::process::ExitCode;
use std::sync::atomic::AtomicBool;
use std::sync::Arc;
use std::time::Duration;

const USAGE: &str = "usage:
  pathrelay client <server ip:port> <key file> [paths, default 16] [copies, default 2]
  pathrelay server <listen ip:port> <wireguard ip:port> <key file>

The client listens on 127.0.0.1:51821. Point WireGuard's Endpoint there.";

fn main() -> ExitCode {
    let args: Vec<String> = std::env::args().skip(1).collect();
    let args: Vec<&str> = args.iter().map(String::as_str).collect();
    let result = match args.as_slice() {
        ["client", server, key, rest @ ..] if rest.len() <= 2 => client(server, key, rest),
        ["server", listen, wireguard, key] => serve(listen, wireguard, key),
        _ => Err(USAGE.to_string()),
    };
    match result {
        Ok(()) => ExitCode::SUCCESS,
        Err(e) => {
            eprintln!("{e}");
            ExitCode::FAILURE
        }
    }
}

fn address(text: &str) -> Result<SocketAddr, String> {
    text.parse().map_err(|_| format!("{text} is not an ip:port address"))
}

fn token(path: &str) -> Result<[u8; 16], String> {
    let text = std::fs::read_to_string(path).map_err(|e| format!("cannot read {path}: {e}"))?;
    parse_token(&text)
}

fn number(rest: &[&str], i: usize, default: usize, max: usize) -> Result<usize, String> {
    let Some(text) = rest.get(i) else { return Ok(default) };
    text.parse().ok().filter(|n| (1..=max).contains(n)).ok_or(format!("{text} must be from 1 to {max}"))
}

fn client(server: &str, key: &str, rest: &[&str]) -> Result<(), String> {
    let config = Config {
        server: address(server)?,
        token: token(key)?,
        paths: number(rest, 0, 16, 32)?,
        copies: number(rest, 1, 2, 4)?,
    };
    let local = UdpSocket::bind("127.0.0.1:51821").map_err(|e| format!("cannot use 127.0.0.1:51821: {e}"))?;
    let client = Client::start(local, config).map_err(|e| e.to_string())?;
    println!("Running. Leave this window open while you play, and press Ctrl+C to stop.");
    loop {
        std::thread::sleep(Duration::from_secs(5));
        let show = |v: Option<f64>| v.map_or("no answer".into(), |r| format!("{r:.0} ms"));
        let active: Vec<String> = client
            .active()
            .iter()
            .map(|s| format!("port {} {} loss {:.0}%", s.port, show(s.rtt), 100.0 * s.loss))
            .collect();
        let mut all: Vec<f64> = client.all().iter().filter_map(|s| s.rtt).collect();
        all.sort_by(f64::total_cmp);
        let all: Vec<String> = all.iter().map(|r| format!("{r:.0}")).collect();
        println!("in use: {} | all paths, ms: {}", active.join(", "), all.join(" "));
    }
}

fn serve(listen: &str, wireguard: &str, key: &str) -> Result<(), String> {
    let public = UdpSocket::bind(address(listen)?).map_err(|e| format!("cannot listen on {listen}: {e}"))?;
    server::run(public, address(wireguard)?, token(key)?, Arc::new(AtomicBool::new(false))).map_err(|e| e.to_string())
}