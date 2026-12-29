// Draws the night city for the Skippr preview: a small path tracer over boxes, with lens blur. Writes raw f32 RGB.
// city <out> <width> <samples> <on 0..1> <threads>
use std::ops::*;
#[derive(Clone, Copy, Default)] struct V(f32, f32, f32);
impl Add for V { type Output = V; fn add(self, b: V) -> V { V(self.0 + b.0, self.1 + b.1, self.2 + b.2) } }
impl Sub for V { type Output = V; fn sub(self, b: V) -> V { V(self.0 - b.0, self.1 - b.1, self.2 - b.2) } }
impl Mul<f32> for V { type Output = V; fn mul(self, b: f32) -> V { V(self.0 * b, self.1 * b, self.2 * b) } }
impl Mul for V { type Output = V; fn mul(self, b: V) -> V { V(self.0 * b.0, self.1 * b.1, self.2 * b.2) } }
impl AddAssign for V { fn add_assign(&mut self, b: V) { *self = *self + b } }
fn dot(a: V, b: V) -> f32 { a.0 * b.0 + a.1 * b.1 + a.2 * b.2 }
fn cross(a: V, b: V) -> V { V(a.1 * b.2 - a.2 * b.1, a.2 * b.0 - a.0 * b.2, a.0 * b.1 - a.1 * b.0) }
fn norm(a: V) -> V { a * (1. / dot(a, a).sqrt()) }
fn mix(a: V, b: V, k: f32) -> V { a * (1. - k) + b * k }
fn ss(a: f32, b: f32, x: f32) -> f32 { let t = ((x - a) / (b - a)).clamp(0., 1.); t * t * (3. - 2. * t) }
fn fr(x: f32) -> f32 { x - x.floor() }
struct R(u32);
impl R { fn f(&mut self) -> f32 { self.0 = self.0.wrapping_mul(747796405).wrapping_add(2891336453); let s = self.0; let w = ((s >> ((s >> 28) + 4)) ^ s).wrapping_mul(277803737); (((w >> 22) ^ w) >> 8) as f32 / 16777216. } }
fn h2(x: f32, y: f32) -> f32 { let mut n = (x as i32).wrapping_mul(374761393).wrapping_add((y as i32).wrapping_mul(668265263)) as u32; n = (n ^ (n >> 13)).wrapping_mul(1274126177); ((n ^ (n >> 16)) >> 8) as f32 / 16777216. }
fn vn(x: f32, y: f32) -> f32 { let (i, j) = (x.floor(), y.floor()); let (f, g) = (x - i, y - j); let (f, g) = (f * f * (3. - 2. * f), g * g * (3. - 2. * g)); let a = h2(i, j) * (1. - f) + h2(i + 1., j) * f; let b = h2(i, j + 1.) * (1. - f) + h2(i + 1., j + 1.) * f; a * (1. - g) + b * g }
fn fbm(x: f32, y: f32) -> f32 { vn(x, y) * 0.55 + vn(x * 2.1 + 7., y * 2.1 + 7.) * 0.28 + vn(x * 4.3 + 3., y * 4.3 + 3.) * 0.17 }
type P2 = (f32, f32);
fn seg(p: P2, a: P2, b: P2) -> f32 { let q = (p.0 - a.0, p.1 - a.1); let d = (b.0 - a.0, b.1 - a.1); let t = ((q.0 * d.0 + q.1 * d.1) / (d.0 * d.0 + d.1 * d.1)).clamp(0., 1.); (q.0 - d.0 * t).hypot(q.1 - d.1 * t) }
/* The city's plan. Slabs: centre x z, half size x z, tallest building. */
const SL: [[f32; 5]; 12] = [[-6.5, 5.5, 2.5, 2.5, 2.8], [-0.4, 6.5, 2.5, 2.5, 5.6], [6.5, 5.0, 2.5, 3.0, 6.2], [-1.0, 0.5, 2.0, 1.5, 1.9], [5.0, -1.5, 2.0, 1.5, 1.7], [-7.0, -0.5, 2.0, 1.5, 1.5], [0.5, 13.0, 4.0, 2.0, 4.6], [9.5, 12.0, 3.0, 2.0, 5.2], [-9.0, 12.0, 3.0, 2.0, 3.0], [12.5, 1.0, 1.5, 3.0, 3.4], [12.0, -5.5, 2.0, 1.5, 1.8], [3.0, 19.0, 5.0, 2.0, 4.5]];
const RT: [P2; 6] = [(-4., -4.5), (-0.6, -4.5), (2., -1.9), (2., 1.4), (3.1, 2.5), (3.1, 8.6)];
const PL: [P2; 7] = [(-4., -4.5), (-4., -1.), (-4., 1.5), (-3.5, 2.6), (-3.5, 9.2), (3.1, 9.9), (3.1, 8.6)];
fn path(p: P2, l: &[P2]) -> f32 { l.windows(2).map(|w| seg(p, w[0], w[1])).fold(1e9, f32::min) }
fn line(p: P2, x: f32, z: f32, a: f32, b: f32) -> f32 { let n = a.hypot(b); (((p.0 - x) * a + (p.1 - z) * b) / n).abs() }
fn roads(p: P2) -> f32 {
    let mut d = line(p, 0., -3.1, -0.18, 1.).min(line(p, 9.6, 0., 1., 0.1)).min(line(p, -10., 0., 1., -0.22)).min(line(p, 0., 10., 0.05, 1.)).min(line(p, 0., -7.6, 0.42, 1.));
    d = d.min(((p.0 + 4.).hypot(p.1 + 13.) - 7.2).abs()).min(((p.0 - 9.).hypot(p.1 + 13.) - 6.).abs()); if p.0 < -3.5 { d = d.min(line(p, -4., 2.8, 0., 1.)) } d }
