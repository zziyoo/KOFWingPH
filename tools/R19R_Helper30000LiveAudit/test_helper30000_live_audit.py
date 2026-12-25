#!/usr/bin/env python3
"""Independent regression tests for the R19R helper 30000 live replay audit.

Run from repository root:
  python -B -m unittest tools.R19R_Helper30000LiveAudit.test_helper30000_live_audit -v

Static evidence, patch, sanitization and analyzer tests always run.
Environment-gated tests require:
  R19R_ARCHIVE / R19C_TERRY_ZIP: authorized archive path (name-map contract)
  R19R_RUNTIME: disposable probe runtime built with instrumentation.patch
  R19R_DLL_DIR (optional): directory prepended to PATH for runtime DLLs
"""
from __future__ import annotations

import json
import os
import subprocess
import sys
import tempfile
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
TOOLS = ROOT / "tools" / "R19R_Helper30000LiveAudit"
EVID = ROOT / "docs" / "r19r" / "helper30000-live-evidence.json"
MD = ROOT / "docs" / "R19R_HELPER30000_LIVE_REPLAY.md"
sys.path.insert(0, str(TOOLS))
import helper30000_trace_analysis as analysis  # noqa: E402


def env_any(*names):
    for n in names:
        v = os.environ.get(n)
        if v:
            return v
    return None


def load_ev():
    return json.loads(EVID.read_text(encoding="utf-8"))


def find_frame(scn, f):
    for row in scn["frames"]:
        if row["f"] == f:
            return row
    raise AssertionError("frame %s not selected in evidence" % f)


def helper_at(frame_row, h, seat):
    for hrow in frame_row["helpers"]:
        if hrow["h"] == h and hrow["p"] == seat:
            return hrow
    return None


class SanitizationTests(unittest.TestCase):
    def test_committed_files_pure_ascii_and_no_local_paths(self):
        files = [EVID, TOOLS / "r19q_probe.go", TOOLS / "instrumentation.patch",
                 TOOLS / "scenarios.json", TOOLS / "helper30000_trace_analysis.py",
                 TOOLS / "helper30000_live_replay.py"]
        fixtures = TOOLS / "fixtures"
        files.extend(sorted(fixtures.glob("*")))
        if MD.is_file():
            files.append(MD)
        forbidden = ("c:/users", "c:\\users", "/users/", "/home/", "32360",
                     "local-mugen", "terry.zip", "desktop/newkof", "build/isolated")
        for p in files:
            with self.subTest(path=p.name):
                raw = p.read_bytes()
                self.assertEqual([b for b in raw if b >= 128], [])
                low = raw.decode("utf-8").lower()
                for tok in forbidden:
                    self.assertNotIn(tok, low)

    def test_evidence_has_only_opaque_command_labels(self):
        ev = load_ev()
        text = EVID.read_text(encoding="utf-8")
        for label in analysis.LABELS:
            self.assertIn(label, text)
        # No raw command-name or command-string fields in scenario structures.
        bad_keys = {"command", "rawName", "rawCommand", "name"}

        def walk(node, path=""):
            if isinstance(node, dict):
                for k, v in node.items():
                    if path.startswith("scenarios"):
                        self.assertNotIn(k, bad_keys, path + "/" + k)
                    walk(v, path + "/" + k)
            elif isinstance(node, list):
                for i, v in enumerate(node):
                    walk(v, path + "/%d" % i)

        walk(ev)
        for sc in ev["scenarios"].values():
            for evt in sc["events"]:
                if evt["k"] == "helper_create":
                    self.assertIn(evt["h"], (30000, 7600))
                if evt["k"] == "varset59":
                    self.assertIn(evt["role"], ("root", "helper"))


class EvidenceContractTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.ev = load_ev()
        cls.sc = cls.ev["scenarios"]

    def test_metadata_and_suite_coverage(self):
        ev = self.ev
        self.assertIn("native-full-engine-measured", ev["evidenceGrade"])
        self.assertEqual(ev["referenceEngineCommit"],
                         "5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0")
        self.assertEqual(ev["archiveSha256"],
                         "299203338248952735fd33b4951aba84b39580123290abd8ac70387580ff4698")
        self.assertEqual(ev["runtimeHarness"]["buttonAssist"], 0)
        self.assertEqual(ev["runtimeHarness"]["fightDefOverrides"]["start.waittime"], 3)
        self.assertEqual(len(ev["scenarios"]), 9)
        self.assertFalse(ev["summary"]["positivePlus1VarSetObserved"])
        for name, sc in self.sc.items():
            self.assertEqual(sc["doneFrame"], sc["maxFrames"] - 1, name)
            self.assertFalse(sc["var59WriteCounts"]["positivePlus1Observed"], name)
            self.assertEqual(sc["var59WriteCounts"]["primaryHelper30000"]["1"], 0, name)
            self.assertEqual(sc["var59WriteCounts"]["roots"]["1"], 0, name)

    def test_baseline_lifecycle_and_round_states(self):
        sc = self.sc["baseline_idle"]
        self.assertEqual(sc["rs2FirstFrame"], 311)
        self.assertEqual(sc["roundStateRanges"], [
            {"state": 0, "first": 0, "last": 1, "count": 2},
            {"state": 1, "first": 2, "last": 310, "count": 309},
            {"state": 2, "first": 311, "last": 329, "count": 19},
        ])
        for seat, hid in (("h30000", None), ("h7600", None)):
            for row in sc["primaryHelpers"][seat]:
                if seat == "h30000":
                    self.assertEqual(row["createdFrame"], 0)
                    self.assertEqual(row["cmdInitFrame"], 0)
                    self.assertTrue(row["cmdInitOwn"])
                    self.assertTrue(row["ownBufferObserved"])
                    self.assertEqual(row["kc"], 9)
                    self.assertEqual(row["pMove"], 2147483647)
                    self.assertEqual(row["sMove"], 2147483647)
                    self.assertEqual(row["var59Writes"], [])
                    self.assertEqual(row["rootSyncWrites"], [])
                    self.assertEqual(row["destroyCalls"], [])
                    self.assertIsNone(row["removedFrame"])
                else:
                    self.assertEqual(row["createdFrame"], 0)
                    self.assertEqual(row["cmdInitFrame"], 0)
                    self.assertTrue(row["ownBufferObserved"])
                    self.assertEqual([(d["f"], d["accepted"]) for d in row["destroyCalls"]], [(303, True)])
                    self.assertEqual(row["removedFrame"], 303)
        self.assertEqual(len(sc["primaryHelpers"]["h30000"]), 2)
        self.assertEqual(len(sc["primaryHelpers"]["h7600"]), 2)
        self.assertFalse(sc["ghostCycle"]["observed"])
        self.assertEqual(sc["pauseWindows"], [])
        self.assertEqual(sc["hitPauseWindows"], [])
        # Frame 311 is the first RoundState 2 tick; roots are in state 0, helpers alive.
        f311 = find_frame(sc, 311)
        self.assertEqual(f311["rs"], 2)
        self.assertEqual(f311["intro"], 0)
        self.assertEqual([r["st"] for r in f311["roots"]], [0, 0])

    def test_press_c_p1_ordering_and_ghost_cycle(self):
        sc = self.sc["press_c_rs2_p1"]
        self.assertEqual(sc["rs2FirstFrame"], 311)
        self.assertEqual(sc["inputWindowsObserved"],
                         [{"seat": 1, "buttons": ["c"], "first": 314, "last": 315, "count": 2}])
        p1 = next(h for h in sc["primaryHelpers"]["h30000"] if h["p"] == 1)
        p2 = next(h for h in sc["primaryHelpers"]["h30000"] if h["p"] == 2)
        self.assertEqual([(w["f"], w["old"], w["new"], w["state"], w["minus"]) for w in p1["var59Writes"]],
                         [(314, 0, -1, 30000, 0)])
        self.assertEqual([(w["f"], w["old"], w["new"]) for w in p1["rootSyncWrites"]],
                         [(315, 0, -1)])
        self.assertEqual([(d["f"], d["accepted"]) for d in p1["destroyCalls"]], [(316, True)])
        self.assertEqual(p1["removedFrame"], 316)
        self.assertEqual(p2["var59Writes"], [])
        self.assertEqual(p2["rootSyncWrites"], [])
        self.assertIsNone(p2["removedFrame"])
        g = sc["ghostCycle"]
        self.assertTrue(g["observed"])
        self.assertEqual(g["first_spawn_frame"], 316)
        self.assertEqual(g["parent_helper_ids"], [99999])
        self.assertTrue(g["same_frame_remove_all"])
        self.assertEqual(g["total_spawns"], 10)
        # Event order at frame 314-316: helper write, root sync, destroy/remove.
        seq = [(e["f"], e["k"], e.get("role"), e.get("h")) for e in sc["events"]
               if e["f"] in (314, 315, 316) and e["k"] in ("varset59", "destroyself_call", "char_remove")]
        self.assertEqual(seq[:4], [
            (314, "varset59", "helper", 30000),
            (315, "varset59", "root", 0),
            (316, "destroyself_call", "helper", 30000),
            (316, "char_remove", "helper", 30000),
        ])
        f314 = find_frame(sc, 314)
        self.assertEqual(f314["inj"]["p1"], "c")
        self.assertEqual(f314["roots"][0]["v59"], 0)
        f315 = find_frame(sc, 315)
        self.assertEqual(f315["roots"][0]["v59"], 0)
        self.assertEqual(helper_at(f315, 30000, 1)["v59"], -1)
        self.assertEqual(f315["runOrder"][0], "p1/h30000#61")
        self.assertEqual(f315["runOrder"][2], "p1/root#56")
        f317 = find_frame(sc, 317)
        self.assertEqual(f317["roots"][0]["v59"], -1)
        self.assertEqual(f317["roots"][0]["st"], 762)
        self.assertEqual(f317["roots"][0]["keys"], [-1, -317, -317])

    def test_press_z_p2_symmetric_but_same_frame_destroy(self):
        sc = self.sc["press_z_rs2_p2"]
        p1 = next(h for h in sc["primaryHelpers"]["h30000"] if h["p"] == 1)
        p2 = next(h for h in sc["primaryHelpers"]["h30000"] if h["p"] == 2)
        self.assertEqual(p1["var59Writes"], [])
        self.assertEqual(p2["var59Writes"][0]["f"], 314)
        self.assertEqual(p2["var59Writes"][0]["new"], -1)
        self.assertEqual([(w["f"], w["old"], w["new"]) for w in p2["rootSyncWrites"]],
                         [(315, 0, -1)])
        self.assertEqual([(d["f"], d["accepted"]) for d in p2["destroyCalls"]], [(315, True)])
        self.assertEqual(p2["removedFrame"], 315)
        self.assertEqual(sc["ghostCycle"]["first_spawn_frame"], 315)
        self.assertEqual(sc["ghostCycle"]["parent_helper_ids"], [99999])
        f315 = find_frame(sc, 315)
        self.assertEqual(f315["roots"][1]["st"], 250)
        self.assertEqual(f315["roots"][1]["v59"], 0)
        self.assertEqual(f315["roots"][1]["keys"], [-315, 1, -315])
        self.assertEqual(helper_at(f315, 30000, 2)["v59"], -1)
        f316 = find_frame(sc, 316)
        self.assertIsNone(helper_at(f316, 30000, 2))
        self.assertEqual(f316["roots"][1]["v59"], -1)

    def test_both_press_s_during_intro(self):
        sc = self.sc["both_press_s_intro"]
        self.assertEqual(sc["rs2FirstFrame"], 201)
        self.assertEqual([(r["state"], r["first"], r["last"]) for r in sc["roundStateRanges"]],
                         [(0, 0, 1), (1, 2, 200), (2, 201, 205)])
        p1 = next(h for h in sc["primaryHelpers"]["h30000"] if h["p"] == 1)
        p2 = next(h for h in sc["primaryHelpers"]["h30000"] if h["p"] == 2)
        self.assertEqual([(w["f"], w["old"], w["new"]) for w in p1["var59Writes"]],
                         [(8, 0, -1), (9, -1, -1)])
        self.assertEqual([(w["f"], w["old"], w["new"]) for w in p2["var59Writes"]],
                         [(12, 0, -1), (13, -1, -1)])
        self.assertEqual([(w["f"], w["old"], w["new"]) for w in p1["rootSyncWrites"]], [(8, 0, -1)])
        self.assertEqual([(w["f"], w["old"], w["new"]) for w in p2["rootSyncWrites"]], [(12, 0, -1)])
        self.assertEqual(p1["removedFrame"], 9)
        self.assertEqual(p2["removedFrame"], 13)
        h7600p1 = next(h for h in sc["primaryHelpers"]["h7600"] if h["p"] == 1)
        h7600p2 = next(h for h in sc["primaryHelpers"]["h7600"] if h["p"] == 2)
        self.assertEqual([(d["f"], d["accepted"]) for d in h7600p1["destroyCalls"]], [(8, True)])
        self.assertEqual([(d["f"], d["accepted"]) for d in h7600p2["destroyCalls"]], [(12, True)])
        self.assertEqual(h7600p1["removedFrame"], 8)
        self.assertEqual(h7600p2["removedFrame"], 12)
        self.assertEqual(sc["inputWindowsObserved"], [
            {"seat": 1, "buttons": ["s"], "first": 8, "last": 9, "count": 2},
            {"seat": 2, "buttons": ["s"], "first": 12, "last": 13, "count": 2},
        ])
        g = sc["ghostCycle"]
        self.assertTrue(g["observed"])
        self.assertEqual(g["parent_helper_ids"], [99999])
        self.assertEqual(g["first_spawn_frame"], 9)
        self.assertEqual(g["total_spawns"], 390)
        self.assertTrue(g["same_frame_remove_all"])
        # P2 exits intro state before P1 because P2 uses shorter intro animation 191.
        f164 = find_frame(sc, 164)
        self.assertEqual([r["st"] for r in f164["roots"]], [192, 0])
        f195 = find_frame(sc, 195)
        self.assertEqual([r["st"] for r in f195["roots"]], [0, 0])
        f201 = find_frame(sc, 201)
        self.assertEqual(f201["rs"], 2)
        self.assertEqual(f201["intro"], 0)

    def test_prehold_c_and_z_from_frame_zero(self):
        c = self.sc["prehold_c_from_frame0_p1"]
        self.assertEqual([(r["state"], r["first"], r["last"]) for r in c["roundStateRanges"]],
                         [(0, 0, 1), (1, 2, 11)])
        p1 = next(h for h in c["primaryHelpers"]["h30000"] if h["p"] == 1)
        self.assertEqual([(w["f"], w["old"], w["new"]) for w in p1["var59Writes"]],
                         [(1, 0, -1), (2, -1, -1)])
        self.assertEqual([(w["f"], w["old"], w["new"]) for w in p1["rootSyncWrites"]], [(1, 0, -1)])
        self.assertEqual([(d["f"], d["accepted"]) for d in p1["destroyCalls"]], [(2, True)])
        self.assertEqual(p1["removedFrame"], 2)
        self.assertEqual(c["ghostCycle"]["parent_helper_ids"], [7600])
        self.assertEqual(c["ghostCycle"]["first_spawn_frame"], 2)
        f0 = find_frame(c, 0)
        self.assertEqual(f0["inj"]["p1"], "c")
        self.assertEqual(f0["helpers"], [])
        f1 = find_frame(c, 1)
        self.assertTrue(helper_at(f1, 30000, 1)["cmd"])
        self.assertTrue(helper_at(f1, 30000, 1)["ownBuf"])
        self.assertEqual(f1["roots"][0]["v59"], 0)
        self.assertEqual(f1["roots"][0]["st"], 190)
        self.assertEqual(f1["roots"][0]["keys"], [1, -1, -1])
        f2 = find_frame(c, 2)
        self.assertEqual(f2["rs"], 1)
        self.assertEqual(f2["roots"][0]["v59"], -1)
        self.assertEqual(f2["roots"][0]["st"], 192)
        self.assertEqual(f2["roots"][0]["keys"], [2, -2, -2])
        z = self.sc["prehold_z_from_frame0_p2"]
        zp2 = next(h for h in z["primaryHelpers"]["h30000"] if h["p"] == 2)
        self.assertEqual([(w["f"], w["old"], w["new"]) for w in zp2["var59Writes"]],
                         [(1, 0, -1), (2, -1, -1)])
        self.assertEqual([(w["f"], w["old"], w["new"]) for w in zp2["rootSyncWrites"]], [(1, 0, -1)])
        self.assertEqual(zp2["removedFrame"], 2)
        self.assertEqual(z["ghostCycle"]["parent_helper_ids"], [7600])
        zp1 = next(h for h in z["primaryHelpers"]["h30000"] if h["p"] == 1)
        self.assertEqual(zp1["var59Writes"], [])
        f2z = find_frame(z, 2)
        self.assertEqual(f2z["roots"][1]["keys"], [-2, 2, -2])

    def test_hold_c_from_frame5_during_intro(self):
        sc = self.sc["hold_c_from_frame5_p1"]
        p1 = next(h for h in sc["primaryHelpers"]["h30000"] if h["p"] == 1)
        self.assertEqual([(w["f"], w["old"], w["new"]) for w in p1["var59Writes"]],
                         [(5, 0, -1), (6, -1, -1)])
        self.assertEqual([(w["f"], w["old"], w["new"]) for w in p1["rootSyncWrites"]], [(5, 0, -1)])
        self.assertEqual([(d["f"], d["accepted"]) for d in p1["destroyCalls"]], [(6, True)])
        self.assertEqual(p1["removedFrame"], 6)
        self.assertEqual(sc["ghostCycle"]["parent_helper_ids"], [7600])
        self.assertEqual(sc["inputWindowsObserved"][0]["first"], 5)
        f6 = find_frame(sc, 6)
        self.assertEqual(f6["roots"][0]["keys"], [1, -6, -6])
        self.assertEqual(f6["roots"][0]["v59"], -1)
        self.assertEqual(helper_at(f6, 30000, 1)["act"].get("hold_group"), 1)

    def test_pause_sctrl_delays_root_sync_only(self):
        sc = self.sc["pause_press_c"]
        self.assertEqual(sc["rs2FirstFrame"], 311)
        self.assertEqual(sc["pauseWindows"], [{
            "first": 316, "last": 327, "count": 12, "peakPausetime": 12,
            "rootPausedSeats": [1, 2], "primaryHelper30000PausedSeats": [],
        }])
        p1 = next(h for h in sc["primaryHelpers"]["h30000"] if h["p"] == 1)
        self.assertEqual([(w["f"], w["old"], w["new"]) for w in p1["var59Writes"]], [(317, 0, -1)])
        self.assertEqual([(w["f"], w["old"], w["new"]) for w in p1["rootSyncWrites"]], [(328, 0, -1)])
        self.assertEqual([(d["f"], d["accepted"]) for d in p1["destroyCalls"]], [(329, True)])
        self.assertEqual(p1["removedFrame"], 329)
        self.assertEqual(sc["ghostCycle"]["first_spawn_frame"], 329)
        f317 = find_frame(sc, 317)
        self.assertEqual(f317["pt"], 11)
        self.assertTrue(f317["roots"][0]["pause"])
        self.assertFalse(helper_at(f317, 30000, 1)["pause"])
        self.assertEqual(helper_at(f317, 30000, 1)["pMove"], 2147483646)
        self.assertEqual(f317["inj"]["p1"], "c")
        f318 = find_frame(sc, 318)
        h318 = helper_at(f318, 30000, 1)
        self.assertEqual(h318["v59"], -1)
        self.assertEqual(h318["pMove"], 2147483645)
        self.assertEqual(h318["act"].get("single_c"), 1)
        self.assertEqual(h318["act"].get("press_group"), 1)
        self.assertEqual(h318["act"].get("hold_group"), 1)
        f328 = find_frame(sc, 328)
        self.assertEqual(f328["pt"], 0)
        self.assertEqual(f328["roots"][0]["v59"], 0)
        self.assertTrue(f328["roots"][0]["pause"])
        self.assertEqual(helper_at(f328, 30000, 1)["v59"], -1)
        f329 = find_frame(sc, 329)
        self.assertFalse(f329["roots"][0]["pause"])
        self.assertEqual(f329["roots"][0]["v59"], -1)
        self.assertEqual(helper_at(f329, 30000, 1)["v59"], -1)
        f330 = find_frame(sc, 330)
        self.assertEqual(f330["roots"][0]["v59"], -1)
        self.assertIsNone(helper_at(f330, 30000, 1))
        # ghost spawned by helper 99999 is removed in the same frame
        self.assertEqual(sc["ghostCycle"]["parent_helper_ids"], [99999])

    def test_hitpause_root_sync_runs_with_root_attacker_pause(self):
        sc = self.sc["hitpause_attack_then_c"]
        self.assertEqual(sc["hitPauseWindows"], [{
            "seat": 1, "first": 319, "last": 329, "count": 11, "peakHitPause": 11,
        }])
        self.assertEqual(sc["assertWindowsObserved"],
                         [{"seat": 1, "buttons": ["a"], "first": 314, "last": 314, "count": 1}])
        self.assertEqual(sc["inputWindowsObserved"],
                         [{"seat": 1, "buttons": ["c"], "first": 321, "last": 322, "count": 2}])
        p1 = next(h for h in sc["primaryHelpers"]["h30000"] if h["p"] == 1)
        self.assertEqual([(w["f"], w["old"], w["new"]) for w in p1["var59Writes"]], [(321, 0, -1)])
        self.assertEqual([(w["f"], w["old"], w["new"]) for w in p1["rootSyncWrites"]], [(322, 0, -1)])
        self.assertEqual([(d["f"], d["accepted"]) for d in p1["destroyCalls"]], [(322, True)])
        self.assertEqual(p1["removedFrame"], 322)
        f314 = find_frame(sc, 314)
        self.assertEqual(f314["assert"]["p1"], "a")
        self.assertEqual(f314["inj"]["p1"], "")
        f315 = find_frame(sc, 315)
        self.assertEqual(f315["roots"][0]["st"], 235)
        f319 = find_frame(sc, 319)
        self.assertEqual(f319["roots"][0]["hitP"], 11)
        self.assertEqual(f319["roots"][1]["st"], 5000)
        self.assertEqual(f319["roots"][1]["hitP"], 0)
        self.assertEqual(f319["roots"][1]["shk"], 13)
        f321 = find_frame(sc, 321)
        self.assertEqual(f321["roots"][0]["hitP"], 9)
        self.assertEqual(f321["inj"]["p1"], "c")
        f322 = find_frame(sc, 322)
        self.assertEqual(f322["roots"][0]["hitP"], 8)
        self.assertEqual(f322["roots"][0]["st"], 235)
        self.assertEqual(f322["roots"][0]["stt"], 5)
        self.assertEqual(f322["roots"][0]["v59"], 0)
        h322 = helper_at(f322, 30000, 1)
        self.assertEqual(h322["v59"], -1)
        self.assertEqual(h322["act"].get("single_c"), 1)
        self.assertEqual(h322["act"].get("press_group"), 1)
        self.assertEqual(h322["act"].get("hold_group"), 1)
        # frame 323 shows root sync completed during hitpause (hitP=7, root v59=-1)
        f323 = find_frame(sc, 323)
        self.assertEqual(f323["roots"][0]["hitP"], 7)
        self.assertEqual(f323["roots"][0]["v59"], -1)
        self.assertIsNone(helper_at(f323, 30000, 1))
        # after hitpause ends, root state time resumes advancing
        f330 = find_frame(sc, 330)
        self.assertEqual(f330["roots"][0]["hitP"], 0)
        self.assertEqual(f330["roots"][0]["stt"], 5)
        f331 = find_frame(sc, 331)
        self.assertEqual(f331["roots"][0]["stt"], 6)
        self.assertEqual(sc["ghostCycle"]["first_spawn_frame"], 322)
        self.assertTrue(sc["ghostCycle"]["same_frame_remove_all"])


