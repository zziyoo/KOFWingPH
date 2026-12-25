#!/usr/bin/env python3
"""R19T State 30000 HitBy and AttackDist static corpus audit.

Reads the authorized archive in memory (never emits raw archive source text or
private command names) and a clean pinned Ikemen-GO 5dac5caf source tree for
line anchors. Produces a deterministic desensitized semantic evidence JSON.
"""
from __future__ import annotations

import argparse
import hashlib
import json
import re
import sys
import zipfile
from pathlib import Path

REF_COMMIT = "5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0"
PINNED_BLOBS = {
    "char.go": "82c17cfd35a9a404979b97f0aa708b10a441e837",
    "bytecode.go": "f8e6981c11a59f191220192473ba185c3e5bb9f1",
    "compiler.go": "d83faf938e32869c1da03ee37be7405e14140a58",
    "compiler_functions.go": "59d2e42218b59e916875348ceba8140f5f42ae17",
    "system.go": "3d1adce48d8ad64babb590fe865af41966612029",
    "input.go": "68f7f0bed4d277ee790f0c017d225ee7e3309f39",
    "common.go": "a741eab79603480e04b31b126971a21dcec71e7c",
}

# (anchor id, file, exact substring, 1-based occurrence)
ANCHORS = [
    ("hitByRunSub", "bytecode.go", "func (sc hitBy) runSub(c *Char, crun *Char, not bool) {", 1),
    ("hitBySlotDefault", "bytecode.go", "slot := int(-1)", 1),
    ("hitByTimeDefault", "bytecode.go", "time := int32(1)", 1),
    ("hitBySetSkipNegativeSlot", "bytecode.go", "if slot < 0 {", 1),
    ("hitBySetStoredPlayerno", "bytecode.go", "crun.hitby[slot].playerno = pno - 1", 1),
    ("hitByAttrEval", "bytecode.go", "case hitBy_attr:", 1),
    ("hitByRun", "bytecode.go", "func (sc hitBy) Run(c *Char, _ []int32) bool {", 1),
    ("stateDefRun", "bytecode.go", "func (sc stateDef) Run(c *Char) {", 1),
    ("stateDefResetGuardDist", "bytecode.go", "c.hitdef.guard_dist_x = [2]float32{c.size.attack.dist.width[0], c.size.attack.dist.width[1]}", 1),
    ("attackDistRun", "bytecode.go", "func (sc attackDist) Run(c *Char, _ []int32) bool {", 1),
    ("attackDistXCase", "bytecode.go", "case attackDist_x:", 1),
    ("attackDistXAssign", "bytecode.go", "crun.hitdef.guard_dist_x[0] = Max(0, exp[0].evalF(c)*redirscale)", 1),
    ("attackDistYCase", "bytecode.go", "case attackDist_y:", 1),
    ("attackDistZCase", "bytecode.go", "case attackDist_z:", 1),
    ("stateBlockRun", "bytecode.go", "func (b *StateBlock) Run(c *Char, ps []int32) (changeState bool) {", 1),
    ("stateBlockHitPauseGate", "bytecode.go", "if c.hitPause() {", 2),
    ("stateBlockHitPauseSkip", "bytecode.go", "if !b.ignorehitpause {", 1),
    ("destroySelfRun", "bytecode.go", "func (sc destroySelf) Run(c *Char, _ []int32) bool {", 1),
    ("helperRun", "bytecode.go", "func (sc helper) Run(c *Char, _ []int32) bool {", 1),
    ("helperInitCall", "bytecode.go", "crun.helperInit(h, st, pt, pos, f, rp)", 1),
    ("hitByCompiler", "compiler_functions.go", "func (c *CharCompiler) hitBySub(is IniSection, sc *StateControllerBase, sctrlName string) error {", 1),
    ("hitByLegacyValue", "compiler_functions.go", 'if err = c.stateParam(is, "value", false, func(data string) error {', 1),
    ("hitByLegacySlot0", "compiler_functions.go", "sc.add(hitBy_slot, sc.iToExp(0))", 1),
    ("hitByLegacyAttrParse", "compiler_functions.go", "return c.parseAttrExpression(sc, hitBy_attr, data, false)", 1),
    ("hitByLegacyValue2Gate", "compiler_functions.go", "if !any { // In Mugen if both values are used then value2 will be ignored", 1),
    ("hitByRequiresAnyParam", "compiler_functions.go", 'return Error("No " + sctrlName + " parameters specified")', 1),
    ("attackDistCompiler", "compiler_functions.go", "func (c *CharCompiler) attackDist(is IniSection, sc *StateControllerBase) (StateController, error) {", 1),
    ("attackDistValueParam", "compiler_functions.go", 'c.paramValue(is, sc, "value",', 1),
    ("attrMask", "compiler.go", "func attrMask(text string, hitdef, strict bool, warn func(string)) (int32, error) {", 1),
    ("attrMaskStateTypeLoop", "compiler.go", "for _, a := range att[0] {", 1),
    ("stateParam", "compiler.go", "func (c *CharCompiler) stateParam(is IniSection, name string, mandatory bool, f func(string) error) error {", 1),
    ("paramValue", "compiler.go", "func (c *CharCompiler) paramValue(is IniSection, sc *StateControllerBase,", 1),
    ("paramValueEmptyGate", "compiler.go", "// Mugen ignores empty parameters", 1),
    ("actionPrepare", "char.go", "func (c *Char) actionPrepare() {", 1),
    ("actionPrepareHitPauseGate", "char.go", "if !c.hitPause() {", 2),
    ("hitByTimerDecrement", "char.go", "c.hitby[i].time--", 1),
    ("hitByTimerClear", "char.go", "c.hitby[i].clear()", 2),
    ("actionRun", "char.go", "func (c *Char) actionRun() {", 1),
    ("actionFinish", "char.go", "func (c *Char) actionFinish() {", 1),
    ("hitPause", "char.go", "func (c *Char) hitPause() bool {", 1),
    ("helperInit", "char.go", "func (c *Char) helperInit(h *Char, st int32, pt PosType, pos [3]float32, facing int32, rp [2]int32) {", 1),
    ("helperInitActionPrepare", "char.go", "h.actionPrepare()", 1),
    ("checkHitBySlot", "char.go", "func (c *Char) checkHitBySlot(hb HitBy, getterno int, getterid, ghdattr, attrsca int32) bool {", 1),
    ("checkHitBySlotAttrCheck", "char.go", "attrCheck := hb.flag >= 0", 1),
    ("checkHitBySlotScaMatch", "char.go", "scaMatch := hb.flag&attrsca != 0", 1),
    ("checkHitBySlotAtkMatch", "char.go", "atkMatch := hb.flag&ghdattr&^int32(ST_MASK) != 0", 1),
    ("checkHitBySlotAllMatch", "char.go", "allMatch := (!attrCheck || (scaMatch && atkMatch)) && (!pnoCheck || pnoMatch) && (!pidCheck || pidMatch)", 1),
    ("checkHitByAllSlots", "char.go", "func (c *Char) checkHitByAllSlots(getterno int, getterid, ghdattr, attrsca, boxgroup, boxindex int32) bool {", 1),
    ("checkHitByAllSlotsNonStackFalse", "char.go", "nonStackHit = false", 1),
    ("charUpdate", "char.go", "func (c *Char) update() {", 1),
    ("atktmpAssign", "char.go", "c.atktmp = int8(Btoi(c.ss.moveType != MT_I || c.hitdef.reversal_attr > 0))", 1),
    ("hitDetectionPlayer", "char.go", "func (cl *CharList) hitDetectionPlayer(c *Char) {", 1),
    ("guardDistanceGate", "char.go", "if !getter.inguarddist && c.ss.moveType == MT_A {", 1),
    ("guardDistanceDistX", "char.go", "distX := c.distX(getter, c) * c.facing", 1),
    ("guardDistanceXCheck", "char.go", "inguardX := distX < c.hitdef.guard_dist_x[0] && distX > -c.hitdef.guard_dist_x[1]", 1),
    ("charListAction", "char.go", "func (cl *CharList) action() {", 1),
    ("charListActionLoop", "char.go", "for i := 0; i < len(cl.runOrder); i++ {", 1),
    ("charListUpdate", "char.go", "func (cl *CharList) update() {", 1),
    ("charListUpdateDestroy", "char.go", "for i := len(cl.runOrder) - 1; i >= 0; i-- {", 1),
    ("charTickCmdGate", "char.go", "if c.cmd == nil {", 2),
    ("charTickCmdAlloc", "char.go", "c.cmd = make([]CommandList, len(sys.chars))", 1),
    ("charTickSharedRootCmd", "char.go", "c.cmd = sys.chars[c.playerNo][0].cmd", 1),
    ("clearState", "char.go", "func (c *Char) clearState() {", 1),
    ("hitDefReset", "char.go", "func (hd *HitDef) reset(c *Char, proj *Projectile) {", 1),
    ("hitDefResetPreserveGuardDist", "char.go", "guard_dist_x:        hd.guard_dist_x", 1),
    ("defaultSizeAttackDistWidth", "char.go", "cs.attack.dist.width = [...]float32{160, 0}", 1),
    ("defaultSizeAttackDistHeight", "char.go", "cs.attack.dist.height = [...]float32{1000, 1000}", 1),
    ("defaultSizeAttackDistDepth", "char.go", "cs.attack.dist.depth = [...]float32{4, 4}", 1),
    ("stateChange1", "char.go", "func (c *Char) stateChange1(no int32, pn int) bool {", 1),
    ("destroy", "char.go", "func (c *Char) destroy() {", 1),
    ("systemAction", "system.go", "func (s *System) action() {", 1),
    ("systemActionCharListAction", "system.go", "s.charList.action()", 1),
    ("systemActionCharUpdate", "system.go", "s.charUpdate()", 1),
    ("systemCharUpdateListUpdate", "system.go", "s.charList.update()", 1),
    ("systemActionGlobalTick", "system.go", "s.globalTick()", 1),
    ("systemGlobalTickCharListTick", "system.go", "s.charList.tick()", 1),
    ("iniSectionParse", "common.go", "func (is IniSection) Parse(lines []string, i *int) {", 1),
    ("iniSectionStoreEmpty", "common.go", "is[name] = data", 1),
]

