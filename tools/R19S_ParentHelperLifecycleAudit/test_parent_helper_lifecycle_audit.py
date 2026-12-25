#!/usr/bin/env python3
"""Independent regression tests for the R19S parent helper lifecycle audit.

Run from repository root:
  python -B -m unittest tools.R19S_ParentHelperLifecycleAudit.test_parent_helper_lifecycle_audit -v

Static evidence, parser, attachment-rule and sanitization tests always run.
Environment-gated tests require:
  R19S_ARCHIVE / R19C_TERRY_ZIP : authorized archive path (read only, never committed)
  R19S_REF_SOURCE / R19C_REF_SOURCE : pinned Ikemen-GO source tree (5dac5caf)
  R19S_RUNTIME : disposable instrumented runtime built with instrumentation.patch
  R19S_DLL_DIR (optional) : directory with runtime DLLs
  R19S_REF_SOURCE is also reused for the corpus regeneration test.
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
TOOLS = ROOT / "tools" / "R19S_ParentHelperLifecycleAudit"
DOCS = ROOT / "docs" / "r19s"
CORPUS = DOCS / "parent-helper-corpus-evidence.json"
LIVE = DOCS / "parent-helper-live-evidence.json"
MD = ROOT / "docs" / "R19S_PARENT_HELPER_LIFECYCLE_AUDIT.md"
sys.path.insert(0, str(TOOLS))
import parent_helper_corpus_audit as corpus  # noqa: E402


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


def frame(live, scenario, f):
    for row in live["scenarios"][scenario]["frames"]:
        if row["f"] == f:
            return row
    raise AssertionError("frame %s not selected for %s" % (f, scenario))


def actor(frame_row, h=None, role=None, p=None):
    for a in frame_row["actors"]:
        if h is not None and a.get("h") != h:
            continue
        if role is not None and a.get("role") != role:
            continue
        if p is not None and a.get("p") != p:
            continue
        return a
    return None


class SanitizationTests(unittest.TestCase):
    def test_committed_files_pure_ascii_and_no_local_paths(self):
        files = [CORPUS, LIVE, TOOLS / "r19s_probe.go", TOOLS / "instrumentation.patch",
                 TOOLS / "scenarios.json", TOOLS / "parent_helper_live_replay.py",
                 TOOLS / "parent_helper_corpus_audit.py"]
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
        self.assertEqual(live["probeSourceSha256"], sha256_file(TOOLS / "r19s_probe.go"))
        self.assertEqual(live["instrumentationPatchSha256"], sha256_file(TOOLS / "instrumentation.patch"))
        self.assertEqual(live["scenariosSha256"], sha256_file(TOOLS / "scenarios.json"))
        self.assertEqual(live["archiveSha256"], load_corpus()["archiveSha256"])
        self.assertEqual(live["referenceEngineCommit"], load_corpus()["referenceEngineCommit"])


class ParserUnitTests(unittest.TestCase):
    def test_label_number_is_ignored_attachment_follows_statedef(self):
        text = "\n".join([
            "[Statedef -2]",
            "type = S",
            "[State -3, helper creation]",
            "type = Helper",
            "id = 7600",
            "stateno = 7600",
            "keyctrl = 1",
            "trigger1 = RoundState = 0",
            "trigger1 = numhelper(7600) = 0 && !ishelper",
            "",
            "[Statedef 192]",
            "anim = 192",
            "[State 191, exit inherited label]",
            "type = ChangeState",
            "trigger1 = AnimElemTime(21) >= 4 && numhelper(7600) = 0",
            "value = 0",
        ])
        states = corpus.parse_cns(text)
        self.assertEqual([s["no"] for s in states], [-2, 192])
        self.assertEqual(len(states[0]["controllers"]), 1)
        ctrl = states[0]["controllers"][0]
        self.assertEqual(ctrl["label"], "-3")
        s = corpus.controller_summary(ctrl, -2, 0)
        self.assertTrue(s["labelMismatch"])
        self.assertEqual(s["helperId"], 7600)
        self.assertEqual(s["stateNo"], 7600)
        self.assertEqual(s["keyCtrl"], 1)
        self.assertEqual(s["triggers"]["numHelperIds"], [7600])
        exit_s = corpus.controller_summary(states[1]["controllers"][0], 192, 0)
        self.assertTrue(exit_s["labelMismatch"])
        self.assertEqual(exit_s["triggers"]["animElemTimeGe"], [[21, 4]])
        self.assertEqual(exit_s["triggers"]["numHelperIds"], [7600])
        self.assertEqual(exit_s["value"], 0)

    def test_trigger_summary_and_comment_strip(self):
        lines = [
            "type = VarSet",
            'triggerall = RoundState >= 1 ; comment',
            'trigger1 = command = "start;still" && !var(59)',
            "trigger2 = var(2) >= ((Helper(40000),var(1) * 60) + 1)",
            "var(1) = 1",
        ]
        fields = []
        for line in lines:
            kv = corpus.parse_kv_line(line)
            if kv:
                fields.append(kv)
        self.assertEqual(corpus.strip_comment('x = "a;b" ; c'), 'x = "a;b"')
        s = corpus.controller_summary({"line": 1, "label": "900", "fields": fields}, 7600, 0)
        tr = s["triggers"]
        self.assertEqual(tr["commandLiteralQueries"], 1)
        self.assertEqual(tr["helperIds"], [40000])
        self.assertEqual(tr["varIndices"], [1, 2, 59])
        self.assertTrue(tr["roundStateGe1"])
        self.assertTrue(tr.get("var59Negated"))
        self.assertEqual(s["varIndex"], 1)
        self.assertEqual(s["value"], 1)

    def test_timeout_model_arithmetic_matches_derived_threshold(self):
        base = 5
        threshold = base * 60 + 1
        self.assertEqual(threshold, 301)
        # RoundState 0 on frames 0-1, RoundState 1 from frame 2: var(2) is reset
        # during RoundState 0 and incremented once per RoundState>=1 tick; the
        # decision controller runs before the increment in the same state block.
        def var2_at_start(f):
            return 0 if f < 2 else f - 2
        decision = next(f for f in range(2, 400) if var2_at_start(f) >= threshold)
        self.assertEqual(decision, 303)


class CorpusEvidenceTests(unittest.TestCase):
    def test_creation_controllers_attach_to_state_minus2(self):
        c = load_corpus()
        self.assertEqual(c["stateMinus2Summary"]["headerLine"], 2)
        self.assertEqual(c["stateMinus2Summary"]["controllerCount"], 190)
        self.assertEqual(c["stateMinus3Summary"]["headerLine"], 1931)
        self.assertEqual(c["stateMinus3Summary"]["controllerCount"], 15)
        creators = c["helperCreationControllers"]["stateMinus2"]
        self.assertEqual([x["line"] for x in creators[:3]], [150, 165, 185])
        self.assertEqual([x["helperId"] for x in creators[:3]], [40000, 7600, 99999])
        self.assertEqual([x["stateNo"] for x in creators[:3]], [40000, 7600, 99999])
        self.assertEqual([x["keyCtrl"] for x in creators[:3]], [0, 1, 1])
        self.assertEqual([x["bracketLabel"] for x in creators[:3]], [-2, -3, -3])
        self.assertEqual([x["labelMismatch"] for x in creators[:3]], [False, True, True])
        self.assertEqual([x["orderAmongHelperCreators"] for x in creators[:3]], [0, 1, 2])
        c7600 = creators[1]
        self.assertEqual(c7600["pauseMoveTime"], 2147483647)
        self.assertEqual(c7600["superMoveTime"], 2147483647)
        self.assertEqual(c7600["helperType"], "normal")
        self.assertEqual(c7600["triggers"]["numHelperIds"], [7600])
        self.assertTrue(c7600["triggers"].get("isHelperNegated"))
        c99999 = creators[2]
        self.assertEqual(c99999["triggers"]["numHelperIds"], [99999])

    def test_state_7600_complete_order_and_ownership(self):
        c = load_corpus()
        s = c["state7600"]
        self.assertEqual(s["headerLine"], 1478)
        self.assertEqual(s["controllerCount"], 29)
        self.assertTrue(s["hasDestroySelf"])
        self.assertFalse(s["hasChangeState"])
        self.assertTrue(s["hasSelfState"])
        by_order = {x["order"]: x for x in s["controllers"]}
        self.assertEqual((by_order[0]["line"], by_order[0]["type"], by_order[0]["value"]), (1485, "selfstate", 0))
        d = by_order[20]
        self.assertEqual((d["line"], d["type"], d["varIndex"], d["value"]), (1659, "varset", 1, 1))
        self.assertEqual(d["triggers"]["commandLiteralQueries"], 1)
        self.assertTrue(d["triggers"]["roundStateGe1"])
        self.assertEqual(d["triggers"]["helperIds"], [40000])
        self.assertEqual(d["triggers"]["varIndices"], [1, 2])
        r = by_order[21]
        self.assertEqual((r["line"], r["varIndex"], r["value"]), (1667, 2, 0))
        self.assertEqual(r["triggers"]["roundStateEquals"], [0])
        a = by_order[22]
        self.assertEqual((a["line"], a["varIndex"], a["value"]), (1672, 2, 1))
        self.assertTrue(a["triggers"]["roundStateGe1"])
        ds = by_order[28]
        self.assertEqual((ds["line"], ds["type"]), (1727, "destroyself"))
        self.assertEqual(ds["triggers"]["varIndices"], [1])
        self.assertEqual({x["varIndex"] for x in s["ownVarWrites"]}, {1, 2})
        self.assertEqual({x["varIndex"] for x in s["parentVarWrites"]}, {9, 10})
        self.assertEqual(s["commandControllers"], [6, 7, 10, 11, 20])

    def test_state_99999_complete_order_and_persistence_shape(self):
        c = load_corpus()
        s = c["state99999"]
        self.assertEqual(s["headerLine"], 1911)
        self.assertEqual(s["controllerCount"], 88)
        self.assertFalse(s["hasDestroySelf"])
        self.assertFalse(s["hasChangeState"])
        self.assertTrue(s["hasSelfState"])
        self.assertEqual(s["parentVarWrites"], [])
        self.assertEqual(s["fvarIndicesWritten"], [1, 2, 3, 4, 5, 6])
        self.assertEqual(len(s["ownVarWrites"]), 82)
        self.assertEqual(len(s["commandControllers"]), 41)
        self.assertEqual(len(s["controllersLabeledMinus2"]), 12)
        first = s["controllers"][0]
        self.assertEqual((first["order"], first["line"], first["type"]), (0, 1918, "selfstate"))
        self.assertTrue(first["triggers"].get("isHelperNegated"))

    def test_state_40000_labeled_controllers_and_timer_source(self):
        c = load_corpus()
        s = c["state40000"]
        self.assertEqual(s["headerLine"], 4)
        self.assertEqual(s["controllerCount"], 42)
        w = s["ownVarWrites"][0]
        self.assertEqual((w["line"], w["varIndex"], w["value"], w["order"]), (15, 1, 5, 0))
        self.assertEqual({(x["line"], x["varIndex"], x["value"]) for x in s["ownVarWrites"][:4]},
                         {(15, 1, 5), (25, 3, 1), (36, 4, 0), (47, 10, 1)})
        self.assertIn({"line": 59, "order": 4, "type": "parentvarset", "value": 6, "valueType": "int", "varIndex": 57}, s["parentVarWrites"])
        self.assertIn({"line": 69, "order": 5, "type": "parentvarset", "value": 6, "valueType": "int", "varIndex": 56}, s["parentVarWrites"])
        self.assertEqual(len(s["controllersLabeled7600"]), 12)
        self.assertEqual(len(s["controllersLabeledMinus1"]), 6)
        self.assertEqual(len(s["controllersLabeledMinus2"]), 13)

    def test_state_minus1_helpers_root_sync_and_state_30000_lifecycle(self):
        c = load_corpus()
        m = c["stateMinus1"]
        self.assertEqual((m["headerLine"], m["controllerCount"]), (589, 236))
        hc = m["helperCreationControllers"]
        self.assertEqual([x["line"] for x in hc], [1843, 1856, 1876, 1891, 1906])
        self.assertEqual((hc[0]["helperId"], hc[0]["stateNo"], hc[0]["keyCtrl"]), (30000, 30000, 1))
        self.assertEqual(hc[0]["triggers"]["varIndices"], [59])
        sync = m["rootSyncControllers"]
        self.assertEqual(len(sync), 1)
        self.assertEqual(sync[0]["line"], 1950)
        self.assertTrue(sync[0]["ignoreHitPause"])
        self.assertEqual(sync[0]["triggers"]["helperIds"], [30000])
        self.assertEqual(sync[0]["triggers"]["varIndices"], [59])
        self.assertEqual([(x["line"], x["type"], x["value"]) for x in m["helperRedirectControllers"]],
                         [(1922, "changestate", 30000), (1928, "changestate", 30100),
                          (1935, "selfstate", 30200), (1941, "selfstate", 30250)])
        st = c["state30000Lifecycle"]
        self.assertEqual((st["headerLine"], st["controllerCount"]), (2712, 7))
        seq = [(x["order"], x["line"], x["type"], x.get("varIndex"), x.get("value")) for x in st["controllers"]]
        self.assertEqual(seq, [
            (0, 2717, "selfstate", None, 0),
            (1, 2722, "assertspecial", None, None),
            (2, 2727, "hitby", None, None),
            (3, 2733, "attackdist", None, None),
            (4, 2738, "varset", 59, -1),
            (5, 2754, "varset", 59, 1),
            (6, 2762, "destroyself", None, None),
        ])
        self.assertTrue(st["controllers"][5]["triggers"].get("var59Negated"))
        self.assertTrue(st["controllers"][5]["triggers"].get("rootVar59"))
        self.assertTrue(st["controllers"][6]["triggers"].get("rootVar59"))

    def test_root_intro_chain_and_7600_gate(self):
        c = load_corpus()
        r = c["rootIntroLifecycle"]
        self.assertEqual(r["state5900"]["changeControllers"][0]["line"], 4038)
        self.assertEqual(r["state5900"]["changeControllers"][0]["value"], 190)
        s190 = r["state190"]["controllers"]
        vr = [x for x in s190 if x["type"] == "varrandom"][0]
        self.assertEqual((vr["line"], vr["varRandomV"], vr["varRandomRANGE"]), (887, 0, "0,2"))
        branches = {x["value"]: x for x in s190 if x["type"] == "changestate"}
        self.assertEqual(branches[191]["triggers"]["varIndices"], [0])
        self.assertEqual(branches[192]["triggers"]["varIndices"], [0])
        self.assertEqual(branches[193]["triggers"]["varIndices"], [0])
        expect = {
            "191": (959, [[16, 4]]), "192": (997, [[21, 4]]), "193": (1035, [[11, 4]]),
            "194": (1073, [[11, 4]]), "195": (1106, [[15, 4]]),
        }
        for st, (line, ge) in expect.items():
            ctrls = [x for x in r["state191to195"][st]["controllers"] if x["type"] == "changestate"]
            self.assertEqual(len(ctrls), 1)
            self.assertEqual((ctrls[0]["line"], ctrls[0]["value"]), (line, 0))
            self.assertEqual(ctrls[0]["triggers"]["animElemTimeGe"], ge)
            self.assertEqual(ctrls[0]["triggers"]["numHelperIds"], [7600])
        self.assertEqual(r["state191to195"]["192"]["controllers"][0]["line"], 975)
        # State 0 common has DestroySelf on IsHelper
        s0 = r["state0"]["controllers"]
        self.assertIn(52, [x["line"] for x in s0 if x["type"] == "destroyself"])
        d0 = [x for x in s0 if x["type"] == "destroyself"][0]
        self.assertTrue(d0["triggers"].get("isHelperNegated") is None and "ishelper" in d0["triggers"]["tokens"])

    def test_engine_anchor_lines_and_references(self):
        c = load_corpus()
        a = {k: v["line"] for k, v in c["engineAnchors"].items()}
        self.assertEqual(len(a), 41)
        self.assertEqual(a["stateCompileCNS"], 7173)
        self.assertEqual(a["stateHeaderSwitchToEnclosing"], 7247)
        self.assertEqual(a["positiveStatedefFirstWins"], 7499)
        self.assertEqual(a["actionRunMinus3Gate"], 12446)
        self.assertEqual(a["actionRunMinus2Gate"], 12453)
        self.assertEqual(a["actionRunMinus1Gate"], 12460)
        self.assertEqual(a["charListActionLoop"], 14018)
        self.assertEqual(a["charListUpdateDestroy"], 14041)
        self.assertEqual(a["bytecodeHelperKeyctrl"], 6201)
        self.assertEqual(a["bytecodeHelperKeyctrlSet"], 6205)
        self.assertEqual(a["numHelperSkipsDestroyed"], 6186)
        self.assertEqual(a["inputUpdateAIHelperSlashGate"], 2599)
        self.assertEqual(a["systemIntroExpiryForcedSelfState"], 3345)
        self.assertEqual(a["systemRoundStateIntroZero"], 1895)
        self.assertEqual(a["systemActionCharListAction"], 2902)
        self.assertEqual(a["systemActionCharUpdate"], 2914)
        self.assertEqual(a["systemActionGlobalTick"], 2925)
        self.assertEqual(c["pinnedEngineBlobs"]["char.go"], "82c17cfd35a9a404979b97f0aa708b10a441e837")
        refs = c["helperIdReferences"]
        self.assertEqual(refs["7600"]["Terry-2-3.cns"]["numHelperGateLines"], [168, 228, 244])
        self.assertEqual(refs["7600"]["Terry.cns"]["numHelperGateLines"], [962, 1000, 1038, 1076, 1109])
        self.assertEqual(len(refs["99999"]["Terry.cmd"]["helperRedirectReadLines"]), 77)
        self.assertEqual(len(refs["99999"]["common_kof.cns"]["helperRedirectReadLines"]), 2)
        self.assertEqual(c["crossChecks"]["timeoutThresholdDerived"], 301)
        self.assertEqual(c["archiveMemberCount"], 41)


class LiveEvidenceTests(unittest.TestCase):
    def test_scenarios_and_cross_contract(self):
        live = load_live()
        self.assertEqual(sorted(live["scenarios"]), [
            "baseline_no_input_timeout", "dual_start_s_early", "hitpause_attack_then_c",
            "pause_rs1_press_c", "pause_rs2_ghost", "prehold_c_f0_p1_long",
            "prehold_z_f0_p2_long", "press_x_latch",
        ])
        self.assertEqual(live["evidenceGrade"]["live"].split()[0], "native-full-engine-measured")
        self.assertEqual(live["referenceEngineCommit"], "5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0")

    def test_baseline_birth_order_own_buffers_and_timeout(self):
        live = load_live()
        s = live["scenarios"]["baseline_no_input_timeout"]
        self.assertEqual([(r["state"], r["first"], r["last"]) for r in s["roundStates"]],
                         [(0, 0, 1), (1, 2, 310), (2, 311, 339)])
        self.assertEqual(s["rs2FirstFrame"], 311)
        self.assertEqual(s["rootStateTransitions"], [
            {"f": 0, "from": 5900, "p": 1, "to": 190},
            {"f": 0, "from": 5900, "p": 2, "to": 190},
            {"f": 1, "from": 190, "p": 1, "to": 192},
            {"f": 1, "from": 190, "p": 2, "to": 191},
            {"f": 304, "from": 192, "p": 1, "to": 0},
            {"f": 304, "from": 191, "p": 2, "to": 0},
        ])
        inst = {(x["p"], x["h"]): x for x in s["helperInstances"]}
        for p in (1, 2):
            for hid, idx in ((40000, 1), (7600, 2), (99999, 3), (30000, 4)):
                self.assertEqual(inst[(p, hid)]["idx"], idx)
                self.assertEqual(inst[(p, hid)]["createdFrame"], 0)
            self.assertEqual(inst[(p, 40000)]["cmdInitOwnValues"], [False])
            for hid in (7600, 99999, 30000):
                self.assertEqual(inst[(p, hid)]["cmdInitFrames"], [0])
                self.assertEqual(inst[(p, hid)]["cmdInitOwnValues"], [True])
            self.assertEqual(inst[(p, 7600)]["destroyCalls"][0]["f"], 303)
            self.assertEqual(inst[(p, 7600)]["removedFrame"], 303)
            self.assertIsNone(inst[(p, 99999)]["removedFrame"])
            self.assertEqual(inst[(p, 99999)]["destroyCalls"], [])
            self.assertEqual(inst[(p, 40000)]["destroyCalls"], [])
        for p in ("p1", "p2"):
            tv = s["h7600VarTimeline"][p]
            self.assertEqual(tv["threshold"], 301)
            self.assertEqual(tv["firstVar2AtOrAboveThreshold"], 303)
            self.assertEqual(tv["var1SetTo1Frames"], [303])
            self.assertEqual(tv["destroyAcceptedFrames"], [303])
            self.assertEqual(tv["removedFrames"], [303])
            self.assertEqual(tv["sampleFrames"]["302"], {"d": False, "v1": 0, "v2": 300})
            self.assertEqual(tv["sampleFrames"]["303"], {"d": False, "v1": 0, "v2": 301})
        self.assertEqual(s["ghostCycles"]["total"], 0)
        self.assertEqual(s["var59WriteCounts"], {"ghost30000": 0, "other": 0, "primary30000": 0, "root": 0})
        f1 = frame(live, "baseline_no_input_timeout", 1)
        root1 = actor(f1, h=0, role="root", p=1)
        self.assertEqual(root1["vr"], [0, 0, 6, 6, 0])
        f2 = frame(live, "baseline_no_input_timeout", 2)
        self.assertEqual(actor(f2, h=0, role="root", p=1)["vr"], [1, 0, 6, 6, 0])
        self.assertEqual(actor(f1, h=7600, p=1)["vr"], [0, 0, 0])
        self.assertEqual(actor(f1, h=40000, p=1)["vr"], [5, 1, 0, 1])
        self.assertTrue(actor(f1, h=99999, p=1)["own"])
        self.assertEqual(actor(f1, h=40000, p=1)["kc"], 8)
        self.assertEqual(actor(f1, h=7600, p=1)["kc"], 9)

    def test_dual_start_s_early_7600_destroy_and_intro_gates(self):
        live = load_live()
        s = live["scenarios"]["dual_start_s_early"]
        self.assertEqual(s["rs2FirstFrame"], 201)
        self.assertEqual([(r["state"], r["first"], r["last"]) for r in s["roundStates"]],
                         [(0, 0, 1), (1, 2, 200), (2, 201, 239)])
        self.assertEqual(s["inputWindowsObserved"], [
            {"buttons": "s", "first": 8, "last": 9, "seat": 2},
            {"buttons": "s", "first": 12, "last": 13, "seat": 3},
        ])
        inst = {(x["p"], x["h"]): x for x in s["helperInstances"]}
        self.assertEqual(inst[(1, 7600)]["destroyCalls"][0]["f"], 8)
        self.assertEqual(inst[(1, 7600)]["removedFrame"], 8)
        self.assertEqual(inst[(2, 7600)]["destroyCalls"][0]["f"], 12)
        self.assertEqual(inst[(2, 7600)]["removedFrame"], 12)
        self.assertEqual(inst[(1, 30000)]["destroyCalls"][0]["f"], 9)
        self.assertEqual(inst[(1, 30000)]["removedFrame"], 9)
        self.assertEqual(inst[(2, 30000)]["destroyCalls"][0]["f"], 13)
        self.assertEqual(inst[(2, 30000)]["removedFrame"], 13)
        self.assertEqual(s["rootStateTransitions"][-2:], [
            {"f": 163, "from": 191, "p": 2, "to": 0},
            {"f": 194, "from": 192, "p": 1, "to": 0},
        ])
        g = s["ghostCycles"]
        self.assertEqual(g["total"], 458)
        self.assertEqual(g["bySeat"]["p1"]["byParentHId"], {"99999": 231})
        self.assertEqual(g["bySeat"]["p2"]["byParentHId"], {"99999": 227})
        for seat in ("p1", "p2"):
            st = g["bySeat"][seat]
            self.assertEqual(st["sameFrameDestroyCount"], st["total"])
            self.assertEqual(st["sameFrameRemoveCount"], st["total"])
            self.assertEqual(st["cmdInitCount"], 0)
            self.assertEqual(st["maxPerFrame"], 1)
        self.assertEqual(s["var59WriteCounts"], {"ghost30000": 0, "other": 0, "primary30000": 2, "root": 2})
        f8 = frame(live, "dual_start_s_early", 8)
        self.assertEqual(f8["inj"], {"p1": "s", "p2": ""})
        self.assertEqual(actor(f8, h=7600, p=1)["ks"], [-8, -8, 1])
        self.assertEqual(actor(f8, h=30000, p=1)["vr"], [0])
        self.assertEqual(actor(frame(live, "dual_start_s_early", 9), h=30000, p=1)["vr"], [-1])

    def test_prehold_c_parent_transition_7600_to_99999(self):
        live = load_live()
        s = live["scenarios"]["prehold_c_f0_p1_long"]
        self.assertEqual(s["rs2FirstFrame"], 311)
        inst = {(x["p"], x["h"]): x for x in s["helperInstances"]}
        self.assertEqual(inst[(1, 30000)]["destroyCalls"][0]["f"], 2)
        self.assertEqual(inst[(1, 30000)]["removedFrame"], 2)
        self.assertEqual(inst[(1, 7600)]["removedFrame"], 303)
        self.assertIsNone(inst[(2, 99999)]["removedFrame"])
        g = s["ghostCycles"]
        self.assertEqual(g["total"], 343)
        st = g["bySeat"]["p1"]
        self.assertEqual(st["byParentHId"], {"7600": 302, "99999": 41})
        self.assertEqual(st["parentRanges"], [
            {"count": 302, "first": 2, "last": 303, "parentHId": 7600},
            {"count": 41, "first": 304, "last": 344, "parentHId": 99999},
        ])
        self.assertEqual(st["sameFrameDestroyCount"], 343)
        self.assertEqual(st["sameFrameRemoveCount"], 343)
        self.assertEqual(st["cmdInitCount"], 0)
        self.assertEqual(st["maxPerFrame"], 1)
        self.assertNotIn("p2", g["bySeat"])
        self.assertEqual(s["var59WriteCounts"], {"ghost30000": 0, "other": 0, "primary30000": 1, "root": 1})
        rootw = [e for e in s["events"] if e["k"] == "var_write" and e["idx"] == 59 and e["a"]["role"] == "root"]
        self.assertEqual([e["f"] for e in rootw], [1])
        primaryw = [e for e in s["events"] if e["k"] == "var_write" and e["idx"] == 59 and e["a"].get("h") == 30000]
        self.assertEqual([(e["f"], e["old"], e["new"]) for e in primaryw], [(1, 0, -1)])

    def test_prehold_z_seat_two_symmetry(self):
        live = load_live()
        s = live["scenarios"]["prehold_z_f0_p2_long"]
        inst = {(x["p"], x["h"]): x for x in s["helperInstances"]}
        self.assertEqual(inst[(2, 30000)]["destroyCalls"][0]["f"], 2)
        self.assertEqual(inst[(2, 30000)]["removedFrame"], 2)
        self.assertEqual(inst[(1, 30000)]["destroyCalls"], [])
        g = s["ghostCycles"]
        self.assertEqual(g["total"], 343)
        self.assertEqual(list(g["bySeat"]), ["p2"])
        self.assertEqual(g["bySeat"]["p2"]["byParentHId"], {"7600": 302, "99999": 41})
        self.assertEqual(g["bySeat"]["p2"]["parentRanges"][0]["first"], 2)
        self.assertEqual(g["bySeat"]["p2"]["parentRanges"][1]["first"], 304)
        self.assertEqual(s["inputWindowsObserved"], [{"buttons": "z", "first": 0, "last": 344, "seat": 3}])

    def test_pause_rs1_parent_7600_and_deferred_sync(self):
        live = load_live()
        s = live["scenarios"]["pause_rs1_press_c"]
        self.assertEqual([(r["state"], r["first"], r["last"]) for r in s["roundStates"]],
                         [(0, 0, 1), (1, 2, 9), (2, 10, 69)])
        self.assertEqual(s["pauseWindows"], [{"count": 12, "first": 4, "last": 15}])
        self.assertEqual(s["rootPauseTrueFrames"], [{"count": 12, "first": 5, "last": 16}])
        inst = {(x["p"], x["h"]): x for x in s["helperInstances"]}
        self.assertEqual(inst[(1, 7600)]["destroyCalls"][0]["f"], 10)
        self.assertEqual(inst[(1, 7600)]["removedFrame"], 10)
        self.assertEqual(inst[(1, 30000)]["destroyCalls"][0]["f"], 17)
        self.assertEqual(inst[(1, 30000)]["removedFrame"], 17)
        self.assertEqual(s["h7600VarTimeline"]["p1"]["var1SetTo1Frames"], [10])
        self.assertEqual(s["h7600VarTimeline"]["p1"]["sampleFrames"]["10"], {"d": False, "v1": 0, "v2": 8})
        ev59 = [(e["f"], e["a"]["role"], e["old"], e["new"]) for e in s["events"] if e["k"] == "var_write" and e["idx"] == 59]
        self.assertEqual(ev59, [(8, "helper", 0, -1), (16, "root", 0, -1)])
        self.assertEqual(s["var59WriteCounts"], {"ghost30000": 0, "other": 0, "primary30000": 1, "root": 1})
        g = s["ghostCycles"]
        self.assertEqual(g["total"], 53)
        self.assertEqual(g["bySeat"]["p1"]["byParentHId"], {"99999": 53})
        self.assertEqual(g["bySeat"]["p1"]["firstFrame"], 17)
        self.assertEqual(g["bySeat"]["p1"]["sameFrameRemoveCount"], 53)
        f8 = frame(live, "pause_rs1_press_c", 8)
        self.assertTrue(actor(f8, h=0, role="root", p=1)["pz"])
        self.assertFalse(actor(f8, h=7600, p=1)["pz"])
        self.assertFalse(actor(f8, h=99999, p=1)["pz"])
        self.assertEqual(actor(f10 := frame(live, "pause_rs1_press_c", 10), h=99999, p=1)["vr"],
                         [0, 0, 0, 0, 1, 0, 0, 0])
        self.assertTrue(actor(f10, h=0, role="root", p=1)["pz"])
        self.assertTrue(actor(frame(live, "pause_rs1_press_c", 16), h=0, role="root", p=1)["pz"])

    def test_pause_rs2_ghost_and_deferred_fields(self):
        live = load_live()
        s = live["scenarios"]["pause_rs2_ghost"]
        self.assertEqual(s["rs2FirstFrame"], 311)
        self.assertEqual(s["pauseWindows"], [{"count": 12, "first": 316, "last": 327}])
        self.assertEqual(s["rootPauseTrueFrames"], [{"count": 12, "first": 317, "last": 328}])
        inst = {(x["p"], x["h"]): x for x in s["helperInstances"]}
        self.assertEqual(inst[(1, 30000)]["destroyCalls"][0]["f"], 316)
        self.assertEqual(inst[(1, 30000)]["removedFrame"], 316)
        self.assertEqual(inst[(1, 7600)]["removedFrame"], 303)
        self.assertIsNone(inst[(1, 99999)]["removedFrame"])
        g = s["ghostCycles"]["bySeat"]["p1"]
        self.assertEqual(g["total"], 28)
        self.assertEqual(g["byParentHId"], {"99999": 28})
        self.assertEqual((g["firstFrame"], g["lastFrame"]), (316, 343))
        self.assertEqual(g["sameFrameDestroyCount"], 28)
        self.assertEqual(g["sameFrameRemoveCount"], 28)
        self.assertEqual(g["cmdInitCount"], 0)
        rootw = [(e["f"], e["new"]) for e in s["events"] if e["k"] == "var_write" and e["idx"] == 59 and e["a"]["role"] == "root"]
        self.assertEqual(rootw, [(315, -1)])
        f316 = frame(live, "pause_rs2_ghost", 316)
        self.assertEqual(f316["pt"], 12)
        self.assertTrue(actor(f316, h=99999, p=1)["pz"] is False)
        self.assertTrue(actor(frame(live, "pause_rs2_ghost", 328), h=0, role="root", p=1)["pz"])

    def test_hitpause_parent_99999_and_sync_during_hitpause(self):
        live = load_live()
        s = live["scenarios"]["hitpause_attack_then_c"]
        self.assertEqual(s["rs2FirstFrame"], 311)
        self.assertEqual(s["hitPauseWindows"], {"p1": [{"count": 11, "first": 319, "last": 329}]})
        self.assertEqual(s["inputWindowsObserved"], [{"buttons": "c", "first": 321, "last": 322, "seat": 2}])
        self.assertEqual(s["assertWindowsObserved"], [{"buttons": "a", "first": 314, "last": 314, "seat": 2}])
        inst = {(x["p"], x["h"]): x for x in s["helperInstances"]}
        self.assertEqual(inst[(1, 30000)]["destroyCalls"][0]["f"], 322)
        self.assertEqual(inst[(1, 30000)]["removedFrame"], 322)
        self.assertEqual(inst[(1, 7600)]["removedFrame"], 303)
        rootw = [(e["f"], e["old"], e["new"]) for e in s["events"] if e["k"] == "var_write" and e["idx"] == 59 and e["a"]["role"] == "root"]
        self.assertEqual(rootw, [(322, 0, -1)])
        helperw = [(e["f"], e["old"], e["new"]) for e in s["events"] if e["k"] == "var_write" and e["idx"] == 59 and e["a"].get("h") == 30000]
        self.assertEqual(helperw, [(321, 0, -1)])
        g = s["ghostCycles"]["bySeat"]["p1"]
        self.assertEqual(g["total"], 22)
        self.assertEqual(g["byParentHId"], {"99999": 22})
        self.assertEqual((g["firstFrame"], g["lastFrame"]), (322, 343))
        self.assertEqual(g["sameFrameDestroyCount"], 22)
        self.assertEqual(g["sameFrameRemoveCount"], 22)
        self.assertEqual(g["cmdInitCount"], 0)
        f322 = frame(live, "hitpause_attack_then_c", 322)
        self.assertEqual(actor(f322, h=0, role="root", p=1)["hp"], 8)
        self.assertEqual(actor(f322, h=0, role="root", p=1)["vr"], [1, 0, 6, 6, 0])
        self.assertEqual(actor(f322, h=0, role="root", p=1)["v"], 0)
        self.assertEqual(actor(f322, h=99999, p=1)["st"], 99999)
        f323 = frame(live, "hitpause_attack_then_c", 323)
        self.assertEqual(actor(f323, h=0, role="root", p=1)["vr"], [1, 0, 6, 6, -1])
        self.assertEqual(actor(f323, h=0, role="root", p=1)["v"], -1)
        self.assertEqual(actor(f323, h=0, role="root", p=1)["hp"], 7)

    def test_press_x_99999_own_latch_and_7600_ghost_parent(self):
        live = load_live()
        s = live["scenarios"]["press_x_latch"]
        self.assertEqual(s["inputWindowsObserved"], [{"buttons": "x", "first": 6, "last": 6, "seat": 2}])
        w = [(e["f"], e["op"], e["old"], e["new"]) for e in s["events"]
             if e["k"] == "var_write" and e["a"].get("h") == 99999 and e["idx"] == 0]
        self.assertEqual(w, [(6, "set", 0, 3), (6, "add", 3, 2), (7, "add", 2, 1), (8, "add", 1, 0)])
        self.assertEqual(s["var59WriteCounts"], {"ghost30000": 0, "other": 0, "primary30000": 1, "root": 1})
        inst = {(x["p"], x["h"]): x for x in s["helperInstances"]}
        self.assertEqual(inst[(1, 30000)]["destroyCalls"][0]["f"], 7)
        self.assertEqual(inst[(1, 30000)]["removedFrame"], 7)
        self.assertEqual(inst[(1, 7600)]["destroyCalls"], [])
        g = s["ghostCycles"]["bySeat"]["p1"]
        self.assertEqual(g["total"], 11)
        self.assertEqual(g["byParentHId"], {"7600": 11})
        self.assertEqual((g["firstFrame"], g["lastFrame"]), (7, 17))
        self.assertEqual(g["sameFrameRemoveCount"], 11)
        f6 = frame(live, "press_x_latch", 6)
        self.assertEqual(actor(f6, h=99999, p=1)["vr"][0], 0)
        self.assertEqual(actor(frame(live, "press_x_latch", 7), h=99999, p=1)["vr"][0], 2)
        self.assertEqual(actor(frame(live, "press_x_latch", 8), h=99999, p=1)["vr"][0], 1)


class EnvironmentReproductionTests(unittest.TestCase):
    def test_regenerate_corpus_and_archive_name_scan(self):
        archive = env_any("R19S_ARCHIVE", "R19C_TERRY_ZIP")
        source = env_any("R19S_REF_SOURCE", "R19C_REF_SOURCE")
        if not archive or not source:
            self.skipTest("R19S_ARCHIVE/R19C_TERRY_ZIP or R19S_REF_SOURCE/R19C_REF_SOURCE not set")
        with tempfile.TemporaryDirectory() as td:
            out = Path(td) / "corpus.json"
            proc = subprocess.run([sys.executable, "-B", str(TOOLS / "parent_helper_corpus_audit.py"),
                                   "--archive", archive, "--source", source, "--output", str(out)],
                                  capture_output=True, text=True, timeout=120)
            self.assertEqual(proc.returncode, 0, proc.stderr[-500:])
            self.assertEqual(out.read_bytes(), CORPUS.read_bytes())
        # Non-ASCII archive command names must never appear in committed files.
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
        for p in [CORPUS, LIVE, TOOLS / "r19s_probe.go", TOOLS / "parent_helper_live_replay.py"]:
            txt = p.read_text(encoding="utf-8")
            for nm in names:
                self.assertNotIn(nm, txt, "private name leaked in " + p.name)

    def test_regenerate_live_evidence_matches_committed(self):
        archive = env_any("R19S_ARCHIVE", "R19C_TERRY_ZIP")
        runtime = env_any("R19S_RUNTIME")
        if not archive or not runtime:
            self.skipTest("R19S_ARCHIVE/R19C_TERRY_ZIP or R19S_RUNTIME not set")
        dll = env_any("R19S_DLL_DIR")
        with tempfile.TemporaryDirectory() as td:
            out = Path(td) / "live.json"
            raw_dir = Path(td) / "raw"
            cmd = [sys.executable, "-B", str(TOOLS / "parent_helper_live_replay.py"),
                   "--runtime", runtime, "--archive", archive, "--raw-dir", str(raw_dir),
                   "--output", str(out), "--timeout", "120"]
            if dll:
                cmd += ["--dll-dir", dll]
            proc = subprocess.run(cmd, capture_output=True, text=True, timeout=420)
            self.assertEqual(proc.returncode, 0, (proc.stdout[-1000:] + proc.stderr[-1000:]))
            self.assertEqual(out.read_bytes(), LIVE.read_bytes())


if __name__ == "__main__":
    unittest.main()
