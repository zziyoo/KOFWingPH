#!/usr/bin/env python3
"""R19S parent helper lifecycle live replay driver and evidence reducer.

Runs an observation-only instrumented copy of pinned Ikemen-GO 5dac5caf on
original fixtures plus the authorized archive (read at run time only), then
reduces raw NDJSON traces into a desensitized pure-ASCII evidence JSON.
No archive command name or raw source text is emitted.
"""
from __future__ import annotations

import argparse
import hashlib
import json
import os
import re
import shutil
import subprocess
import sys
import time
import zipfile
from pathlib import Path

TOOL_DIR = Path(__file__).resolve().parent
FIXTURE_NAMES = ("r19s_pause_rs1", "r19s_pause_rs2", "r19s_passive")
FIGHT_DEF_OVERRIDES = {
    "start.waittime": 3,
    "round.default.displaytime": 1,
    "round.single.displaytime": 1,
    "round.final.displaytime": 1,
    "fight.sndtime": 0,
    "callfight.time": 2,
    "ctrl.time": 3,
}
WATCHED_HELPERS = (30000, 40000, 7600, 99999)


def sha256_bytes(data: bytes) -> str:
    return hashlib.sha256(data).hexdigest()


def sha256_file(path: Path) -> str:
    h = hashlib.sha256()
    with path.open("rb") as f:
        for chunk in iter(lambda: f.read(65536), b""):
            h.update(chunk)
    return h.hexdigest()


def unpack_character(archive: Path, runtime: Path) -> str:
    chars_dir = runtime / "chars"
    target = chars_dir / "terry"
    with zipfile.ZipFile(archive) as z:
        names = [n for n in z.namelist() if not n.endswith("/")]
        defs = [n for n in names if n.lower().endswith(".def")]
        if len(defs) != 1:
            raise RuntimeError("expected one .def member, found %d" % len(defs))
        def_member = defs[0]
        prefix = def_member.rsplit("/", 1)[0] + "/" if "/" in def_member else ""
        if target.exists():
            shutil.rmtree(target)
        target.mkdir(parents=True)
        for member in names:
            if prefix and not member.startswith(prefix):
                continue
            rel = member[len(prefix):]
            if not rel or rel.endswith("/"):
                continue
            dst = target / rel
            dst.parent.mkdir(parents=True, exist_ok=True)
            dst.write_bytes(z.read(member))
        return def_member.rsplit("/", 1)[-1]


def prepare_fixtures(runtime: Path, fixtures_src: Path) -> None:
    chars = runtime / "chars"
    base = chars / "kfm"
    if not base.is_dir():
        raise RuntimeError("runtime chars/kfm assets missing")
    for name in FIXTURE_NAMES:
        dst = chars / name
        if dst.exists():
            shutil.rmtree(dst)
        shutil.copytree(base, dst)
        shutil.copy2(fixtures_src / "r19s_def.def", dst / "r19s_def.def")
        shutil.copy2(fixtures_src / "r19s_dummy.cmd", dst / "r19s_dummy.cmd")
        shutil.copy2(fixtures_src / (name + ".cns"), dst / "r19s_dummy.cns")
        shutil.copy2(dst / "kfm.air", dst / "r19s_dummy.air")


def configure_runtime_config(runtime: Path) -> None:
    cfg = runtime / "save" / "config.ini"
    if not cfg.is_file():
        raise RuntimeError("runtime save/config.ini missing")
    lines = cfg.read_text(encoding="utf-8", errors="surrogateescape").splitlines()
    section = None
    changed = False
    out = []
    for line in lines:
        m = re.match(r"^\s*\[([^\]]+)\]\s*$", line)
        if m:
            section = m.group(1).strip()
            out.append(line)
            continue
        if section and section.lower() == "input" and re.match(r"^\s*ButtonAssist\s*=", line):
            out.append("ButtonAssist               = 0")
            changed = True
            continue
        out.append(line)
    if not changed:
        raise RuntimeError("ButtonAssist key not found")
    cfg.write_text("\n".join(out) + "\n", encoding="utf-8", errors="surrogateescape")


