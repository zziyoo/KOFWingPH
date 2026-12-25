#!/usr/bin/env python3
"""Independent regression tests for the R19T State 30000 guard audit.

Run from repository root:
  python -B -m unittest tools.R19T_State30000GuardAudit.test_state30000_guard_audit -v

Static evidence, parser, anchor and sanitization tests always run.
Environment-gated tests require:
  R19T_ARCHIVE / R19C_TERRY_ZIP : authorized archive path (read only, never committed)
  R19T_REF_SOURCE / R19C_REF_SOURCE : clean pinned Ikemen-GO source tree (5dac5caf)
  R19T_RUNTIME : disposable instrumented runtime built with instrumentation.patch
  R19T_DLL_DIR (optional) : directory with runtime DLLs
"""
from __future__ import annotations

import hashlib
import json
import os
import subprocess
import sys
import tempfile
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
TOOLS = ROOT / "tools" / "R19T_State30000GuardAudit"
DOCS = ROOT / "docs" / "r19t"
CORPUS = DOCS / "state30000-guard-corpus-evidence.json"
LIVE = DOCS / "state30000-guard-live-evidence.json"
MD = ROOT / "docs" / "R19T_STATE30000_GUARD_AUDIT.md"
R19S_LIVE = ROOT / "docs" / "r19s" / "parent-helper-live-evidence.json"
R19S_MD = ROOT / "docs" / "R19S_PARENT_HELPER_LIFECYCLE_AUDIT.md"
sys.path.insert(0, str(TOOLS))
import state30000_guard_corpus_audit as corpus  # noqa: E402


def env_any(*names):
    for n in names:
        v = os.environ.get(n)
        if v:
            return v
    return None


def sha256_file(p: Path) -> str:
    h = hashlib.sha256()
    with p.open("rb") as f:
        for chunk in iter(lambda: f.read(65536), b""):
            h.update(chunk)
    return h.hexdigest()


def load_corpus():
    return json.loads(CORPUS.read_text(encoding="utf-8"))


def load_live():
    return json.loads(LIVE.read_text(encoding="utf-8"))


def scenario(live, name):
    return live["scenarios"][name]


def root_obs(s, p):
    for r in s["rootObservations"]:
        if r["p"] == p:
            return r
    raise AssertionError("root p%d not found" % p)


def scope_actor(s, p, role, h):
    for x in s["scopeSummary"]:
        if x["p"] == p and x["role"] == role and x.get("h") == h:
            return x
    raise AssertionError("scope actor p%s %s h%s not found" % (p, role, h))


class SanitizationTests(unittest.TestCase):
    def test_committed_files_pure_ascii_and_no_local_paths(self):
        files = [CORPUS, LIVE, TOOLS / "r19t_probe.go", TOOLS / "instrumentation.patch",
                 TOOLS / "scenarios.json", TOOLS / "state30000_guard_live_replay.py",
                 TOOLS / "state30000_guard_corpus_audit.py"]
        files.extend(sorted((TOOLS / "fixtures").glob("*")))
        if MD.is_file():
            files.append(MD)
        forbidden = ("c:/users", "c://users", "/users/", "/home/", "32360",
                     "local-mugen", "terry.zip", "desktop/newkof", "build/isolated")
        for p in files:
            with self.subTest(path=p.name):
                raw = p.read_bytes()
                self.assertFalse(any(b >= 128 for b in raw), "non-ASCII byte in " + p.name)
                low = raw.decode("utf-8").lower()
                for tok in forbidden:
                    self.assertNotIn(tok, low, "%s leaked in %s" % (tok, p.name))

    def test_live_evidence_has_no_private_source_fields(self):
        live = load_live()
        bad = {"name", "command", "rawName", "rawCommand"}

        def walk(node):
            if isinstance(node, dict):
                for k, v in node.items():
                    self.assertNotIn(k, bad)
                    walk(v)
            elif isinstance(node, list):
                for v in node:
                    walk(v)

        walk(live["scenarios"])

    def test_hashes_match_tool_files(self):
        live = load_live()
        self.assertEqual(live["probeSourceSha256"], sha256_file(TOOLS / "r19t_probe.go"))
        self.assertEqual(live["instrumentationPatchSha256"], sha256_file(TOOLS / "instrumentation.patch"))
        self.assertEqual(live["scenariosSha256"], sha256_file(TOOLS / "scenarios.json"))
        self.assertEqual(live["archiveSha256"], load_corpus()["archiveSha256"])
        self.assertEqual(live["referenceEngineCommit"], load_corpus()["referenceEngineCommit"])

    def test_r19s_report_home_counts_corrected_against_json(self):
        live = json.loads(R19S_LIVE.read_text(encoding="utf-8"))
        ghost_total = sum(s["ghostCycles"]["total"] for s in live["scenarios"].values())
        primary_births = sum(len(s["primary30000"]) for s in live["scenarios"].values())
        primary_writes = sum(s["var59WriteCounts"]["primary30000"] for s in live["scenarios"].values())
        self.assertEqual(ghost_total, 1258)
        self.assertEqual(primary_births, 13)
        self.assertEqual(primary_writes, 8)
        md = R19S_MD.read_text(encoding="utf-8")
        self.assertNotIn("1,216 instances", md)
        self.assertNotIn("primary 30000: 8 instances", md)
        self.assertIn("1,258 instances", md)
        self.assertIn("13 births", md)
        self.assertIn("8 primary 30000 `var(59)` write events", md)
        self.assertIn("13 root-created primary births", md)


