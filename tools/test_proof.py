"""Checks proof.py with made-up notes.   python tools/test_proof.py"""
import contextlib, io, os, re, sys, tempfile, unittest
from datetime import datetime, timedelta, timezone

import proof

HERE = os.path.dirname(os.path.abspath(__file__))
NOTES_FILE = os.path.join(HERE, "..", "desktop", "src", "Infrastructure", "Files", "NotesFile.cs")


def at(day, hour=21, minute=0):
    """A time in January 2027 on this PC's clock."""
    return datetime(2027, 1, day, hour, minute).astimezone()


def look(time, gain):
    return time, timedelta(minutes=1), 60.0, 60.0 + gain


def line(time, way, since, ping):
    used = "50.0,55.0,90.0,70.0" if way == "Skippr" else "50.0,,90.0,70.0"
    return f"{time.astimezone(timezone.utc):%Y-%m-%dT%H:%M:%SZ},{way},{since:.1f},{ping:.1f},2.0,0,300,{used},0\r\n"


def match(start, skippr, normal, readings=12):
    """Half a minute on the normal route, two minutes through Skippr, and a look."""
    ways = [("Normal", 10 * i, 100) for i in range(3)] + [("Skippr", 10 * i, skippr) for i in range(1, readings + 1)] + [("Normal", 9, normal), ("Skippr", 9, skippr)]
    return [line(start + timedelta(seconds=10 * i), *w) for i, w in enumerate(ways)]


def folder(data):
    path = tempfile.mkdtemp()
    with open(os.path.join(path, "proof-2027-01.csv"), "wb") as f:
        f.write(data)
    return path


def notes(lines):
    return (",".join(proof.FIELDS) + "\r\n" + "".join(lines)).encode()


class TheVerdict(unittest.TestCase):
    def test_seven_of_eight_evenings_prove_it_and_six_do_not(self):
        self.assertIn("PROVEN: Skippr helps", proof.verdict([look(at(d), 20 if d > 1 else -20) for d in range(1, 9)]))
        self.assertIn("3.5 %", proof.verdict([look(at(d), 20 if d > 1 else -20) for d in range(1, 9)]))
        self.assertTrue(proof.verdict([look(at(d), 20 if d > 2 else -20) for d in range(1, 9)]).startswith("NOT PROVEN"))

    def test_many_good_matches_of_few_evenings_prove_nothing(self):
        looks = [look(at(d, 20, m), 20) for d in range(1, 5) for m in (0, 40)] + [look(at(5, 20, m), 20) for m in range(0, 60, 5)]
        self.assertTrue(proof.verdict(looks).startswith("Not enough yet: 5 evenings"), proof.verdict(looks))

    def test_only_the_first_look_of_an_evening_counts(self):
        for first, later, said in ((20, -20, "PROVEN: Skippr helps"), (-20, 20, "NOT PROVEN")):
            looks = [l for d in range(1, 9) for l in (look(at(d, 20), first), look(at(d, 22), later))]
            self.assertTrue(proof.verdict(looks).startswith(said), proof.verdict(looks))

    def test_a_match_after_midnight_belongs_to_the_evening_before(self):
        self.assertEqual(proof.evening(at(2, 23)), proof.evening(at(3, 3, 59)))
        self.assertNotEqual(proof.evening(at(2, 23)), proof.evening(at(3, 4, 1)))

    def test_a_ninth_evening_changes_nothing(self):
        looks = [look(at(d), 20 if d > 2 else -20) for d in range(1, 20)]
        self.assertIn("6 of the first 8", proof.verdict(looks))

    def test_less_than_five_ms_counts_against_skippr(self):
        self.assertTrue(proof.verdict([look(at(d), 4.9) for d in range(1, 9)]).startswith("NOT PROVEN"))


class WholeRuns(unittest.TestCase):
    def run_on(self, data):
        said, before = io.StringIO(), sys.argv
        said.reconfigure = lambda **_: None
        sys.argv = ["proof.py", folder(data)]
        try:
            with contextlib.redirect_stdout(said):
                proof.main()
        finally:
            sys.argv = before
        return said.getvalue()

    def test_eight_evenings_of_two_matches(self):
        said = self.run_on(notes([l for d in range(1, 9) for hour in (21, 22) for l in match(at(d, hour), 60, 90)]))
        self.assertTrue(said.startswith("PROVEN"), said)
        self.assertEqual(8, len(re.findall(r"\| yes \|$", said, re.M)), said)
        self.assertEqual(8, len(re.findall(r"\| no \|$", said, re.M)), said)
        self.assertIn("16 matches", said)

    def test_a_match_that_the_game_broke_in_two_is_still_one_evening(self):
        said = self.run_on(notes(match(at(1), 60, 90) + match(at(1, 21, 10), 60, 90)))
        self.assertTrue(said.startswith("Not enough yet: 1 evenings"), said)


class DamagedNotes(unittest.TestCase):
    """What a power cut leaves behind costs the lines that it hit, and nothing else."""
    LINES = match(at(1), 60, 90)

    def read(self, data):
        return proof.read(folder(data))

    def test_the_app_writes_the_same_columns(self):
        with open(NOTES_FILE, encoding="utf-8-sig") as f:
            self.assertIn('"' + ",".join(proof.FIELDS) + '"', f.read())

    def test_whole_notes(self):
        rows, damaged = self.read(notes(self.LINES))
        self.assertEqual((len(self.LINES), 0), (len(rows), damaged))
        self.assertEqual((at(1), "Normal", 100.0, None, 300.0), tuple(rows[0][k] for k in ("time", "way", "ping", "second", "sent")))

    def test_the_last_line_cut_off_anywhere(self):
        whole, last = notes(self.LINES[:-1]), self.LINES[-1].rstrip().encode()
        for n in range(1, len(last)):
            rows, damaged = self.read(whole + last[:n])
            self.assertEqual((len(self.LINES) - 1, 1), (len(rows), damaged), last[:n])

    def test_the_next_line_is_glued_to_half_a_line(self):
        half = self.LINES[4].encode()
        for n in range(1, len(half) - 2):
            rows, damaged = self.read(notes(self.LINES[:4]) + half[:n] + "".join(self.LINES[5:]).encode())
            self.assertEqual((len(self.LINES) - 2, 1), (len(rows), damaged), half[:n])

    def test_windows_left_zeros(self):
        rows, damaged = self.read(notes(self.LINES[:4]) + b"\0" * 700 + "".join(self.LINES[4:]).encode() + b"\0" * 90)
        self.assertEqual(len(self.LINES), len(rows))

    def test_bytes_that_are_no_text(self):
        rows, damaged = self.read(notes(self.LINES[:4]) + b"\xff\xfe\x9c,\"\r\n" + "".join(self.LINES[4:]).encode())
        self.assertEqual((len(self.LINES), 1), (len(rows), damaged))

    def test_the_head_is_gone(self):
        rows, damaged = self.read("".join(self.LINES).encode())
        self.assertEqual((len(self.LINES), 0), (len(rows), damaged))

    def test_it_says_how_many_it_left_out(self):
        said = WholeRuns.run_on(self, notes(self.LINES) + b"2027-01-01T20:0")
        self.assertIn("1 damaged line was left out", said)
        self.assertNotIn("damaged", WholeRuns.run_on(self, notes(self.LINES)))

    def test_nothing_but_damage(self):
        with self.assertRaises(SystemExit) as end:
            WholeRuns.run_on(self, b"\0" * 300)
        self.assertIn("There are no notes", str(end.exception))


if __name__ == "__main__":
    unittest.main()