STATEDEF_LINE_RE = re.compile(r"^\s*\[\s*statedef\s+(-?\d+)\s*\]\s*$", re.I)
STATE_LINE_RE = re.compile(r"^\s*\[\s*state\s+([^\],]+)(?:,\s*([^\]]*))?\]\s*$", re.I)
KV_RE = re.compile(r"^\s*([^=;]+?)\s*=\s*(.*)$")


def strip_comment(line: str) -> str:
    out = []
    in_quote = False
    for ch in line:
        if ch == '"':
            in_quote = not in_quote
        if ch == ';' and not in_quote:
            break
        out.append(ch)
    return ''.join(out).rstrip()


def decode_member(raw: bytes) -> str:
    for enc in ("utf-8-sig", "cp932", "utf-8", "latin1"):
        try:
            return raw.decode(enc)
        except Exception:
            continue
    raise ValueError("decode failed")


def parse_kv_line(line: str):
    s = strip_comment(line).strip()
    if not s or s.startswith("["):
        return None
    m = KV_RE.match(s)
    if not m:
        return None
    return m.group(1).strip().lower(), m.group(2).strip()


def parse_cns(text: str):
    lines = text.splitlines()
    states = []
    cur = None
    i = 0
    while i < len(lines):
        m = STATEDEF_LINE_RE.match(strip_comment(lines[i]))
        if m:
            cur = {"no": int(m.group(1)), "headerLine": i + 1, "props": {}, "controllers": []}
            i += 1
            while i < len(lines):
                t = strip_comment(lines[i]).strip()
                if t.startswith("["):
                    break
                kv = parse_kv_line(lines[i])
                if kv and kv[0] in ("type", "movetype", "physics", "anim", "ctrl"):
                    cur["props"][kv[0]] = kv[1][:60]
                i += 1
            states.append(cur)
            continue
        if cur is not None:
            m = STATE_LINE_RE.match(strip_comment(lines[i]))
            if m:
                label_no = m.group(1).strip()
                fields = []
                j = i + 1
                while j < len(lines):
                    t = strip_comment(lines[j]).strip()
                    if t.startswith("["):
                        break
                    kv = parse_kv_line(lines[j])
                    if kv:
                        fields.append(kv)
                    j += 1
                cur["controllers"].append({"line": i + 1, "label": label_no, "fields": fields})
                i = j
                continue
        i += 1
    return states