def configure_fight_def(runtime: Path) -> None:
    fd = runtime / "data" / "fight.def"
    text = fd.read_text(encoding="utf-8", errors="surrogateescape")
    for key, val in FIGHT_DEF_OVERRIDES.items():
        pat = re.compile(r"(?m)^" + re.escape(key) + r"\s*=\s*-?\d+")
        text, n = pat.subn("%s = %s" % (key, val), text, count=1)
        if n != 1:
            raise RuntimeError("fight.def key replacement failed: " + key)
    fd.write_text(text, encoding="utf-8", errors="surrogateescape")


def run_scenario(runtime: Path, scenario: dict, terry_def: str, raw_dir: Path,
                 dll_dir: str | None, timeout: int) -> list[dict]:
    name = scenario["name"]
    raw_path = raw_dir / (name + ".ndjson")
    if raw_path.exists():
        raw_path.unlink()
    scen_path = raw_dir / (name + ".scenario.json")
    scen_path.write_text(json.dumps({
        "name": name,
        "maxFrames": scenario["maxFrames"],
        "seed": scenario.get("seed", 1337),
        "inputs": scenario.get("inputs", []),
        "assertInputs": scenario.get("assertInputs", []),
    }, ensure_ascii=True), encoding="utf-8")
    env = dict(os.environ)
    if dll_dir:
        env["PATH"] = dll_dir + os.pathsep + env.get("PATH", "")
    env["R19S_TRACE"] = str(raw_path)
    env["R19S_SCENARIO"] = str(scen_path)
    fighters = scenario.get("fighters", ["terry", "terry"])
    def resolve(spec: str) -> str:
        return "terry/" + terry_def if spec == "terry" else spec + "/r19s_def.def"
    argv = [
        str(runtime / "Ikemen_GO.exe"),
        "-p1", resolve(fighters[0]), "-p2", resolve(fighters[1]),
        "-s", "stages/kfm.def", "-time", "99", "-rounds", "1",
        "-windowed", "-nojoy", "-nosound",
    ]
    t0 = time.time()
    proc = subprocess.Popen(argv, cwd=str(runtime), env=env,
                            stdout=subprocess.DEVNULL, stderr=subprocess.PIPE)
    try:
        _, stderr = proc.communicate(timeout=timeout)
    except subprocess.TimeoutExpired:
        proc.kill()
        proc.communicate()
        raise RuntimeError("scenario %s timed out after %ds" % (name, timeout))
    elapsed = round(time.time() - t0, 2)
    err = stderr.decode("utf-8", errors="replace")
    (raw_dir / (name + ".stderr.log")).write_text(err, encoding="utf-8")
    marker = "R19S_PROBE_DONE " + name
    if proc.returncode != 0 or marker not in err:
        raise RuntimeError("scenario %s failed rc=%s: %s" % (name, proc.returncode, err[-800:]))
    if not raw_path.is_file() or raw_path.stat().st_size == 0:
        raise RuntimeError("scenario %s produced empty trace" % name)
    recs = [json.loads(line) for line in raw_path.read_text(encoding="utf-8").splitlines() if line.strip()]
    print("  %-28s %6d frames, %7d records, %.2fs" % (name, scenario["maxFrames"], len(recs), elapsed), flush=True)
    return recs


def compact_actor(a: dict) -> dict:
    out = {}
    for k in ("p", "role", "idx", "id", "h", "st", "tm", "v", "d", "pz", "hp", "cmd",
              "own", "ob", "kc", "x", "y", "rv", "vr", "ks"):
        if k in a:
            out[k] = a[k]
    return out


def event_actor(a: dict | None) -> dict | None:
    if not a:
        return None
    out = {}
    for k in ("p", "role", "idx", "id", "h", "st", "v", "d"):
        if k in a:
            out[k] = a[k]
    return out


def event_helper(h: dict) -> dict:
    out = event_actor(h) or {}
    for k in ("kc", "parentId", "cmd", "own", "pm", "sm"):
        if k in h:
            out[k] = h[k]
    return out


def ranges_for_frames(frames: list[int]) -> list[dict]:
    out = []
    for f in sorted(frames):
        if out and f == out[-1]["last"] + 1:
            out[-1]["last"] = f
            out[-1]["count"] += 1
        else:
            out.append({"first": f, "last": f, "count": 1})
    return out


