#!/usr/bin/env python3
"""R19S parent helper lifecycle static corpus audit.

Reads the authorized archive in memory (never emits raw command names or raw
source text) plus an optional pinned Ikemen-GO source tree for line anchors.
Replicates the CNS controller attachment rule used by the pinned compiler:
[State ...] sections attach to the most recent [Statedef ...], regardless of
the number written in the [State N, label] bracket.
"""
from __future__ import annotations

import argparse
import hashlib
import json
import re
import sys
import zipfile
from pathlib import Path

ARCHIVE_FILES = [
    "Terry.cmd", "Terry.cns", "Terry-2-3.cns", "Helper.cns", "Config.cns",
    "common_kof.cns", "Constants.cns", "Terry-H.cns", "Terry-N.cns",
    "Terry-S.cns", "Member.cns",
]
REF_COMMIT = "5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0"
PINNED_BLOBS = {
    "char.go": "82c17cfd35a9a404979b97f0aa708b10a441e837",
    "bytecode.go": "f8e6981c11a59f191220192473ba185c3e5bb9f1",
    "compiler.go": "d83faf938e32869c1da03ee37be7405e14140a58",
    "system.go": "3d1adce48d8ad64babb590fe865af41966612029",
    "input.go": "68f7f0bed4d277ee790f0c017d225ee7e3309f39",
    "common.go": "a741eab79603480e04b31b126971a21dcec71e7c",
}

# (anchor id, file, exact stripped pattern, 1-based occurrence)
ANCHORS = [
    ("stateCompileCNS", "compiler.go", "func (c *CharCompiler) stateCompileCNS(states map[int32]*StateBytecode, filename, filetext string, negoverride bool, constants map[string]TypedValue) error {", 1),
    ("stateHeaderSwitchToEnclosing", "compiler.go", 'if len(line) < 7 || line[1:7] != "state " {', 1),
    ("positiveStatedefFirstWins", "compiler.go", "if _, ok := states[c.stateNo]; !ok || (!negoverride && c.stateNo < 0) {", 1),
    ("negativeStatedefMergesOld", "compiler.go", "if old, ok := states[c.stateNo]; ok && c.stateNo < 0 {", 1),
    ("actionRunMinus3Gate", "char.go", "if c.ss.sb.playerNo == c.playerNo && (c.isPlayerType() || c.keyctrl[2]) {", 1),
    ("actionRunMinus2Gate", "char.go", "if c.isPlayerType() || c.keyctrl[1] {", 1),
    ("actionRunMinus1Gate", "char.go", "if c.ss.sb.playerNo == c.playerNo && c.keyctrl[0] {", 1),
    ("charListActionLoop", "char.go", "for i := 0; i < len(cl.runOrder); i++ {", 1),
    ("charListUpdateDestroy", "char.go", "for i := len(cl.runOrder) - 1; i >= 0; i-- {", 1),
    ("charTickCmdAlloc", "char.go", "c.cmd = make([]CommandList, len(sys.chars))", 1),
    ("charTickSharedRootCmd", "char.go", "c.cmd = sys.chars[c.playerNo][0].cmd", 1),
    ("newHelper", "char.go", "func (c *Char) newHelper() (h *Char) {", 1),
    ("helperInheritsController", "char.go", "h.controller = c.controller", 1),
    ("helperInitPrepare", "char.go", "h.actionPrepare()", 1),
    ("rootKeyctrlDefault", "char.go", "c.keyctrl = [4]bool{true, true, true, true}", 1),
    ("helperKeyctrlDefault", "char.go", "c.keyctrl = [4]bool{false, false, false, true}", 1),
    ("numHelperSkipsDestroyed", "char.go", "if !h.csf(CSF_destroy) && (id <= 0 || h.helperId == id) {", 1),
    ("commandUpdateOwnBufferGate", "char.go", "if (c.helperIndex == 0 || c.helperIndex > 0 && &c.cmd[0] != &root.cmd[0]) &&", 1),
    ("commandUpdateInputCall", "char.go", "c.cmd[0].InputUpdate(c, c.controller) {", 1),
    ("rootReturnsSeatRoot", "char.go", "return sys.chars[c.playerNo][0]", 1),
    ("stateChange1", "char.go", "func (c *Char) stateChange1(no int32, pn int) bool {", 1),
    ("varSet", "char.go", "func (c *Char) varSet(i, v int32) BytecodeValue {", 1),
    ("varAdd", "char.go", "func (c *Char) varAdd(i, v int32) BytecodeValue {", 1),
    ("helperTriggerSkipsDestroyed", "char.go", "if h.helperIndex == 0 || h.playerNo != c.playerNo || h.csf(CSF_destroy) {", 1),
    ("bytecodeHelperKeyctrl", "bytecode.go", "case helper_keyctrl:", 1),
    ("bytecodeHelperKeyctrlSet", "bytecode.go", "h.keyctrl[m-1] = true", 1),
    ("bytecodeHelperInit", "bytecode.go", "crun.helperInit(h, st, pt, pos, f, rp)", 1),
    ("bytecodeDestroySelfCall", "bytecode.go", "crun.destroySelf(rec, rem, rtx)", 1),
    ("bytecodeStateBlockRun", "bytecode.go", "func (b *StateBlock) Run(c *Char, ps []int32) (changeState bool) {", 1),
    ("systemActionCharListAction", "system.go", "s.charList.action()", 1),
    ("systemActionCharUpdate", "system.go", "s.charUpdate()", 1),
    ("systemActionGlobalTick", "system.go", "s.globalTick()", 1),
    ("systemCharUpdateListUpdate", "system.go", "s.charList.update()", 1),
    ("systemGlobalTickCharListTick", "system.go", "s.charList.tick()", 1),
    ("systemRoundStateIntroZero", "system.go", "case sys.intro == 0 || sys.finishType == FT_NotYet:", 1),
    ("systemStepRoundState", "system.go", "func (s *System) stepRoundState() {", 1),
    ("systemIntroExpiryForcedSelfState", "system.go", 'p[0].selfState(0, -1, -1, 1, "")', 1),
    ("inputUpdate", "input.go", "func (cl *CommandList) InputUpdate(char *Char, controller int) bool {", 1),
    ("inputUpdateLocalInput", "input.go", "buttons = cl.Buffer.InputReader.LocalInput(in)", 1),
    ("inputUpdateAIHelperSlashGate", "input.go", "if ai && isHelper {", 1),
    ("inputUpdateAIHelperReturn", "input.go", "if !hasSlash {", 1),
]