#[derive(Clone, Copy, Default)] struct Lot { c: [f32; 4], y0: f32, y1: f32, id: f32, off: f32 }
fn plan() -> Vec<Lot> { let mut r = R(77); let mut v = vec![Lot::default(); 100 * 100];
    for z in 0..100 { for x in 0..100 { let m = ((x as f32 - 49.5) * 0.5, (z as f32 - 49.5) * 0.5); let a: Vec<f32> = (0..8).map(|_| r.f()).collect();
        if let Some(s) = SL.iter().find(|s| (m.0 - s[0]).abs() < s[2] - 0.05 && (m.1 - s[1]).abs() < s[3] - 0.05) { if a[0] > 0.9 || path(m, &RT).min(path(m, &PL)) < 0.42 { continue }
            let core = (1. - ((m.0 - s[0]) / s[2]).hypot((m.1 - s[1]) / s[3]) * 0.72).max(0.); let h = 0.22 + s[4] * core.powf(1.3) * (0.25 + 0.75 * a[1].powf(1.4));
            v[z * 100 + x] = Lot { c: [m.0, m.1, 0.15 + 0.08 * a[2], 0.15 + 0.08 * a[3]], y0: 0.1 + h * if a[4] > 0.5 { 0.6 } else { 1. }, y1: 0.1 + h, id: a[5], off: a[6] } } } } v }
#[derive(Clone, Copy)] struct Hit { t: f32, n: V, b: [f32; 4], y: (f32, f32), id: f32, k: u8 }
fn bx(ro: V, inv: V, lo: V, hi: V, h: &mut Hit) -> bool { let (ax, bx_) = ((lo.0 - ro.0) * inv.0, (hi.0 - ro.0) * inv.0); let (ay, by) = ((lo.1 - ro.1) * inv.1, (hi.1 - ro.1) * inv.1); let (az, bz) = ((lo.2 - ro.2) * inv.2, (hi.2 - ro.2) * inv.2);
    let (mx, my, mz) = (ax.min(bx_), ay.min(by), az.min(bz)); let tn = mx.max(my).max(mz); let tf = ax.max(bx_).min(ay.max(by)).min(az.max(bz)); if tn > tf || tn < 1e-3 || tn >= h.t { return false }
    h.t = tn; h.n = if tn == mx { V(-inv.0.signum(), 0., 0.) } else if tn == my { V(0., -inv.1.signum(), 0.) } else { V(0., 0., -inv.2.signum()) }; true }