def reduce_scenario(scenario: dict, recs: list[dict]) -> dict:
    name = scenario["name"]
    start = next(r for r in recs if r["rec"] == "start")
    done = next(r for r in recs if r["rec"] == "done")
    events = [r for r in recs if r["rec"] == "event"]
    traces = [r for r in recs if r["rec"] == "trace"]
    after_cmd = {r["frame"]: r for r in traces if r["phase"] == "after-command"}
    all_frames = sorted(after_cmd)

    # Round states / pause / hitpause / input windows from per-frame snapshots
    rs_frames: dict[int, list[int]] = {}
    pause_frames = []
    pause_points = []
    hitpause_frames: dict[int, list[int]] = {}
    inj_windows: dict[int, list[tuple[int, str]]] = {}
    assert_windows: dict[int, list[tuple[int, str]]] = {}
    for f in all_frames:
        r = after_cmd[f]
        rs_frames.setdefault(r["roundState"], []).append(f)
        if r["pausetime"] > 0:
            pause_frames.append(f)
            pause_points.append({"f": f, "pt": r["pausetime"], "rootsPaused": sorted(a["p"] for a in r["actors"] if a["role"] == "root" and a.get("pz"))})
        for a in r["actors"]:
            if a["role"] == "root" and a.get("hp", 0) > 0:
                hitpause_frames.setdefault(a["p"], []).append(f)
        for seat_key in ("p1", "p2"):
            val = r.get("inj", {}).get(seat_key, "")
            if val:
                inj_windows.setdefault(int(seat_key[1]), []).append((f, val))
            aval = r.get("assert", {}).get(seat_key, "")
            if aval:
                assert_windows.setdefault(int(seat_key[1]), []).append((f, aval))

    def merge_labeled(windows: dict[int, list[tuple[int, str]]]) -> list[dict]:
        out = []
        for seat, items in sorted(windows.items()):
            for f, label in items:
                if out and out[-1]["seat"] == seat + 1 and out[-1]["last"] == f - 1 and out[-1]["buttons"] == label:
                    out[-1]["last"] = f
                else:
                    out.append({"seat": seat + 1, "first": f, "last": f, "buttons": label})
        return out

    # Instance tracking from raw lifecycle events
    creates = [e for e in events if e["kind"] == "helper_create"]
    destroys = [e for e in events if e["kind"] == "destroyself_call"]
    removals = [e for e in events if e["kind"] == "char_remove"]
    cmd_inits = [e for e in events if e["kind"] == "cmd_init"]
    state_changes = [e for e in events if e["kind"] == "state_change"]

    instances: dict[tuple[int, int], dict] = {}
    ordered_keys = []
    for e in creates:
        h = e["helper"]
        p = h["p"]
        hid = h["h"]
        key = (p, h["id"])
        parent = e.get("actor") or {}
        inst = {
            "p": p, "h": hid, "idx": h["idx"], "id": h["id"], "createdFrame": e["frame"],
            "createdBy": {"role": parent.get("role"), "idx": parent.get("idx"), "h": parent.get("h"), "id": parent.get("id")},
            "kc": h.get("kc"), "cmdInit": [], "stateChanges": [], "destroyCalls": [], "removedFrame": None,
            "initState": h.get("st"), "initVars": h.get("vr"),
        }
        instances[key] = inst
        ordered_keys.append(key)
    for e in cmd_inits:
        a = e["actor"]
        key = (a["p"], a["id"])
        if key in instances:
            instances[key]["cmdInit"].append({"f": e["frame"], "own": e.get("own")})
    for e in state_changes:
        a = e["actor"]
        key = (a["p"], a["id"])
        if key in instances:
            instances[key]["stateChanges"].append({"f": e["frame"], "from": e.get("from"), "to": e.get("to")})
    for e in destroys:
        a = e["actor"]
        key = (a["p"], a["id"])
        if key in instances:
            instances[key]["destroyCalls"].append({
                "f": e["frame"], "accepted": e.get("accepted"), "self": e.get("self"),
                "csDestroyAfter": e.get("csDestroyAfter"),
            })
    for e in removals:
        a = e["actor"]
        key = (a["p"], a["id"])
        if key in instances:
            instances[key]["removedFrame"] = e["frame"]

    # Ghost cycle: helper 30000 created by a helper parent (not root)
    ghost_stats: dict[str, dict] = {}
    ghost_instances = []
    primary_30000 = []
    for key in ordered_keys:
        inst = instances[key]
        if inst["h"] != 30000:
            continue
        creator = inst["createdBy"]
        rec = dict(inst)
        rec["sameFrameDestroy"] = bool(rec["destroyCalls"] and rec["destroyCalls"][0]["f"] == rec["createdFrame"] and rec["destroyCalls"][0]["accepted"])
        rec["sameFrameRemove"] = rec["removedFrame"] == rec["createdFrame"]
        rec["cmdInitCount"] = len(rec["cmdInit"])
        if creator["role"] == "helper":
            ghost_instances.append(rec)
            seat = "p%d" % inst["p"]
            st = ghost_stats.setdefault(seat, {
                "total": 0, "byParentHId": {}, "firstFrame": None, "lastFrame": None,
                "firstParentHId": None, "lastParentHId": None,
                "sameFrameDestroyCount": 0, "sameFrameRemoveCount": 0,
                "cmdInitCount": 0, "maxPerFrame": 0, "_frames": {},
            })
            st["total"] += 1
            ph = str(creator["h"])
            st["byParentHId"][ph] = st["byParentHId"].get(ph, 0) + 1
            if st["firstFrame"] is None:
                st["firstFrame"] = inst["createdFrame"]
                st["firstParentHId"] = creator["h"]
            st["lastFrame"] = inst["createdFrame"]
            st["lastParentHId"] = creator["h"]
            if rec["sameFrameDestroy"]:
                st["sameFrameDestroyCount"] += 1
            if rec["sameFrameRemove"]:
                st["sameFrameRemoveCount"] += 1
            st["cmdInitCount"] += rec["cmdInitCount"]
            st["_frames"][str(inst["createdFrame"])] = st["_frames"].get(str(inst["createdFrame"]), 0) + 1
        else:
            primary_30000.append(rec)

    ghost_summary = {}
    for seat, st in ghost_stats.items():
        per = st.pop("_frames")
        st["maxPerFrame"] = max(per.values()) if per else 0
        parents_in_order = [(i["createdFrame"], i["createdBy"]["h"]) for i in ghost_instances if "p%d" % i["p"] == seat]
        pr = []
        for f, ph in parents_in_order:
            if pr and pr[-1]["parentHId"] == ph and f == pr[-1]["last"] + 1:
                pr[-1]["last"] = f
                pr[-1]["count"] += 1
            else:
                pr.append({"parentHId": ph, "first": f, "last": f, "count": 1})
        st["parentRanges"] = pr
        st["ghostSamples"] = [
            {"p": i["p"], "idx": i["idx"], "id": i["id"], "createdFrame": i["createdFrame"],
             "parentHId": i["createdBy"]["h"], "sameFrameDestroy": i["sameFrameDestroy"],
             "sameFrameRemove": i["sameFrameRemove"], "cmdInitCount": i["cmdInitCount"]}
            for i in (ghost_instances[:2] + ghost_instances[-2:])
        ]
        ghost_summary[seat] = st
    ghost_total = len(ghost_instances)

    # Parent/primary instances summary (exclude ghost instances from instance list)
    helper_instances = []
    for key in ordered_keys:
        inst = instances[key]
        creator = inst["createdBy"]
        if inst["h"] == 30000 and creator["role"] == "helper":
            continue
        helper_instances.append({
            "p": inst["p"], "h": inst["h"], "idx": inst["idx"], "id": inst["id"],
            "createdFrame": inst["createdFrame"], "createdByRole": creator["role"],
            "kc": inst["kc"], "cmdInitFrames": [c["f"] for c in inst["cmdInit"] if c["own"]],
            "cmdInitOwnValues": sorted({c["own"] for c in inst["cmdInit"]}),
            "stateChanges": inst["stateChanges"],
            "destroyCalls": inst["destroyCalls"], "removedFrame": inst["removedFrame"],
        })

    # 7600 var2 / var1 live timeline per seat (from frame snapshots)
    h7600_var = {}
    for seat in (1, 2):
        vals = []
        for f in all_frames:
            for a in after_cmd[f]["actors"]:
                if a["role"] == "helper" and a.get("h") == 7600 and a["p"] == seat:
                    vals.append((f, a["vr"][0], a["vr"][1], a.get("d")))
        if vals:
            thresh = 301
            first_ge = next((f for f, v1, v2, d in vals if v2 >= thresh), None)
            v1_events = sorted({e["frame"] for e in events if e["kind"] == "var_write" and e["actor"].get("h") == 7600 and e["actor"].get("p") == seat and e.get("idx") == 1 and e.get("new") == 1})
            destroy_events = sorted({e["frame"] for e in destroys if e["actor"].get("h") == 7600 and e["actor"].get("p") == seat and e.get("accepted")})
            remove_events = sorted({e["frame"] for e in removals if e["actor"].get("h") == 7600 and e["actor"].get("p") == seat})
            first_v1 = v1_events[0] if v1_events else None
            first_d = destroy_events[0] if destroy_events else None
            sample = {}
            for want in (0, 1, 2, 10, 100, 200, 300, 301, 302, 303, 304, 310, 311):
                hit = next((v for v in vals if v[0] == want), None)
                if hit:
                    sample[str(want)] = {"v1": hit[1], "v2": hit[2], "d": hit[3]}
            h7600_var["p%d" % seat] = {
                "threshold": thresh,
                "firstVar2AtOrAboveThreshold": first_ge,
                "var1SetTo1Frames": v1_events,
                "firstVar1EqualsOne": first_v1,
                "destroyAcceptedFrames": destroy_events,
                "firstDestroyFlag": first_d,
                "removedFrames": remove_events,
                "maxVar2": max(v[2] for v in vals),
                "sampleFrames": sample,
            }

    # Round state ranges
    round_ranges = []
    for state in sorted(rs_frames):
        fs = sorted(rs_frames[state])
        round_ranges.append({"state": state, "first": fs[0], "last": fs[-1], "count": len(fs)})

    # Root state transitions and helper state transitions
    root_trans = []
    helper_trans = []
    for e in state_changes:
        a = e["actor"]
        if e.get("from") == e.get("to"):
            continue
        if a["role"] == "root":
            root_trans.append({"p": a["p"], "f": e["frame"], "from": e.get("from"), "to": e.get("to")})
        elif not (a.get("h") == 30000 and e.get("from") == 0):
            helper_trans.append({"p": a["p"], "idx": a["idx"], "id": a["id"], "h": a["h"], "f": e["frame"], "from": e.get("from"), "to": e.get("to")})

    # var(59) write counts from raw var_write events
    var59_counts = {"root": 0, "primary30000": 0, "ghost30000": 0, "other": 0}
    ghost_ids = {(i["p"], i["id"]) for i in ghost_instances}
    primary_ids = {(i["p"], i["id"]) for i in primary_30000}
    for e in events:
        if e["kind"] != "var_write" or e.get("idx") != 59:
            continue
        a = e["actor"]
        if a["role"] == "root":
            var59_counts["root"] += 1
        elif (a["p"], a["id"]) in ghost_ids:
            var59_counts["ghost30000"] += 1
        elif (a["p"], a["id"]) in primary_ids:
            var59_counts["primary30000"] += 1
        else:
            var59_counts["other"] += 1

    # ---- Evidence frame selection ----
    sel = {0, 1, 2, all_frames[-1]}
    for state in (0, 1, 2):
        if state in rs_frames and rs_frames[state]:
            for f in (rs_frames[state][0], rs_frames[state][-1]):
                sel.update((f - 1, f, f + 1))
    def add_window_edges(frame_values):
        fs = sorted(set(frame_values))
        if not fs:
            return
        prev = None
        for f in fs:
            if prev is None or f != prev + 1:
                sel.update((f - 1, f, f + 1))
            prev = f
        sel.update((fs[0] - 1, fs[0], fs[0] + 1, fs[-1] - 1, fs[-1], fs[-1] + 1))

    add_window_edges(pause_frames)
    for seat_frames in hitpause_frames.values():
        for f in (seat_frames[0], seat_frames[-1]):
            sel.update((f - 1, f, f + 1))
    for e in events:
        if e["kind"] in ("state_change",):
            a = e["actor"]
            if a["role"] == "root" or a.get("h") in (7600, 99999, 40000) or (a.get("h") == 30000 and e.get("from") != 0):
                sel.update((e["frame"] - 1, e["frame"], e["frame"] + 1))
        elif e["kind"] in ("destroyself_call", "char_remove"):
            a = e["actor"]
            if a["role"] == "root" or a.get("h") in (7600, 99999, 40000):
                sel.update((e["frame"] - 1, e["frame"], e["frame"] + 1))
        elif e["kind"] == "var_write" and e.get("idx") == 1 and e["actor"].get("h") == 7600:
            sel.update((e["frame"] - 1, e["frame"], e["frame"] + 1))
    for seat, items in list(inj_windows.items()) + list(assert_windows.items()):
        add_window_edges([f for f, _ in items])
    if ghost_instances:
        gf = ghost_instances[0]["createdFrame"]
        gl = ghost_instances[-1]["createdFrame"]
        sel.update((gf - 1, gf, gf + 1, gl - 1, gl, gl + 1))
    for f in all_frames[::50]:
        sel.add(f)
    selected = sorted(f for f in sel if 0 <= f <= all_frames[-1])

    frames_out = []
    for f in selected:
        r = after_cmd[f]
        frames_out.append({
            "f": f, "rs": r["roundState"], "intro": r["intro"], "pt": r["pausetime"], "st": r["supertime"],
            "inj": r.get("inj", {}), "assert": r.get("assert", {}),
            "order": r.get("runOrder", []),
            "actors": [compact_actor(a) for a in r["actors"]],
        })

    # ---- Evidence event filtering ----
    ghost_id_set = {(i["p"], i["id"]) for i in ghost_instances}
    primary_id_set = {(i["p"], i["id"]) for i in primary_30000}
    ghost_create_events = [e for e in creates if (e["helper"]["p"], e["helper"]["id"]) in ghost_id_set]
    keep_ghost_keys = set()
    for e in ghost_create_events[:2] + ghost_create_events[-2:]:
        keep_ghost_keys.add((e["helper"]["p"], e["helper"]["id"]))
    out_events = []
    for e in events:
        kind = e["kind"]
        a = e.get("actor") or {}
        if kind == "state_change":
            if a.get("role") == "helper" and a.get("h") == 30000 and e.get("from") == 0:
                continue
        if kind == "helper_create":
            h = e["helper"]
            if h.get("h") == 30000 and (h["p"], h["id"]) in ghost_id_set and (h["p"], h["id"]) not in keep_ghost_keys:
                continue
        if kind in ("char_remove", "destroyself_call"):
            if (a.get("p"), a.get("id")) in ghost_id_set:
                continue
        if kind == "cmd_init" and (a.get("p"), a.get("id")) in ghost_id_set:
            continue
        if kind == "var_write":
            idx = e.get("idx")
            if a.get("role") == "root":
                if idx not in (9, 10, 56, 57, 59):
                    continue
            elif a.get("h") == 7600:
                if idx == 2:
                    continue
            elif a.get("h") == 40000:
                if idx != 1:
                    continue
            elif a.get("h") == 99999:
                if idx not in (0, 1, 2, 3, 8, 9, 40, 41):
                    continue
            elif a.get("h") == 30000:
                if idx != 59 or (a.get("p"), a.get("id")) not in primary_id_set:
                    continue
            else:
                continue
        rec = {"f": e["frame"], "s": e["seq"], "k": kind}
        if a:
            rec["a"] = event_actor(a)
        if kind == "state_change":
            rec["from"] = e.get("from")
            rec["to"] = e.get("to")
        elif kind == "helper_create":
            rec["h"] = event_helper(e["helper"])
        elif kind == "cmd_init":
            rec["own"] = e.get("own")
        elif kind == "destroyself_call":
            rec["accepted"] = e.get("accepted")
            rec["self"] = e.get("self")
            rec["csD"] = e.get("csDestroyAfter")
            rec["caller"] = event_actor(e.get("caller"))
        elif kind == "var_write":
            rec["op"] = e.get("op")
            rec["idx"] = e.get("idx")
            rec["old"] = e.get("old")
            rec["new"] = e.get("new")
        elif kind in ("round_state",):
            rec["old"] = e.get("old")
            rec["new"] = e.get("new")
            rec["intro"] = e.get("intro")
        out_events.append(rec)

    data = {
        "purpose": scenario.get("purpose", ""),
        "fighters": scenario.get("fighters", []),
        "maxFrames": scenario["maxFrames"],
        "seed": start.get("seed"),
        "doneFrame": done["frame"],
        "rs2FirstFrame": done.get("rs2FirstFrame"),
        "roundStates": round_ranges,
        "pauseWindows": ranges_for_frames(pause_frames),
        "pausePoints": pause_points,
        "rootPauseTrueFrames": ranges_for_frames([f for f in all_frames if any(a["role"] == "root" and a.get("pz") for a in after_cmd[f]["actors"])]),
        "hitPauseWindows": {("p%d" % p): ranges_for_frames(fs) for p, fs in sorted(hitpause_frames.items())},
        "inputWindowsObserved": merge_labeled(inj_windows),
        "assertWindowsObserved": merge_labeled(assert_windows),
        "rootStateTransitions": root_trans,
        "helperStateTransitions": helper_trans,
        "helperInstances": helper_instances,
        "primary30000": primary_30000,
        "ghostCycles": {"total": ghost_total, "bySeat": ghost_summary},
        "h7600VarTimeline": h7600_var,
        "var59WriteCounts": var59_counts,
        "frames": frames_out,
        "events": out_events,
    }
    return data


