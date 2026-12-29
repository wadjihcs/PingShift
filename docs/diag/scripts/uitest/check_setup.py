"""Checks the texts the app writes for a server: python check_setup.py <keytest folder>"""
import base64, io, re, sys, tarfile
d = sys.argv[1]; key = open(d + "/relay.key").read()
for name in "setup.sh", "update.sh":
    raw = open(f"{d}/{name}", "rb").read(); s = raw.decode(); n = len(base64.b64encode(raw))
    print(name, "size", len(raw), "base64", n, "(Azure allows 64 KB, Oracle 32 KB) fits both:", n < 32000)
    print("  no CR:", b"\r" not in raw, " no leftover marks:", not re.search(r"@[A-Z_]+@", s), " holds this PC's key:", key in s)
    t = tarfile.open(fileobj=io.BytesIO(base64.b64decode(s.split("<<'SOURCE'", 1)[1].split("\n", 1)[1].split("\nSOURCE")[0])))
    print("  source:", t.getnames())
