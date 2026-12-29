//! Command line for both ends.

use pathrelay::client::{Client, Config, Status};
use pathrelay::proto::parse_token;
use pathrelay::server;
use std::io::Write;
use std::net::{SocketAddr, UdpSocket};
use std::process::ExitCode;
use std::sync::atomic::{AtomicBool, Ordering};
use std::sync::Arc;
use std::time::Duration;

const USAGE: &str = "usage:
  pathrelay client <server ip:port> <key file> [paths, default 16] [copies, default 2]
  pathrelay client --lines <server ip:port> <key file>    (one status line a second, for the desktop app)
  pathrelay server <config file>    (a hangup signal makes it read the client list again)

The client listens on 127.0.0.1:51821. Point WireGuard's Endpoint there.";

fn main() -> ExitCode {
    let args: Vec<String> = std::env::args().skip(1).collect();
    let args: Vec<&str> = args.iter().map(String::as_str).collect();
    let result = match args.as_slice() {
        ["client", "--lines", server, key] => client(server, key, &[], true),
        ["client", server, key, rest @ ..] if rest.len() <= 2 => client(server, key, rest, false),
        ["server", config] => serve(config),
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

fn client(server: &str, key: &str, rest: &[&str], lines: bool) -> Result<(), String> {
    let config = Config {
        server: address(server)?,
        token: token(key)?,
        paths: number(rest, 0, 16, 32)?,
        copies: number(rest, 1, 2, 4)?,
    };
    let local = UdpSocket::bind("127.0.0.1:51821").map_err(|e| format!("cannot use 127.0.0.1:51821: {e}"))?;
    let client = Client::start(local, config).map_err(|e| e.to_string())?;
    if lines {
        report_lines(&client);
    }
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

/// Prints one line a second: `status in_use=<ms>:<loss %>,... all=<ms>:<loss %>,...`, with `-` for no answer yet.
fn report_lines(client: &Client) -> ! {
    let show = |list: Vec<Status>| -> String {
        let one = |s: &Status| format!("{}:{:.0}", s.rtt.map_or("-".into(), |r| format!("{r:.0}")), 100.0 * s.loss);
        list.iter().map(one).collect::<Vec<_>>().join(",")
    };
    loop {
        std::thread::sleep(Duration::from_secs(1));
        // Keep carrying the game even if the app that reads these lines is gone.
        let mut out = std::io::stdout();
        let _ = writeln!(out, "status in_use={} all={}", show(client.active()), show(client.all()));
        let _ = out.flush();
    }
}

fn serve(path: &str) -> Result<(), String> {
    let read = || {
        let text = std::fs::read_to_string(path).map_err(|e| format!("cannot read {path}: {e}"))?;
        server::parse_config(&text).map_err(|e| format!("{path}, {e}"))
    };
    hangup::watch();
    let config = read()?;
    let public = UdpSocket::bind(config.listen).map_err(|e| format!("cannot listen on {}: {e}", config.listen))?;
    let reload = || {
        if !hangup::RECEIVED.swap(false, Ordering::Relaxed) {
            return None;
        }
        // A mistake in the file must not end the games that are running, so the old list stays.
        match read() {
            Ok(new) => {
                eprintln!("the list has {} clients now", new.clients.len());
                Some(new.clients)
            }
            Err(e) => {
                eprintln!("the old client list stays: {e}");
                None
            }
        }
    };
    server::run(public, &config.clients, Arc::new(AtomicBool::new(false)), reload).map_err(|e| e.to_string())
}

/// The hangup signal, which systemd sends to ask for a reload. Rust's own library has no signals, but every Linux program
/// already contains the C library, so declaring its function here needs no extra package.
mod hangup {
    use std::sync::atomic::AtomicBool;

    /// Set when the signal came.
    pub static RECEIVED: AtomicBool = AtomicBool::new(false);

    #[cfg(unix)]
    pub fn watch() {
        extern "C" fn note(_: i32) {
            RECEIVED.store(true, std::sync::atomic::Ordering::Relaxed);
        }
        extern "C" {
            fn signal(number: i32, handler: extern "C" fn(i32)) -> usize;
        }
        const SIGHUP: i32 = 1;
        // Safe: storing an atomic is one of the few things a signal handler may do.
        unsafe { signal(SIGHUP, note) };
    }

    #[cfg(not(unix))]
    pub fn watch() {}
}
