"""Detour: carries pathrelay's packets between a PC and this server as messages of a Firebase Realtime Database.

Some evenings a PC's direct way here takes a huge detour through its provider, while its way to Google is fine. The packets
are encrypted by pathrelay before they get here, so Google can't read them. For pathrelay every lane is one more address of
the PC, and it stays as it is.

The PC and this program meet under a name made from the PC's key (a "room"), which nobody else can guess. In it, u0 to u3
carry packets up from the PC, and d0 to d3 carry them down again. Each lane is a connection of its own.

  python3 detour.py rooms CLIENTS_CONF     prints the rooms of all PCs, so that the part below never sees a key
  python3 detour.py run HOST ROOMS_FILE    carries the packets; HOST is the database's address

Skippr's Detour.cs is the other end, so both have to change together.
"""
import asyncio
import base64
import hashlib
import json
import os
import re
import ssl
import struct
import sys

LANES = 4
RELAY = ("127.0.0.1", 51900)
# More than this waiting to be sent means the way to Google is stuck, and late packets are worth nothing.
MOST_WAITING = 64 * 1024
KEEP_ALIVE = 20
SILENT_FOR = 50


def room(key):
    """The name under which a PC and its server meet. The key can't be found out from it."""
    return hashlib.sha256(b"skippr detour\0" + bytes.fromhex(key)).hexdigest()


def rooms(conf):
    return [room(key) for key in re.findall(r"^client ([0-9a-fA-F]{64})\s*$", conf, re.M)]


def text_of(packet, turn):
    """A message's text. The digit changes each time, because the database doesn't pass on a text that is already there."""
    return str(turn % 10) + base64.urlsafe_b64encode(packet).decode().rstrip("=")


def packet_of(text):
    """The packet in a text, or None if it is something else."""
    try:
        return base64.b64decode(text[1:] + "=" * (-len(text[1:]) % 4), b"-_", validate=True) or None
    except (ValueError, TypeError):
        return None


def framed(text):
    """One WebSocket message."""
    body, mask = text.encode(), os.urandom(4)
    size = bytes([128 | len(body)]) if len(body) < 126 else b"\xfe" + struct.pack(">H", len(body))
    return b"\x81" + size + mask + bytes(c ^ mask[i & 3] for i, c in enumerate(body))


async def message(reader):
    """The next message from the database."""
    whole = b""
    while True:
        first, n = await reader.readexactly(2)
        if n == 126:
            n, = struct.unpack(">H", await reader.readexactly(2))
        elif n == 127:
            n, = struct.unpack(">Q", await reader.readexactly(8))
        part = await reader.readexactly(n)
        if first & 15 == 8:
            raise ConnectionError("the database closed the connection")
        if first & 15 < 8:
            whole += part
            if first & 128:
                return json.loads(whole)


class Link:
    """One connection to the database."""

    def __init__(self, reader, writer):
        self.reader, self.writer, self.asked = reader, writer, 0

    @classmethod
    async def open(cls, host):
        name = host.split(".")[0]
        for _ in range(3):
            reader, writer = await asyncio.open_connection(host, 443, ssl=ssl.create_default_context())
            key = base64.b64encode(os.urandom(16)).decode()
            writer.write((f"GET /.ws?v=5&ns={name} HTTP/1.1\r\nHost: {host}\r\nUpgrade: websocket\r\nConnection: Upgrade\r\n"
                          f"Sec-WebSocket-Key: {key}\r\nSec-WebSocket-Version: 13\r\n\r\n").encode())
            answer = (await reader.readuntil(b"\r\n\r\n")).split(b"\r\n")[0]
            if b" 101 " not in answer:
                writer.close()
                raise ConnectionError(answer.decode(errors="replace"))
            hello = (await message(reader))["d"]
            if hello["t"] != "r":
                return cls(reader, writer)
            host = hello["d"]           # the machine that holds this database
            writer.close()
        raise ConnectionError("sent from one machine to the next")

    def ask(self, action, path, **more):
        self.asked += 1
        body = {"t": "d", "d": {"r": self.asked, "a": action, "b": {"p": path, **more}}}
        self.writer.write(framed(json.dumps(body, separators=(",", ":"))))

    def put(self, path, text):
        if self.writer.transport.get_write_buffer_size() < MOST_WAITING:
            self.ask("p", path, d=text)

    def ping(self):
        self.writer.write(framed('{"t":"c","d":{"t":"p","d":{}}}'))


class Door(asyncio.DatagramProtocol):
    """Where pathrelay's packets for one PC come out, for one lane."""

    def __init__(self, lane, path):
        self.lane, self.path, self.turn = lane, path, 0

    def datagram_received(self, packet, _):
        if self.lane.link:
            self.turn += 1
            self.lane.link.put(self.path, text_of(packet, self.turn))

    def error_received(self, _):
        pass                            # pathrelay is being restarted


class Lane:
    """Carries the packets of all PCs that came over one of their lanes."""

    def __init__(self, host, number, names):
        self.host, self.number, self.names, self.link = host, number, names, None

    async def run(self):
        loop, doors = asyncio.get_running_loop(), {}
        for name in self.names:
            door, _ = await loop.create_datagram_endpoint(lambda n=name: Door(self, f"/r/{n}/d{self.number}"), remote_addr=RELAY)
            doors[f"r/{name}/u{self.number}"] = door
        while True:
            try:
                await self.carry(doors)
            except (OSError, EOFError, ValueError, KeyError, TypeError, asyncio.TimeoutError, asyncio.LimitOverrunError) as e:
                print(f"lane {self.number}: {type(e).__name__} {e}", flush=True)
            await asyncio.sleep(2)

    async def carry(self, doors):
        link = await asyncio.wait_for(Link.open(self.host), 15)
        pings = asyncio.create_task(self.keep_alive(link))
        try:
            for path in doors:
                link.ask("q", "/" + path, h="")
            self.link = link
            print(f"lane {self.number}: connected", flush=True)
            while True:
                news = await asyncio.wait_for(message(link.reader), SILENT_FOR)
                if news["t"] == "c" and news["d"]["t"] in ("r", "s"):
                    raise ConnectionError("the database moves")
                body = news["d"].get("b") if news["t"] == "d" else None
                if not body:
                    continue
                if news["d"].get("a") == "d" and body["p"] in doors:
                    packet = packet_of(body["d"])
                    if packet:
                        doors[body["p"]].sendto(packet)
                elif body.get("s", "ok") != "ok":
                    raise ConnectionError(f"the database said {body['s']}")
        finally:
            self.link = None
            pings.cancel()
            link.writer.close()

    @staticmethod
    async def keep_alive(link):
        while True:
            await asyncio.sleep(KEEP_ALIVE)
            link.ping()


async def run(host, names):
    await asyncio.gather(*(Lane(host, i, names).run() for i in range(LANES)))


if __name__ == "__main__":
    if len(sys.argv) == 3 and sys.argv[1] == "rooms":
        with open(sys.argv[2], encoding="ascii") as conf:
            print("\n".join(rooms(conf.read())))
    elif len(sys.argv) == 4 and sys.argv[1] == "run":
        with open(sys.argv[3], encoding="ascii") as file:
            asyncio.run(run(sys.argv[2], file.read().split()))
    else:
        sys.exit(__doc__)
