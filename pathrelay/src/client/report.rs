//! How a running client describes itself: one line for the app, and one for people.

use super::{Client, Status};

/// `status in_use=<ms>:<loss %>,... all=<ms>:<loss %>,... open=<ports> received=<bytes>`, with `-` for no answer yet, and a `d` at
/// the end of every path that is a detour.
/// The app reads this, so both have to change together.
pub fn line(client: &Client) -> String {
    let (used, all) = (short(&client.active()), short(&client.all()));
    format!("status in_use={used} all={all} open={} received={}", client.open(), client.received())
}

fn short(list: &[Status]) -> String {
    let one = |s: &Status| {
        let end = if s.detour { "d" } else { "" };
        format!("{}:{:.0}{end}", s.rtt.map_or("-".into(), |r| format!("{r:.0}")), 100.0 * s.loss)
    };
    list.iter().map(one).collect::<Vec<_>>().join(",")
}

/// The same in words, for a window.
pub fn table(client: &Client) -> String {
    let show = |v: Option<f64>| v.map_or("no answer".into(), |r| format!("{r:.0} ms"));
    let active: Vec<String> =
        client.active().iter().map(|s| format!("port {} {} loss {:.0}%", s.port, show(s.rtt), 100.0 * s.loss)).collect();
    let mut all: Vec<f64> = client.all().iter().filter_map(|s| s.rtt).collect();
    all.sort_by(f64::total_cmp);
    let all: Vec<String> = all.iter().map(|r| format!("{r:.0}")).collect();
    format!(
        "in use: {} | all paths, ms: {} | {} ports open for the game, {} bytes from Riot",
        active.join(", "),
        all.join(" "),
        client.open(),
        client.received()
    )
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn short_list() {
        let path = |rtt, loss, detour| Status { port: 1, rtt, loss, detour };
        assert_eq!(short(&[path(Some(41.4), 0.0, false), path(None, 1.0, true)]), "41:0,-:100d");
        assert_eq!(short(&[]), "");
    }
}
