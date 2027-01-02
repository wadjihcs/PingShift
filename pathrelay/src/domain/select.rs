//! The choice of the paths that carry the game.

use std::time::{Duration, Instant};

/// How long another path must stay better before it replaces a working one.
pub const SWITCH_AFTER: Duration = Duration::from_millis(750);
/// So many times the best score, and a spare path is not worth keeping.
const FAR_SLOWER: f64 = 1.5;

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

    /// The path worth trading for a new one: the slowest of those that are far slower than the best. It is never one in use, nor one
    /// that hasn't been `tried` for long enough. None if nothing at all is alive, because then the line is at fault and not the port.
    pub fn hopeless(&self, scores: &[Option<f64>], tried: &[bool]) -> Option<usize> {
        let best = scores.iter().flatten().copied().min_by(f64::total_cmp)?;
        let spare = scores.iter().zip(tried).enumerate().filter(|(i, (_, tried))| **tried && !self.active.contains(i));
        spare
            .map(|(i, (score, _))| (i, score.unwrap_or(f64::INFINITY)))
            .filter(|(_, score)| *score > best * FAR_SLOWER)
            .max_by(|a, b| a.1.total_cmp(&b.1))
            .map(|(i, _)| i)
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

    #[test]
    fn trades_the_slowest_spare_that_had_its_chance() {
        let mut s = Selector::new(2);
        let scores = [Some(40.0), Some(41.0), Some(59.0), Some(90.0), Some(80.0)];
        s.update(&scores, Instant::now());
        assert_eq!(s.hopeless(&scores, &[true; 5]), Some(3));
        assert_eq!(s.hopeless(&scores, &[true, true, true, false, true]), Some(4), "the slowest is too new");
        assert_eq!(s.hopeless(&scores, &[true, true, true, false, false]), None, "59 is less than one and a half times 40");
        assert_eq!(
            s.hopeless(&[Some(40.0), Some(41.0), Some(90.0), None, Some(80.0)], &[true; 5]),
            Some(3),
            "a dead one is the slowest"
        );
    }

    #[test]
    fn never_trades_a_path_in_use_or_all_of_them() {
        let (mut s, t) = (Selector::new(2), Instant::now());
        s.update(&[Some(40.0), Some(41.0), Some(50.0)], t);
        assert_eq!(s.active(), &[0, 1]);
        assert_eq!(s.hopeless(&[Some(200.0), Some(41.0), Some(50.0)], &[true; 3]), None, "the game still goes over it");
        assert_eq!(s.hopeless(&[None, None, None], &[true; 3]), None, "nothing is alive");
    }
}
