//! Carries a game's packets over several UDP paths at once and keeps using the fastest ones.
//!
//! The network gives every source port its own international path, and some of those are congested.
//! The PC takes the game's packets (`door`), encrypts them (`crypto`, `proto`), measures many paths to one server, and sends
//! each packet over the best few (`client`, `select`). The server drops the extra copies and talks to Riot (`server`).

pub mod client;
pub mod crypto;
pub mod door;
pub mod proto;
pub mod select;
pub mod server;

use std::sync::{Mutex, MutexGuard};

/// Locks a mutex, and carries on if another thread panicked while holding it.
pub fn lock<T>(m: &Mutex<T>) -> MutexGuard<'_, T> {
    m.lock().unwrap_or_else(|e| e.into_inner())
}