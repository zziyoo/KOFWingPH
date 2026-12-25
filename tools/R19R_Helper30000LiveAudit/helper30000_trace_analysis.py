#!/usr/bin/env python3
"""Pure analysis helpers for the R19R helper 30000 live replay audit.

Inputs are raw NDJSON traces emitted by the observation-only instrumented
Ikemen-GO probe (r19q_probe.go) plus archive-derived opaque label mappings.
No private command name is read from committed data; the label mapping is
derived directly from the authorized archive and kept in memory / temp files.
"""
from __future__ import annotations

import json
import re
import zipfile
from pathlib import Path

EVIDENCE_GRADE = (
    "native-full-engine-measured (observation-only instrumented pinned Ikemen-GO "
    "5dac5caf) + static-source-anchor-plus-model for trigger-branch attribution"
)

# Opaque command labels used in probe traces (order fixed in r19q_probe.go).
LABELS = [
    "single_c", "single_z", "single_start", "press_group", "hold_group",
    "aux_c_slash", "aux_z_slash", "pair_z_group", "pair_c_group",
    "dir_F", "dir_B", "dir_U", "dir_D",
]

# Opaque labels mapped to expected [Command] header line numbers (1-based).
EXPECTED_LINES = {
    "single_c": [306],
    "single_z": [321],
    "single_start": [326],
    "press_group": [436, 440, 444, 448, 452, 456, 460, 464, 468, 472, 476],
    "hold_group": [482, 486, 490, 494, 498, 502, 506, 510, 514, 518, 522],
    "aux_c_slash": [394],
    "aux_z_slash": [409],
    "pair_z_group": [251, 256],
    "pair_c_group": [261, 266],
    "dir_F": [418],
    "dir_B": [422],
    "dir_U": [426],
    "dir_D": [430],
}


def _decode_text(raw: bytes) -> str:
    for enc in ("cp932", "shift_jis", "utf-8-sig", "cp1252", "latin1"):
        try:
            return raw.decode(enc)
        except Exception:
            continue
    raise ValueError("could not decode archive text member")


def parse_command_sections(cmd_text: str) -> list[dict]:
    """Parse [Command] sections with header line numbers, name, and command string."""
    lines = cmd_text.splitlines()
    sections = []
    i = 0
    while i < len(lines):
        m = re.match(r"^\s*\[([^\]]+)\]\s*$", lines[i])
        if m:
            hdr = m.group(1).strip().lower()
            j = i + 1
            props: dict[str, list[str]] = {}
            while j < len(lines) and not re.match(r"^\s*\[", lines[j]):
                s = lines[j].strip()
                if s and not s.startswith(";") and "=" in s:
                    k, v = s.split("=", 1)
                    v = re.sub(r";.*$", "", v).strip()
                    if len(v) >= 2 and v[0] == '"' and v[-1] == '"':
                        v = v[1:-1]
                    props.setdefault(k.strip().lower(), []).append(v)
                j += 1
            if hdr == "command":
                sections.append({
                    "line": i + 1,
                    "name": props.get("name", [""])[0],
                    "command": props.get("command", [""])[0],
                })
            i = j
        else:
            i += 1
    return sections


