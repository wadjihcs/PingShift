//! Keeps the connection, measures every path, updates the choice, and swaps lasting bad ports for new ones.

use super::path::Path;
use super::Shared;
use crate::lock;
use std::sync::atomic::Ordering;
use std::sync::Arc;
use std::thread;
use std::time::{Duration, Instant};

const PROBE_EVERY: Duration = Duration::from_millis(250);
const REPLACE_EVERY: Duration = Duration::from_secs(5);

/// Starts the thread that does all this until the client stops.
pub fn spawn(shared: Arc<Shared>) {
    thread::spawn(move || {
        let (mut seq, mut out, mut replaced) = (0, Vec::with_capacity(64), Instant::now());
        while !shared.stop.load(Ordering::Relaxed) {
            let started = Instant::now();
            {
                let mut s = lock(&shared.state);
                s.connect(&shared.config.key, started);
                let scores = s.scores(started);
                s.selector.update(&scores, started);
                s.probe(&mut seq, &mut out);
            }
            if started.duration_since(replaced) >= REPLACE_EVERY {
                replaced = started;
                replace_worst(&shared, started);
            }
            thread::sleep(PROBE_EVERY.saturating_sub(started.elapsed()));
        }
    });
}

/// Trades the worst unused port for a new one if it is far slower than the best, in the hope of a better path. A detour takes the
/// new port as the sign to connect anew.
fn replace_worst(shared: &Arc<Shared>, now: Instant) {
    let worst = {
        let s = lock(&shared.state);
        let tried: Vec<_> = s.paths.iter().map(|p| now.saturating_duration_since(p.born) >= shared.config.trial).collect();
        s.selector.hopeless(&s.scores(now), &tried).and_then(|i| Some((i, s.paths.get(i)?.to)))
    };
    let Some((i, to)) = worst else { return };
    let Ok(new) = Path::open(shared, to) else { return };
    let mut s = lock(&shared.state);
    s.selector.forget(i);
    if let Some(old) = s.paths.get_mut(i) {
        *old = new;
    }
}