class CorpusEvidenceTests(unittest.TestCase):
    def test_state30000_controller_sequence(self):
        c = load_corpus()
        st = c["state30000"]
        self.assertEqual(st["headerLine"], 2712)
        self.assertEqual(st["controllerCount"], 7)
        seq = [(x["order"], x["line"], x["type"]) for x in st["controllers"]]
        self.assertEqual(seq, [
            (0, 2717, "selfstate"),
            (1, 2722, "assertspecial"),
            (2, 2727, "hitby"),
            (3, 2733, "attackdist"),
            (4, 2738, "varset"),
            (5, 2754, "varset"),
            (6, 2762, "destroyself"),
        ])

    def test_hitby_exact_trigger_mask_and_compiler_model(self):
        c = load_corpus()
        h = c["hitByAudit"]
        self.assertEqual((h["order"], h["line"], h["type"]), (2, 2727, "hitby"))
        self.assertTrue(h["triggerAlwaysTrue"])
        self.assertEqual(h["trigger"]["triggerLineCount"], 1)
        self.assertEqual(h["trigger"]["triggerTexts"], ["1"])
        self.assertFalse(h["trigger"]["triggerAllPresent"])
        self.assertEqual(h["legacyKeysPresent"], ["value", "value2"])
        self.assertTrue(h["legacyValuesEmpty"])
        self.assertEqual(h["newSyntaxKeysPresent"], [])
        self.assertFalse(h["timeParamPresent"])
        self.assertFalse(h["redirectIdPresent"])
        self.assertFalse(h["ignoreHitPausePresent"])
        cm = h["compilerModel"]
        self.assertEqual(cm["slot"], 0)
        self.assertEqual(cm["attrMask"], 0)
        self.assertTrue(cm["value2Processed"] is False)
        self.assertEqual(cm["time"], 1)
        self.assertFalse(cm["not"])
        self.assertEqual(cm["rawPlayerno"], -1)
        self.assertEqual(cm["storedPlayerno"], -2)
        self.assertEqual(cm["playerid"], -1)
        self.assertFalse(cm["stack"])
        self.assertEqual(cm["clsnGroup"], -1)
        self.assertEqual(cm["clsnIndex"], -1)
        em = h["engineModel"]
        self.assertTrue(em["nonStackSlotBlocksAttack"])
        self.assertIn("attrCheck", em)
        self.assertIn("immune to all HitBy-checked attacks", em["effectiveSemantics"])

    def test_attackdist_exact_trigger_value_and_range_model(self):
        c = load_corpus()
        a = c["attackDistAudit"]
        self.assertEqual((a["order"], a["line"], a["type"]), (3, 2733, "attackdist"))
        self.assertTrue(a["triggerAlwaysTrue"])
        self.assertEqual(a["trigger"]["triggerTexts"], ["1"])
        self.assertEqual(a["paramsPresent"], ["value"])
        self.assertEqual(a["valueRaw"], "0")
        cm = a["compilerModel"]
        self.assertEqual(cm["axesSet"], ["x"])
        self.assertEqual(cm["argCounts"], {"x": 1})
        self.assertEqual(cm["x0"], 0.0)
        self.assertEqual(cm["x1"], "unchanged")
        self.assertEqual(cm["y0y1"], "unchanged")
        self.assertEqual(cm["z0z1"], "unchanged")
        ac = a["archiveConstants"]
        self.assertEqual(ac["attackDist"], 230)
        self.assertEqual(ac["attackDistLine"], 32)
        self.assertEqual(ac["derivedDefaultGuardDist"], [230, 0, 1000, 1000, 4, 4])
        self.assertEqual(ac["afterState30000AttackDist"], [0, 0, 1000, 1000, 4, 4])
        em = a["engineModel"]
        self.assertIn("MT_A", em["consumer"])
        self.assertIn("distX = c.distX(getter, c) * c.facing", em["direction"])
        self.assertIn("proximity guard distance only", em["rangeScope"])

    def test_engine_anchors_and_pinned_blobs(self):
        c = load_corpus()
        a = {k: v["line"] for k, v in c["engineAnchors"].items()}
        self.assertEqual(a["hitByRunSub"], 5468)
        self.assertEqual(a["hitBySlotDefault"], 5469)
        self.assertEqual(a["hitByTimeDefault"], 5471)
        self.assertEqual(a["hitBySetStoredPlayerno"], 5487)
        self.assertEqual(a["hitByCompiler"], 14)
        self.assertEqual(a["hitByLegacyValue"], 75)
        self.assertEqual(a["hitByLegacySlot0"], 77)
        self.assertEqual(a["hitByLegacyValue2Gate"], 82)
        self.assertEqual(a["hitByRequiresAnyParam"], 106)
        self.assertEqual(a["attackDistCompiler"], 3914)
        self.assertEqual(a["attackDistRun"], 11664)
        self.assertEqual(a["attackDistXCase"], 11674)
        self.assertEqual(a["attackDistXAssign"], 11675)
        self.assertEqual(a["stateDefResetGuardDist"], 5417)
        self.assertEqual(a["checkHitBySlotAttrCheck"], 10973)
        self.assertEqual(a["checkHitBySlotScaMatch"], 10974)
        self.assertEqual(a["checkHitBySlotAtkMatch"], 10975)
        self.assertEqual(a["checkHitBySlotAllMatch"], 10992)
        self.assertEqual(a["checkHitByAllSlots"], 10998)
        self.assertEqual(a["checkHitByAllSlotsNonStackFalse"], 11023)
        self.assertEqual(a["actionPrepare"], 12215)
        self.assertEqual(a["hitByTimerDecrement"], 12304)
        self.assertEqual(a["hitByTimerClear"], 12306)
        self.assertEqual(a["stateBlockHitPauseSkip"], 5072)
        self.assertEqual(a["atktmpAssign"], 12921)
        self.assertEqual(a["guardDistanceGate"], 14096)
        self.assertEqual(a["guardDistanceDistX"], 14098)
        self.assertEqual(a["guardDistanceXCheck"], 14103)
        self.assertEqual(a["charListActionLoop"], 14018)
        self.assertEqual(a["charTickCmdAlloc"], 13036)
        self.assertEqual(a["helperInitActionPrepare"], 7263)
        self.assertEqual(c["pinnedEngineBlobs"]["char.go"], "82c17cfd35a9a404979b97f0aa708b10a441e837")
        self.assertEqual(c["pinnedEngineBlobs"]["bytecode.go"], "f8e6981c11a59f191220192473ba185c3e5bb9f1")
        self.assertEqual(c["pinnedEngineBlobs"]["compiler_functions.go"], "59d2e42218b59e916875348ceba8140f5f42ae17")
        cc = c["crossChecks"]
        self.assertEqual(cc["state30000ControllerTypes"], ["selfstate", "assertspecial", "hitby", "attackdist", "varset", "varset", "destroyself"])
        self.assertTrue(cc["hitByOrderBeforeAttackDist"])
        self.assertTrue(cc["hitByAndAttackDistBothTrigger1One"])
        self.assertTrue(cc["attackDistValueIsZero"])