def extract_name_map(archive_path: str | Path) -> dict[str, str]:
    """Derive opaque label -> raw command name mapping from authorized archive.

    The returned mapping is intended to be kept in memory or a temporary file.
    Structural checks verify the archive matches the R19C/R19O topology without
    emitting any raw private name.
    """
    with zipfile.ZipFile(archive_path) as z:
        member = None
        for n in z.namelist():
            if n.split("/")[-1].lower() == "terry.cmd":
                member = n
                break
        if member is None:
            raise ValueError("Terry.cmd member not found in archive")
        text = _decode_text(z.read(member))
    sections = parse_command_sections(text)
    if len(sections) != 88:
        raise ValueError("expected 88 [Command] sections, got %d" % len(sections))

    by_cmd: dict[str, list[dict]] = {}
    by_name: dict[str, list[dict]] = {}
    for s in sections:
        by_cmd.setdefault(s["command"].lower(), []).append(s)
        by_name.setdefault(s["name"], []).append(s)

    def only(cands: list[dict], desc: str) -> dict:
        if len(cands) != 1:
            raise ValueError("%s: expected 1 candidate, got %d" % (desc, len(cands)))
        return cands[0]

    out: dict[str, str] = {}
    out["single_c"] = only([
        s for s in by_cmd.get("c", [])
        if len(s["name"]) == 1 and s["name"].isascii() and s["name"] == "c"
    ], "single_c")["name"]
    out["single_z"] = only([
        s for s in by_cmd.get("z", [])
        if len(s["name"]) == 1 and s["name"].isascii() and s["name"] == "z"
    ], "single_z")["name"]
    s_start = only([
        s for s in by_cmd.get("s", [])
        if len(s["name"]) == 5 and s["name"].isascii()
    ], "single_start")
    out["single_start"] = s_start["name"]

    press_seqs = ["a", "b", "c", "x", "y", "z", "s", "$f", "$b", "$u", "$d"]
    hold_seqs = ["/a", "/b", "/c", "/x", "/y", "/z", "/s", "/$f", "/$b", "/$u", "/$d"]
    press_names = sorted(
        n for n, ss in by_name.items()
        if len(n) == 2 and n.isascii()
        and all(any(x["command"].lower() == c for x in ss) for c in press_seqs)
    )
    if len(press_names) != 1:
        raise ValueError("press_group candidates: %d" % len(press_names))
    out["press_group"] = press_names[0]
    hold_names = sorted(
        n for n, ss in by_name.items()
        if len(n) == 8 and n.isascii()
        and all(any(x["command"].lower() == c for x in ss) for c in hold_seqs)
    )
    if len(hold_names) != 1:
        raise ValueError("hold_group candidates: %d" % len(hold_names))
    out["hold_group"] = hold_names[0]

    out["aux_c_slash"] = only([
        s for s in by_cmd.get("/$c", [])
        if len(s["name"]) == 5 and s["name"].isascii()
    ], "aux_c_slash")["name"]
    out["aux_z_slash"] = only([
        s for s in by_cmd.get("/$z", [])
        if len(s["name"]) == 5 and s["name"].isascii()
    ], "aux_z_slash")["name"]

    pair_z_names = sorted(
        n for n, ss in by_name.items()
        if len(n) == 7 and not n.isascii()
        and {x["command"].lower() for x in ss} == {"y+b", "z"}
    )
    if len(pair_z_names) != 1:
        raise ValueError("pair_z_group candidates: %d" % len(pair_z_names))
    out["pair_z_group"] = pair_z_names[0]
    pair_c_names = sorted(
        n for n, ss in by_name.items()
        if len(n) == 5 and not n.isascii()
        and {x["command"].lower() for x in ss} == {"c", "x+a+y"}
    )
    if len(pair_c_names) != 1:
        raise ValueError("pair_c_group candidates: %d" % len(pair_c_names))
    out["pair_c_group"] = pair_c_names[0]

    for label, cmd in (("dir_F", "$f"), ("dir_B", "$b"), ("dir_U", "$u"), ("dir_D", "$d")):
        out[label] = only([
            s for s in by_cmd.get(cmd, [])
            if len(s["name"]) == 1 and s["name"].isascii()
        ], label)["name"]

    # Verify archive matches the R19O section-line topology.
    for label in LABELS:
        raw = out[label]
        lines = sorted(s["line"] for s in by_name.get(raw, []))
        if lines != sorted(EXPECTED_LINES[label]):
            raise ValueError("line topology mismatch for %s: %s" % (label, lines))
    return out


def _load_ndjson(path: Path) -> list[dict]:
    return [json.loads(line) for line in path.read_text(encoding="utf-8").splitlines() if line.strip()]


