#![no_main]
use libfuzzer_sys::fuzz_target;
fuzz_target!(|d: &[u8]| { if d.len()>2 && d[0]==b'a' && d[1]==b'b' { std::hint::black_box(d); } });
