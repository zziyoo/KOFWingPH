#!/usr/bin/env python3
"""R19T State 30000 HitBy and AttackDist live replay driver and reducer.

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
FIXTURE_NAMES = ("r19t_pause_rs2", "r19t_passive", "r19t_hitby_probe", "r19t_guard_probe")
FIGHT_DEF_OVERRIDES = {
    "start.waittime": 3,
    "round.default.displaytime": 1,
    "round.single.displaytime": 1,
    "round.final.displaytime": 1,
    "fight.sndtime": 0,
    "callfight.time": 2,
    "ctrl.time": 3,
}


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
        shutil.copy2(fixtures_src / "r19t_def.def", dst / "r19t_def.def")
        shutil.copy2(fixtures_src / "r19t_dummy.cmd", dst / "r19t_dummy.cmd")
        shutil.copy2(fixtures_src / (name + ".cns"), dst / "r19t_dummy.cns")
        shutil.copy2(dst / "kfm.air", dst / "r19t_dummy.air")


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
    env["R19T_TRACE"] = str(raw_path)
    env["R19T_SCENARIO"] = str(scen_path)
    fighters = scenario.get("fighters", ["terry", "terry"])

    def resolve(spec: str) -> str:
        return "terry/" + terry_def if spec == "terry" else spec + "/r19t_def.def"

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
    marker = "R19T_PROBE_DONE " + name
    if proc.returncode != 0 or marker not in err:
        raise RuntimeError("scenario %s failed rc=%s: %s" % (name, proc.returncode, err[-800:]))
    if not raw_path.is_file() or raw_path.stat().st_size == 0:
        raise RuntimeError("scenario %s produced empty trace" % name)
    recs = [json.loads(line) for line in raw_path.read_text(encoding="utf-8").splitlines() if line.strip()]
    print("  %-28s %6d frames, %7d records, %.2fs" % (name, scenario["maxFrames"], len(recs), elapsed), flush=True)
    return recs


def ranges_for_frames(frames: list[int]) -> list[dict]:
    out = []
    for f in sorted(frames):
        if out and f == out[-1]["last"] + 1:
            out[-1]["last"] = f
            out[-1]["count"] += 1
        else:
            out.append({"first": f, "last": f, "count": 1})
    return out


def compact_actor(a: dict) -> dict:
    out = {}
    for k in ("p", "role", "idx", "id", "h", "parentId", "st", "tm", "mt", "stt", "f", "x", "y",
              "v", "rv", "d", "pz", "hp", "sh", "pm", "sm", "atk", "igd", "cmd", "own", "kc",
              "ctrl", "lf", "uh", "gd", "ha", "hr", "hitby"):
        if k in a:
            out[k] = a[k]
    return out


def event_actor(a: dict | None) -> dict | None:
    if not a:
        return None
    out = {}
    for k in ("p", "role", "idx", "id", "h", "st", "tm", "v", "d"):
        if k in a:
            out[k] = a[k]
    return out


def hitby_sig(hitby: list[dict]) -> list[list]:
    return [[h["i"], h["flag"], h["time"], h["not"], h["pno"], h["pid"], h["stack"], h["cgrp"], h["cidx"]] for h in hitby]


def is_active_hitby(hitby: list[dict], want_not: bool, flag: int | None = None) -> bool:
    for h in hitby:
        if h["not"] != want_not:
            continue
        if flag is not None and h["flag"] != flag:
            continue
        if h["time"] > 0:
            return True
    return False


def has_30000_slot0(hitby: list[dict]) -> bool:
    for h in hitby:
        if h["i"] == 0 and h["not"] is False and h["flag"] == 0 and h["time"] == 1 and h["pno"] == -2 and h["pid"] == -1 and h["stack"] is False and h["cgrp"] == -1 and h["cidx"] == -1:
            return True
    return False


def reduce_scenario(scenario: dict, recs: list[dict]) -> dict:
    name = scenario["name"]
    start = next(r for r in recs if r["rec"] == "start")
    done = next(r for r in recs if r["rec"] == "done")
    events = [r for r in recs if r["rec"] == "event"]
    traces = [r for r in recs if r["rec"] == "trace"]

    by_frame: dict[int, dict[str, list[dict]]] = {}
    for r in traces:
        by_frame.setdefault(r["frame"], {}).setdefault(r["phase"], []).append(r)
    all_frames = sorted(by_frame)
    last_frame = all_frames[-1]

    def trace_actors(frame: int, phase: str, which: int = -1):
        lst = by_frame.get(frame, {}).get(phase)
        if not lst:
            return None
        return lst[which]["actors"]

    def trace_rec(frame: int, phase: str, which: int = -1):
        lst = by_frame.get(frame, {}).get(phase)
        if not lst:
            return None
        return lst[which]

    def actor_by_id(actors, p, aid):
        if not actors:
            return None
        for a in actors:
            if a["p"] == p and a["id"] == aid:
                return a
        return None

    def actor_by_role_h(actors, p, role, h=None):
        if not actors:
            return None
        for a in actors:
            if a["p"] == p and a["role"] == role and (h is None or a.get("h") == h):
                return a
        return None

    # Round states / pause / hitpause / input windows from after-command snapshots
    rs_frames: dict[int, list[int]] = {}
    pause_frames = []
    hitpause_frames: dict[int, list[int]] = {}
    inj_windows: dict[int, list[tuple[int, str]]] = {}
    assert_windows: dict[int, list[tuple[int, str]]] = {}
    for f in all_frames:
        r = trace_rec(f, "after-command")
        rs_frames.setdefault(r["roundState"], []).append(f)
        if r["pausetime"] > 0:
            pause_frames.append(f)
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

    root_pause_true = []
    for f in all_frames:
        actors = trace_actors(f, "after-command")
        if any(a["role"] == "root" and a.get("pz") for a in actors):
            root_pause_true.append(f)

    # Index events by actor key (p, id)
    ev_by_actor: dict[tuple[int, int], list[dict]] = {}
    for e in events:
        a = e.get("actor")
        if a:
            ev_by_actor.setdefault((a["p"], a["id"]), []).append(e)
        h = e.get("helper")
        if h:
            ev_by_actor.setdefault((h["p"], h["id"]), []).append(e)

    # Lifecycle instances for 30000 (primary and ghosts)
    creates_30000 = [e for e in events if e["kind"] == "helper_create" and e["helper"].get("h") == 30000]
    primary_ids = set()
    ghost_ids = set()
    for e in creates_30000:
        key = (e["helper"]["p"], e["helper"]["id"])
        if e["actor"]["role"] == "root":
            primary_ids.add(key)
        else:
            ghost_ids.add(key)

    def instance_record(e: dict, ghost: bool) -> dict:
        h = e["helper"]
        p, aid = h["p"], h["id"]
        key = (p, aid)
        evs = sorted(ev_by_actor.get(key, []), key=lambda x: x["seq"])
        label = "p%d/H30000#%d" % (p, aid)
        birth = None
        for tr in by_frame.get(e["frame"], {}).get("after-actionRun", []):
            if tr.get("run") == label:
                a = actor_by_id(tr["actors"], p, aid)
                if a:
                    birth = compact_actor(a)
                    break
        if birth is None:
            a = actor_by_id(trace_actors(e["frame"], "after-actionRun"), p, aid)
            if a:
                birth = compact_actor(a)
        hitby_apply = [x for x in evs if x["kind"] == "hitby_apply"]
        attackdist_apply = [x for x in evs if x["kind"] == "attackdist_apply"]
        cmd_inits = [x for x in evs if x["kind"] == "cmd_init"]
        state_changes = [x for x in evs if x["kind"] == "state_change"]
        destroy_calls = [x for x in evs if x["kind"] == "destroyself_call"]
        removes = [x for x in evs if x["kind"] == "char_remove"]
        rec = {
            "p": p,
            "idx": h.get("idx"),
            "id": aid,
            "createdFrame": e["frame"],
            "createdBy": {"role": e["actor"].get("role"), "idx": e["actor"].get("idx"), "h": e["actor"].get("h"), "id": e["actor"].get("id")},
            "cmdAtCreate": h.get("cmd"),
            "facingAtCreate": h.get("f"),
            "xAtCreate": h.get("x"),
            "yAtCreate": h.get("y"),
            "hitbyAtCreate": hitby_sig(h.get("hitby", [])),
            "guardDistAtCreate": h.get("gd"),
            "stateChangeAtBirth": [{"f": x["frame"], "from": x.get("from"), "to": x.get("to")} for x in state_changes if x["frame"] == e["frame"]],
            "birthSnapshot": birth,
            "cmdInitFrames": [x["frame"] for x in cmd_inits],
            "cmdInitOwnValues": sorted({x.get("own") for x in cmd_inits}),
            "stateChanges": [{"f": x["frame"], "from": x.get("from"), "to": x.get("to")} for x in state_changes],
            "destroyCalls": [{"f": x["frame"], "accepted": x.get("accepted"), "self": x.get("self"), "csDestroyAfter": x.get("csDestroyAfter")} for x in destroy_calls],
            "removedFrame": removes[0]["frame"] if removes else None,
            "hitbyApplyCount": len(hitby_apply),
            "attackDistApplyCount": len(attackdist_apply),
            "hitbyApplyParams": sorted({(x.get("slot"), x.get("applied"), x.get("attr"), x.get("time"), x.get("playerno"), x.get("playerid"), x.get("stack"), x.get("clsnGroup"), x.get("clsnIndex"), x.get("not")) for x in hitby_apply}),
            "hitbyPrevActiveValues": sorted({x.get("prevActive") for x in hitby_apply}),
            "attackDistShapes": sorted({(tuple(x.get("axes", [])), tuple(x.get("argCounts", [])), tuple(x.get("before", [])), tuple(x.get("after", []))) for x in attackdist_apply}),
            "hitbyFirstApply": None,
            "attackDistFirstApply": None,
        }
        if hitby_apply:
            x = hitby_apply[0]
            rec["hitbyFirstApply"] = {"f": x["frame"], "seq": x["seq"], "slot": x.get("slot"), "applied": x.get("applied"), "attr": x.get("attr"), "time": x.get("time"), "playerno": x.get("playerno"), "playerid": x.get("playerid"), "stack": x.get("stack"), "clsnGroup": x.get("clsnGroup"), "clsnIndex": x.get("clsnIndex"), "not": x.get("not"), "prevActive": x.get("prevActive"), "prevTime": x.get("prevTime"), "prevFlag": x.get("prevFlag")}
        if attackdist_apply:
            x = attackdist_apply[0]
            rec["attackDistFirstApply"] = {"f": x["frame"], "seq": x["seq"], "before": x.get("before"), "after": x.get("after"), "axes": x.get("axes"), "argCounts": x.get("argCounts")}
        if ghost:
            hb = hitby_apply[0] if hitby_apply else None
            ad = attackdist_apply[0] if attackdist_apply else None
            ds = destroy_calls[0] if destroy_calls else None
            rm = removes[0] if removes else None
            rec["sameFrameDestroy"] = bool(ds and ds["frame"] == e["frame"] and ds.get("accepted"))
            rec["sameFrameRemove"] = bool(rm and rm["frame"] == e["frame"])
            rec["cmdInitCount"] = len(cmd_inits)
            rec["controllerOrderOk"] = bool(hb and ad and ds and rm and hb["seq"] < ad["seq"] < ds["seq"] < rm["seq"] and hb["frame"] == ad["frame"] == ds["frame"] == rm["frame"] == e["frame"])
            rec["birthHitbyActive"] = bool(birth and has_30000_slot0(birth.get("hitby", [])))
            rec["birthGuardDistZero"] = bool(birth and birth.get("gd") == [0, 0, 1000, 1000, 4, 4])
            rec["birthCmdFalse"] = bool(birth and birth.get("cmd") is False)
        return rec

    primary_records = []
    ghost_records = []
    for e in creates_30000:
        key = (e["helper"]["p"], e["helper"]["id"])
        ghost = key in ghost_ids
        rec = instance_record(e, ghost)
        if ghost:
            ghost_records.append(rec)
        else:
            primary_records.append(rec)

    # Primary per-frame invariants across all frames
    for rec in primary_records:
        p, aid = rec["p"], rec["id"]
        root = None
        act_frames = end_frames = prep_frames = prep_cleared = prep_active = 0
        act_active = end_active = act_gd_zero = end_gd_zero = act_mt_a = act_atk1 = act_cmd_false = act_cmd_true_own = 0
        pause_root_frames = pause_active = hitpause_root_frames = hitpause_active = 0
        act_pause_root_frames = act_pause_active = act_hitpause_root_frames = act_hitpause_active = 0
        global_cmd_true_own = global_frames = 0
        for f in all_frames:
            root_actors = trace_actors(f, "after-command")
            root_a = actor_by_role_h(root_actors, p, "root")
            ar_actors = trace_actors(f, "after-actionRun")
            a = actor_by_id(ar_actors, p, aid)
            if a:
                act_frames += 1
                active_ar = has_30000_slot0(a.get("hitby", []))
                if active_ar:
                    act_active += 1
                if a.get("gd") == [0, 0, 1000, 1000, 4, 4]:
                    act_gd_zero += 1
                if a.get("mt") == "A":
                    act_mt_a += 1
                if a.get("atk") == 1:
                    act_atk1 += 1
                if a.get("cmd") is False:
                    act_cmd_false += 1
                if a.get("cmd") is True and a.get("own") is True:
                    act_cmd_true_own += 1
                if root_a and root_a.get("pz"):
                    act_pause_root_frames += 1
                    if active_ar:
                        act_pause_active += 1
                if root_a and root_a.get("hp", 0) > 0:
                    act_hitpause_root_frames += 1
                    if active_ar:
                        act_hitpause_active += 1
            end_a = actor_by_id(trace_actors(f, "end"), p, aid)
            if end_a:
                end_frames += 1
                if has_30000_slot0(end_a.get("hitby", [])):
                    end_active += 1
                if end_a.get("gd") == [0, 0, 1000, 1000, 4, 4]:
                    end_gd_zero += 1
                if root_a and root_a.get("pz"):
                    pause_root_frames += 1
                    if has_30000_slot0(end_a.get("hitby", [])):
                        pause_active += 1
                if root_a and root_a.get("hp", 0) > 0:
                    hitpause_root_frames += 1
                    if has_30000_slot0(end_a.get("hitby", [])):
                        hitpause_active += 1
            prep_a = actor_by_id(trace_actors(f, "after-prepare"), p, aid)
            if prep_a:
                prep_frames += 1
                if prep_a.get("hitby"):
                    prep_active += 1
                else:
                    prep_cleared += 1
            g_a = actor_by_id(trace_actors(f, "after-globalTick"), p, aid)
            if g_a:
                global_frames += 1
                if g_a.get("cmd") is True and g_a.get("own") is True:
                    global_cmd_true_own += 1
        rec["timelineInvariants"] = {
            "actionRunFrames": act_frames,
            "actionRunActiveHitby": act_active,
            "actionRunGuardDistZero": act_gd_zero,
            "actionRunMovetypeA": act_mt_a,
            "actionRunAtktmpOne": act_atk1,
            "actionRunCmdNil": act_cmd_false,
            "actionRunCmdOwn": act_cmd_true_own,
            "endFrames": end_frames,
            "endActiveHitby": end_active,
            "endGuardDistZero": end_gd_zero,
            "prepareFrames": prep_frames,
            "prepareHitbyCleared": prep_cleared,
            "prepareHitbyActive": prep_active,
            "globalTickFrames": global_frames,
            "globalTickCmdOwn": global_cmd_true_own,
            "rootPausedFrames": pause_root_frames,
            "rootPausedActiveHitby": pause_active,
            "rootHitPausedFrames": hitpause_root_frames,
            "rootHitPausedActiveHitby": hitpause_active,
            "actionRunRootPausedFrames": act_pause_root_frames,
            "actionRunRootPausedActiveHitby": act_pause_active,
            "actionRunRootHitPausedFrames": act_hitpause_root_frames,
            "actionRunRootHitPausedActiveHitby": act_hitpause_active,
        }

    ghost_summary = {}
    for seat in sorted({r["p"] for r in ghost_records}):
        rs = [r for r in ghost_records if r["p"] == seat]
        frames = [r["createdFrame"] for r in rs]
        by_parent: dict[str, int] = {}
        for r in rs:
            k = str(r["createdBy"]["h"])
            by_parent[k] = by_parent.get(k, 0) + 1
        per_frame: dict[int, int] = {}
        for r in rs:
            per_frame[r["createdFrame"]] = per_frame.get(r["createdFrame"], 0) + 1
        parent_ranges = []
        for r in rs:
            ph = r["createdBy"]["h"]
            f = r["createdFrame"]
            if parent_ranges and parent_ranges[-1]["parentHId"] == ph and f == parent_ranges[-1]["last"] + 1:
                parent_ranges[-1]["last"] = f
                parent_ranges[-1]["count"] += 1
            else:
                parent_ranges.append({"parentHId": ph, "first": f, "last": f, "count": 1})
        ghost_summary["p%d" % seat] = {
            "total": len(rs),
            "byParentHId": by_parent,
            "firstFrame": min(frames) if frames else None,
            "lastFrame": max(frames) if frames else None,
            "parentRanges": parent_ranges,
            "sameFrameDestroyCount": sum(1 for r in rs if r["sameFrameDestroy"]),
            "sameFrameRemoveCount": sum(1 for r in rs if r["sameFrameRemove"]),
            "cmdInitCount": sum(r["cmdInitCount"] for r in rs),
            "maxPerFrame": max(per_frame.values()) if per_frame else 0,
            "controllerOrderOkCount": sum(1 for r in rs if r["controllerOrderOk"]),
            "birthHitbyActiveCount": sum(1 for r in rs if r["birthHitbyActive"]),
            "birthGuardDistZeroCount": sum(1 for r in rs if r["birthGuardDistZero"]),
            "birthCmdFalseCount": sum(1 for r in rs if r["birthCmdFalse"]),
            "sampleInstances": rs[:2] + (rs[-2:] if len(rs) > 2 else []),
        }

    # Apply summaries and scope summaries
    def actor_category(a: dict) -> str:
        if a.get("h") == 30000:
            return "h30000_ghost" if (a["p"], a["id"]) in ghost_ids else "h30000_primary"
        if a.get("role") == "root":
            fighters = scenario.get("fighters", [])
            spec = fighters[a["p"] - 1] if a["p"] - 1 < len(fighters) else "?"
            return "archive_root_p%d" % a["p"] if spec == "terry" else "fixture_root_p%d" % a["p"]
        return "helper_%s_p%d" % (a.get("h"), a["p"])

    apply_summary: dict[str, dict] = {}

    def apply_cat(cat: str) -> dict:
        return apply_summary.setdefault(cat, {
            "hitbyApplyCount": 0, "hitbyAppliedValues": set(), "hitbyParams": set(), "hitbyPrevActive": set(),
            "hitbyFrames": [], "attackDistApplyCount": 0, "attackDistShapes": set(), "attackDistFrames": [],
        })

    for e in events:
        a = e.get("actor")
        if not a:
            continue
        cat = actor_category(a)
        st = apply_cat(cat)
        if e["kind"] == "hitby_apply":
            st["hitbyApplyCount"] += 1
            st["hitbyFrames"].append(e["frame"])
            st["hitbyAppliedValues"].add(e.get("applied"))
            st["hitbyParams"].add((e.get("slot"), e.get("applied"), e.get("attr"), e.get("time"), e.get("playerno"), e.get("playerid"), e.get("stack"), e.get("clsnGroup"), e.get("clsnIndex"), e.get("not")))
            st["hitbyPrevActive"].add(e.get("prevActive"))
        elif e["kind"] == "attackdist_apply":
            st["attackDistApplyCount"] += 1
            st["attackDistFrames"].append(e["frame"])
            st["attackDistShapes"].add((tuple(e.get("axes", [])), tuple(e.get("argCounts", [])), tuple(e.get("before", [])), tuple(e.get("after", []))))

    apply_out = {}
    for cat in sorted(apply_summary):
        st = apply_summary[cat]
        apply_out[cat] = {
            "hitbyApplyCount": st["hitbyApplyCount"],
            "hitbyAppliedValues": sorted(st["hitbyAppliedValues"], key=lambda x: str(x)),
            "hitbyParams": [list(x) for x in sorted(st["hitbyParams"], key=lambda x: str(x))],
            "hitbyPrevActive": sorted(st["hitbyPrevActive"], key=lambda x: str(x)),
            "hitbyFirstFrame": min(st["hitbyFrames"]) if st["hitbyFrames"] else None,
            "hitbyLastFrame": max(st["hitbyFrames"]) if st["hitbyFrames"] else None,
            "attackDistApplyCount": st["attackDistApplyCount"],
            "attackDistShapes": [{"axes": list(x[0]), "argCounts": list(x[1]), "before": list(x[2]), "after": list(x[3])} for x in sorted(st["attackDistShapes"], key=lambda x: str(x))],
            "attackDistFirstFrame": min(st["attackDistFrames"]) if st["attackDistFrames"] else None,
            "attackDistLastFrame": max(st["attackDistFrames"]) if st["attackDistFrames"] else None,
        }

    scope_acc: dict[str, dict] = {}
    for f in all_frames:
        actors = trace_actors(f, "end")
        if not actors:
            continue
        for a in actors:
            key = "%s#%d" % (a["role"], a["id"])
            rec = scope_acc.setdefault(key, {
                "p": a["p"], "role": a["role"], "idx": a.get("idx"), "id": a["id"], "h": a.get("h"),
                "framesSeen": 0, "guardDistValues": set(), "hitbyValues": set(),
                "lifeMin": a.get("lf"), "lifeMax": a.get("lf"), "states": set(),
                "hitbyNotFalseFrames": 0,
            })
            rec["framesSeen"] += 1
            rec["guardDistValues"].add(tuple(a.get("gd", [])))
            rec["hitbyValues"].add(tuple(tuple(x) for x in hitby_sig(a.get("hitby", []))))
            if a.get("lf") is not None:
                rec["lifeMin"] = min(rec["lifeMin"], a["lf"]) if rec["lifeMin"] is not None else a["lf"]
                rec["lifeMax"] = max(rec["lifeMax"], a["lf"]) if rec["lifeMax"] is not None else a["lf"]
            rec["states"].add(a.get("st"))
            if is_active_hitby(a.get("hitby", []), want_not=False):
                rec["hitbyNotFalseFrames"] += 1
    scope_out = []
    for key in sorted(scope_acc, key=lambda k: (scope_acc[k]["p"], scope_acc[k]["role"], scope_acc[k].get("h") or 0, scope_acc[k]["id"])):
        rec = scope_acc[key]
        scope_out.append({
            "p": rec["p"], "role": rec["role"], "idx": rec["idx"], "id": rec["id"], "h": rec["h"],
            "framesSeen": rec["framesSeen"],
            "guardDistValues": [list(x) for x in sorted(rec["guardDistValues"])],
            "hitbyValues": [[list(y) for y in x] for x in sorted(rec["hitbyValues"])],
            "lifeMin": rec["lifeMin"], "lifeMax": rec["lifeMax"],
            "stateValues": sorted(rec["states"]),
            "hitbyNotFalseFrames": rec["hitbyNotFalseFrames"],
        })

    # Root state transitions and root life range
    root_trans = []
    for e in events:
        if e["kind"] == "state_change":
            a = e.get("actor") or {}
            if a.get("role") == "root" and e.get("from") != e.get("to"):
                root_trans.append({"p": a["p"], "f": e["frame"], "from": e.get("from"), "to": e.get("to")})

    # Root observations per seat (end-of-frame snapshots)
    root_obs_acc: dict[int, dict] = {}
    for f in all_frames:
        actors = trace_actors(f, "end")
        if not actors:
            continue
        for a in actors:
            if a["role"] != "root":
                continue
            p = a["p"]
            rec = root_obs_acc.setdefault(p, {"p": p, "frames": 0, "igdFrames": [], "stateFrames": {}, "lifeMin": a.get("lf"), "lifeMax": a.get("lf")})
            rec["frames"] += 1
            if a.get("igd"):
                rec["igdFrames"].append(f)
            rec["stateFrames"].setdefault(a.get("st"), []).append(f)
            if a.get("lf") is not None:
                rec["lifeMin"] = min(rec["lifeMin"], a["lf"]) if rec["lifeMin"] is not None else a["lf"]
                rec["lifeMax"] = max(rec["lifeMax"], a["lf"]) if rec["lifeMax"] is not None else a["lf"]
    root_observations = []
    for p in sorted(root_obs_acc):
        rec = root_obs_acc[p]
        root_observations.append({
            "p": p,
            "framesSeen": rec["frames"],
            "inguarddistTrueFrames": ranges_for_frames(rec["igdFrames"]),
            "stateRanges": [{"state": st, "first": min(fs), "last": max(fs), "count": len(fs)} for st, fs in sorted(rec["stateFrames"].items(), key=lambda kv: (kv[0] is None, kv[0]))],
            "lifeMin": rec["lifeMin"],
            "lifeMax": rec["lifeMax"],
        })

    # Selected frames and phase samples
    sel = {0, 1, 2, last_frame}
    if done.get("rs2FirstFrame") is not None and done["rs2FirstFrame"] >= 0:
        rs2 = done["rs2FirstFrame"]
        for d in (-1, 0, 1, 2, 3, 4, 5):
            sel.add(rs2 + d)
    def add_edges(fs):
        fs = sorted(set(fs))
        if not fs:
            return
        prev = None
        for f in fs:
            if prev is None or f != prev + 1:
                sel.update((f - 1, f, f + 1))
            prev = f
        sel.update((fs[0] - 1, fs[0], fs[0] + 1, fs[-1] - 1, fs[-1], fs[-1] + 1))
    add_edges(pause_frames)
    for fs in hitpause_frames.values():
        add_edges(fs)
    for items in list(inj_windows.values()) + list(assert_windows.values()):
        add_edges([f for f, _ in items])
    primary_id_set = {(r["p"], r["id"]) for r in primary_records}
    ghost_id_set = {(r["p"], r["id"]) for r in ghost_records}
    for e in events:
        if e["kind"] in ("helper_create", "cmd_init", "destroyself_call", "char_remove", "state_change"):
            a = e.get("actor") or {}
            h = e.get("helper") or {}
            is_primary = (a.get("p"), a.get("id")) in primary_id_set or (h.get("p"), h.get("id")) in primary_id_set
            is_ghost = (a.get("p"), a.get("id")) in ghost_id_set or (h.get("p"), h.get("id")) in ghost_id_set
            fixture_root = a.get("role") == "root" and a.get("p") == 2 and scenario.get("fighters", ["", ""])[1] != "terry"
            if is_primary or fixture_root:
                sel.update((e["frame"] - 1, e["frame"], e["frame"] + 1))
            elif is_ghost:
                pass
    for r in ghost_records[:2] + ghost_records[-2:]:
        f = r["createdFrame"]
        sel.update((f - 1, f, f + 1))
    for f in all_frames[::50]:
        sel.add(f)
    selected = sorted(f for f in sel if 0 <= f <= last_frame)

    frame_samples = []
    for f in selected:
        cmd_row = trace_rec(f, "after-command")
        end_actors = trace_actors(f, "end")
        frame_samples.append({
            "f": f,
            "rs": cmd_row["roundState"],
            "intro": cmd_row["intro"],
            "pt": cmd_row["pausetime"],
            "inj": cmd_row.get("inj", {}),
            "assert": cmd_row.get("assert", {}),
            "afterCommand": [compact_actor(a) for a in cmd_row["actors"]],
            "end": [compact_actor(a) for a in (end_actors or [])],
        })

    phase_frames = {0, 1}
    if pause_frames:
        phase_frames.add(pause_frames[0])
    for fs in hitpause_frames.values():
        if fs:
            phase_frames.add(fs[0])
    if ghost_records:
        phase_frames.add(ghost_records[0]["createdFrame"])
    phase_samples = []
    for f in sorted(phase_frames):
        for phase in ("after-prepare", "after-actionRun", "after-globalTick", "end"):
            tr = trace_rec(f, phase)
            if not tr:
                continue
            phase_samples.append({
                "f": f,
                "phase": phase,
                "run": tr.get("run", ""),
                "actors": [compact_actor(a) for a in tr["actors"]],
            })

    # Filtered events: lifecycle + var59 writes + first/last controller applies
    out_events = []
    apply_seen: dict[tuple[str, str], int] = {}
    apply_keep: set[tuple[int, int]] = set()
    for e in events:
        if e["kind"] in ("hitby_apply", "attackdist_apply"):
            a = e.get("actor") or {}
            cat = actor_category(a)
            key = (cat, e["kind"])
            apply_seen[key] = apply_seen.get(key, 0) + 1
    apply_indices: dict[tuple[str, str], list[int]] = {}
    for e in events:
        if e["kind"] in ("hitby_apply", "attackdist_apply"):
            a = e.get("actor") or {}
            cat = actor_category(a)
            key = (cat, e["kind"])
            apply_indices.setdefault(key, []).append(e["seq"])
    keep_seqs = set()
    for key, seqs in apply_indices.items():
        for s in seqs[:2] + seqs[-2:]:
            keep_seqs.add(s)
    for e in events:
        kind = e["kind"]
        a = e.get("actor") or {}
        h = e.get("helper") or {}
        keep = False
        if kind == "var_write" and e.get("idx") == 59:
            keep = True
        elif kind == "helper_create" and h.get("h") == 30000:
            keep = True
        elif kind == "state_change" and (a.get("h") == 30000 or a.get("role") == "root"):
            keep = True
        elif kind in ("cmd_init", "destroyself_call", "char_remove") and a.get("h") == 30000:
            keep = True
        elif kind in ("hitby_apply", "attackdist_apply") and e["seq"] in keep_seqs:
            keep = True
        if not keep:
            continue
        rec = {"f": e["frame"], "s": e["seq"], "k": kind}
        if a:
            rec["a"] = event_actor(a)
        if kind == "state_change":
            rec["from"] = e.get("from")
            rec["to"] = e.get("to")
        elif kind == "helper_create":
            rec["h"] = {"p": h.get("p"), "role": h.get("role"), "idx": h.get("idx"), "id": h.get("id"), "h": h.get("h"), "st": h.get("st"), "cmd": h.get("cmd"), "f": h.get("f"), "x": h.get("x"), "y": h.get("y"), "gd": h.get("gd"), "hitby": hitby_sig(h.get("hitby", []))}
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
        elif kind == "hitby_apply":
            for k in ("slot", "applied", "attr", "time", "playerno", "playerid", "stack", "clsnGroup", "clsnIndex", "not", "prevActive", "prevTime", "prevFlag"):
                rec[k] = e.get(k)
        elif kind == "attackdist_apply":
            for k in ("before", "after", "axes", "argCounts"):
                rec[k] = e.get(k)
        out_events.append(rec)

    data = {
        "purpose": scenario.get("purpose", ""),
        "fighters": scenario.get("fighters", []),
        "maxFrames": scenario["maxFrames"],
        "seed": start.get("seed"),
        "doneFrame": done["frame"],
        "rs2FirstFrame": done.get("rs2FirstFrame"),
        "rawRecordCount": len(recs),
        "roundStates": [{"state": s, "first": min(fs), "last": max(fs), "count": len(fs)} for s, fs in sorted(rs_frames.items())],
        "pauseWindows": ranges_for_frames(pause_frames),
        "rootPauseTrueFrames": ranges_for_frames(root_pause_true),
        "hitPauseWindows": {("p%d" % p): ranges_for_frames(fs) for p, fs in sorted(hitpause_frames.items())},
        "inputWindowsObserved": merge_labeled(inj_windows),
        "assertWindowsObserved": merge_labeled(assert_windows),
        "rootStateTransitions": root_trans,
        "rootObservations": root_observations,
        "primary30000": primary_records,
        "ghost30000": {"total": len(ghost_records), "bySeat": ghost_summary, "instances": ghost_records},
        "applySummary": apply_out,
        "scopeSummary": scope_out,
        "frames": frame_samples,
        "phaseSamples": phase_samples,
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
    ap.add_argument("--probe-source", default=str(TOOL_DIR / "r19t_probe.go"))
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
    for sc in suite["scenarios"]:
        sc = dict(sc, seed=sc.get("seed", suite.get("seed", 1337)))
        print("running", sc["name"], flush=True)
        raw_path = raw_dir / (sc["name"] + ".ndjson")
        if args.reuse_raw and raw_path.is_file() and raw_path.stat().st_size > 0:
            recs = [json.loads(line) for line in raw_path.read_text(encoding="utf-8").splitlines() if line.strip()]
            print("  reused raw trace", len(recs), "records", flush=True)
        else:
            recs = run_scenario(runtime, sc, terry_def, raw_dir, args.dll_dir, args.timeout)
        scenarios_out[sc["name"]] = reduce_scenario(sc, recs)

    out = {
        "audit": "R19T State 30000 HitBy and AttackDist live replay",
        "referenceEngineCommit": "5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0",
        "evidenceGrade": {
            "live": "native-full-engine-measured (observation-only instrumented pinned Ikemen-GO)",
            "attribution": "static-source-anchor-plus-model for controller branch naming",
        },
        "archiveSha256": archive_sha,
        "probeSourceSha256": sha256_file(Path(args.probe_source)),
        "instrumentationPatchSha256": sha256_file(Path(args.patch)),
        "scenariosSha256": sha256_file(scen_path),
        "scenarios": scenarios_out,
    }
    data = json.dumps(out, ensure_ascii=False, indent=2, sort_keys=True) + "\n"
    if any(ord(ch) >= 128 for ch in data):
        raise SystemExit("non-ASCII evidence output")
    Path(args.output).write_bytes(data.encode("utf-8"))
    print("wrote", args.output, len(data.encode("utf-8")), "bytes", flush=True)
    return 0


if __name__ == "__main__":
    sys.exit(main())
