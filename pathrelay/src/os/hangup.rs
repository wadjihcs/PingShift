//! The hangup signal, which systemd sends to ask for a reload.

use std::sync::atomic::{AtomicBool, Ordering};

static RECEIVED: AtomicBool = AtomicBool::new(false);

/// Starts to listen for the signal. Without this it would end the program.
#[cfg(unix)]
pub fn watch() {
    extern "C" fn note(_: i32) {
        RECEIVED.store(true, Ordering::Relaxed);
    }
    extern "C" {
        fn signal(number: i32, handler: extern "C" fn(i32)) -> usize;
    }
    const SIGHUP: i32 = 1;
    // Safe: storing an atomic is one of the few things a signal handler may do.
    unsafe { signal(SIGHUP, note) };
}

/// Windows has no such signal.
#[cfg(not(unix))]
pub fn watch() {}

/// Whether the signal came since the last look.
pub fn received() -> bool {
    RECEIVED.swap(false, Ordering::Relaxed)
}