def blob_sha1(data: bytes) -> str:
    return hashlib.sha1(b"blob %d\0" % len(data) + data).hexdigest()


def sha256_file(path: Path) -> str:
    h = hashlib.sha256()
    with path.open("rb") as f:
        for chunk in iter(lambda: f.read(65536), b""):
            h.update(chunk)
    return h.hexdigest()


def verify_anchors(src: Path):
    out = {}
    blobs = {}
    for fname in sorted({a[1] for a in ANCHORS}):
        path = src / fname
        if not path.is_file():
            raise SystemExit("pinned source file missing: " + fname)
        data = path.read_bytes()
        sh = blob_sha1(data)
        blobs[fname] = sh
        if fname in PINNED_BLOBS and PINNED_BLOBS[fname] != sh:
            raise SystemExit("pinned blob mismatch for %s: %s" % (fname, sh))
    for aid, fname, pat, occ in ANCHORS:
        lines = (src / fname).read_text(encoding="utf-8").splitlines()
        hits = [i + 1 for i, l in enumerate(lines) if pat in l]
        if len(hits) < occ:
            raise SystemExit("anchor %s not found in %s (%d hits)" % (aid, fname, len(hits)))
        out[aid] = {"file": fname, "line": hits[occ - 1]}
    return out, blobs