def main() -> int:
    ap = argparse.ArgumentParser()
    ap.add_argument("--runtime", required=True)
    ap.add_argument("--archive", required=True)
    ap.add_argument("--raw-dir", required=True)
    ap.add_argument("--output", required=True)
    ap.add_argument("--dll-dir", default=None)
    ap.add_argument("--timeout", type=int, default=90)
    ap.add_argument("--scenarios", default=str(TOOL_DIR / "scenarios.json"))
    ap.add_argument("--probe-source", default=str(TOOL_DIR / "r19s_probe.go"))
    ap.add_argument("--patch", default=str(TOOL_DIR / "instrumentation.patch"))
    ap.add_argument("--only", default="")
    ap.add_argument("--reuse-raw", action="store_true")
    args = ap.parse_args()

    runtime = Path(args.runtime).resolve()
    archive = Path(args.archive).resolve()
    raw_dir = Path(args.raw_dir).resolve()
    raw_dir.mkdir(parents=True, exist_ok=True)
    scen_path = Path(args.scenarios)
    suite = json.loads(scen_path.read_text(encoding="utf-8"))
    if args.only:
        wanted = set(args.only.split(","))
        suite["scenarios"] = [s for s in suite["scenarios"] if s["name"] in wanted]
        if len(suite["scenarios"]) != len(wanted):
            raise SystemExit("unknown --only scenario")

    archive_sha = sha256_file(archive)
    terry_def = unpack_character(archive, runtime)
    prepare_fixtures(runtime, TOOL_DIR / "fixtures")
    configure_runtime_config(runtime)
    configure_fight_def(runtime)

    scenarios_out = {}
    var_slots = {}
    for sc in suite["scenarios"]:
        sc = dict(sc, seed=sc.get("seed", suite.get("seed", 1337)))
        print("running", sc["name"], flush=True)
        raw_path = raw_dir / (sc["name"] + ".ndjson")
        if args.reuse_raw and raw_path.is_file() and raw_path.stat().st_size > 0:
            recs = [json.loads(line) for line in raw_path.read_text(encoding="utf-8").splitlines() if line.strip()]
            print("  reused raw trace", len(recs), "records", flush=True)
        else:
            recs = run_scenario(runtime, sc, terry_def, raw_dir, args.dll_dir, args.timeout)
        if not var_slots:
            var_slots = start_var_slots(recs)
        scenarios_out[sc["name"]] = reduce_scenario(sc, recs)

    out = {
        "audit": "R19S parent helper lifecycle live replay",
        "referenceEngineCommit": "5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0",
        "evidenceGrade": {
            "live": "native-full-engine-measured (observation-only instrumented pinned Ikemen-GO)",
            "attribution": "static-source-anchor-plus-model for controller branch naming",
        },
        "archiveSha256": archive_sha,
        "probeSourceSha256": sha256_file(Path(args.probe_source)),
        "instrumentationPatchSha256": sha256_file(Path(args.patch)),
        "scenariosSha256": sha256_file(scen_path),
        "varSlots": var_slots,
        "scenarios": scenarios_out,
    }
    data = json.dumps(out, ensure_ascii=False, indent=2, sort_keys=True) + "\n"
    if any(ord(ch) >= 128 for ch in data):
        raise SystemExit("non-ASCII evidence output")
    Path(args.output).write_bytes(data.encode("utf-8"))
    print("wrote", args.output, len(data.encode("utf-8")), "bytes", flush=True)
    return 0


def start_var_slots(recs: list[dict]) -> dict:
    for r in recs:
        if r["rec"] == "start":
            return r.get("varSlots", {})
    return {}


if __name__ == "__main__":
    sys.exit(main())
