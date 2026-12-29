//! Command line for both ends.

use pathrelay::client::{Client, Config, Status};
use pathrelay::door::{Door, LEAGUE_PORTS};
use pathrelay::proto::parse_key;
use pathrelay::server;
use std::io::Write;
use std::net::{Ipv4Addr, SocketAddr, UdpSocket};
use std::process::ExitCode;
use std::sync::atomic::{AtomicBool, Ordering};
use std::sync::Arc;
use std::time::Duration;

const USAGE: &str = "usage:
  pathrelay client [--lines] <server ip:port> <key file> <match server> [more match servers]
  pathrelay server <config file>    (a hangup signal makes it read the client list again)

The client listens on the match servers' own addresses, as soon as this PC has them. PingShift's Windows service adds them.
With --lines it prints one status line a second, for the app. For tests without that service, 127.9.9.9=162.249.72.5 listens
on the first address for the second. The client ends when the server is silent for 10 seconds.";

const PATHS: usize = 16;
const COPIES: usize = 2;
/// With the client gone, the service takes the addresses back, and the game's normal route works again.
const GIVE_UP_AFTER: Duration = Duration::from_secs(10);

fn main() -> ExitCode {
    let args: Vec<String> = std::env::args().skip(1).collect();
    let args: Vec<&str> = args.iter().map(String::as_str).collect();
    let result = match args.as_slice() {
        ["client", "--lines", server, key, games @ ..] if !games.is_empty() => client(server, key, games, true),
        ["client", server, key, games @ ..] if !games.is_empty() && *server != "--lines" => client(server, key, games, false),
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

fn read_key(path: &str) -> Result<[u8; 32], String> {
    let text = std::fs::read_to_string(path).map_err(|e| format!("cannot read {path}: {e}"))?;
    parse_key(&text)
}

/// One door for each range of League's ports, for "address" or "address on this PC=address".
fn doors(text: &str) -> Result<impl Iterator<Item = Door>, String> {
    let (at, server) = text.split_once('=').unwrap_or((text, text));
    let ip = |t: &str| t.parse::<Ipv4Addr>().map_err(|_| format!("{t} is not an IPv4 address"));
    let (at, server) = (ip(at)?, ip(server)?);
    Ok(LEAGUE_PORTS.into_iter().map(move |ports| Door { at, server, ports }))
}

fn client(server: &str, key: &str, games: &[&str], lines: bool) -> Result<(), String> {
    let mut list = Vec::new();
    for game in games {
        list.extend(doors(game)?);
    }
    let config = Config { server: address(server)?, key: read_key(key)?, paths: PATHS, copies: COPIES, doors: list };
    let client = Client::start(config).map_err(|e| e.to_string())?;
    if !lines {
        println!("Running. Leave this window open while you play, and press Ctrl+C to stop.");
    }
    for second in 1.. {
        std::thread::sleep(Duration::from_secs(1));
        if client.silent() > GIVE_UP_AFTER {
            return Err("Your server didn't answer.".into());
        }
        if lines {
            print_line(&client);
        } else if second % 5 == 0 {
            print_table(&client);
        }
    }
    Ok(())
}

fn print_table(client: &Client) {
    let show = |v: Option<f64>| v.map_or("no answer".into(), |r| format!("{r:.0} ms"));
    let active: Vec<String> =
        client.active().iter().map(|s| format!("port {} {} loss {:.0}%", s.port, show(s.rtt), 100.0 * s.loss)).collect();
    let mut all: Vec<f64> = client.all().iter().filter_map(|s| s.rtt).collect();
    all.sort_by(f64::total_cmp);
    let all: Vec<String> = all.iter().map(|r| format!("{r:.0}")).collect();
    println!(
        "in use: {} | all paths, ms: {} | {} ports open for the game, {} bytes from Riot",
        active.join(", "),
        all.join(" "),
        client.open(),
        client.received()
    );
}

/// `status in_use=<ms>:<loss %>,... all=<ms>:<loss %>,... open=<ports> received=<bytes>`, with `-` for no answer yet.
fn print_line(client: &Client) {
    let show = |list: Vec<Status>| -> String {
        let one = |s: &Status| format!("{}:{:.0}", s.rtt.map_or("-".into(), |r| format!("{r:.0}")), 100.0 * s.loss);
        list.iter().map(one).collect::<Vec<_>>().join(",")
    };
    // Keeps carrying the game even if the app that reads these lines is gone.
    let mut out = std::io::stdout();
    let (used, all) = (show(client.active()), show(client.all()));
    let _ = writeln!(out, "status in_use={used} all={all} open={} received={}", client.open(), client.received());
    let _ = out.flush();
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
                eprintln!("the list has {} clients now", new.keys.len());
                Some(new)
            }
            Err(e) => {
                eprintln!("the old client list stays: {e}");
                None
            }
        }
    };
    server::run(public, config, Arc::new(AtomicBool::new(false)), reload).map_err(|e| e.to_string())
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