def _mk_trace(f, rs, actors, pt=0, inp=None, ass=None, intro=0, seq=0):
    return {
        "rec": "trace", "seq": seq, "frame": f, "phase": "before-command",
        "roundState": rs, "intro": intro, "tickCount": f, "matchTime": f,
        "pausetime": pt, "supertime": 0, "pauseEndCmd": 0, "superEndCmd": 0,
        "inj": inp or {"p1": "", "p2": ""}, "assert": ass or {"p1": "", "p2": ""},
        "actors": actors,
    }


def _root(seat, st=0, v59=0, keys=None):
    return {
        "p": seat, "role": "root", "idx": 0, "id": 50 + seat, "hId": 0, "state": st,
        "st": 1, "minus": 0, "var59": v59, "pause": False, "hitP": 0, "shake": 0,
        "pMove": 0, "sMove": 0, "csD": False, "ctrl": True, "cmd": True,
        "life": 1000, "keys": keys or [0, 0, 0], "g": [0] * 26, "ownCmd": False, "ownBuf": False,
    }


def _helper(seat, hid, idx, ident, st=30000, v=0, own_buf=True, act=None):
    g = [0] * 26
    if act:
        for label, count in act.items():
            i = analysis.LABELS.index(label)
            g[2 * i] = count
    return {
        "p": seat, "role": "helper", "idx": idx, "id": ident, "hId": hid, "state": st,
        "st": 1, "minus": 0, "var59": v, "pause": False, "hitP": 0, "shake": 0,
        "pMove": 2147483647 if hid == 30000 else 0, "sMove": 2147483647, "csD": False,
        "ctrl": False, "cmd": True, "life": 1000, "keys": [0, 0, 0], "g": g,
        "ownCmd": own_buf, "ownBuf": own_buf, "kc": 9, "rootVar59": 0,
    }


