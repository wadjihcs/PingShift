"""Compares pathrelay's own encryption with OpenSSL's: python docs/diag/scripts/cryptocheck.py (needs the cryptography package)"""
import pathlib, struct, subprocess
from cryptography.hazmat.primitives.ciphers.aead import ChaCha20Poly1305

crate = pathlib.Path(__file__).resolve().parents[3] / "pathrelay"
out = subprocess.run(["cargo", "test", "--release", "--lib", "samples", "--", "--nocapture"], cwd=crate, capture_output=True, text=True).stdout
rows = [line.split("sample ", 1)[1].split(" ") for line in out.splitlines() if "sample " in line]
same = 0
for key, number, head, plain, packet in rows:
    plain, head = bytes.fromhex(plain), int(head)
    want = ChaCha20Poly1305(bytes.fromhex(key)).encrypt(b"\0" * 4 + struct.pack("<Q", int(number)), plain[head:], plain[:head])
    same += bytes.fromhex(packet) == plain[:head] + want
print(f"{same} of {len(rows)} packets are the same as OpenSSL's")
raise SystemExit(0 if rows and same == len(rows) else 1)