def _active_groups(actor: dict) -> dict[str, int]:
    g = actor.get("g") or []
    out = {}
    for i, label in enumerate(LABELS):
        if 2 * i < len(g) and g[2 * i] > 0:
            out[label] = g[2 * i]
    return out


def _root_row(a: dict) -> dict:
    keys = a.get("keys")
    return {
        "p": a["p"], "id": a["id"], "st": a["state"], "stt": a["st"],
        "v59": a["var59"], "pause": a["pause"], "hitP": a["hitP"],
        "shk": a.get("shake", 0), "life": a["life"], "ctrl": a["ctrl"],
        "keys": keys if keys is not None else None,
    }


def _helper_row(a: dict) -> dict:
    row = {
        "p": a["p"], "h": a["hId"], "id": a["id"], "idx": a["idx"],
        "st": a["state"], "stt": a["st"], "v59": a["var59"],
        "rv": a.get("rootVar59"), "cmd": a["cmd"], "ownBuf": a.get("ownBuf"),
        "kc": a.get("kc"), "pause": a["pause"], "pMove": a["pMove"],
        "sMove": a["sMove"], "csD": a["csD"],
    }
    if a.get("keys") is not None:
        row["keys"] = a["keys"]
    row["act"] = _active_groups(a)
    return row


def _compact_event(r: dict) -> dict | None:
    k = r["kind"]
    a = r.get("actor") or {}
    out = {"f": r["frame"], "s": r["seq"], "k": k, "ph": r["phase"]}
    if k == "round_state":
        out.update({"old": r.get("old"), "new": r.get("new"), "intro": r.get("intro")})
        return out
    if k == "round_state2_first":
        out.update({"intro": r.get("intro")})
        return out
    if k == "helper_create":
        h = r.get("helper") or {}
        out.update({
            "by": "%s/%s" % ("p%d" % a.get("p", 0), a.get("role", "?")),
            "h": h.get("hId"), "id": h.get("id"), "idx": h.get("idx"),
            "state": h.get("state"), "kc": r.get("kc"),
            "pMove": r.get("pauseMove"), "sMove": r.get("superMove"),
        })
        return out
    if k == "cmd_init":
        out.update({"p": a.get("p"), "role": a.get("role"), "h": a.get("hId"),
                    "id": a.get("id"), "idx": a.get("idx"), "own": r.get("own")})
        return out
    if k == "varset59":
        out.update({"p": a.get("p"), "role": a.get("role"), "h": a.get("hId"),
                    "id": a.get("id"), "state": a.get("state"), "minus": a.get("minus"),
                    "op": r.get("op"), "old": r.get("old"), "new": r.get("new"),
                    "in": r.get("in")})
        return out
    if k == "varrange59":
        out.update({"p": a.get("p"), "role": a.get("role"), "h": a.get("hId"),
                    "id": a.get("id"), "state": a.get("state"),
                    "first": r.get("first"), "last": r.get("last"),
                    "old": r.get("old"), "new": r.get("new")})
        return out
    if k == "destroyself_call":
        out.update({"p": a.get("p"), "role": a.get("role"), "h": a.get("hId"),
                    "id": a.get("id"), "idx": a.get("idx"), "state": a.get("state"),
                    "minus": a.get("minus"), "accepted": r.get("accepted"),
                    "csD": r.get("csDestroyAfter")})
        return out
    if k == "char_remove":
        out.update({"p": a.get("p"), "role": a.get("role"), "h": a.get("hId"),
                    "id": a.get("id"), "idx": a.get("idx"), "state": a.get("state"),
                    "minus": a.get("minus")})
        return out
    return None


def _ranges_from_frames(frames: list[int]) -> list[dict]:
    if not frames:
        return []
    frames = sorted(frames)
    out = []
    start = prev = frames[0]
    count = 1
    for f in frames[1:]:
        if f == prev + 1:
            count += 1
        else:
            out.append({"first": start, "last": prev, "count": count})
            start = f
            count = 1
        prev = f
    out.append({"first": start, "last": prev, "count": count})
    return out