STATEDEF_RE = re.compile(r"^\s*\[*[Ss]tatedef\s+(-?\d+)\s*\]?", re.I)
# tolerate [Statedef N] with trailing comments removed earlier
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


def decode_member(raw: bytes) -> tuple[str, str]:
    for enc in ("utf-8-sig", "cp932", "utf-8", "latin1"):
        try:
            return raw.decode(enc), enc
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
    k = m.group(1).strip().lower()
    v = m.group(2).strip()
    return k, v


def parse_cns(text: str):
    """Replicate Ikemen CNS attachment: [State] belongs to latest [Statedef]."""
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
                if kv and kv[0] in ("type", "movetype", "physics", "anim", "ctrl", "stateno", "velset"):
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
                cur["controllers"].append({
                    "line": i + 1,
                    "label": label_no,
                    "fields": fields,
                })
                i = j
                continue
        i += 1
    return states


TOKENS = {
    "command": r"\bcommand\b",
    "roundstate": r"\broundstate\b",
    "roundsexisted": r"\broundsexisted\b",
    "time": r"\btime\b",
    "stateno": r"\bstateno\b",
    "statetype": r"\bstatetype\b",
    "movetype": r"\bmovetype\b",
    "ctrl": r"\bctrl\b",
    "alive": r"\balive\b",
    "ishelper": r"\bishelper\b",
    "numhelper": r"\bnumhelper\b",
    "helper": r"(?<![a-z])helper\s*\(",
    "root": r"\broot\b",
    "parent": r"\bparent\b",
    "var": r"\bvar\s*\(",
    "fvar": r"\bfvar\s*\(",
    "animelemtime": r"\banimelemtime\b",
    "animelem": r"\banimelem\b",
    "random": r"\brandom\b",
    "teamside": r"\bteamside\b",
    "palno": r"\bpalno\b",
    "p2stateno": r"\bp2stateno\b",
    "p2name": r"\bp2name\b",
    "roundno": r"\broundno\b",
    "teammode": r"\bteammode\b",
    "p4name": r"\bp4name\b",
    "numexplod": r"\bnumexplod\b",
    "enemynear": r"\benemynear\b",
    "life": r"\blife\b",
}