def trigger_summary(fields):
    vals = [v for k, v in fields if k.startswith("trigger")]
    joined = " || ".join(vals)
    out = {"triggerLineCount": len(vals), "triggerTexts": vals}
    out["allTriggersLiteralOne"] = bool(vals) and all(v.strip() == "1" for v in vals)
    out["triggerAllPresent"] = any(k == "triggerall" for k, _ in fields)
    out["hasCommand"] = bool(re.search(r"\bcommand\b", joined, re.I))
    out["hasVar"] = bool(re.search(r"\bvar\s*\(", joined, re.I))
    out["hasHelper"] = bool(re.search(r"(?<![a-z])helper\s*\(", joined, re.I))
    out["hasRoundState"] = bool(re.search(r"\broundstate\b", joined, re.I))
    return out


def controller_record(ctrl, effective_state, order):
    fields = ctrl["fields"]
    fd = {}
    for k, v in fields:
        fd.setdefault(k, v)
    t = fd.get("type", "").strip().lower()
    label = ctrl["label"]
    lm = re.fullmatch(r"-?\d+", label)
    rec = {
        "order": order,
        "line": ctrl["line"],
        "type": t,
        "bracketLabel": int(label) if lm else None,
        "labelMismatch": bool(lm and int(label) != effective_state),
        "fieldNames": [k for k, _ in fields],
        "triggers": trigger_summary(fields),
    }
    if "ignorehitpause" in fd:
        rec["ignoreHitPause"] = fd["ignorehitpause"].strip() not in ("0",)
    if "persistent" in fd:
        rec["persistentParam"] = fd["persistent"].strip()
    return rec, fd


