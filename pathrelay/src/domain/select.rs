//! The choice of the paths that carry the game.

use std::time::{Duration, Instant};

/// How long another path must stay better before it replaces a working one.
pub const SWITCH_AFTER: Duration = Duration::from_millis(750);

/// Keeps the list of paths in use.
#[derive(Debug)]
pub struct Selector {
    copies: usize,
    active: Vec<usize>,
    better_since: Option<Instant>,
}

impl Selector {
    /// Creates a selector that sends over `copies` paths at once.
    pub fn new(copies: usize) -> Self {
        Self { copies: copies.max(1), active: Vec::new(), better_since: None }
    }

    /// Paths in use, best first at the time they were chosen.
    pub fn active(&self) -> &[usize] {
        &self.active
    }

    /// Updates the choice from the current scores. Returns true if it changed.
    pub fn update(&mut self, scores: &[Option<f64>], now: Instant) -> bool {
        let score = |i: usize| scores.get(i).copied().flatten();
        let mut ranked: Vec<(usize, f64)> = (0..scores.len()).filter_map(|i| Some((i, score(i)?))).collect();
        ranked.sort_by(|a, b| a.1.total_cmp(&b.1));
        let before = self.active.clone();

        // Dead paths go at once, unless nothing at all is alive.
        if !ranked.is_empty() {
            self.active.retain(|i| score(*i).is_some());
        }
        for (i, _) in &ranked {
            if self.active.len() >= self.copies {
                break;
            }
            if !self.active.contains(i) {
                self.active.push(*i);
            }
        }

        // Replace the worst path in use once a spare has been clearly better for a while.
        let worst = self.active.iter().filter_map(|i| Some((*i, score(*i)?))).max_by(|a, b| a.1.total_cmp(&b.1));
        let spare = ranked.iter().find(|(i, _)| !self.active.contains(i));
        match (worst, spare) {
            (Some((w, ws)), Some((s, ss))) if *ss < ws * 0.9 && *ss + 5.0 < ws => {
                let since = *self.better_since.get_or_insert(now);
                if now.duration_since(since) >= SWITCH_AFTER {
                    for a in self.active.iter_mut().filter(|a| **a == w) {
                        *a = *s;
                    }
                    // Leave the timer running, so a second bad path is replaced on the next update.
                }
            }
            _ => self.better_since = None,
        }
        self.active != before
    }

    /// Forgets a path whose port was replaced.
    pub fn forget(&mut self, index: usize) {
        self.active.retain(|i| *i != index);
    }
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn picks_best_and_waits_before_switching() {
        let (mut s, t) = (Selector::new(2), Instant::now());
        assert!(s.update(&[Some(300.0), Some(40.0), Some(150.0), Some(45.0)], t));
        assert_eq!(s.active(), &[1, 3]);
        let worse = [Some(42.0), Some(150.0), Some(150.0), Some(45.0)];
        assert!(!s.update(&worse, t));
        assert!(s.update(&worse, t + SWITCH_AFTER));
        assert_eq!(s.active(), &[0, 3]);
    }

    #[test]
    fn small_differences_do_not_switch_and_dead_paths_go_at_once() {
        let (mut s, t) = (Selector::new(1), Instant::now());
        s.update(&[Some(40.0), Some(60.0)], t);
        s.update(&[Some(44.0), Some(41.0)], t);
        assert!(!s.update(&[Some(44.0), Some(41.0)], t + Duration::from_secs(9)));
        assert!(s.update(&[None, Some(60.0)], t));
        assert_eq!(s.active(), &[1]);
        assert!(!s.update(&[None, None], t));
    }
}