def literal_int(v: str | None):
    if v is None:
        return None
    t = v.strip()
    if re.fullmatch(r"-?\d+", t):
        try:
            return int(t)
        except ValueError:
            return None
    return None


def value_kind(v: str | None) -> str:
    if v is None:
        return "missing"
    t = v.strip()
    if re.fullmatch(r"-?\d+", t):
        return "int"
    if re.search(r"(?i)helper\s*\(", t):
        return "helper_expression"
    if ";" in t:
        return "alternate_syntax"
    if '"' in t:
        return "string"
    return "expression"


def trigger_summary(fields):
    vals = [v for k, v in fields if k.startswith("trigger")]
    joined = " || ".join(vals)
    tokens = sorted(name for name, pat in TOKENS.items() if re.search(pat, joined, re.I))
    out = {}
    if joined:
        out["tokens"] = tokens
        cl = len(re.findall(r'command\s*!?=\s*"', joined, re.I))
        if cl:
            out["commandLiteralQueries"] = cl
        nh = sorted({int(x) for x in re.findall(r"numhelper\s*\(\s*(\d+)", joined, re.I)})
        if nh:
            out["numHelperIds"] = nh
        hids = sorted({int(x) for x in re.findall(r"(?<![a-z])helper\s*\(\s*(\d+)", joined, re.I)})
        if hids:
            out["helperIds"] = hids
        vars_ = sorted({int(x) for x in re.findall(r"var\s*\(\s*(\d+)", joined, re.I)})
        if vars_:
            out["varIndices"] = vars_
        rv = sorted({int(x) for x in re.findall(r"root\s*,\s*var\s*\(\s*(\d+)", joined, re.I)})
        if rv:
            out["rootVarIndices"] = rv
        aet = sorted({(int(a), int(b)) for a, b in re.findall(r"animelemtime\s*\(\s*(\d+)\s*\)\s*>=\s*(\d+)", joined, re.I)})
        if aet:
            out["animElemTimeGe"] = [list(x) for x in aet]
        rs = sorted({int(x) for x in re.findall(r"roundstate\s*=\s*(\d+)", joined, re.I)})
        if rs:
            out["roundStateEquals"] = rs
        if re.search(r"roundstate\s*>=\s*2", joined, re.I):
            out["roundStateGe2"] = True
        if re.search(r"roundstate\s*>=\s*1", joined, re.I):
            out["roundStateGe1"] = True
        if re.search(r"!\s*ishelper", joined, re.I):
            out["isHelperNegated"] = True
        if re.search(r"!\s*var\s*\(\s*59\s*\)", joined, re.I):
            out["var59Negated"] = True
        if re.search(r"root\s*,\s*var\s*\(\s*59\s*\)", joined, re.I):
            out["rootVar59"] = True
        if re.search(r"var\s*\(\s*59\s*\)\s*=\s*1", joined, re.I):
            out["var59Equals1"] = True
    return out


