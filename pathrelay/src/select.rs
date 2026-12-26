//! Path measurements and the choice of which paths carry the game.

use std::collections::VecDeque;
use std::time::{Duration, Instant};

/// A path with no answer for this long is dead.
pub const DEAD_AFTER: Duration = Duration::from_secs(2);
/// How long another path must stay better before it replaces a working one.
pub const SWITCH_AFTER: Duration = Duration::from_millis(750);
const LOSS_WINDOW: usize = 64;

/// Measurements for one path.
#[derive(Debug, Default)]
pub struct PathStats {
    waiting: VecDeque<(u32, Instant)>,
    answered: VecDeque<bool>,
    recent: VecDeque<f64>,
    srtt: Option<f64>,
    jitter: f64,
    last_ack: Option<Instant>,
}

impl PathStats {
    /// Notes that a probe was sent.
    pub fn on_probe(&mut self, seq: u32, now: Instant) {
        self.waiting.push_back((seq, now));
        while self.waiting.front().is_some_and(|(_, t)| now.duration_since(*t) > DEAD_AFTER) {
            self.waiting.pop_front();
            self.note(false);
        }
    }

    /// Notes the answer to a probe. Unknown or repeated answers are ignored.
    pub fn on_ack(&mut self, seq: u32, now: Instant) {
        let Some(i) = self.waiting.iter().position(|(s, _)| *s == seq) else { return };
        let Some((_, sent)) = self.waiting.remove(i) else { return };
        let rtt = now.duration_since(sent).as_secs_f64() * 1000.0;
        if let Some(previous) = self.recent.back() {
            self.jitter += ((rtt - previous).abs() - self.jitter) / 16.0;
        }
        self.srtt = Some(self.srtt.map_or(rtt, |s| s + (rtt - s) / 8.0));
        self.recent.push_back(rtt);
        if self.recent.len() > 3 {
            self.recent.pop_front();
        }
        self.last_ack = Some(now);
        self.note(true);
    }

    fn note(&mut self, ok: bool) {
        self.answered.push_back(ok);
        if self.answered.len() > LOSS_WINDOW {
            self.answered.pop_front();
        }
    }

    /// Share of recent probes that got no answer, from 0 to 1.
    pub fn loss(&self) -> f64 {
        if self.answered.is_empty() {
            return 0.0;
        }
        self.answered.iter().filter(|ok| !**ok).count() as f64 / self.answered.len() as f64
    }

    /// Current round trip in ms. It rises at once when the last three answers were all slower than the average.
    pub fn rtt(&self) -> Option<f64> {
        let floor = self.recent.iter().copied().fold(f64::INFINITY, f64::min);
        self.srtt.map(|s| if self.recent.len() == 3 { s.max(floor) } else { s })
    }

    /// Cost in ms, lower is better. `None` means the path is dead or not measured yet.
    pub fn score(&self, now: Instant) -> Option<f64> {
        let last = self.last_ack?;
        if now.duration_since(last) > DEAD_AFTER {
            return None;
        }
        // A probe still unanswered after longer than the usual round trip means the path just got slower.
        let overdue = self
            .waiting
            .iter()
            .filter(|(_, t)| *t > last)
            .map(|(_, t)| now.duration_since(*t).as_secs_f64() * 1000.0)
            .fold(0.0, f64::max);
        Some(self.rtt()?.max(overdue) + 4.0 * self.jitter + 200.0 * self.loss())
    }
}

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

    fn feed(p: &mut PathStats, t: &mut Instant, seq: &mut u32, rtt: u64, n: usize) {
        for _ in 0..n {
            p.on_probe(*seq, *t);
            p.on_ack(*seq, *t + Duration::from_millis(rtt));
            *seq += 1;
            *t += Duration::from_millis(250);
        }
    }

    #[test]
    fn jump_is_seen_within_three_probes() {
        let (mut p, mut t, mut seq) = (PathStats::default(), Instant::now(), 0);
        feed(&mut p, &mut t, &mut seq, 40, 20);
        assert!((p.rtt().unwrap() - 40.0).abs() < 1.0);
        feed(&mut p, &mut t, &mut seq, 150, 3);
        assert!(p.rtt().unwrap() >= 149.0);
    }

    #[test]
    fn one_spike_barely_counts() {
        let (mut p, mut t, mut seq) = (PathStats::default(), Instant::now(), 0);
        feed(&mut p, &mut t, &mut seq, 40, 20);
        feed(&mut p, &mut t, &mut seq, 150, 1);
        assert!(p.rtt().unwrap() < 60.0);
    }

    #[test]
    fn silent_path_dies_and_counts_as_loss() {
        let (mut p, mut t, mut seq) = (PathStats::default(), Instant::now(), 0);
        feed(&mut p, &mut t, &mut seq, 40, 4);
        for _ in 0..12 {
            p.on_probe(seq, t);
            seq += 1;
            t += Duration::from_millis(250);
        }
        assert_eq!(p.score(t), None);
        assert!(p.loss() > 0.0);
    }

    #[test]
    fn repeated_ack_is_ignored() {
        let (mut p, t) = (PathStats::default(), Instant::now());
        p.on_probe(1, t);
        p.on_ack(1, t + Duration::from_millis(40));
        p.on_ack(1, t + Duration::from_millis(900));
        assert_eq!(p.rtt().unwrap().round(), 40.0);
    }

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