def analyze_scenario(records: list[dict], scenario: dict) -> dict:
    """Convert raw probe records for one scenario into desensitized evidence."""
    traces = [r for r in records if r["rec"] == "trace"]
    bc = {r["frame"]: r for r in traces if r["phase"] == "before-command"}
    events = [r for r in records if r["rec"] == "event"]
    start = next((r for r in records if r["rec"] == "start"), {})
    done = next((r for r in records if r["rec"] == "done"), {})
    if not start or not done:
        raise ValueError("trace missing start/done records for %s" % scenario["name"])

    root_ids = {}
    for r in bc.values():
        for a in r["actors"]:
            if a["role"] == "root":
                root_ids[a["p"]] = a["id"]

    primary_ids: dict[int, set[int]] = {30000: set(), 7600: set()}
    primary_meta: dict[int, dict[int, dict]] = {30000: {}, 7600: {}}
    for r in events:
        if r["kind"] != "helper_create":
            continue
        a = r.get("actor") or {}
        h = r.get("helper") or {}
        if a.get("role") != "root":
            continue
        hid = h.get("hId")
        if hid in primary_ids:
            primary_ids[hid].add(h["id"])
            primary_meta[hid][h["id"]] = {
                "p": h.get("p"), "id": h.get("id"), "idx": h.get("idx"),
                "state": h.get("state"), "kc": r.get("kc"),
                "pMove": r.get("pauseMove"), "sMove": r.get("superMove"),
                "createdFrame": r["frame"], "createdSeq": r["seq"],
            }
    all_primary = set().union(*primary_ids.values())

    retained_events = []
    ghost_stats = {
        "observed": False, "total_spawns": 0, "total_removes": 0,
        "first_spawn_frame": None, "last_spawn_frame": None,
        "parent_helper_ids": [], "same_frame_remove_all": True,
        "sample_spawns": [],
    }
    ghost_spawn_frames: dict[int, int] = {}
    ghost_create_frames: dict[int, int] = {}
    ghost_remove_frames: dict[int, int] = {}
    parent_helper_ids = set()

    for r in events:
        k = r["kind"]
        a = r.get("actor") or {}
        if k == "helper_create":
            h = r.get("helper") or {}
            if a.get("role") == "root":
                if h.get("hId") in primary_ids:
                    ev = _compact_event(r)
                    if ev:
                        retained_events.append(ev)
                continue
            if h.get("hId") == 30000:
                ghost_stats["observed"] = True
                ghost_stats["total_spawns"] += 1
                ghost_create_frames[h["id"]] = r["frame"]
                ghost_spawn_frames[r["frame"]] = ghost_spawn_frames.get(r["frame"], 0) + 1
                parent_helper_ids.add(a.get("hId"))
                if len(ghost_stats["sample_spawns"]) < 3:
                    ghost_stats["sample_spawns"].append({
                        "f": r["frame"], "s": r["seq"], "parent": "%s/h%d" % ("p%d" % a.get("p", 0), a.get("hId", 0)),
                        "id": h.get("id"), "idx": h.get("idx"), "state": h.get("state"), "cmd": h.get("cmd"),
                    })
            continue
        if k in ("cmd_init", "varset59", "varrange59"):
            if a.get("id") in all_primary or a.get("role") == "root":
                ev = _compact_event(r)
                if ev:
                    retained_events.append(ev)
            continue
        if k in ("destroyself_call", "char_remove"):
            if a.get("id") in all_primary:
                ev = _compact_event(r)
                if ev:
                    retained_events.append(ev)
                continue
            if a.get("role") == "helper" and a.get("hId") == 30000:
                if k == "char_remove":
                    ghost_stats["total_removes"] += 1
                    ghost_remove_frames[a.get("id")] = r["frame"]
                continue
        if k in ("round_state", "round_state2_first"):
            ev = _compact_event(r)
            if ev:
                retained_events.append(ev)
            continue

    if ghost_stats["observed"]:
        ghost_stats["first_spawn_frame"] = min(ghost_create_frames.values()) if ghost_create_frames else None
        ghost_stats["last_spawn_frame"] = max(ghost_create_frames.values()) if ghost_create_frames else None
        ghost_stats["parent_helper_ids"] = sorted(x for x in parent_helper_ids if x is not None)
        ghost_stats["same_frame_remove_all"] = all(
            ghost_remove_frames.get(gid) == f for gid, f in ghost_create_frames.items()
        )
        ghost_stats["max_spawns_per_frame"] = max(ghost_spawn_frames.values()) if ghost_spawn_frames else 0

    retained_events.sort(key=lambda e: e["s"])

    # Round state ranges from before-command traces.
    rs_ranges = []
    prev_rs = None
    for f in sorted(bc):
        rs = bc[f]["roundState"]
        if rs != prev_rs:
            rs_ranges.append({"state": rs, "first": f, "last": f, "count": 1})
            prev_rs = rs
        else:
            rs_ranges[-1]["last"] = f
            rs_ranges[-1]["count"] += 1
    rs2_first = next((r["frame"] for r in events if r["kind"] == "round_state2_first"), None)
    if rs2_first is None:
        rs2_first = next((f for f in sorted(bc) if bc[f]["roundState"] == 2), None)

    # Primary helper summaries.
    traces_count = len(bc)
    helpers_out = {}
    for hid in (30000, 7600):
        key = "h%d" % hid
        helpers_out[key] = []
        for seat in sorted({m["p"] for m in primary_meta[hid].values()}):
            entries = [m for m in primary_meta[hid].values() if m["p"] == seat]
            if len(entries) != 1:
                raise ValueError("expected one primary helper %d for seat %s" % (hid, seat))
            m = entries[0]
            gid = m["id"]
            cmd_init = next((e for e in events if e["kind"] == "cmd_init" and (e.get("actor") or {}).get("id") == gid), None)
            own_buffer = any(
                a["id"] == gid and a.get("cmd") and a.get("ownBuf") is True
                for r in bc.values() for a in r["actors"]
            )
            writes = [
                {"f": r["frame"], "s": r["seq"], "ph": r["phase"],
                 "old": r.get("old"), "new": r.get("new"), "in": r.get("in"),
                 "op": r.get("op"),
                 "state": (r.get("actor") or {}).get("state"),
                 "minus": (r.get("actor") or {}).get("minus")}
                for r in events if r["kind"] == "varset59" and (r.get("actor") or {}).get("id") == gid
            ]
            destroys = [
                {"f": r["frame"], "s": r["seq"], "ph": r["phase"],
                 "accepted": r.get("accepted"), "csD": r.get("csDestroyAfter"),
                 "callerH": (r.get("caller") or {}).get("hId")}
                for r in events if r["kind"] == "destroyself_call" and (r.get("actor") or {}).get("id") == gid
            ]
            removed = next((r["frame"] for r in events if r["kind"] == "char_remove" and (r.get("actor") or {}).get("id") == gid), None)
            row = {
                "p": seat, "id": gid, "idx": m["idx"], "createdFrame": m["createdFrame"],
                "createdSeq": m["createdSeq"], "stateAtCreate": m["state"],
                "kc": m["kc"], "pMove": m["pMove"], "sMove": m["sMove"],
                "cmdInitFrame": cmd_init["frame"] if cmd_init else None,
                "cmdInitOwn": cmd_init.get("own") if cmd_init else None,
                "ownBufferObserved": own_buffer,
                "var59Writes": writes,
                "destroyCalls": destroys,
                "removedFrame": removed,
            }
            if hid == 30000:
                row["rootSyncWrites"] = [
                    {"f": r["frame"], "s": r["seq"], "ph": r["phase"],
                     "old": r.get("old"), "new": r.get("new"), "in": r.get("in")}
                    for r in events if r["kind"] == "varset59"
                    and (r.get("actor") or {}).get("role") == "root"
                    and (r.get("actor") or {}).get("p") == seat
                ]
            helpers_out[key].append(row)

    # Pause / hitpause / input / assert observed windows.
    pause_frames = [f for f in sorted(bc) if bc[f].get("pausetime", 0) > 0]
    pause_windows = []
    for rng in _ranges_from_frames(pause_frames):
        frames = range(rng["first"], rng["last"] + 1)
        roots_paused = sorted({
            a["p"] for f in frames for a in bc[f]["actors"] if a["role"] == "root" and a.get("pause")
        })
        h30000_paused = sorted({
            a["p"] for f in frames for a in bc[f]["actors"]
            if a["role"] == "helper" and a.get("hId") == 30000 and a.get("pause") and a["id"] in primary_ids[30000]
        })
        pause_windows.append({
            "first": rng["first"], "last": rng["last"], "count": rng["count"],
            "peakPausetime": max(bc[f].get("pausetime", 0) for f in frames),
            "rootPausedSeats": roots_paused,
            "primaryHelper30000PausedSeats": h30000_paused,
        })

    hitpause_windows = []
    for seat in (1, 2):
        frames = [
            f for f in sorted(bc)
            for a in bc[f]["actors"]
            if a["role"] == "root" and a["p"] == seat and a.get("hitP", 0) > 0
        ]
        for rng in _ranges_from_frames(frames):
            peak = max(
                a.get("hitP", 0) for f in range(rng["first"], rng["last"] + 1)
                for a in bc[f]["actors"] if a["role"] == "root" and a["p"] == seat
            )
            hitpause_windows.append({
                "seat": seat, "first": rng["first"], "last": rng["last"],
                "count": rng["count"], "peakHitPause": peak,
            })

    def observed_windows(field: str) -> list[dict]:
        out = []
        for seat_key, seat in (("p1", 1), ("p2", 2)):
            frames = sorted(f for f in bc if bc[f].get(field, {}).get(seat_key))
            buttons = sorted({bc[f].get(field, {}).get(seat_key, "") for f in frames})
            for rng in _ranges_from_frames(frames):
                out.append({"seat": seat, "first": rng["first"], "last": rng["last"],
                            "count": rng["count"], "buttons": buttons})
        return out

    # Selected frame snapshots.
    frames_sel = set()
    for ev in retained_events:
        f = ev["f"]
        frames_sel.update({f - 1, f, f + 1})
    for rng in pause_windows:
        frames_sel.update({rng["first"], rng["first"] + 1, rng["last"], rng["last"] + 1, rng["last"] + 2})
    for w in hitpause_windows:
        frames_sel.update({w["first"], w["first"] + 1, w["last"], w["last"] + 1, w["last"] + 2})
    for w in observed_windows("inj") + observed_windows("assert"):
        for f in range(w["first"], w["last"] + 1):
            frames_sel.update({f, f + 1})
    if ghost_stats["observed"] and ghost_stats["first_spawn_frame"] is not None:
        gf = ghost_stats["first_spawn_frame"]
        frames_sel.update({gf - 1, gf, gf + 1})
    # Root state transitions (tracks intros / move triggers / exits).
    prev_states = {}
    for f in sorted(bc):
        for a in bc[f]["actors"]:
            if a["role"] != "root":
                continue
            key = a["p"]
            if key in prev_states and prev_states[key] != a["state"]:
                frames_sel.update({f - 1, f, f + 1})
            prev_states[key] = a["state"]
    frames_sel.update({0, 1, 2})
    frames_sel = sorted(f for f in frames_sel if f in bc)

    # runOrder per selected frame (tracked chars only, in observed actionRun order).
    run_order_by_frame: dict[int, list[str]] = {}
    for r in traces:
        if r["phase"] != "after-actionRun":
            continue
        pc = r.get("phaseChar") or {}
        label = "p%s/%s%s#%s" % (
            pc.get("p"), "h" if pc.get("role") == "helper" else "root",
            pc.get("hId") if pc.get("role") == "helper" else "", pc.get("id"),
        )
        run_order_by_frame.setdefault(r["frame"], []).append(label)

    frames_out = []
    for f in frames_sel:
        r = bc[f]
        row = {
            "f": f, "rs": r["roundState"], "intro": r["intro"],
            "pt": r["pausetime"], "st": r["supertime"],
            "inj": r["inj"], "assert": r.get("assert", {}),
            "roots": [_root_row(a) for a in r["actors"] if a["role"] == "root"],
            "helpers": [_helper_row(a) for a in r["actors"] if a["role"] == "helper"],
            "runOrder": run_order_by_frame.get(f, []),
        }
        frames_out.append(row)

    # Contracts / counts.
    primary_write_values = {"-1": 0, "1": 0, "0": 0, "other": 0}
    root_write_values = {"-1": 0, "1": 0, "0": 0, "other": 0}
    all_primary_ids = primary_ids[30000] | primary_ids[7600]
    for r in events:
        if r["kind"] != "varset59":
            continue
        a = r.get("actor") or {}
        val = r.get("new")
        bucket = str(val) if val in (-1, 0, 1) else "other"
        if a.get("role") == "root":
            root_write_values[bucket] += 1
        elif a.get("id") in primary_ids[30000]:
            primary_write_values[bucket] += 1
    plus_observed = (primary_write_values["1"] + root_write_values["1"]) > 0

    return {
        "purpose": scenario.get("purpose", ""),
        "fighters": scenario.get("fighters", ["terry", "terry"]),
        "maxFrames": scenario["maxFrames"],
        "seed": scenario.get("seed"),
        "inputs": scenario.get("inputs", []),
        "assertInputs": scenario.get("assertInputs", []),
        "records": {"traces": traces_count, "events": len(events), "rawRecords": len(records)},
        "doneFrame": done.get("frame"),
        "rs2FirstFrame": rs2_first,
        "roundStateRanges": rs_ranges,
        "events": retained_events,
        "primaryHelpers": helpers_out,
        "ghostCycle": ghost_stats,
        "pauseWindows": pause_windows,
        "hitPauseWindows": hitpause_windows,
        "inputWindowsObserved": observed_windows("inj"),
        "assertWindowsObserved": observed_windows("assert"),
        "var59WriteCounts": {
            "primaryHelper30000": primary_write_values,
            "roots": root_write_values,
            "positivePlus1Observed": plus_observed,
        },
        "frames": frames_out,
    }


def analyze_raw_dir(raw_dir: str | Path, scenarios: list[dict]) -> dict:
    raw_dir = Path(raw_dir)
    out = {
        "audit": "R19R helper 30000 live replay audit",
        "evidenceGrade": EVIDENCE_GRADE,
        "scenarios": {},
    }
    for sc in scenarios:
        name = sc["name"]
        records = _load_ndjson(raw_dir / (name + ".ndjson"))
        out["scenarios"][name] = analyze_scenario(records, sc)
    return out


def check_sanitized(obj: dict, forbid_tokens: list[str] | None = None) -> list[str]:
    """Return list of violations for committed evidence desensitization."""
    violations = []
    if forbid_tokens is None:
        forbid_tokens = [
            "c:" + "/" + "users", "c:" + "\\" + "users", "/" + "users/",
            "/" + "home/", "323" + "60", "local" + "-mugen",
            "terry" + ".zip", "desktop" + "/newkof", "build" + "/isolated",
        ]
    text = json.dumps(obj, ensure_ascii=False)
    if any(ord(ch) >= 128 for ch in text):
        violations.append("non-ascii-character-in-evidence")
    low = text.lower()
    for tok in forbid_tokens:
        if tok in low:
            violations.append("forbidden-token:" + tok)
    return violations
