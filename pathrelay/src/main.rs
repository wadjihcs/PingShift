//! Command line for both ends.

use pathrelay::client::door::{Door, LEAGUE_PORTS};
use pathrelay::client::{report, Client, Config};
use pathrelay::domain::key;
use pathrelay::os::hangup;
use pathrelay::server;
use std::io::Write;
use std::net::{Ipv4Addr, SocketAddr, UdpSocket};
use std::process::ExitCode;
use std::sync::atomic::AtomicBool;
use std::sync::Arc;
use std::time::Duration;

const USAGE: &str = "usage:
  pathrelay client [--lines] <server ip:port>[,<detour ip:port>...] <key file> <match server> [more match servers]
  pathrelay server <config file>    (a hangup signal makes it read the client list again)

The client listens on the match servers' own addresses, as soon as this PC has them. Skippr's Windows service adds them.
With --lines it prints one status line a second, for the app. For tests without that service, 127.9.9.9=162.249.72.5 listens
on the first address for the second. The client ends when the server is silent for 10 seconds. A detour is a program on this PC
that passes every packet on to the same server and back; each one is measured and used like any other path.";

const PATHS: usize = 16;
const COPIES: usize = 2;
const TRIAL: Duration = Duration::from_secs(30);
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

fn read(path: &str) -> Result<String, String> {
    std::fs::read_to_string(path).map_err(|e| format!("cannot read {path}: {e}"))
}

fn address(text: &str) -> Result<SocketAddr, String> {
    text.parse().map_err(|_| format!("{text} is not an ip:port address"))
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
    let mut ways = server.split(',').map(address);
    let server = ways.next().unwrap_or_else(|| address(server))?;
    let detours = ways.collect::<Result<_, _>>()?;
    let config =
        Config { server, detours, key: key::parse(&read(key)?)?, paths: PATHS, copies: COPIES, trial: TRIAL, doors: list };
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
            // Keeps carrying the game even if the app that reads these lines is gone.
            let mut out = std::io::stdout();
            let _ = writeln!(out, "{}", report::line(&client));
            let _ = out.flush();
        } else if second % 5 == 0 {
            println!("{}", report::table(&client));
        }
    }
    Ok(())
}

fn serve(path: &str) -> Result<(), String> {
    let load = || server::config::parse(&read(path)?).map_err(|e| format!("{path}, {e}"));
    hangup::watch();
    let config = load()?;
    let public = UdpSocket::bind(config.listen).map_err(|e| format!("cannot listen on {}: {e}", config.listen))?;
    let reload = || {
        if !hangup::received() {
            return None;
        }
        // A mistake in the file must not end the games that are running, so the old list stays.
        match load() {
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