const TOP: f32 = 6.6;
fn trace(lots: &[Lot], ro: V, rd: V, tmax: f32, shadow: bool) -> Hit {
    let s = |v: f32| if v.abs() < 1e-6 { 1e-6 } else { v }; let rd = V(s(rd.0), s(rd.1), s(rd.2)); let inv = V(1. / rd.0, 1. / rd.1, 1. / rd.2); let mut h = Hit { t: tmax, n: V(0., 1., 0.), b: [0.; 4], y: (0., 0.), id: 0., k: 0 };
    if rd.1 < 0. { let t = -ro.1 * inv.1; if t > 1e-3 && t < h.t { h.t = t; h.k = 1 } }
    for s in SL.iter() { if bx(ro, inv, V(s[0] - s[2], 0., s[1] - s[3]), V(s[0] + s[2], 0.1, s[1] + s[3]), &mut h) { h.k = 2; h.b = [s[0], s[1], s[2], s[3]] } }
    let t0 = if ro.1 > TOP && rd.1 < 0. { (TOP - ro.1) * inv.1 } else { 0. }; let p = ((ro.0 + rd.0 * t0) * 2. + 50., (ro.2 + rd.2 * t0) * 2. + 50.); let mut c = (p.0.floor(), p.1.floor()); let sg = (rd.0.signum(), rd.2.signum()); let dt = ((0.5 * inv.0).abs(), (0.5 * inv.2).abs());
    let mut tn = ((if sg.0 > 0. { c.0 + 1. - p.0 } else { p.0 - c.0 }) * dt.0 + t0, (if sg.1 > 0. { c.1 + 1. - p.1 } else { p.1 - c.1 }) * dt.1 + t0); let mut tc = t0;
    for _ in 0..220 { if tc > h.t || (rd.1 > 0. && ro.1 + rd.1 * tc > TOP) { break }
        if c.0 >= 0. && c.1 >= 0. && c.0 < 100. && c.1 < 100. { let l = &lots[c.1 as usize * 100 + c.0 as usize]; if l.y1 > 0. { let b = l.c;
            if bx(ro, inv, V(b[0] - b[2], 0.1, b[1] - b[3]), V(b[0] + b[2], l.y0, b[1] + b[3]), &mut h) { h.k = 3; h.b = b; h.y = (0.1, l.y0); h.id = l.id }
            if l.y1 > l.y0 + 0.01 { let b = [b[0] + (l.off - 0.5) * 0.05, b[1] - (l.off - 0.5) * 0.05, b[2] * 0.68, b[3] * 0.68]; if bx(ro, inv, V(b[0] - b[2], l.y0, b[1] - b[3]), V(b[0] + b[2], l.y1, b[1] + b[3]), &mut h) { h.k = 3; h.b = b; h.y = (l.y0, l.y1); h.id = l.id } }
            if shadow && h.k == 3 { return h } } }
        if tn.0 < tn.1 { tc = tn.0; tn.0 += dt.0; c.0 += sg.0 } else { tc = tn.1; tn.1 += dt.1; c.1 += sg.1 } } h }
