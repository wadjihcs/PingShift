"""Speaks pathrelay's protocol without any of its code, first as the PC and then as the server, against the real program.

It is written from RFC 8439 and the description in protocol.rs. A mistake that both ends of pathrelay share would show here, and
in none of its own tests. Nothing leaves this PC.

  cargo build --release --manifest-path pathrelay/Cargo.toml
  python pathrelay/tests/wire.py
"""
import os, pathlib, socket, struct, subprocess, sys, tempfile, time

HOME, DOOR, RIOT = "127.0.0.1", "127.9.9.9", "162.249.72.5"
HELLO, WELCOME, DATA, GAME, PROBE, ACK = 1, 2, 3, 0, 1, 2
HEAD, REACH = 17, 31 * 64


def turn(x, n):
    return (x << n | x >> 32 - n) & 0xFFFFFFFF


def rounds(s):
    for _ in range(10):
        for a, b, c, d in ((0, 4, 8, 12), (1, 5, 9, 13), (2, 6, 10, 14), (3, 7, 11, 15),
                           (0, 5, 10, 15), (1, 6, 11, 12), (2, 7, 8, 13), (3, 4, 9, 14)):
            for x, y, z, n in ((a, b, d, 16), (c, d, b, 12), (a, b, d, 8), (c, d, b, 7)):
                s[x] = s[x] + s[y] & 0xFFFFFFFF
                s[z] = turn(s[z] ^ s[x], n)
    return s


def start(key, last):
    return list(struct.unpack("<4I", b"expand 32-byte k") + struct.unpack("<8I", key) + struct.unpack("<4I", last))


def derive(key, data):
    """HChaCha20."""
    s = rounds(start(key, data))
    return struct.pack("<8I", *s[:4], *s[12:])


def block(key, counter, nonce):
    first = start(key, struct.pack("<I", counter) + nonce)
    return struct.pack("<16I", *(a + b & 0xFFFFFFFF for a, b in zip(rounds(first[:]), first)))


