"""Puts the dot maps and fonts into dashboard.src.html. Run: python docs/design/build.py"""
import json
d = json.load(open("docs/design/dots.json")); s = open("docs/design/dashboard.src.html", encoding="utf-8").read()
open("docs/design/dashboard.html", "w", encoding="utf-8", newline="\n").write(s.replace("@FONTS@", open("docs/design/fonts.css").read()).replace("@NEAR@", d["near"]).replace("@WORLD@", d["world"]))
