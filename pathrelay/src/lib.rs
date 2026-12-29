//! Carries a game's packets over several UDP paths at once and keeps using the fastest ones.
//!
//! The network gives every source port its own international path, and some of those are congested.
//! The PC takes the game's packets, encrypts them, measures many paths to one server, and sends each packet over the best few
//! (`client`). The server drops the extra copies and talks to Riot (`server`).
//!
//! `domain` holds the rules both ends follow: encryption, packets, sessions, and the choice of paths. It opens no socket and
//! asks no clock, so everything in it can be tested alone. `client` and `server` use it, and never each other. `net` is what
//! both do with sockets, and `os` holds the few system calls Rust's library doesn't have, which is all the unsafe code.

pub mod client;
pub mod domain;
pub mod net;
pub mod os;
pub mod server;

use std::sync::{Mutex, MutexGuard};

/// Locks a mutex, and carries on if another thread panicked while holding it.
pub fn lock<T>(m: &Mutex<T>) -> MutexGuard<'_, T> {
    m.lock().unwrap_or_else(|e| e.into_inner())
}