def _event(f, s, kind, actor=None, **kw):
    d = {"rec": "event", "seq": s, "frame": f, "phase": "after-command",
         "roundState": 2, "tickCount": f, "kind": kind}
    if actor is not None:
        d["actor"] = actor
    d.update(kw)
    return d


class AnalyzerUnitTests(unittest.TestCase):
    def test_synthetic_analyzer_primary_ghost_and_sanitization(self):
        root1 = _root(1)
        root2 = _root(2)
        h1 = _helper(1, 30000, 4, 61)
        h2 = _helper(2, 30000, 4, 65)
        recs = [
            {"rec": "start", "seq": 1, "frame": 0},
            _mk_trace(0, 0, [root1, root2]),
            _event(0, 2, "helper_create", root1, helper={"p": 1, "id": 61, "hId": 30000, "idx": 4, "state": 30000, "var59": 0, "cmd": False}, kc=9, pauseMove=2147483647, superMove=2147483647),
            _event(0, 3, "helper_create", root2, helper={"p": 2, "id": 65, "hId": 30000, "idx": 4, "state": 30000, "var59": 0, "cmd": False}, kc=9, pauseMove=2147483647, superMove=2147483647),
            _event(0, 4, "cmd_init", h1, own=True),
            _event(1, 5, "varset59", h1, op="set", old=0, new=-1, **{"in": -1}),
            _event(1, 6, "varset59", root1, op="set", old=0, new=-1, **{"in": -1}),
            _event(1, 7, "round_state", None, old=0, new=1, intro=4),
            _event(1, 8, "round_state2_first", None, intro=0),
            _event(2, 9, "destroyself_call", h1, accepted=True, csDestroyAfter=True, caller=h1),
            _event(2, 10, "char_remove", h1),
            _event(2, 11, "helper_create", h1, helper={"p": 1, "id": 72, "hId": 30000, "idx": 4, "state": 30000, "var59": 0, "cmd": False}, kc=9, pauseMove=2147483647, superMove=2147483647),
            _event(2, 12, "destroyself_call", {"p": 1, "role": "helper", "id": 72, "hId": 30000, "idx": 4, "state": 30000, "st": 1, "minus": 0, "var59": 0, "pause": False, "hitP": 0, "pMove": 2147483647, "sMove": 2147483647, "csD": True, "ctrl": False, "cmd": False}, accepted=True, csDestroyAfter=True),
            _event(2, 13, "char_remove", {"p": 1, "role": "helper", "id": 72, "hId": 30000, "idx": 4, "state": 30000, "st": 1, "minus": 1, "var59": 0, "pause": False, "hitP": 0, "pMove": 2147483647, "sMove": 2147483647, "csD": True, "ctrl": False, "cmd": False}),
            _mk_trace(1, 1, [root1, root2, _helper(1, 30000, 4, 61), _helper(2, 30000, 4, 65)]),
            _mk_trace(2, 2, [root1, root2, _helper(1, 30000, 4, 61)]),
            {"rec": "done", "seq": 20, "frame": 2, "rs2FirstFrame": 1},
        ]
        sc = {"name": "synthetic", "maxFrames": 3, "purpose": "unit", "fighters": ["terry", "terry"]}
        out = analysis.analyze_scenario(recs, sc)
        self.assertEqual(out["rs2FirstFrame"], 1)
        self.assertEqual([(r["state"], r["first"], r["last"]) for r in out["roundStateRanges"]],
                         [(0, 0, 0), (1, 1, 1), (2, 2, 2)])
        p1 = next(h for h in out["primaryHelpers"]["h30000"] if h["p"] == 1)
        self.assertEqual([(w["f"], w["old"], w["new"]) for w in p1["var59Writes"]], [(1, 0, -1)])
        self.assertEqual([(w["f"], w["old"], w["new"]) for w in p1["rootSyncWrites"]], [(1, 0, -1)])
        self.assertEqual(p1["removedFrame"], 2)
        self.assertTrue(p1["cmdInitOwn"])
        self.assertTrue(p1["ownBufferObserved"])
        g = out["ghostCycle"]
        self.assertTrue(g["observed"])
        self.assertEqual(g["total_spawns"], 1)
        self.assertEqual(g["total_removes"], 1)
        self.assertEqual(g["parent_helper_ids"], [30000])
        self.assertTrue(g["same_frame_remove_all"])
        self.assertEqual(out["var59WriteCounts"]["primaryHelper30000"]["-1"], 1)
        self.assertEqual(out["var59WriteCounts"]["roots"]["-1"], 1)
        self.assertFalse(out["var59WriteCounts"]["positivePlus1Observed"])
        # Ghost events are summarized, not duplicated into retained events.
        self.assertFalse(any(e.get("id") == 72 for e in out["events"]))
        self.assertEqual(analysis.check_sanitized(out), [])
        bad = json.loads(json.dumps(out))
        bad["note"] = "path C:/Users/x/terry.zip"
        self.assertTrue(analysis.check_sanitized(bad))
        bad2 = {"note": "\u4e2d"}
        self.assertTrue(analysis.check_sanitized(bad2))

    def test_parse_command_sections_synthetic(self):
        text = "\n".join([
            "[Command]",
            'name = "alpha"',
            'command = "a"',
            "",
            "[Command]",
            'name = "beta" ; comment',
            'command = "/$F" ; comment',
            "",
            "[Remap]",
            "x = x",
        ])
        secs = analysis.parse_command_sections(text)
        self.assertEqual(secs, [
            {"line": 1, "name": "alpha", "command": "a"},
            {"line": 5, "name": "beta", "command": "/$F"},
        ])