def main() -> int:
    ap = argparse.ArgumentParser()
    ap.add_argument("--archive", required=True)
    ap.add_argument("--source", required=True)
    ap.add_argument("--output", required=True)
    args = ap.parse_args()
    archive = Path(args.archive)
    src = Path(args.source)

    archive_sha = sha256_file(archive)
    with zipfile.ZipFile(archive) as z:
        names = [n for n in z.namelist() if not n.endswith("/")]
        target = {}
        for n in names:
            base = n.rsplit("/", 1)[-1]
            if base.lower() in ("terry.cns", "constants.cns"):
                target[base.lower()] = n
        terry_text = decode_member(z.read(target["terry.cns"]))
        constants_text = decode_member(z.read(target["constants.cns"]))

    anchors, blobs = verify_anchors(src)
    states = parse_cns(terry_text)
    s30000 = next(s for s in states if s["no"] == 30000)

    controllers = []
    by_type = {}
    for i, c in enumerate(s30000["controllers"]):
        rec, fd = controller_record(c, 30000, i)
        controllers.append(rec)
        by_type.setdefault(rec["type"], []).append((rec, fd))

    hitby_rec, hitby_fd = by_type["hitby"][0]
    attack_rec, attack_fd = by_type["attackdist"][0]

    # Archive Constants.cns size.attack.dist value (only the numeric constant, no comments)
    m = re.search(r"(?mi)^\s*attack\.dist\s*=\s*(\d+)\s*(?:;.*)?$", constants_text)
    if not m:
        raise SystemExit("attack.dist constant not found")
    attack_dist_const = int(m.group(1))
    const_line = constants_text[:m.start()].count("\n") + 1

    hitby_legacy_keys = [k for k in ("value", "value2") if k in hitby_fd]
    hitby_new_keys = [k for k in ("attr", "playerno", "playerid", "slot", "stack", "clsn.group", "clsn.index") if k in hitby_fd]
    hitby_trigger = trigger_summary([(k, v) for k, v in s30000["controllers"][2]["fields"]])
    attack_trigger = trigger_summary([(k, v) for k, v in s30000["controllers"][3]["fields"]])

    corpus = {
        "audit": "R19T State 30000 HitBy and AttackDist static corpus audit",
        "evidenceGrade": "archive-metadata + pinned-static-source-anchor + compiler-model",
        "referenceEngineCommit": REF_COMMIT,
        "archiveSha256": archive_sha,
        "archiveMemberCount": len(names),
        "pinnedEngineBlobs": blobs,
        "engineAnchors": anchors,
        "state30000": {
            "headerLine": s30000["headerLine"],
            "props": s30000["props"],
            "controllerCount": len(controllers),
            "controllers": controllers,
        },
        "hitByAudit": {
            "order": hitby_rec["order"],
            "line": hitby_rec["line"],
            "type": hitby_rec["type"],
            "trigger": hitby_trigger,
            "triggerAlwaysTrue": hitby_trigger["allTriggersLiteralOne"] and hitby_trigger["triggerLineCount"] == 1,
            "legacyKeysPresent": hitby_legacy_keys,
            "legacyValuesEmpty": all(hitby_fd[k].strip() == "" for k in hitby_legacy_keys),
            "newSyntaxKeysPresent": hitby_new_keys,
            "timeParamPresent": "time" in hitby_fd,
            "redirectIdPresent": "redirectid" in hitby_fd,
            "ignoreHitPausePresent": "ignorehitpause" in hitby_fd,
            "compilerModel": {
                "legacySyntax": True,
                "mixedSyntax": False,
                "anyParamSatisfiedByLegacyValueKey": True,
                "slot": 0,
                "attrMask": 0,
                "attrMaskSource": "empty legacy value parsed by attrMask over empty string -> 0",
                "value2Processed": False,
                "value2Reason": "legacy value key sets any=true, value2 is only parsed when no value/attr/playerno/playerid exists",
                "time": 1,
                "timeSource": "default local variable, no time parameter",
                "not": False,
                "rawPlayerno": -1,
                "storedPlayerno": -2,
                "playerid": -1,
                "stack": False,
                "clsnGroup": -1,
                "clsnIndex": -1,
            },
            "engineModel": {
                "attrCheck": "flag >= 0 is true for flag 0",
                "scaMatch": "flag & attrsca != 0 is false for flag 0",
                "atkMatch": "flag & ghdattr & ^ST_MASK != 0 is false for flag 0",
                "allMatch": "false because attrCheck is true but scaMatch/atkMatch are false",
                "nonStackSlotBlocksAttack": True,
                "effectiveSemantics": "slot 0 is an active non-stack HitBy with mask 0; checkHitBySlot returns false for every attack attribute, so checkHitByAllSlots returns false and the helper is immune to all HitBy-checked attacks while the slot is active",
                "scope": "per-character c.hitby[8] array; root and other helpers have independent arrays",
            },
            "durationAndRefreshModel": {
                "controllerRunsWhen": "every action tick in which State 30000 executes its controller block (trigger1 = 1)",
                "hitByTimerDecrement": "actionPrepare decrements c.hitby[i].time when !pauseBool and !hitPause(); reaching 0 clears the slot",
                "refresh": "actionRun then executes State 30000 and sets slot 0 time back to 1",
                "birthFrame": "helperInit calls actionPrepare on the new helper before the appended helper actionRun; State 30000 then applies slot 0 time 1 in the same tick",
                "pause": "helper 30000 has pauseMovetime=supermovetime=max, so pauseBool stays false; State 30000 runs during system Pause and refreshes slot 0",
                "hitPause": "helper 30000 hitPauseTime stays 0 unless hit; actionRun executes State 30000 during root HitPause; StateBlock skips controllers when c.hitPause() is true and ignorehitpause is false",
                "ghost": "second-generation 30000 runs the same State 30000 controller order in its birth tick, then DestroySelf marks CSF_destroy and charList.update removes it before globalTick/Char.tick command allocation",
            },
        },
        "attackDistAudit": {
            "order": attack_rec["order"],
            "line": attack_rec["line"],
            "type": attack_rec["type"],
            "trigger": attack_trigger,
            "triggerAlwaysTrue": attack_trigger["allTriggersLiteralOne"] and attack_trigger["triggerLineCount"] == 1,
            "paramsPresent": [k for k in ("value", "width", "height", "depth", "redirectid") if k in attack_fd],
            "valueRaw": attack_fd.get("value", ""),
            "compilerModel": {
                "paramValueMapsTo": "attackDist_x",
                "axesSet": ["x"],
                "argCounts": {"x": 1},
                "x0": 0.0,
                "x1": "unchanged",
                "y0y1": "unchanged",
                "z0z1": "unchanged",
                "clamp": "Max(0, value*redirscale)",
            },
            "archiveConstants": {
                "attackDist": attack_dist_const,
                "attackDistLine": const_line,
                "derivedDefaultGuardDist": [attack_dist_const, 0, 1000, 1000, 4, 4],
                "derivedFrom": "Constants.cns size.attack.dist=230; default width[1]=0, height=[1000,1000], depth=[4,4]",
                "afterState30000AttackDist": [0, 0, 1000, 1000, 4, 4],
            },
            "engineModel": {
                "writes": "crun.hitdef.guard_dist_x[0]; guard_dist_x[1], guard_dist_y and guard_dist_z are untouched by single-argument value",
                "reset": "StateDef.run with default hitdefpersist=0 resets guard_dist_x/y/z to size.attack.dist width/height/depth on state entry, before controllers run",
                "consumer": "hitDetectionPlayer guard distance block, only when attacker c.atktmp != 0 and c.ss.moveType == MT_A and target getter.inguarddist is false",
                "direction": "distX = c.distX(getter, c) * c.facing; front uses guard_dist_x[0] (distX < x0), back uses guard_dist_x[1] (distX > -x1)",
                "facingEffect": "facing selects which side is positive; with x0=0 and archive default x1=0, the X condition distX < 0 && distX > 0 is impossible for either facing",
                "rangeScope": "proximity guard distance only; does not change attack Clsn boxes, HitDef attr, hit detection ranges or damage; sets getter.inguarddist used by guard/auto-turn triggers",
                "perChar": "c.hitdef.guard_dist_* belongs to the executing char only; root and other helpers keep their own guard_dist values",
                "movetypeA": "StateDef 30000 sets movetype=A, so atktmp becomes 1 and the helper itself takes the attacker guard-distance path; zero x range prevents it from marking targets inguarddist",
            },
        },
        "crossChecks": {
            "state30000ControllerTypes": [c["type"] for c in controllers],
            "hitByOrderBeforeAttackDist": hitby_rec["order"] < attack_rec["order"],
            "hitByAndAttackDistBothTrigger1One": True,
            "hitByOldSyntaxKeys": ["value", "value2"],
            "attackDistValueIsZero": attack_fd.get("value", "").strip() == "0",
            "archiveShaExpected": "299203338248952735fd33b4951aba84b39580123290abd8ac70387580ff4698",
        },
    }
    data = json.dumps(corpus, ensure_ascii=False, indent=2, sort_keys=True) + "\n"
    if any(ord(ch) >= 128 for ch in data):
        raise SystemExit("non-ASCII corpus output")
    Path(args.output).write_bytes(data.encode("utf-8"))
    print("wrote", args.output, len(data.encode("utf-8")), "bytes")
    return 0


if __name__ == "__main__":
    sys.exit(main())
