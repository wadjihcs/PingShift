//! How fast and how reliable one path is.

use std::collections::VecDeque;
use std::time::{Duration, Instant};

/// A path with no answer for this long is dead.
pub const DEAD_AFTER: Duration = Duration::from_secs(2);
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

    /// Current round trip in ms. It follows at once when the last three answers were all slower or all faster than the average.
    pub fn rtt(&self) -> Option<f64> {
        let floor = self.recent.iter().copied().fold(f64::INFINITY, f64::min);
        let ceiling = self.recent.iter().copied().fold(0.0, f64::max);
        self.srtt.map(|s| if self.recent.len() == 3 { s.max(floor).min(ceiling) } else { s })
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
    fn a_recovery_is_seen_as_fast() {
        let (mut p, mut t, mut seq) = (PathStats::default(), Instant::now(), 0);
        feed(&mut p, &mut t, &mut seq, 280, 20);
        feed(&mut p, &mut t, &mut seq, 31, 2);
        assert!(p.rtt().unwrap() > 200.0, "two good answers may be luck");
        feed(&mut p, &mut t, &mut seq, 31, 1);
        assert!(p.rtt().unwrap() < 32.0);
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
}