class PatchIntegrityTests(unittest.TestCase):
    def test_patch_targets_pinned_blobs_and_only_observation_hooks(self):
        patch = (TOOLS / "instrumentation.patch").read_text(encoding="utf-8")
        self.assertIn("index 82c17cfd", patch)  # char.go pinned blob prefix
        self.assertIn("index f8e6981c", patch)  # bytecode.go
        self.assertIn("index 68f7f0be", patch)  # input.go
        self.assertIn("index 3d1adce4", patch)  # system.go
        self.assertEqual(patch.count("diff --git "), 4)
        added = [line[1:] for line in patch.splitlines() if line.startswith("+") and not line.startswith("+++")]
        removed = [line[1:] for line in patch.splitlines() if line.startswith("-") and not line.startswith("---")]
        self.assertLessEqual(len(added), 40)
        self.assertLessEqual(len(removed), 4)
        allowed_fragments = (
            "r19q", "researchTrace", "researchEnd", "researchInput",
            "res := crun.destroySelf", "return res && self",
            "if i == 59", "oldV", "old59", "cnsvar[59]",
            "r19qEventVar", "r19qEventHelper", "r19qEventDestroy",
            "r19qEventChar", "r19qEventCmd", "r19qBeginTick", "r19qTrace",
            "r19qFrameEnd", "r19qInjectInput",
            "first <= 59 && last >= 59",
        )
        for line in added:
            compact = line.strip()
            if compact in ("{", "}"):
                continue
            self.assertTrue(any(frag in line for frag in allowed_fragments), repr(line))
        probe = (TOOLS / "r19q_probe.go").read_text(encoding="utf-8")
        self.assertIn("func r19qBeginTick()", probe)
        self.assertIn("func r19qEventVarSet59", probe)
        self.assertIn("func r19qEventHelperCreate", probe)
        self.assertIn("func r19qEventDestroySelf", probe)
        self.assertIn("func r19qEventCharRemove", probe)
        self.assertIn("func r19qInjectInput", probe)