class LiveEvidenceTests(unittest.TestCase):
    def test_scenarios_and_evidence_contract(self):
        live = load_live()
        self.assertEqual(sorted(live["scenarios"]), [
            "birth_dual_no_input", "ghost_prehold_c_p1", "guard_default_control",
            "guard_fixture_attack", "guard_zero_attackdist", "hitby_fixture_empty",
            "hitpause_attack_c", "pause_ghost_rs2", "pause_primary_rs2",
        ])
        self.assertEqual(live["evidenceGrade"]["live"].split()[0], "native-full-engine-measured")
        self.assertEqual(live["referenceEngineCommit"], "5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0")
        self.assertEqual(sum(s["rawRecordCount"] for s in live["scenarios"].values()), 62781)
        self.assertEqual(sum(s["maxFrames"] for s in live["scenarios"].values()), 2364)

    def test_birth_frame_dual_seat(self):
        live = load_live()
        s = scenario(live, "birth_dual_no_input")
        self.assertEqual(len(s["primary30000"]), 2)
        by_p = {r["p"]: r for r in s["primary30000"]}
        self.assertEqual(by_p[1]["createdFrame"], 0)
        self.assertEqual(by_p[2]["createdFrame"], 0)
        self.assertEqual(by_p[1]["facingAtCreate"], 1)
        self.assertEqual(by_p[2]["facingAtCreate"], -1)
        for p in (1, 2):
            r = by_p[p]
            self.assertEqual(r["cmdAtCreate"], False)
            self.assertEqual(r["hitbyAtCreate"], [])
            self.assertEqual(r["guardDistAtCreate"], [0, 0, 0, 0, 0, 0])
            self.assertEqual(r["cmdInitFrames"], [0])
            self.assertEqual(r["cmdInitOwnValues"], [True])
            self.assertEqual(r["hitbyApplyParams"], [[0, True, 0, 1, -1, -1, False, -1, -1, False]])
            self.assertEqual(r["hitbyPrevActiveValues"], [False])
            self.assertEqual(r["birthSnapshot"]["st"], 30000)
            self.assertEqual(r["birthSnapshot"]["cmd"], False)
            self.assertEqual(r["birthSnapshot"]["mt"], "A")
            self.assertEqual(r["birthSnapshot"]["gd"], [0, 0, 1000, 1000, 4, 4])
            self.assertTrue(corpus_has_slot0(r["birthSnapshot"]["hitby"]))
            inv = r["timelineInvariants"]
            self.assertEqual(inv["actionRunFrames"], 8)
            self.assertEqual(inv["actionRunActiveHitby"], 8)
            self.assertEqual(inv["actionRunGuardDistZero"], 8)
            self.assertEqual(inv["actionRunMovetypeA"], 8)
            self.assertEqual(inv["actionRunCmdNil"], 1)
            self.assertEqual(inv["actionRunCmdOwn"], 7)
            self.assertEqual(inv["prepareFrames"], 7)
            self.assertEqual(inv["prepareHitbyCleared"], 7)
            self.assertEqual(inv["prepareHitbyActive"], 0)
            self.assertEqual(inv["endFrames"], 8)
            self.assertEqual(inv["endActiveHitby"], 8)
            self.assertEqual(inv["globalTickCmdOwn"], 8)
            self.assertEqual(inv["actionRunAtktmpOne"], 7)
            shapes = r["attackDistShapes"]
            self.assertIn([["x"], [1], [230, 0, 1000, 1000, 4, 4], [0, 0, 1000, 1000, 4, 4]], shapes)
            self.assertIn([["x"], [1], [0, 0, 1000, 1000, 4, 4], [0, 0, 1000, 1000, 4, 4]], shapes)
        # Root and other archive helpers keep default guard distance and have no HitBy (not=false)
        for p in (1, 2):
            root = scope_actor(s, p, "root", 0)
            self.assertEqual(root["guardDistValues"], [[230, 0, 1000, 1000, 4, 4]])
            self.assertEqual(root["hitbyValues"], [[]])
            self.assertEqual(root["hitbyNotFalseFrames"], 0)
            for h in (40000, 7600, 99999):
                x = scope_actor(s, p, "helper", h)
                self.assertEqual(x["guardDistValues"], [[230, 0, 1000, 1000, 4, 4]])
                self.assertEqual(x["hitbyNotFalseFrames"], 0)
                self.assertEqual(len(x["hitbyValues"]), 1)
                self.assertTrue(all(slot[3] is True for slot in x["hitbyValues"][0]))
        # Apply summary: only helper 30000 has not=false attr 0
        a = s["applySummary"]
        self.assertEqual(a["h30000_primary"]["hitbyParams"], [[0, True, 0, 1, -1, -1, False, -1, -1, False]])
        self.assertEqual(a["h30000_primary"]["hitbyPrevActive"], [False])
        for cat in ("archive_root_p1", "archive_root_p2"):
            self.assertEqual(a[cat]["hitbyApplyCount"], 0)
        for cat in ("helper_40000_p1", "helper_7600_p1", "helper_99999_p1"):
            self.assertEqual(a[cat]["hitbyApplyCount"], 8)
            for row in a[cat]["hitbyParams"]:
                self.assertTrue(row[9] is True)

    def test_ghost_prehold_second_generation_lifecycle(self):
        live = load_live()
        s = scenario(live, "ghost_prehold_c_p1")
        g = s["ghost30000"]
        self.assertEqual(g["total"], 10)
        st = g["bySeat"]["p1"]
        self.assertEqual(st["byParentHId"], {"7600": 10})
        self.assertEqual((st["firstFrame"], st["lastFrame"]), (2, 11))
        self.assertEqual(st["sameFrameDestroyCount"], 10)
        self.assertEqual(st["sameFrameRemoveCount"], 10)
        self.assertEqual(st["cmdInitCount"], 0)
        self.assertEqual(st["controllerOrderOkCount"], 10)
        self.assertEqual(st["birthHitbyActiveCount"], 10)
        self.assertEqual(st["birthGuardDistZeroCount"], 10)
        self.assertEqual(st["birthCmdFalseCount"], 10)
        self.assertEqual(st["maxPerFrame"], 1)
        self.assertNotIn("p2", g["bySeat"])
        gi = g["instances"][0]
        self.assertEqual(gi["createdBy"], {"role": "helper", "idx": 2, "h": 7600, "id": 59})
        self.assertEqual(gi["cmdAtCreate"], False)
        self.assertEqual(gi["hitbyAtCreate"], [])
        self.assertEqual(gi["guardDistAtCreate"], [0, 0, 0, 0, 0, 0])
        self.assertTrue(gi["sameFrameDestroy"])
        self.assertTrue(gi["sameFrameRemove"])
        self.assertEqual(gi["cmdInitCount"], 0)
        self.assertTrue(gi["controllerOrderOk"])
        self.assertTrue(gi["birthHitbyActive"])
        self.assertTrue(gi["birthGuardDistZero"])
        self.assertTrue(gi["birthCmdFalse"])
        self.assertEqual(gi["hitbyFirstApply"]["slot"], 0)
        self.assertEqual(gi["hitbyFirstApply"]["attr"], 0)
        self.assertEqual(gi["hitbyFirstApply"]["time"], 1)
        self.assertEqual(gi["hitbyFirstApply"]["prevActive"], False)
        self.assertEqual(gi["attackDistFirstApply"]["before"], [230, 0, 1000, 1000, 4, 4])
        self.assertEqual(gi["attackDistFirstApply"]["after"], [0, 0, 1000, 1000, 4, 4])
        self.assertLess(gi["hitbyFirstApply"]["seq"], gi["attackDistFirstApply"]["seq"])
        self.assertEqual(gi["birthSnapshot"]["cmd"], False)
        self.assertTrue(corpus_has_slot0(gi["birthSnapshot"]["hitby"]))
        self.assertEqual(gi["birthSnapshot"]["gd"], [0, 0, 1000, 1000, 4, 4])
        # Primary p1 destroyed at f2; P2 primary remains active and untouched
        p1 = next(r for r in s["primary30000"] if r["p"] == 1)
        p2 = next(r for r in s["primary30000"] if r["p"] == 2)
        self.assertEqual(p1["destroyCalls"][0]["f"], 2)
        self.assertEqual(p1["removedFrame"], 2)
        self.assertEqual(p2["destroyCalls"], [])
        self.assertIsNone(p2["removedFrame"])
        self.assertEqual(p2["timelineInvariants"]["endActiveHitby"], 12)
        # Scope: P1 root and other helpers untouched; P2 primary active 12 frames
        for h in (40000, 7600, 99999, 9900):
            x = scope_actor(s, 1, "helper", h)
            self.assertEqual(x["guardDistValues"], [[230, 0, 1000, 1000, 4, 4]])
            self.assertEqual(x["hitbyNotFalseFrames"], 0)
        self.assertEqual(scope_actor(s, 1, "helper", 30000)["hitbyNotFalseFrames"], 2)
        self.assertEqual(scope_actor(s, 2, "helper", 30000)["hitbyNotFalseFrames"], 12)
        self.assertEqual(s["applySummary"]["h30000_ghost"]["hitbyApplyCount"], 10)
        self.assertEqual(s["applySummary"]["h30000_ghost"]["hitbyPrevActive"], [False])

    def test_pause_primary_refreshes_during_pause(self):
        live = load_live()
        s = scenario(live, "pause_primary_rs2")
        self.assertEqual(s["pauseWindows"], [{"count": 10, "first": 315, "last": 324}])
        self.assertEqual(s["rootPauseTrueFrames"], [{"count": 10, "first": 316, "last": 325}])
        self.assertEqual(s["hitPauseWindows"], {})
        self.assertEqual(s["ghost30000"]["total"], 0)
        p1 = s["primary30000"][0]
        inv = p1["timelineInvariants"]
        self.assertEqual(p1["destroyCalls"], [])
        self.assertIsNone(p1["removedFrame"])
        self.assertEqual(inv["actionRunFrames"], 330)
        self.assertEqual(inv["actionRunActiveHitby"], 330)
        self.assertEqual(inv["actionRunGuardDistZero"], 330)
        self.assertEqual(inv["endActiveHitby"], 330)
        self.assertEqual(inv["prepareFrames"], 329)
        self.assertEqual(inv["prepareHitbyCleared"], 329)
        self.assertEqual(inv["prepareHitbyActive"], 0)
        self.assertEqual(inv["rootPausedFrames"], 10)
        self.assertEqual(inv["rootPausedActiveHitby"], 10)
        self.assertEqual(inv["actionRunRootPausedFrames"], 10)
        self.assertEqual(inv["actionRunRootPausedActiveHitby"], 10)
        self.assertEqual(s["applySummary"]["h30000_primary"]["hitbyApplyCount"], 330)
        self.assertEqual(s["applySummary"]["h30000_primary"]["hitbyPrevActive"], [False])
        # Pause frame phase sample: prepare clears, actionRun reapplies
        f = 315
        prep = [x for x in s["phaseSamples"] if x["f"] == f and x["phase"] == "after-prepare"][0]
        ar = [x for x in s["phaseSamples"] if x["f"] == f and x["phase"] == "after-actionRun"][0]
        ha_prep = [a for a in prep["actors"] if a["p"] == 1 and a.get("h") == 30000][0]
        ha_ar = [a for a in ar["actors"] if a["p"] == 1 and a.get("h") == 30000][0]
        root_prep = [a for a in prep["actors"] if a["p"] == 1 and a["role"] == "root"][0]
        self.assertTrue(root_prep["pz"])
        self.assertEqual(ha_prep["hitby"], [])
        self.assertTrue(corpus_has_slot0(ha_ar["hitby"]))
        self.assertEqual(ha_ar["gd"], [0, 0, 1000, 1000, 4, 4])
        self.assertFalse(ha_ar["pz"])
        for h in (40000, 7600, 99999, 9900, 7510, 8100):
            x = scope_actor(s, 1, "helper", h)
            self.assertEqual(x["guardDistValues"], [[230, 0, 1000, 1000, 4, 4]])
            self.assertEqual(x["hitbyNotFalseFrames"], 0)
        self.assertEqual(scope_actor(s, 1, "root", 0)["guardDistValues"], [[230, 0, 1000, 1000, 4, 4]])
        self.assertEqual(scope_actor(s, 1, "root", 0)["hitbyNotFalseFrames"], 0)

    def test_pause_ghost_cycle_during_pause(self):
        live = load_live()
        s = scenario(live, "pause_ghost_rs2")
        self.assertEqual(s["pauseWindows"], [{"count": 10, "first": 315, "last": 324}])
        p1 = s["primary30000"][0]
        self.assertEqual(p1["destroyCalls"][0]["f"], 314)
        self.assertEqual(p1["removedFrame"], 314)
        g = s["ghost30000"]
        self.assertEqual(g["total"], 16)
        st = g["bySeat"]["p1"]
        self.assertEqual(st["byParentHId"], {"99999": 16})
        self.assertEqual((st["firstFrame"], st["lastFrame"]), (314, 329))
        self.assertEqual(st["parentRanges"], [{"count": 16, "first": 314, "last": 329, "parentHId": 99999}])
        self.assertEqual(st["sameFrameDestroyCount"], 16)
        self.assertEqual(st["sameFrameRemoveCount"], 16)
        self.assertEqual(st["cmdInitCount"], 0)
        self.assertEqual(st["controllerOrderOkCount"], 16)
        self.assertEqual(st["birthHitbyActiveCount"], 16)
        self.assertEqual(st["birthGuardDistZeroCount"], 16)
        self.assertEqual(st["birthCmdFalseCount"], 16)
        self.assertEqual(st["maxPerFrame"], 1)
        ghost_frames = {r["createdFrame"] for r in g["instances"]}
        self.assertTrue(set(range(315, 325)).issubset(ghost_frames))
        self.assertEqual(len([f for f in ghost_frames if 315 <= f <= 324]), 10)
        for gi in g["instances"]:
            self.assertTrue(gi["controllerOrderOk"])
            self.assertEqual(gi["cmdInitCount"], 0)
            self.assertTrue(gi["sameFrameDestroy"])
            self.assertTrue(gi["sameFrameRemove"])
            self.assertEqual(gi["birthSnapshot"]["cmd"], False)
            self.assertTrue(corpus_has_slot0(gi["birthSnapshot"]["hitby"]))
            self.assertEqual(gi["birthSnapshot"]["gd"], [0, 0, 1000, 1000, 4, 4])
        # root/other helpers unaffected during the pause and ghost cycle
        for h in (40000, 7600, 99999, 9900, 7510, 8100):
            x = scope_actor(s, 1, "helper", h)
            self.assertEqual(x["guardDistValues"], [[230, 0, 1000, 1000, 4, 4]])
            self.assertEqual(x["hitbyNotFalseFrames"], 0)
        self.assertEqual(scope_actor(s, 1, "root", 0)["guardDistValues"], [[230, 0, 1000, 1000, 4, 4]])

    def test_hitpause_primary_and_ghosts(self):
        live = load_live()
        s = scenario(live, "hitpause_attack_c")
        self.assertEqual(s["hitPauseWindows"], {"p1": [{"count": 11, "first": 319, "last": 329}]})
        p1 = s["primary30000"][0]
        self.assertEqual(p1["destroyCalls"][0]["f"], 322)
        self.assertEqual(p1["removedFrame"], 322)
        inv = p1["timelineInvariants"]
        self.assertEqual(inv["actionRunFrames"], 323)
        self.assertEqual(inv["actionRunActiveHitby"], 323)
        self.assertEqual(inv["actionRunGuardDistZero"], 323)
        self.assertEqual(inv["prepareHitbyCleared"], 322)
        self.assertEqual(inv["prepareHitbyActive"], 0)
        self.assertEqual(inv["actionRunRootHitPausedFrames"], 4)
        self.assertEqual(inv["actionRunRootHitPausedActiveHitby"], 4)
        self.assertEqual(inv["rootHitPausedFrames"], 3)
        self.assertEqual(inv["rootHitPausedActiveHitby"], 3)
        self.assertEqual(inv["rootPausedFrames"], 0)
        g = s["ghost30000"]
        self.assertEqual(g["total"], 22)
        st = g["bySeat"]["p1"]
        self.assertEqual(st["byParentHId"], {"99999": 22})
        self.assertEqual((st["firstFrame"], st["lastFrame"]), (322, 343))
        self.assertEqual(st["sameFrameDestroyCount"], 22)
        self.assertEqual(st["sameFrameRemoveCount"], 22)
        self.assertEqual(st["cmdInitCount"], 0)
        self.assertEqual(st["controllerOrderOkCount"], 22)
        self.assertEqual(st["birthHitbyActiveCount"], 22)
        self.assertEqual(st["birthGuardDistZeroCount"], 22)
        self.assertEqual(st["birthCmdFalseCount"], 22)
        ghost_frames = {r["createdFrame"] for r in g["instances"]}
        self.assertTrue(set(range(322, 330)).issubset(ghost_frames))
        self.assertEqual(len([f for f in ghost_frames if 319 <= f <= 329]), 8)
        # var(59) writes and root sync in hitpause
        w = [(e["f"], e["a"]["role"], e["a"].get("h"), e["old"], e["new"]) for e in s["events"] if e["k"] == "var_write" and e["idx"] == 59]
        self.assertEqual(w, [(321, "helper", 30000, 0, -1), (322, "root", 0, 0, -1)])
        # passive control target was hit and attacker hitpause observed
        p2 = root_obs(s, 2)
        self.assertEqual(p2["lifeMin"], 978)
        self.assertEqual([r["state"] for r in p2["stateRanges"] if r["state"] == 5000], [5000])
        # scope: root has only its own NotHitBy slot; helper 30000 is the only not=false slot
        root = scope_actor(s, 1, "root", 0)
        self.assertEqual(root["guardDistValues"], [[230, 0, 1000, 1000, 4, 4]])
        self.assertEqual(root["hitbyNotFalseFrames"], 0)
        for h in (40000, 7600, 99999, 9900, 7510, 8100):
            x = scope_actor(s, 1, "helper", h)
            self.assertEqual(x["guardDistValues"], [[230, 0, 1000, 1000, 4, 4]])
            self.assertEqual(x["hitbyNotFalseFrames"], 0)
        self.assertEqual(scope_actor(s, 1, "helper", 30000)["hitbyNotFalseFrames"], 322)
        self.assertEqual(s["applySummary"]["h30000_primary"]["hitbyApplyCount"], 323)
        self.assertEqual(s["applySummary"]["h30000_ghost"]["hitbyApplyCount"], 22)
        self.assertEqual(s["applySummary"]["h30000_ghost"]["hitbyPrevActive"], [False])

    def test_hitby_fixture_empty_value_blocks_attack_with_refresh(self):
        live = load_live()
        s = scenario(live, "hitby_fixture_empty")
        self.assertEqual(s["hitPauseWindows"], {})
        a = s["applySummary"]["fixture_root_p2"]
        self.assertEqual(a["hitbyApplyCount"], 344)
        self.assertEqual((a["hitbyFirstFrame"], a["hitbyLastFrame"]), (0, 343))
        self.assertEqual(a["hitbyParams"], [[0, True, 0, 1, -1, -1, False, -1, -1, False]])
        self.assertEqual(a["hitbyPrevActive"], [False])
        p2 = root_obs(s, 2)
        self.assertEqual([(r["state"], r["first"], r["last"], r["count"]) for r in p2["stateRanges"]], [(0, 0, 343, 344)])
        self.assertEqual((p2["lifeMin"], p2["lifeMax"]), (1000, 1000))
        x = scope_actor(s, 2, "root", 0)
        self.assertEqual(x["hitbyValues"], [[[0, 0, 1, False, -2, -1, False, -1, -1]]])
        self.assertEqual(x["hitbyNotFalseFrames"], 344)
        self.assertEqual(x["guardDistValues"], [[160, 0, 1000, 1000, 4, 4]])
        p1 = root_obs(s, 1)
        st230 = [r for r in p1["stateRanges"] if r["state"] == 230]
        self.assertEqual(len(st230), 1)
        self.assertEqual((st230[0]["first"], st230[0]["last"], st230[0]["count"]), (314, 332, 19))
        # Control: the passive target in hitpause_attack_c was hit
        control = scenario(live, "hitpause_attack_c")
        cp2 = root_obs(control, 2)
        self.assertEqual(cp2["lifeMin"], 978)
        self.assertEqual(control["hitPauseWindows"]["p1"][0]["count"], 11)

    def test_guard_default_vs_attackdist_zero_fixture(self):
        live = load_live()
        ctrl = scenario(live, "guard_default_control")
        zero = scenario(live, "guard_zero_attackdist")
        # Control: default guard distance sets P1 inguarddist for every frame of fixture state 1100
        c1 = root_obs(ctrl, 1)
        c2 = root_obs(ctrl, 2)
        self.assertEqual(c1["inguarddistTrueFrames"], [{"count": 12, "first": 312, "last": 323}])
        s1100 = [r for r in c2["stateRanges"] if r["state"] == 1100][0]
        self.assertEqual((s1100["first"], s1100["last"], s1100["count"]), (312, 323, 12))
        x2 = scope_actor(ctrl, 2, "root", 0)
        self.assertEqual(x2["guardDistValues"], [[160, 0, 1000, 1000, 4, 4]])
        self.assertEqual(ctrl["applySummary"].get("fixture_root_p2", {}).get("attackDistApplyCount", 0), 0)
        # AttackDist(0): P1 inguarddist stays false while only fixture guard distance is zeroed
        z1 = root_obs(zero, 1)
        z2 = root_obs(zero, 2)
        self.assertEqual(z1["inguarddistTrueFrames"], [])
        s1101 = [r for r in z2["stateRanges"] if r["state"] == 1101][0]
        self.assertEqual((s1101["first"], s1101["last"], s1101["count"]), (312, 323, 12))
        zx2 = scope_actor(zero, 2, "root", 0)
        self.assertEqual(zx2["guardDistValues"], [[0, 0, 1000, 1000, 4, 4], [160, 0, 1000, 1000, 4, 4]])
        a2 = zero["applySummary"]["fixture_root_p2"]
        self.assertEqual(a2["attackDistApplyCount"], 13)
        self.assertIn({"axes": ["x"], "argCounts": [1], "before": [160, 0, 1000, 1000, 4, 4], "after": [0, 0, 1000, 1000, 4, 4]}, a2["attackDistShapes"])
        self.assertIn({"axes": ["x"], "argCounts": [1], "before": [0, 0, 1000, 1000, 4, 4], "after": [0, 0, 1000, 1000, 4, 4]}, a2["attackDistShapes"])
        # Archive P1 root and other helpers keep their own defaults; helper 30000 also stays zero
        for s in (ctrl, zero):
            self.assertEqual(scope_actor(s, 1, "root", 0)["guardDistValues"], [[230, 0, 1000, 1000, 4, 4]])
            self.assertEqual(scope_actor(s, 1, "helper", 30000)["guardDistValues"], [[0, 0, 1000, 1000, 4, 4]])
            for h in (40000, 7600, 99999):
                self.assertEqual(scope_actor(s, 1, "helper", h)["guardDistValues"], [[230, 0, 1000, 1000, 4, 4]])

    def test_guard_fixture_attack_root_hit_while_helper_hitby_active(self):
        live = load_live()
        s = scenario(live, "guard_fixture_attack")
        p1 = root_obs(s, 1)
        self.assertEqual((p1["lifeMin"], p1["lifeMax"]), (990, 1000))
        self.assertEqual(p1["inguarddistTrueFrames"], [{"count": 20, "first": 312, "last": 331}])
        states = {r["state"]: (r["first"], r["last"], r["count"]) for r in p1["stateRanges"]}
        self.assertEqual(states[5000], (315, 323, 9))
        self.assertEqual(states[5001], (324, 335, 12))
        p2 = root_obs(s, 2)
        s1200 = [r for r in p2["stateRanges"] if r["state"] == 1200][0]
        self.assertEqual((s1200["first"], s1200["last"], s1200["count"]), (312, 331, 20))
        self.assertEqual(s["hitPauseWindows"], {"p2": [{"count": 8, "first": 316, "last": 323}]})
        # Helper 30000 stays invulnerable/zero-range on every frame while root is hit
        hx = scope_actor(s, 1, "helper", 30000)
        self.assertEqual(hx["hitbyValues"], [[[0, 0, 1, False, -2, -1, False, -1, -1]]])
        self.assertEqual(hx["hitbyNotFalseFrames"], 344)
        self.assertEqual(hx["guardDistValues"], [[0, 0, 1000, 1000, 4, 4]])
        self.assertEqual(s["applySummary"]["h30000_primary"]["hitbyApplyCount"], 344)
        # Root's own HitBy (not=false) never appears; only its own NotHitBy state slot
        rx = scope_actor(s, 1, "root", 0)
        self.assertEqual(rx["hitbyNotFalseFrames"], 0)
        self.assertEqual(rx["guardDistValues"], [[230, 0, 1000, 1000, 4, 4]])
        for h in (40000, 7600, 99999):
            x = scope_actor(s, 1, "helper", h)
            self.assertEqual(x["guardDistValues"], [[230, 0, 1000, 1000, 4, 4]])
            self.assertEqual(x["hitbyNotFalseFrames"], 0)

    def test_global_ghost_and_apply_invariants(self):
        live = load_live()
        total_ghosts = sum(s["ghost30000"]["total"] for s in live["scenarios"].values())
        self.assertEqual(total_ghosts, 48)
        for name, s in live["scenarios"].items():
            with self.subTest(scenario=name):
                for gi in s["ghost30000"]["instances"]:
                    self.assertTrue(gi["sameFrameDestroy"])
                    self.assertTrue(gi["sameFrameRemove"])
                    self.assertEqual(gi["cmdInitCount"], 0)
                    self.assertTrue(gi["controllerOrderOk"])
                    self.assertTrue(gi["birthHitbyActive"])
                    self.assertTrue(gi["birthGuardDistZero"])
                    self.assertTrue(gi["birthCmdFalse"])
                    self.assertEqual(gi["hitbyFirstApply"]["attr"], 0)
                    self.assertEqual(gi["hitbyFirstApply"]["time"], 1)
                    self.assertEqual(gi["hitbyFirstApply"]["slot"], 0)
                    self.assertFalse(gi["hitbyFirstApply"]["not"])
                    self.assertEqual(gi["attackDistFirstApply"]["axes"], ["x"])
                    self.assertEqual(gi["attackDistFirstApply"]["argCounts"], [1])
                for pr in s["primary30000"]:
                    inv = pr["timelineInvariants"]
                    self.assertEqual(inv["actionRunActiveHitby"], inv["actionRunFrames"])
                    self.assertEqual(inv["actionRunGuardDistZero"], inv["actionRunFrames"])
                    self.assertEqual(inv["actionRunMovetypeA"], inv["actionRunFrames"])
                    self.assertEqual(inv["prepareHitbyActive"], 0)
                    self.assertEqual(inv["actionRunCmdNil"], 1)
                    self.assertEqual(pr["hitbyPrevActiveValues"], [False])
                if "h30000_primary" in s["applySummary"]:
                    a = s["applySummary"]["h30000_primary"]
                    self.assertEqual(a["hitbyParams"], [[0, True, 0, 1, -1, -1, False, -1, -1, False]])
                    self.assertEqual(a["hitbyPrevActive"], [False])
                    for shape in a["attackDistShapes"]:
                        self.assertEqual(shape["axes"], ["x"])
                        self.assertEqual(shape["argCounts"], [1])
                        self.assertEqual(shape["after"], [0, 0, 1000, 1000, 4, 4])
                if "h30000_ghost" in s["applySummary"]:
                    a = s["applySummary"]["h30000_ghost"]
                    self.assertEqual(a["hitbyParams"], [[0, True, 0, 1, -1, -1, False, -1, -1, False]])
                    self.assertEqual(a["hitbyPrevActive"], [False])
                    self.assertEqual(a["hitbyApplyCount"], s["ghost30000"]["total"])
                    self.assertEqual(a["attackDistApplyCount"], s["ghost30000"]["total"])


