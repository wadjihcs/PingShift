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
const REPLACE_MIN_AGE: Duration = Duration::from_secs(30);

/// Starts the thread that does all this until the client stops.
pub fn spawn(shared: Arc<Shared>) {
    thread::spawn(move || {
        let (mut seq, mut out, mut replaced) = (0, Vec::with_capacity(64), Instant::now());
        while !shared.stop.load(Ordering::Relaxed) {
            let started = Instant::now();
            {
                let mut s = lock(&shared.state);
                s.connect(&shared.config.key, started);
                let scores: Vec<_> = s.paths.iter().map(|p| p.stats.score(started)).collect();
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
        let score = |p: &Path| p.stats.score(now).unwrap_or(f64::INFINITY);
        let best = s.paths.iter().map(score).fold(f64::INFINITY, f64::min);
        s.paths
            .iter()
            .enumerate()
            .filter(|(i, p)| {
                !s.selector.active().contains(i)
                    && now.duration_since(p.born) >= REPLACE_MIN_AGE
                    && best.is_finite()
                    && score(p) > best * 1.5
            })
            .max_by(|a, b| score(a.1).total_cmp(&score(b.1)))
            .map(|(i, p)| (i, p.to))
    };
    let Some((i, to)) = worst else { return };
    let Ok(new) = Path::open(shared, to) else { return };
    let mut s = lock(&shared.state);
    s.selector.forget(i);
    if let Some(old) = s.paths.get_mut(i) {
        *old = new;
    }
}
