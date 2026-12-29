//! The operating system's own random source.

use std::io;

/// Fills an array from the operating system's own random source.
pub fn random<const N: usize>() -> io::Result<[u8; N]> {
    let mut out = [0; N];
    fill(&mut out)?;
    Ok(out)
}

#[cfg(windows)]
fn fill(out: &mut [u8]) -> io::Result<()> {
    #[link(name = "bcrypt", kind = "raw-dylib")]
    extern "system" {
        fn BCryptGenRandom(algorithm: *mut std::ffi::c_void, buffer: *mut u8, length: u32, flags: u32) -> i32;
    }
    const USE_SYSTEM_PREFERRED_RNG: u32 = 2;
    let length = u32::try_from(out.len()).map_err(io::Error::other)?;
    // Safe: Windows writes exactly `length` bytes into a buffer of that length.
    match unsafe { BCryptGenRandom(std::ptr::null_mut(), out.as_mut_ptr(), length, USE_SYSTEM_PREFERRED_RNG) } {
        0 => Ok(()),
        code => Err(io::Error::other(format!("Windows gave no random numbers ({code:#x})"))),
    }
}

#[cfg(not(windows))]
fn fill(out: &mut [u8]) -> io::Result<()> {
    io::Read::read_exact(&mut std::fs::File::open("/dev/urandom")?, out)
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn random_numbers_differ() {
        assert_ne!(random::<32>().unwrap(), random::<32>().unwrap());
    }
}
