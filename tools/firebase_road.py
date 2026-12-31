"""Can Firebase carry the game between the PC and our server? Sends what a match sends, and times it there and back.

Run `python tools/firebase_road.py HOST pc` on the PC first, then `python3 firebase_road.py HOST server` on the server.
HOST is the Realtime Database's address. Its rules must allow reading and writing under /test while this runs.
Every message goes over two connections, and the first copy counts, as in the relay.
"""
import asyncio
import base64
import json
import os
import ssl
import struct
import sys
import time

RATE, SECONDS = 64, 30          # a match sends and gets about 64 packets a second
UP, DOWN = "u" * 100, "d" * 400  # and they are about this long once they are text


async def frame(reader):
    """The next text message from the database."""
    data = b""
    while True:
        first, n = await reader.readexactly(2)
        n &= 127
        if n == 126:
            n, = struct.unpack(">H", await reader.readexactly(2))
        elif n == 127:
            n, = struct.unpack(">Q", await reader.readexactly(8))
        part = await reader.readexactly(n)
        if first & 15 == 8:
            raise EOFError(part[2:].decode(errors="replace"))
        if first & 15 < 8:
            data += part
            if first & 128:
                return data.decode()


class Road:
    """One kept-open connection to the database."""

    async def open(self, host):
        name = host.split(".")[0]
        while True:
            self.reader, self.writer = await asyncio.open_connection(host, 443, ssl=ssl.create_default_context())
            key = base64.b64encode(os.urandom(16)).decode()
            self.writer.write((f"GET /.ws?v=5&ns={name} HTTP/1.1\r\nHost: {host}\r\nUpgrade: websocket\r\nConnection: Upgrade\r\n"
                               f"Sec-WebSocket-Key: {key}\r\nSec-WebSocket-Version: 13\r\n\r\n").encode())
            head = await self.reader.readuntil(b"\r\n\r\n")
            if b" 101 " not in head.split(b"\r\n")[0]:
                raise ConnectionError(head.split(b"\r\n")[0].decode())
            hello = json.loads(await frame(self.reader))["d"]
            if hello["t"] != "r":   # "r" sends us on to the machine that holds this database
                self.asked = 0
                return self
            host = hello["d"]
            self.writer.close()

    def ask(self, action, path, **body):
        self.asked += 1
        text = json.dumps({"t": "d", "d": {"r": self.asked, "a": action, "b": {"p": path, **body}}}).encode()
        mask = os.urandom(4)
        size = bytes([128 | len(text)]) if len(text) < 126 else b"\xfe" + struct.pack(">H", len(text))
        self.writer.write(b"\x81" + size + mask + bytes(c ^ mask[i & 3] for i, c in enumerate(text)))
        return self.asked

    def put(self, path, value):
        return self.ask("p", path, d=value)

    def listen(self, path):
        self.ask("q", path, h="")

    async def next(self):
        """(path, value) for news, (number, status) for an answer."""
        d = json.loads(await frame(self.reader)).get("d", {})
        body = d.get("b") or {}
        return (body.get("p"), body.get("d")) if d.get("a") == "d" else (d.get("r"), body.get("s"))


def report(name, times, sent):
    g = sorted(times)
    if not g:
        return print(f"| {name} | nothing arrived | | | | |")
    at = lambda share: g[min(len(g) - 1, int(len(g) * share))]
    print(f"| {name} | {at(.5):.0f} | {at(.95):.0f} | {at(.99):.0f} | {g[-1]:.0f} | {sent - len(g)} of {sent} |")


async def server(host):
    roads = await asyncio.gather(Road().open(host), Road().open(host))
    seen = set()

    async def echo(i, road):
        road.listen(f"/test/u{i}")
        while True:
            path, value = await road.next()
            if path == f"test/u{i}" and isinstance(value, str) and value.split("|")[0] not in seen:
                seen.add(value.split("|")[0])
                for j, r in enumerate(roads):
                    r.put(f"/test/d{j}", value.split("|")[0] + "|" + DOWN)

    work = asyncio.gather(*(echo(i, r) for i, r in enumerate(roads)))
    await asyncio.sleep(1)
    roads[0].put("/test/ready", str(time.time()))
    try:
        await asyncio.wait_for(work, SECONDS + 15)
    except asyncio.TimeoutError:
        print("server passed on", len(seen))


async def pc(host):
    roads = await asyncio.gather(Road().open(host), Road().open(host))
    ready, sent, copies, acks, first, direct, refused = asyncio.Event(), {}, [{}, {}], [], {}, [], set()
    asked = [{}, {}]

    async def hear(i, road):
        while True:
            path, value = await road.next()
            now = time.perf_counter()
            if path == "test/ready" and value:
                ready.set()
            elif path == f"test/d{i}" and isinstance(value, str):
                n = int(value.split("|")[0])
                if n in sent and n not in copies[i]:
                    copies[i][n] = (now - sent[n]) * 1000
                    first.setdefault(n, copies[i][n])
            elif path in asked[i]:
                acks.append((now - asked[i].pop(path)) * 1000)
            if isinstance(path, int) and value != "ok":
                refused.add(value)

    async def straight():
        while True:
            began = time.perf_counter()
            try:
                _, w = await asyncio.wait_for(asyncio.open_connection("belgiumcentral.handler.control.monitor.azure.com", 443), 1.5)
                direct.append((time.perf_counter() - began) * 1000)
                w.close()
            except (OSError, asyncio.TimeoutError):
                pass
            await asyncio.sleep(.4)

    tasks = [asyncio.create_task(hear(i, r)) for i, r in enumerate(roads)]
    roads[0].put("/test/ready", None)
    roads[0].listen("/test/ready")
    for i, r in enumerate(roads):
        r.listen(f"/test/d{i}")
    print("waiting for the server", flush=True)
    try:
        await asyncio.wait_for(ready.wait(), 150)
    except asyncio.TimeoutError:
        return print("the server never answered; the database said", refused or "nothing wrong")
    tasks.append(asyncio.create_task(straight()))
    base, began = int(time.time()) % 100000 * 10000, time.perf_counter()
    for n in range(RATE * SECONDS):
        await asyncio.sleep(max(0, began + n / RATE - time.perf_counter()))
        sent[base + n] = time.perf_counter()
        for i, r in enumerate(roads):
            asked[i][r.put(f"/test/u{i}", f"{base + n}|{UP}")] = time.perf_counter()
    await asyncio.sleep(2)
    print(f"{time.strftime('%Y-%m-%d %H:%M:%S')}, {RATE} messages a second for {SECONDS} s, ms\n")
    print("| road | median | 95 of 100 under | 99 of 100 under | worst | lost |\n|---|---|---|---|---|---|")
    report("PC, Firebase, server and back, first of two", first.values(), len(sent))
    for i in (0, 1):
        report(f"the same, connection {i + 1} alone", copies[i].values(), len(sent))
    report("PC to Firebase and its answer", acks, 2 * len(sent))
    report("PC straight to Azure Brussels, new connections", direct, len(direct))
    if refused:
        print("\nthe database also said", refused)


asyncio.run({"pc": pc, "server": server}[sys.argv[2]](sys.argv[1]))
