"""Checks the text the app copies for a new server against its own WireGuard file: python check_setup.py <keytest folder>"""
import base64, io, re, subprocess, sys, tarfile
from cryptography.hazmat.primitives.asymmetric.x25519 import X25519PrivateKey as K
from cryptography.hazmat.primitives.serialization import Encoding as E, PublicFormat as F
d = sys.argv[1]; raw = open(d + "/setup.sh", "rb").read(); s = raw.decode(); c = open(d + "/league.conf").read()
pub = lambda k: base64.b64encode(K.from_private_bytes(base64.b64decode(k)).public_key().public_bytes(E.Raw, F.Raw)).decode()
v = lambda n: re.search(n + "='(.*)'", s).group(1); w = lambda n: re.search(n + " = (.*)", c).group(1).strip()
print("size", len(raw), "base64", len(base64.b64encode(raw)), "(Azure allows 64 KB, Oracle 32 KB)", "fits both:", len(base64.b64encode(raw)) < 32000)
print("no CR:", b"\r" not in raw, " no leftover marks:", not re.search(r"@[A-Z_]+@", s))
print("server key matches the PC's file:", pub(v("SERVER_KEY")) == w("PublicKey"), " PC key matches the server's:", pub(w("PrivateKey")) == v("CLIENT_PUB"))
print("shared key:", v("PSK") == w("PresharedKey"), " relay key:", v("RELAY_KEY") == open(d + "/relay.key").read(), " PC's private key stays home:", w("PrivateKey") not in s)
t = tarfile.open(fileobj=io.BytesIO(base64.b64decode(s.split("<<'SOURCE'", 1)[1].split("\n", 1)[1].split("\nSOURCE")[0])))
print("source:", t.getnames()); t.extractall(d + "/src", filter="data")