def stream(key, nonce, data):
    return b"".join(bytes(a ^ b for a, b in zip(data[i:i + 64], block(key, 1 + i // 64, nonce))) for i in range(0, len(data), 64))


def tag(key, nonce, head, secret):
    """Poly1305 over the readable head and the encrypted rest."""
    once = block(key, 0, nonce)
    r, h = int.from_bytes(once[:16], "little") & 0x0FFFFFFC0FFFFFFC0FFFFFFC0FFFFFFF, 0
    pad = lambda b: b + bytes(-len(b) % 16)
    data = pad(head) + pad(secret) + struct.pack("<QQ", len(head), len(secret))
    for i in range(0, len(data), 16):
        h = (h + int.from_bytes(data[i:i + 16] + b"\1", "little")) * r % (2 ** 130 - 5)
    return (h + int.from_bytes(once[16:32], "little")).to_bytes(17, "little")[:16]


def seal(key, number, head, body=b""):
    nonce = struct.pack("<IQ", 0, number)
    secret = stream(key, nonce, body)
    return head + secret + tag(key, nonce, head, secret)


def unseal(key, number, size, packet):
    """What is in a packet whose first `size` bytes are readable, or None if it isn't genuine."""
    nonce, head, secret = struct.pack("<IQ", 0, number), packet[:size], packet[size:-16]
    return stream(key, nonce, secret) if tag(key, nonce, head, secret) == packet[-16:] else None


class Connection:
    """One connection's keys, as the PC (up) or as the server (down)."""

    def __init__(self, key, ours, theirs, up):
        root = derive(derive(derive(key, b"pingshift data\0\0"), ours), theirs)
        keys = derive(root, b"pingshift up\0\0\0\0"), derive(root, b"pingshift down\0\0")
        self.name, self.number = ours[:8], 0
        self.sending, self.receiving = keys if up else keys[::-1]

    def packet(self, message, number=None):
        self.number = number or self.number + 1
        return seal(self.sending, self.number, bytes([DATA]) + self.name + struct.pack("<Q", self.number), message)

    def read(self, packet):
        """A packet's number and message."""
        assert packet[0] == DATA and packet[1:9] == self.name, "a packet of another connection"
        number, = struct.unpack("<Q", packet[9:HEAD])
        message = unseal(self.receiving, number, HEAD, packet)
        assert message is not None, "a packet that isn't genuine"
        return number, message


def hello(key, ours):
    return seal(derive(derive(key, b"pingshift hello\0"), ours), 0, bytes([HELLO]) + ours)


def welcome_key(key, ours, theirs):
    return derive(derive(derive(derive(key, b"pingshift data\0\0"), ours), theirs), b"pingshift welcom")


def game(port, server, body):
    return struct.pack("<BH4sH", GAME, port, socket.inet_aton(server[0]), server[1]) + body


def port(at=HOME, wait=2.0):
    s = socket.socket(socket.AF_INET, socket.SOCK_DGRAM)
    s.bind((at, 0))
    s.settimeout(wait)
    return s


def silent(*sockets):
    """Whether nothing comes in for a moment."""
    time.sleep(0.15)
    for s in sockets:
        s.setblocking(False)
        try:
            s.recv(2048)
            return False
        except OSError:
            pass
        finally:
            s.settimeout(2)
    return True


def as_the_pc(run, folder):
    key, public = os.urandom(32), port()
    at = public.getsockname()
    public.close()
    (folder / "list").write_text(f"listen {at[0]}:{at[1]}\nclient {os.urandom(32).hex()}\nclient {key.hex()}\nallow {HOME}/32\n")
    run("server", folder / "list")
    time.sleep(0.5)
    pc, riot, elsewhere = port(), port(), port("127.0.0.2")
    ours = os.urandom(16)
    pc.sendto(hello(os.urandom(32), ours), at)
    assert silent(pc), "the server answered somebody without a key"
    pc.sendto(hello(key, ours), at)
    answer = pc.recv(2048)
    theirs = answer[9:25]
    assert len(answer) == 41 and answer[:9] == bytes([WELCOME]) + ours[:8]
    assert unseal(welcome_key(key, ours, theirs), 0, 25, answer) == b""
    print("ok  hello and welcome")

    line = Connection(key, ours, theirs, up=True)
    pc.sendto(line.packet(struct.pack("<BIB", PROBE, 77, 1)), at)
    assert line.read(pc.recv(2048))[1] == struct.pack("<BI", ACK, 77)
    flow = riot.getsockname()
    packet = line.packet(game(50000, flow, b"from the game"))
    pc.sendto(packet, at)
    body, back = riot.recvfrom(2048)
    assert body == b"from the game"
    riot.sendto(b"from Riot", back)
    assert line.read(pc.recv(2048))[1] == game(50000, flow, b"from Riot")
    print("ok  a probe, and the game's packets in both directions")

    pc.sendto(packet, at)
    pc.sendto(line.packet(game(1, elsewhere.getsockname(), b"x")), at)
    assert silent(riot, elsewhere, pc), "a copy, or a packet to somebody who isn't Riot, went out"
    print("ok  a second copy and a forbidden address go nowhere")

    fresh = line.packet(game(50000, flow, b"changed"))
    for i in range(len(fresh)):
        pc.sendto(fresh[:i] + bytes([fresh[i] ^ 1]) + fresh[i + 1:], at)
    assert silent(riot, pc), "a changed packet was taken"
    pc.sendto(fresh, at)
    assert riot.recv(2048) == b"changed", "a forged number shut out the real packet"
    print(f"ok  each of {len(fresh)} bytes changed, the readable {HEAD} too: refused, and the real packet still gets in")

    for number, taken in ((9000, True), (9000 - REACH, False), (9001 - REACH, True), (9001 - REACH, False)):
        pc.sendto(line.packet(game(50000, flow, b"late"), number), at)
        assert (not silent(riot)) == taken, number
    print(f"ok  late packets count up to {REACH} numbers back, and once")


def as_the_server(run, folder):
    key, server, player = os.urandom(32), port(), port()
    (folder / "key").write_text(key.hex())
    run("client", "%s:%d" % server.getsockname(), folder / "key", f"{DOOR}={RIOT}")
    asked, line, seen, lanes, echoed, sent, end = set(), None, {}, {}, 0, 0, time.time() + 4
    player.setblocking(False)
    while time.time() < end or line is None:
        assert time.time() < end + 5, "the client never asked"
        if line and time.time() > end - 2.5 and sent < 50 and sent < (time.time() - end + 2.5) * 50:
            player.sendto(b"game %d" % sent, (DOOR, 7100))
            sent += 1
        try:
            echo, door = player.recvfrom(2048)
            assert echo[:5] == b"game " and door == (DOOR, 7100), "the answer must seem to come from the match server"
            echoed += 1
        except OSError:
            pass
        server.settimeout(0.005)
        try:
            packet, path = server.recvfrom(2048)
        except OSError:
            continue
        if packet[0] == HELLO:
            ours = packet[1:17]
            assert packet == hello(key, ours)
            if ours not in asked:
                asked.add(ours)
                theirs = os.urandom(16)
                line = Connection(key, ours, theirs, up=False)
                server.sendto(seal(welcome_key(key, ours, theirs), 0, bytes([WELCOME]) + ours[:8] + theirs), path)
            continue
        number, message = line.read(packet)
        first = seen.setdefault(number, packet)
        assert first == packet, "one number was used for two different packets"
        if message[0] == PROBE:
            server.sendto(line.packet(struct.pack("<B", ACK) + message[1:5]), path)
        else:
            assert message[3:9] == socket.inet_aton(RIOT) + struct.pack("<H", 7100)
            lanes.setdefault(number, []).append(path)
            if len(lanes[number]) == 1:
                server.sendto(line.packet(message), path)
    twice = [p for p in lanes.values() if len(p) == 2 and p[0] != p[1]]
    assert sent == 50 and len(lanes) >= 48 and echoed >= 48 and len(twice) >= 48, (sent, len(lanes), echoed, len(twice))
    print(f"ok  the client: {len(seen)} numbers, none used for two different packets; each game packet twice, over two paths")
    time.sleep(1.6)                     # no answers for more than a second
    server.settimeout(2)
    again = set()
    while not again and time.time() < end + 8:
        packet = server.recv(2048)
        if packet[0] == HELLO:
            again.add(packet[1:17])
    assert again and not again & asked, "a silent server must be asked with new random bytes"
    print("ok  after a second of silence it asks for a new connection, with new keys")


def main():
    # The examples of RFC 8439 (2.8.2) and of the HChaCha20 draft (2.2.1), so that this program is right by itself.
    text = b"Ladies and Gentlemen of the class of '99: If I could offer you only one tip for the future, sunscreen would be it."
    key, nonce = bytes(range(0x80, 0xA0)), bytes.fromhex("070000004041424344454647")
    secret = stream(key, nonce, text)
    assert tag(key, nonce, bytes.fromhex("50515253c0c1c2c3c4c5c6c7"), secret).hex() == "1ae10b594f09e26a7e902ecbd0600691"
    assert derive(bytes(range(32)), bytes.fromhex("000000090000004a0000000031415927")).hex().startswith("82413b4227b27bfed30e42508a877d73")
    print("ok  this program's own encryption, against the published examples")

    crate = pathlib.Path(__file__).resolve().parents[1]
    program = pathlib.Path(sys.argv[1]) if len(sys.argv) > 1 else crate / "target" / "release" / ("pathrelay" + ".exe" * (os.name == "nt"))
    running = []

    def run(*words):
        running.append(subprocess.Popen([program, *words], stdout=subprocess.DEVNULL))

    with tempfile.TemporaryDirectory() as folder:
        try:
            as_the_pc(run, pathlib.Path(folder))
            as_the_server(run, pathlib.Path(folder))
        finally:
            for p in running:
                p.kill()
                p.wait()


if __name__ == "__main__":
    main()
