"""Makes docs/design/skippr-city.html, the clickable preview of the city design.

Run: python docs/design/city/build.py            puts the parts together
     python docs/design/city/build.py render     first draws the two city pictures again (needs rustc and numpy, about a minute)

off.webp is the city with the normal route, on.webp the same city with the relay's route. city.rs draws them, grade.py adds glow and contrast.
"""
import base64, json, os, subprocess, sys, tempfile

HERE = os.path.dirname(os.path.abspath(__file__))
WIDTH, SAMPLES, THREADS = "1680", "90", str(max(1, (os.cpu_count() or 4) * 7 // 12))


def render():
    with tempfile.TemporaryDirectory() as t:
        exe = os.path.join(t, "city.exe")
        subprocess.run(["rustc", "-O", "-C", "target-cpu=native", "-o", exe, os.path.join(HERE, "city.rs")], check=True)
        for name, on in (("off", "0"), ("on", "1")):
            raw = os.path.join(t, name + ".raw")
            subprocess.run([exe, raw, WIDTH, SAMPLES, on, THREADS], check=True)
            subprocess.run([sys.executable, os.path.join(HERE, "grade.py"), raw, WIDTH, os.path.join(HERE, name + ".webp")], check=True)


def picture(name): return "data:image/webp;base64," + base64.b64encode(open(os.path.join(HERE, name), "rb").read()).decode()


if __name__ == "__main__":
    if "render" in sys.argv: render()
    page = open(os.path.join(HERE, "city.src.html"), encoding="utf-8").read()
    games = json.load(open(os.path.join(HERE, "..", "skippr.json"), encoding="utf-8"))["games"]
    for key, value in (("@OFF@", picture("off.webp")), ("@ON@", picture("on.webp")), ("@GAMES@", json.dumps(games, separators=(",", ":")))): page = page.replace(key, value)
    open(os.path.join(HERE, "..", "skippr-city.html"), "w", encoding="utf-8", newline="\n").write(page)