def corpus_has_slot0(hitby):
    for h in hitby:
        if h["i"] == 0 and h["not"] is False and h["flag"] == 0 and h["time"] == 1 and h["pno"] == -2 and h["pid"] == -1 and h["stack"] is False and h["cgrp"] == -1 and h["cidx"] == -1:
            return True
    return False


class EnvironmentReproductionTests(unittest.TestCase):
    def test_regenerate_corpus_and_archive_name_scan(self):
        archive = env_any("R19T_ARCHIVE", "R19C_TERRY_ZIP")
        source = env_any("R19T_REF_SOURCE", "R19C_REF_SOURCE")
        if not archive or not source:
            self.skipTest("R19T_ARCHIVE/R19C_TERRY_ZIP or R19T_REF_SOURCE/R19C_REF_SOURCE not set")
        with tempfile.TemporaryDirectory() as td:
            out = Path(td) / "corpus.json"
            proc = subprocess.run([sys.executable, "-B", str(TOOLS / "state30000_guard_corpus_audit.py"),
                                   "--archive", archive, "--source", source, "--output", str(out)],
                                  capture_output=True, text=True, timeout=120)
            self.assertEqual(proc.returncode, 0, proc.stderr[-500:])
            self.assertEqual(out.read_bytes(), CORPUS.read_bytes())
        import zipfile
        names = set()
        with zipfile.ZipFile(archive) as z:
            member = next(n for n in z.namelist() if n.rsplit("/", 1)[-1].lower() == "terry.cmd")
            raw = z.read(member)
            text = None
            for enc in ("cp932", "utf-8-sig", "latin1"):
                try:
                    text = raw.decode(enc)
                    break
                except Exception:
                    continue
            for line in text.splitlines():
                m = __import__("re").match(r'(?i)^\s*name\s*=\s*"([^"]+)"', line)
                if m and any(ord(ch) >= 128 for ch in m.group(1)):
                    names.add(m.group(1))
        self.assertTrue(names)
        for p in [CORPUS, LIVE, TOOLS / "r19t_probe.go", TOOLS / "state30000_guard_live_replay.py", MD]:
            txt = p.read_text(encoding="utf-8")
            for nm in names:
                self.assertNotIn(nm, txt, "private name leaked in " + p.name)

    def test_regenerate_live_evidence_matches_committed(self):
        archive = env_any("R19T_ARCHIVE", "R19C_TERRY_ZIP")
        runtime = env_any("R19T_RUNTIME")
        if not archive or not runtime:
            self.skipTest("R19T_ARCHIVE/R19C_TERRY_ZIP or R19T_RUNTIME not set")
        dll = env_any("R19T_DLL_DIR")
        with tempfile.TemporaryDirectory() as td:
            out = Path(td) / "live.json"
            raw_dir = Path(td) / "raw"
            cmd = [sys.executable, "-B", str(TOOLS / "state30000_guard_live_replay.py"),
                   "--runtime", runtime, "--archive", archive, "--raw-dir", str(raw_dir),
                   "--output", str(out), "--timeout", "120"]
            if dll:
                cmd += ["--dll-dir", dll]
            proc = subprocess.run(cmd, capture_output=True, text=True, timeout=420)
            self.assertEqual(proc.returncode, 0, (proc.stdout[-1000:] + proc.stderr[-1000:]))
            self.assertEqual(out.read_bytes(), LIVE.read_bytes())


if __name__ == "__main__":
    unittest.main()
