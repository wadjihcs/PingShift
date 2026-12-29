//! Carries WireGuard packets over several UDP paths at once and keeps using the fastest ones.
//!
//! The network gives every source port its own international path, and some of those are congested.
//! The client opens many ports to one server, measures all of them, and sends each packet over the best few.
//! WireGuard encrypts everything and throws away the extra copies, so no encryption happens here.

pub mod client;
pub mod crypto;
pub mod proto;
pub mod select;
pub mod server;

use std::sync::{Mutex, MutexGuard};

/// Locks a mutex, and carries on if another thread panicked while holding it.
pub fn lock<T>(m: &Mutex<T>) -> MutexGuard<'_, T> {
    m.lock().unwrap_or_else(|e| e.into_inner())
}