def controller_summary(ctrl, effective_state, order):
    fields = ctrl["fields"]
    fd = {}
    for k, v in fields:
        fd.setdefault(k, v)
    t = fd.get("type", "").strip().lower()
    label = ctrl["label"]
    lm = re.fullmatch(r"-?\d+", label)
    record = {
        "order": order,
        "line": ctrl["line"],
        "type": t,
        "bracketLabel": int(label) if lm else None,
        "labelMismatch": bool(lm and int(label) != effective_state),
    }
    if "ignorehitpause" in fd:
        record["ignoreHitPause"] = fd["ignorehitpause"].strip() not in ("0",)
    if "persistent" in fd:
        record["persistentParam"] = fd["persistent"].strip()
    trig = trigger_summary(fields)
    if trig:
        record["triggers"] = trig
    if t == "helper":
        for key, outkey in (("id", "helperId"), ("stateno", "stateNo"), ("keyctrl", "keyCtrl"),
                            ("pausemovetime", "pauseMoveTime"), ("supermovetime", "superMoveTime")):
            if key in fd:
                iv = literal_int(fd[key])
                record[outkey] = iv if iv is not None else value_kind(fd[key])
        if "helpertype" in fd:
            hv = fd["helpertype"].strip().lower()
            record["helperType"] = hv if re.fullmatch(r"[a-z0-9_]+", hv) else value_kind(fd["helpertype"])
        if "name" in fd:
            record["hasName"] = True
        for key in ("postype", "ownpal", "standby"):
            if key in fd:
                record[key] = fd[key].strip().lower() if len(fd[key]) < 20 else "expr"
    elif t in ("varset", "varadd", "parentvarset", "parentvaradd", "varrandom"):
        for k, v in fields:
            m = re.match(r"^(f?var)\((\d+)\)$", k)
            if m:
                record["varKind"] = m.group(1)
                record["varIndex"] = int(m.group(2))
                iv = literal_int(v)
                if iv is not None or t == "varrandom":
                    record["valueType"] = "int" if iv is not None else "expression"
                    if iv is not None:
                        record["value"] = iv
                else:
                    record["valueType"] = value_kind(v)
                if re.search(r"(?i)helper\s*\(", v):
                    record["valueHelperExpr"] = True
        for k in ("v", "range"):
            if k in fd:
                record["varRandom" + k.upper()] = literal_int(fd[k]) if literal_int(fd[k]) is not None else fd[k].strip()[:12]
    elif t in ("changestate", "selfstate"):
        if "value" in fd:
            iv = literal_int(fd["value"])
            record["value"] = iv if iv is not None else value_kind(fd["value"])
        if "ctrl" in fd:
            record["ctrl"] = literal_int(fd["ctrl"])
    elif t == "pause":
        for k in ("time", "movetime", "endcmdbuftime", "pausebg"):
            if k in fd:
                record[k] = literal_int(fd[k])
    elif t == "assertspecial":
        for k in ("flag", "flag2", "flag3"):
            if k in fd and re.fullmatch(r"[A-Za-z0-9_]+", fd[k].strip()):
                record.setdefault("flags", []).append(fd[k].strip().lower())
    elif t == "width":
        for k in ("edge",):
            if k in fd:
                record[k] = literal_int(fd[k])
    return record


def summarize_state(state):
    out = {
        "headerLine": state["headerLine"],
        "props": state["props"],
        "controllerCount": len(state["controllers"]),
        "controllers": [controller_summary(c, state["no"], i) for i, c in enumerate(state["controllers"])],
    }
    return out


def find_state(parsed, file, no, occurrence=0):
    matches = [s for s in parsed[file] if s["no"] == no]
    if len(matches) <= occurrence:
        raise ValueError("state %s %s #%d not found" % (file, no, occurrence))
    return matches[occurrence]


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
        hits = [i + 1 for i, l in enumerate(lines) if l.strip() == pat or pat in l]
        if len(hits) < occ:
            raise SystemExit("anchor %s not found in %s (%d hits)" % (aid, fname, len(hits)))
        out[aid] = {"file": fname, "line": hits[occ - 1]}
    return out, blobs