class EnvironmentReproductionTests(unittest.TestCase):
    def test_archive_name_map_contract_and_no_private_name_leak(self):
        archive = env_any("R19R_ARCHIVE", "R19C_TERRY_ZIP")
        if not archive or not Path(archive).is_file():
            self.skipTest("archive env not set")
        names = analysis.extract_name_map(archive)
        self.assertEqual(sorted(names), sorted(analysis.LABELS))
        for label in analysis.LABELS:
            raw = names[label]
            if label in ("press_group", "hold_group", "aux_c_slash", "aux_z_slash",
                         "pair_z_group", "pair_c_group"):
                self.assertNotEqual(raw, "c")
            if label in ("press_group", "hold_group", "aux_c_slash", "aux_z_slash"):
                self.assertTrue(raw.isascii())
        committed = [EVID, TOOLS / "r19q_probe.go", TOOLS / "instrumentation.patch",
                     TOOLS / "scenarios.json", TOOLS / "helper30000_trace_analysis.py",
                     TOOLS / "helper30000_live_replay.py", TOOLS / "test_helper30000_live_audit.py"]
        if MD.is_file():
            committed.append(MD)
        for p in (TOOLS / "fixtures").glob("*"):
            committed.append(p)
        leak_targets = []
        for label, raw in names.items():
            if label == "single_start":
                continue  # public English word used as ordinary prose elsewhere
            if len(raw) > 1 or not raw.isascii():
                leak_targets.append((label, raw))
        for p in committed:
            text = p.read_text(encoding="utf-8", errors="replace")
            for label, raw in leak_targets:
                with self.subTest(path=p.name, label=label):
                    self.assertNotIn(raw, text)

    def test_full_suite_regeneration_byte_identical(self):
        runtime = env_any("R19R_RUNTIME")
        archive = env_any("R19R_ARCHIVE", "R19C_TERRY_ZIP")
        if not runtime or not archive or not Path(runtime).is_dir() or not Path(archive).is_file():
            self.skipTest("probe runtime or archive env not set")
        with tempfile.TemporaryDirectory(prefix="r19r_reg_") as td:
            out = Path(td) / "evidence.json"
            cmd = [sys.executable, "-B", str(TOOLS / "helper30000_live_replay.py"),
                   "--runtime", runtime, "--archive", archive, "--raw-dir", td,
                   "--output", str(out), "--timeout", "120"]
            dll = env_any("R19R_DLL_DIR")
            if dll:
                cmd.extend(["--dll-dir", dll])
            proc = subprocess.run(cmd, cwd=str(ROOT), capture_output=True, text=True, timeout=600)
            self.assertEqual(proc.returncode, 0, proc.stdout[-1000:] + "\n" + proc.stderr[-1000:])
            got = out.read_bytes().replace(b"\r\n", b"\n")
            want = EVID.read_bytes().replace(b"\r\n", b"\n")
            self.assertEqual(got, want, "regenerated evidence differs from committed bytes")


if __name__ == "__main__":
    unittest.main()