fn sky(d: V) -> V { mix(V(0.05, 0.10, 0.19), V(0.20, 0.36, 0.55), ss(-0.1, 0.9, d.1)) * 0.9 }
const ICE: V = V(0.22, 0.62, 1.); const HOT: V = V(1., 0.22, 0.035);
fn spill(p: V, up: bool, on: f32) -> V { let q = (p.0, p.2); let k = (-p.1 * 1.1).exp(); let c = ICE * (0.16 * (-roads(q) * 2.2).exp() * k) + V(0.35, 0.72, 1.) * ((1. - 0.8 * on) * 0.6 * (-path(q, &PL) * 1.8).exp() * k) + HOT * (on * 3.4 * (-path(q, &RT) * 1.45).exp() * (-p.1 * 0.8).exp()); c * if up { 0.55 } else { 1. } }
/* Red lights on golden beams: x, z, height, strength. The first three stand on the normal way. */
const PINS: [[f32; 4]; 5] = [[-4., -2.3, 1.7, 1.], [-3.6, 4.2, 2.9, 1.], [-3.5, 8.0, 3.4, 1.], [-12.5, 8., 2.6, 0.8], [13.5, 8.5, 2.4, 0.8]];
const CAM: V = V(-10.6, 13.4, -14.8); const AIM: V = V(0.6, 0.2, 1.35); const ZOOM: f32 = 1.62;
fn sample(lots: &[Lot], x: f32, y: f32, w: f32, h: f32, on: f32, r: &mut R) -> V {
    let f = norm(AIM - CAM); let rt = norm(cross(V(0., 1., 0.), f)); let up = cross(f, rt); let (u, v) = ((x + r.f() - 0.5 * w) / h, (0.5 * h - y - r.f()) / h); let d = norm(f * ZOOM + rt * u + up * v);
    let fp = CAM + d * (dot(V(1.6, 0.6, 1.4) - CAM, f) / dot(d, f)); let (a, q) = (r.f() * 6.2832, r.f().sqrt() * 0.23); let mut ro = CAM + (rt * a.cos() + up * a.sin()) * q; let mut rd = norm(fp - ro); let mut col = V(0., 0., 0.); let mut thr = V(1., 1., 1.);
    for bounce in 0..2 { let h = trace(lots, ro, rd, 90., false);
        for l in PINS.iter() { let e = V(l[0], l[2], l[1]) - ro; let tb = dot(e, rd); let o = e - rd * tb; if tb > 0. && tb < h.t && dot(o, o) < 0.0125 { col += thr * V(1., 0.10, 0.09) * (3.4 * l[3]) }
            let tl = ((l[0] - ro.0) * rd.0 + (l[1] - ro.2) * rd.2) / (rd.0 * rd.0 + rd.2 * rd.2); if tl > 0. && tl < h.t { let p = ro + rd * tl; if p.1 > 0. && p.1 < l[2] { let d2 = (p.0 - l[0]).powi(2) + (p.2 - l[1]).powi(2); col += thr * V(1., 0.62, 0.22) * (0.9 * l[3] * (-d2 / 0.0011).exp() * (0.25 + 0.75 * p.1 / l[2])) } } }
        if h.k == 0 { col += thr * V(0.004, 0.008, 0.017); break }
        let p = ro + rd * h.t; let fog = 1. - (-((h.t - 19.).max(0.) / 15.).powf(1.6)).exp(); let mut em = V(0., 0., 0.); let mut alb; let mut spec = 0.03; let g = (p.0, p.2);
        if h.k == 1 { alb = mix(V(0.010, 0.018, 0.036), V(0.022, 0.038, 0.066), fbm(p.0 * 0.6, p.2 * 0.6));
            let (gx, gz) = (p.0 / 0.17, p.2 / 0.17); let k = h2(gx.floor() + 71., gz.floor()); let dens = ss(0.40, 0.70, fbm(p.0 * 0.35 + 9., p.2 * 0.35 + 9.)); if k < 0.26 * dens { em += mix(V(0.05, 0.55, 0.42), V(0.15, 0.45, 0.8), h2(gx.floor(), gz.floor() + 5.)) * (0.6 * ss(0.17, 0.08, (fr(gx) - 0.5).hypot(fr(gz) - 0.5))) }
            let iso = (fr(fbm(p.0 * 0.22 + 2., p.2 * 0.22 + 2.) * 9.) - 0.5).abs(); em += V(0.05, 0.12, 0.2) * (0.55 * ss(0.035, 0., iso));
            let s = SL.iter().map(|s| ((p.0 - s[0]).abs() - s[2]).max(0.).hypot(((p.2 - s[1]).abs() - s[3]).max(0.))).fold(1e9, f32::min); em += V(0.10, 0.2, 0.32) * (0.6 * ss(0.02, 0., (s - 0.16).abs()));
            let d = roads(g); em += ICE * (1.5 * ss(0.03, 0.014, d) + 0.10 * (-d * 7.).exp()); let a = path(g, &PL); em += V(0.42, 0.78, 1.) * ((4.2 * (1. - on) + 0.4 * on) * ss(0.06, 0.03, a)) + V(0.2, 0.55, 1.) * ((1. - on) * 0.34 * (-a * 5.).exp());
            let t = path(g, &RT); em += (HOT * (3.4 * ss(0.095, 0.06, t) + 0.75 * (-t * 3.6).exp()) + V(1., 0.45, 0.18) * (0.9 * ss(0.045, 0.015, t))) * on; spec = 0.05 }
        else if h.k == 2 { alb = V(0.05, 0.085, 0.13); if h.n.1 > 0.5 { let e = (h.b[2] - (p.0 - h.b[0]).abs()).min(h.b[3] - (p.2 - h.b[1]).abs()); em += V(0.3, 0.55, 0.75) * (0.55 * ss(0.035, 0.01, e)); alb = alb * (0.75 + 0.5 * ss(0.46, 0.49, (fr(p.0 * 2.) - 0.5).abs().max((fr(p.2 * 2.) - 0.5).abs()))) } else { em += V(0.06, 0.12, 0.18) } }
        else { let w = h.id; let tint = mix(V(0.17, 0.32, 0.48), V(0.42, 0.60, 0.74), w); let white = w > 0.93;
            if h.n.1 > 0.5 { let e = (h.b[2] - (p.0 - h.b[0]).abs()).min(h.b[3] - (p.2 - h.b[1]).abs()); alb = tint * 0.55; em += V(0.40, 0.70, 0.98) * (0.60 * ss(0.022, 0.008, e)); if e > 0.05 && h2((p.0 * 22.).floor() + 500., (p.2 * 22.).floor()) > 0.7 { alb = alb * 0.6 } }
            else { let side = h.n.0 != 0.; let ux = if side { p.2 - h.b[1] } else { p.0 - h.b[0] }; let hw = if side { h.b[3] } else { h.b[2] }; let e = (hw - ux.abs()).min(h.y.1 - p.1); let (fx, fy) = ((ux + hw) / 0.052, (p.1 - h.y.0) / 0.066); let glass = fr(fy) > 0.16 && fr(fx) > 0.12;
                alb = tint * if glass { 0.16 } else { 0.70 }; spec = if glass { 0.10 } else { 0.03 }; let sd = (w * 9000.).floor(); let k = h2(fx.floor() + sd, fy.floor() + if side { 40. } else { 0. });
                if glass { if white { if k < 0.45 { em += V(0.85, 0.74, 0.78) } } else if k < 0.075 { em += (if h2(fx.floor(), fy.floor() + sd) > 0.8 { V(1., 0.72, 0.5) } else { V(0.75, 0.9, 1.) }) * 0.75 } }
                em += V(0.42, 0.70, 0.95) * (0.62 * ss(0.016, 0.005, e)) + V(0.05, 0.10, 0.16) * (0.12 * p.1) } }
        let l = norm(V(-0.55, 0.9, 0.32) + V(r.f() - 0.5, r.f() - 0.5, r.f() - 0.5) * 0.34); let mut nl = dot(h.n, l).max(0.); if nl > 0. && trace(lots, p + h.n * 2e-3, l, 14., true).k != 0 { nl = 0. }
        let ao = if h.k == 3 && h.n.1 < 0.5 { 0.35 + 0.65 * ss(0., 1.1, p.1) } else { 1. };
        let c = alb * (V(0.75, 0.90, 1.) * (1.55 * nl) + sky(h.n) * (1.15 * ao)) + em + alb * spill(p, h.n.1 > 0.5, on) * 5.;
        let f = spec + (1. - spec) * (1. - (-dot(rd, h.n)).max(0.)).powi(5); col += thr * mix(c, V(0.006, 0.013, 0.028), fog); thr = thr * (f * (1. - fog)); if h.k == 1 || thr.0 < 0.02 { break } ro = p + h.n * 2e-3; rd = rd - h.n * (2. * dot(rd, h.n)); if bounce == 1 { col += thr * sky(rd) } }
    V(col.0.min(12.), col.1.min(12.), col.2.min(12.)) }