def main() -> int:
    ap = argparse.ArgumentParser()
    ap.add_argument("--archive", required=True)
    ap.add_argument("--source", required=True)
    ap.add_argument("--output", required=True)
    args = ap.parse_args()
    archive = Path(args.archive)
    src = Path(args.source)

    archive_sha = sha256_file(archive)
    parsed = {}
    encodings = {}
    archive_json = {}
    with zipfile.ZipFile(archive) as z:
        names = [n for n in z.namelist() if not n.endswith("/")]
        by_base = {}
        for n in names:
            base = n.rsplit("/", 1)[-1]
            if base in ARCHIVE_FILES:
                by_base[base] = n
        for base in ARCHIVE_FILES:
            if base not in by_base:
                raise SystemExit("archive member missing: " + base)
            raw = z.read(by_base[base])
            text, enc = decode_member(raw)
            encodings[base] = enc
            parsed[base] = parse_cns(text)
            archive_json[base] = {"memberBase": base, "decodedAs": enc, "statedefCount": len(parsed[base])}

    anchors, blobs = verify_anchors(src)

    # Helper creation controllers across effective negative states
    creation = {"stateMinus2": [], "stateMinus3": [], "stateMinus1": []}
    st_minus2 = find_state(parsed, "Terry-2-3.cns", -2)
    st_minus3 = find_state(parsed, "Terry-2-3.cns", -3)
    st_minus1 = find_state(parsed, "Terry.cmd", -1)
    for key, st in (("stateMinus2", st_minus2), ("stateMinus3", st_minus3), ("stateMinus1", st_minus1)):
        for i, c in enumerate(st["controllers"]):
            fd = {}
            for k, v in c["fields"]:
                fd.setdefault(k, v)
            if fd.get("type", "").strip().lower() == "helper":
                s = controller_summary(c, st["no"], i)
                s["orderAmongStateControllers"] = i
                s["orderAmongHelperCreators"] = len(creation[key])
                creation[key].append(s)
    # fix orderAmongHelperCreators (computed after append)
    for key in creation:
        for idx, item in enumerate(creation[key]):
            item["orderAmongHelperCreators"] = idx

    def state_report(file, no, occurrence=0):
        return summarize_state(find_state(parsed, file, no, occurrence))

    # Intro chain and state 0 destroy path
    s5900 = find_state(parsed, "common_kof.cns", 5900)
    s190 = find_state(parsed, "Terry.cns", 190)
    intro_states = {}
    for no in (191, 192, 193, 194, 195):
        st = find_state(parsed, "Terry.cns", no)
        intro_states[str(no)] = summarize_state(st)
    s0 = find_state(parsed, "common_kof.cns", 0)

    def change_controllers(st):
        out = []
        for i, c in enumerate(st["controllers"]):
            s = controller_summary(c, st["no"], i)
            if s["type"] in ("changestate", "selfstate"):
                out.append(s)
        return out

    def var_lifecycle(st):
        out = []
        for i, c in enumerate(st["controllers"]):
            s = controller_summary(c, st["no"], i)
            if s["type"] in ("varset", "varadd", "parentvarset", "parentvaradd") and s.get("varIndex") in (1, 2, 3, 9, 10, 59):
                out.append(s)
        return out

    s7600 = find_state(parsed, "Helper.cns", 7600)
    s99999 = find_state(parsed, "Helper.cns", 99999)
    s40000 = find_state(parsed, "Config.cns", 40000)
    s30000 = find_state(parsed, "Terry.cns", 30000)

    r7600 = summarize_state(s7600)
    r99999 = summarize_state(s99999)
    r40000 = summarize_state(s40000)
    r30000 = summarize_state(s30000)

    # Aggregate ownership facts from parsed controllers (no raw values)
    def loop_or_summary(st):
        out = []
        for i, c in enumerate(st["controllers"]):
            s = controller_summary(c, st["no"], i)
            if s["type"].lower() == "loop":
                out.append(s)
        return out

    own_var_write_7600 = []
    parent_var_write_7600 = []
    for s in r7600["controllers"]:
        if s["type"] == "varset" or s["type"] == "varadd":
            if "varIndex" in s:
                own_var_write_7600.append({"order": s["order"], "line": s["line"], "type": s["type"], "varIndex": s["varIndex"], "valueType": s.get("valueType"), "value": s.get("value"), "roundStateGe1": s.get("triggers", {}).get("roundStateGe1", False), "roundStateGe2": s.get("triggers", {}).get("roundStateGe2", False), "commandLiteralQueries": s.get("triggers", {}).get("commandLiteralQueries", 0)})
        if s["type"] in ("parentvarset", "parentvaradd"):
            if "varIndex" in s:
                parent_var_write_7600.append({"order": s["order"], "line": s["line"], "type": s["type"], "varIndex": s["varIndex"], "valueType": s.get("valueType"), "value": s.get("value")})

    own_var_write_99999 = []
    fvar_write_99999 = []
    parent_writes_99999 = []
    for s in r99999["controllers"]:
        if s["type"] in ("varset", "varadd"):
            if "varIndex" in s:
                own_var_write_99999.append({"order": s["order"], "line": s["line"], "type": s["type"], "varKind": s.get("varKind"), "varIndex": s["varIndex"], "valueType": s.get("valueType")})
        if s["type"] in ("parentvarset", "parentvaradd"):
            parent_writes_99999.append(s)
    # fvar writes in state 99999 come from parsed field names not handled in summary; scan raw parsed
    fvar_indices = set()
    for c in s99999["controllers"]:
        for k, v in c["fields"]:
            m = re.match(r"^fvar\((\d+)\)$", k)
            if m:
                fvar_indices.add(int(m.group(1)))
    fvar_write_99999 = sorted(fvar_indices)

    # Root State -1 helper-related controllers
    minus1_summary = {
        "headerLine": st_minus1["headerLine"],
        "controllerCount": len(st_minus1["controllers"]),
        "firstControllerLine": st_minus1["controllers"][0]["line"],
        "lastControllerLine": st_minus1["controllers"][-1]["line"],
        "helperCreationControllers": creation["stateMinus1"],
    }
    type_counts = {}
    for c in st_minus1["controllers"]:
        t = next((v for k, v in c["fields"] if k == "type"), "?").strip().lower()
        type_counts[t] = type_counts.get(t, 0) + 1
    minus1_summary["typeCounts"] = type_counts
    helper_redirects = []
    root_sync = []
    for i, c in enumerate(st_minus1["controllers"]):
        s = controller_summary(c, st_minus1["no"], i)
        tr = s.get("triggers", {})
        if s["type"] in ("changestate", "selfstate") and tr.get("tokens") and "ishelper" in tr["tokens"] and "roundstate" not in tr["tokens"] and "var" not in tr["tokens"] and "stateno" in tr["tokens"]:
            helper_redirects.append({"order": s["order"], "line": s["line"], "type": s["type"], "value": s.get("value"), "triggers": tr})
        if s["type"] == "varset" and s.get("varIndex") == 59 and tr.get("helperIds") and 30000 in tr.get("helperIds", []):
            root_sync.append({"order": s["order"], "line": s["line"], "type": s["type"], "varIndex": s.get("varIndex"), "valueType": s.get("valueType"), "triggers": tr, "ignoreHitPause": s.get("ignoreHitPause", False)})
    minus1_summary["helperRedirectControllers"] = helper_redirects
    minus1_summary["rootSyncControllers"] = root_sync

    # 30000 lifecycle controllers
    c30000 = []
    for i, c in enumerate(s30000["controllers"]):
        s = controller_summary(c, s30000["no"], i)
        if s["type"] in ("varset", "varadd", "destroyself", "selfstate"):
            tr = s.get("triggers", {})
            if s["type"] == "destroyself" or s.get("varIndex") == 59 or (s["type"] == "selfstate" and tr.get("numHelperIds") is None):
                c30000.append(s)
    c30000_all = summarize_state(s30000)

    # Helper id references across archive text (line numbers only)
    refs = {"7600": {}, "99999": {}}
    for base in ARCHIVE_FILES:
        raw_lines = parsed  # not raw text; re-read text below
    texts = {}
    with zipfile.ZipFile(archive) as z:
        for n in names:
            base = n.rsplit("/", 1)[-1]
            if base in ARCHIVE_FILES:
                texts[base] = decode_member(z.read(n))[0]
    for hid in ("7600", "99999"):
        for base, text in texts.items():
            cats = {"numHelperGateLines": [], "helperRedirectReadLines": [], "helperCreateParamLines": [], "statedefHeaderLines": []}
            for i, line in enumerate(text.splitlines(), 1):
                low = line.lower()
                if not re.search(r"\b" + hid + r"\b", low):
                    continue
                if re.search(r"\[\s*statedef\s+" + hid + r"\s*\]", low):
                    cats["statedefHeaderLines"].append(i)
                elif re.search(r"numhelper\s*\(\s*" + hid + r"\s*\)", low):
                    cats["numHelperGateLines"].append(i)
                elif re.search(r"helper\s*\(\s*" + hid + r"\s*\)\s*,", low):
                    cats["helperRedirectReadLines"].append(i)
                elif re.search(r"^\s*(id|stateno)\s*=\s*" + hid + r"\s*$", low):
                    cats["helperCreateParamLines"].append(i)
            nonempty = {k: v for k, v in cats.items() if v}
            if nonempty:
                refs[hid][base] = nonempty

    # Label mismatch summary for key states
    def mismatches(summary):
        return [{"order": c["order"], "line": c["line"], "type": c["type"], "bracketLabel": c["bracketLabel"]} for c in summary["controllers"] if c.get("labelMismatch")]
    label_summary = {
        "state7600": mismatches(r7600),
        "state99999": mismatches(r99999),
        "state40000": mismatches(r40000),
        "state30000": mismatches(c30000_all),
        "stateMinus2HelperCreators": [{"line": c["line"], "helperId": c.get("helperId"), "stateNo": c.get("stateNo"), "bracketLabel": c["bracketLabel"], "labelMismatch": c["labelMismatch"]} for c in creation["stateMinus2"]],
    }

    def intro_exit_summary(name, r):
        out = []
        for c in r["controllers"]:
            if c["type"] in ("changestate", "selfstate"):
                out.append(c)
        return out

    corpus = {
        "audit": "R19S parent helper lifecycle static corpus audit",
        "evidenceGrade": "archive-metadata + pinned-static-source-anchor",
        "referenceEngineCommit": REF_COMMIT,
        "archiveSha256": archive_sha,
        "archiveMemberCount": len(names),
        "parsedFiles": archive_json,
        "encodingByFile": encodings,
        "pinnedEngineBlobs": blobs,
        "engineAnchors": anchors,
        "archiveAttachmentRule": {
            "note": "Controllers attach to the enclosing [Statedef]; numeric text in [State N, label] is ignored (compiler anchor stateHeaderSwitchToEnclosing).",
            "negativeStates": [{"file": "Terry-2-3.cns", "line": st["headerLine"], "state": st["no"], "controllerCount": len(st["controllers"])} for st in (st_minus2, st_minus3)],
            "note2": "Terry-2-3.cns opens Statedef -2 at line 2; its State 7600/99999 creation blocks labeled -3 are therefore State -2 controllers; Statedef -3 begins at line 1931.",
            "stateMinus1Header": {"file": "Terry.cmd", "line": st_minus1["headerLine"]},
            "labelMismatches": label_summary,
        },
        "helperCreationControllers": creation,
        "stateMinus2Summary": {"headerLine": st_minus2["headerLine"], "controllerCount": len(st_minus2["controllers"]), "lastControllerLine": st_minus2["controllers"][-1]["line"], "typeCounts": {}},
        "stateMinus3Summary": {"headerLine": st_minus3["headerLine"], "controllerCount": len(st_minus3["controllers"]), "firstControllerLine": st_minus3["controllers"][0]["line"], "lastControllerLine": st_minus3["controllers"][-1]["line"], "controllers": summarize_state(st_minus3)["controllers"]},
        "stateMinus1": minus1_summary,
        "state7600": {
            **r7600,
            "ownVarWrites": own_var_write_7600,
            "parentVarWrites": parent_var_write_7600,
            "hasDestroySelf": any(c["type"] == "destroyself" for c in r7600["controllers"]),
            "hasChangeState": any(c["type"] == "changestate" for c in r7600["controllers"]),
            "hasSelfState": any(c["type"] == "selfstate" for c in r7600["controllers"]),
            "commandControllers": [c["order"] for c in r7600["controllers"] if c.get("triggers", {}).get("commandLiteralQueries")],
        },
        "state99999": {
            **r99999,
            "ownVarWrites": own_var_write_99999,
            "fvarIndicesWritten": fvar_write_99999,
            "parentVarWrites": parent_writes_99999,
            "hasDestroySelf": any(c["type"] == "destroyself" for c in r99999["controllers"]),
            "hasChangeState": any(c["type"] == "changestate" for c in r99999["controllers"]),
            "hasSelfState": any(c["type"] == "selfstate" for c in r99999["controllers"]),
            "commandControllers": [c["order"] for c in r99999["controllers"] if c.get("triggers", {}).get("commandLiteralQueries")],
            "controllersLabeledMinus2": mismatches(r99999),
        },
        "state40000": {
            **r40000,
            "ownVarWrites": [{"order": c["order"], "line": c["line"], "type": c["type"], "varIndex": c.get("varIndex"), "value": c.get("value"), "valueType": c.get("valueType")} for c in r40000["controllers"] if c["type"] in ("varset", "varadd") and "varIndex" in c],
            "parentVarWrites": [{"order": c["order"], "line": c["line"], "type": c["type"], "varIndex": c.get("varIndex"), "value": c.get("value"), "valueType": c.get("valueType")} for c in r40000["controllers"] if c["type"] in ("parentvarset", "parentvaradd") and "varIndex" in c],
            "controllersLabeled7600": [c["order"] for c in r40000["controllers"] if c.get("bracketLabel") == 7600],
            "controllersLabeledMinus1": [c["order"] for c in r40000["controllers"] if c.get("bracketLabel") == -1],
            "controllersLabeledMinus2": [c["order"] for c in r40000["controllers"] if c.get("bracketLabel") == -2],
        },
        "state30000Lifecycle": {
            "headerLine": c30000_all["headerLine"],
            "controllerCount": c30000_all["controllerCount"],
            "props": c30000_all["props"],
            "lifecycleControllers": c30000,
            "controllers": c30000_all["controllers"],
        },
        "rootIntroLifecycle": {
            "state5900": {"headerLine": s5900["headerLine"], "props": s5900["props"], "changeControllers": change_controllers(s5900)},
            "state190": {"headerLine": s190["headerLine"], "props": s190["props"], "controllers": summarize_state(s190)["controllers"]},
            "state191to195": intro_states,
            "state0": {"headerLine": s0["headerLine"], "props": s0["props"], "controllers": summarize_state(s0)["controllers"][:14]},
        },
        "helperIdReferences": refs,
        "crossChecks": {
            "timeoutBaseSecondsFromState40000Var1": 5,
            "timeoutThresholdDerived": 5 * 60 + 1,
            "derivedFrom": ["state40000 own var(1)=5", "state7600 var(2)>=Helper(40000),var(1)*60+1", "state7600 RoundState>=1 var(2) increment"],
            "modelNote": "Threshold 301 is static arithmetic from corpus literals; live frame counts are measured separately in native evidence.",
        },
    }
    # populate state -2 type counts
    tc2 = {}
    for c in st_minus2["controllers"]:
        t = next((v for k, v in c["fields"] if k == "type"), "?").strip().lower()
        tc2[t] = tc2.get(t, 0) + 1
    corpus["stateMinus2Summary"]["typeCounts"] = tc2

    data = json.dumps(corpus, ensure_ascii=False, indent=2, sort_keys=True) + "\n"
    if any(ord(ch) >= 128 for ch in data):
        raise SystemExit("non-ASCII corpus output")
    Path(args.output).write_bytes(data.encode("utf-8"))
    print("wrote", args.output, len(data.encode("utf-8")), "bytes")
    return 0


if __name__ == "__main__":
    sys.exit(main())