fn main() { let a: Vec<String> = std::env::args().collect(); let w: usize = a[2].parse().unwrap(); let h = w * 680 / 1050; let n: u32 = a[3].parse().unwrap(); let on: f32 = a[4].parse().unwrap(); let th: usize = a[5].parse().unwrap(); let lots = plan(); let row = std::sync::atomic::AtomicUsize::new(0); let out = std::sync::Mutex::new(vec![0f32; w * h * 3]);
    std::thread::scope(|s| { for _ in 0..th { s.spawn(|| loop { let y = row.fetch_add(1, std::sync::atomic::Ordering::Relaxed); if y >= h { break } let mut l = vec![0f32; w * 3];
        for x in 0..w { let mut r = R((y * w + x) as u32 * 2654435 + 17); r.f(); r.f(); let mut c = V(0., 0., 0.); for _ in 0..n { c += sample(&lots, x as f32, y as f32, w as f32, h as f32, on, &mut r) } l[x * 3] = c.0 / n as f32; l[x * 3 + 1] = c.1 / n as f32; l[x * 3 + 2] = c.2 / n as f32 }
        out.lock().unwrap()[y * w * 3..(y + 1) * w * 3].copy_from_slice(&l) }); } });
    let o = out.into_inner().unwrap(); let b: Vec<u8> = o.iter().flat_map(|v| v.to_le_bytes()).collect(); std::fs::write(&a[1], b).unwrap() }
