"""Check lifecycle and timing against the raw engine trace and publish numeric evidence."""

import argparse
from collections import defaultdict
import csv
import hashlib
import json
from pathlib import Path, PurePosixPath
import re
import zipfile

from audit import ARCHIVE, BASE, ENGINE, PARENT_TOOL, TOOL, git, scenarios, sha


ARCHIVE_IDS = (40000, 99999, 9900)
FIXTURE_IDS = (21900, 21901, 21902, 21903)
RETAINED_FIELDS = (
    "id", "slot", "parent", "helper", "preserve", "state", "prev", "time",
    "anim", "clock", "vars", "fvars", "budget", "life",
)
FRAME_FIELDS = (
    "scenario", "seq", "frame", "round", "roundState", "finish", "score", "pause", "super",
    "seat", "id", "slot", "parent", "helper", "preserve", "state", "time", "anim",
    "clock", "facing", "paused", "hitpause", "budget", "life", "win", "lose", "vars", "fvars",
)
VARIABLES = {
    0: (0, 9, 10, 14, 16, 55, 56, 57, 59),
    9900: (9, 10, 11, 12, 13, 14, 15, 16, 22, 33, 41, 43),
    99999: (0, 1, 30, 32, 33, 35, 38, 53, 59),
    40000: (1, 2, 3, 10, 20, 59),
    7600: (0, 1, 59),
    30000: (59,),
}
SOURCE_FILES = (
    "Terry-KOF98.def", "Terry-2-3.cns", "Config.cns", "Helper.cns",
    "Member.cns", "Terry.cns", "Terry.cmd", "Terry.air",
)


class Trace:
    def __init__(self, rows):
        self.rows = rows
        self.events = defaultdict(list)
        self.end = {}
        for row in rows:
            self.events[row["event"]].append(row)
            if row["event"] == "end":
                key = row["frame"], row["seat"], row["helper"]
                assert key not in self.end, key
                self.end[key] = row

    def select(self, event, **fields):
        return [r for r in self.events[event] if all(r.get(k) == v for k, v in fields.items())]

    def frame(self, frame, seat, helper=0):
        return self.end[frame, seat, helper]


def var(row, index, bank="vars"):
    return (row[bank] or {}).get(str(index), 0)


def snapshot(row):
    return {field: row[field] for field in RETAINED_FIELDS}


def common(trace, scene):
    rows = trace.rows
    assert [r["seq"] for r in rows] == list(range(1, len(rows) + 1))
    last = rows[-1]
    assert (last["event"], last["round"], last["roundState"]) == ("done", 2, 2)
    fights = trace.events["fight"]
    assert [r["round"] for r in fights] == [1, 2]
    fight1, fight2 = (r["frame"] for r in fights)
    assert last["frame"] == fight2 + 12
    assert {r["frame"] for r in trace.events["end"]} == set(range(last["frame"] + 1))
    winner, loser = scene["winner"], 3 - scene["winner"]
    start = fight1 + scene["attackAt"]
    setup = trace.select("contact_setup", seat=loser)
    assert len(setup) == 1 and setup[0]["frame"] == start and setup[0]["life"] == 1
    attack_state = 235 if "terry" in scene["fighters"] else 21005
    assert trace.frame(start, winner)["state"] == attack_state
    killed = next(r for r in trace.select("end", seat=loser, helper=0, round=1) if r["life"] == 0)
    result = next(r for r in trace.select("end", seat=winner, helper=0, round=1) if r["finish"] == 1)
    post = next(r for r in trace.select("end", seat=winner, helper=0, round=1) if r["roundState"] == 4)
    pose = next(r for r in trace.select("end", seat=winner, helper=0, round=1) if r["state"] == 180)
    advance, = trace.select("advance", seat=winner, helper=0)
    after, = trace.select("reset_after", seat=winner, helper=0)
    boundary = advance["frame"]
    assert start <= killed["frame"] <= result["frame"] < post["frame"] <= pose["frame"] < boundary < fight2
    assert result["roundState"] == 3 and result["win"] and trace.frame(result["frame"], loser)["lose"]
    assert advance["round"] == 1 and advance["roundState"] == 4 and advance["finish"] == 1
    assert after["frame"] == boundary and after["round"] == 2 and after["state"] == 5900
    for seat in (1, 2):
        prev_root, = trace.select("advance", seat=seat, helper=0)
        reset_root, = trace.select("reset_after", seat=seat, helper=0)
        assert reset_root["id"] == prev_root["id"]
        assert reset_root["life"] == 1000 and reset_root["finish"] == 0
        assert trace.frame(fight2, seat)["state"] == 0
    return dict(
        firstFight=fight1, contactSetup=start, lifeZero=killed["frame"], koDecision=result["frame"],
        winnerPhase=post["frame"], state180=pose["frame"], roundReset=boundary, secondFight=fight2,
    )


def verify_recreation(trace, seat, helper, boundary, first_frame, second_frame):
    old, new = trace.select("spawn", seat=seat, helper=helper)
    removed, = trace.select("remove", seat=seat, helper=helper)
    assert (old["frame"], new["frame"], old["round"], new["round"]) == (first_frame, second_frame, 1, 2)
    assert removed["frame"] == boundary and removed["id"] == old["id"] != new["id"]
    assert removed["resetting"] and not old["preserve"] and not new["preserve"]
    assert not old["vars"] and not new["vars"] and not old["fvars"] and not new["fvars"]
    assert not old["time"] and not new["time"] and new["clock"] == [0, 0, 0]
    assert removed["seq"] < new["seq"]
    assert snapshot(trace.frame(boundary, seat, helper)) == snapshot(removed)
    for frame in range(first_frame, boundary + 1):
        assert trace.frame(frame, seat, helper)["id"] == old["id"]
    assert trace.frame(second_frame, seat, helper)["id"] == new["id"]
    return old, new


def verify_archive(trace, scene, measures):
    boundary = measures["roundReset"]
    winner, loser = scene["winner"], 3 - scene["winner"]
    assert (measures["lifeZero"], measures["koDecision"], measures["winnerPhase"], measures["state180"]) == (346, 347, 437, 481)
    assert (measures["roundReset"], measures["secondFight"]) == (844, 853)
    assert trace.frame(593, winner)["state"] == 184
    root_hp = [r["frame"] for r in trace.select("end", seat=winner, helper=0, round=1) if r["hitpause"]]
    assert root_hp == list(range(345, 356))
    result = []
    for seat in (1, 2):
        root = trace.frame(measures["firstFight"], seat)
        for helper in ARCHIVE_IDS:
            shift = int(helper == 9900)
            old, new = verify_recreation(trace, seat, helper, boundary, shift, boundary + 1 + shift)
            prior = trace.frame(boundary, seat, helper)
            first = trace.frame(new["frame"], seat, helper)
            cohort = trace.select("end", seat=seat, helper=helper)
            assert old["parent"] == new["parent"] == root["id"]
            assert all(r["hitpause"] == 0 and r["anim"] == 9999 for r in cohort)
            assert first["time"] == 1 and first["clock"] == [1, 0, 0]
            for frame in root_hp:
                assert trace.frame(frame, seat, helper)["time"] == trace.frame(frame - 1, seat, helper)["time"] + 1
            if helper == 9900:
                assert trace.frame(measures["lifeZero"], seat, helper)["state"] == (9901 if seat == winner else 9902)
                assert var(prior, 14) == 1 and var(prior, 16) == int(seat == winner)
                assert var(first, 33) == 1 and var(first, 14) == var(first, 16) == 0
                assert var(first, 10) == var(first, 11) == 1000
            elif helper == 99999:
                assert var(prior, 2, "fvars") == var(prior, 5, "fvars") == prior["time"] == 845
                assert var(first, 2, "fvars") == var(first, 5, "fvars") == 1
            else:
                assert all(var(r, 10) == 1 and r["state"] == 40000 for r in cohort)
            result.append(dict(seat=seat, helper=helper, oldId=old["id"], oldSlot=old["slot"],
                               oldEndTime=prior["time"], newId=new["id"], newSlot=new["slot"], bornRound2=new["frame"]))
        intro, = trace.select("spawn", seat=seat, helper=7600)
        intro_end, = trace.select("remove", seat=seat, helper=7600)
        assert intro["id"] == intro_end["id"] and intro_end["frame"] == 303 and not intro_end["resetting"]
    root_ids = {trace.frame(0, seat)["id"] for seat in (1, 2)}
    ghosts = [r for r in trace.select("spawn", helper=30000) if r["parent"] not in root_ids]
    primary = [r for r in trace.select("spawn", helper=30000) if r["parent"] in root_ids]
    retired = {r["id"]: r for r in trace.select("remove", helper=30000)}
    assert [(r["seat"], r["frame"]) for r in primary] == [(1, 0), (2, 0), (loser, 845)]
    for r in primary[:2]:
        assert retired[r["id"]]["frame"] == (342 if r["seat"] == winner else boundary)
        assert retired[r["id"]]["resetting"] == (r["seat"] == loser)
    assert len(ghosts) == 524
    assert all(retired[r["id"]]["frame"] == r["frame"] and not retired[r["id"]]["resetting"] for r in ghosts)
    assert all(r["seat"] == winner and r["parent"] == trace.frame(r["frame"], winner, 99999)["id"] for r in ghosts)
    win_flag = next(r["frame"] for r in trace.select("end", seat=winner, helper=9900) if var(r, 14))
    lose_flag = next(r["frame"] for r in trace.select("end", seat=loser, helper=9900) if var(r, 14))
    assert (win_flag, lose_flag) == (593, 437)
    return dict(measures, rootHitPauseFrames=root_hp, lifecycle=result, transient30000=len(ghosts),
                reserveResultFlags={"winner": win_flag, "loser": lose_flag})


def verify_pause(trace, seat, helper, round_no, column, remaining_moves, expected_frames):
    mode = ("pause", "super")[column]
    events = [r for r in trace.select("prepare", seat=seat, helper=helper, round=round_no) if r[mode]]
    frames = [r["frame"] for r in events]
    assert frames == expected_frames
    assert [r[mode] for r in events] == list(range(len(frames), 0, -1))
    other = 1 - column
    alternate = ("super", "pause")[column]
    assert all(not r[alternate] for r in events)
    for i, r in enumerate(events):
        movable = i < remaining_moves
        actor = trace.frame(r["frame"], seat, helper)
        prev = trace.frame(r["frame"] - 1, seat, helper)
        budget = max(0, remaining_moves - i)
        assert r["beforeBudget"][column] == budget
        assert r["budget"][column] == max(0, budget - 1)
        assert r["budget"][other] == r["beforeBudget"][other] == prev["budget"][other]
        assert actor["paused"] == (not movable)
        assert actor["time"] - prev["time"] == var(actor, 1) - var(prev, 1) == int(movable)
        if movable:
            assert (actor["clock"][0] - prev["clock"][0]) % 25 == 1
        else:
            assert actor["clock"] == prev["clock"]
    resume = trace.frame(frames[-1] + 1, seat, helper)
    frozen = trace.frame(frames[-1], seat, helper)
    assert not resume["paused"] and resume["time"] == frozen["time"] + 1
    assert (resume["clock"][0] - frozen["clock"][0]) % 25 == 1


def verify_fixture(trace, scene, measures):
    boundary = measures["roundReset"]
    winner, loser = scene["winner"], 3 - scene["winner"]
    assert (measures["koDecision"], measures["state180"], boundary, measures["secondFight"]) == (85, 208, 464, 473)
    preserved = []
    for seat in (1, 2):
        for helper in (21900, 21901, 21903):
            _, new = verify_recreation(trace, seat, helper, boundary, 0, boundary + 1)
            assert new["budget"] == ([0, 0] if helper == 21903 else [2, 3])
        old, = trace.select("spawn", seat=seat, helper=21902)
        before, = trace.select("reset_before", seat=seat, helper=21902)
        after, = trace.select("reset_after", seat=seat, helper=21902)
        assert old["preserve"] and not trace.select("remove", seat=seat, helper=21902)
        assert old["state"] == 21900 and before["state"] == 21901
        assert before["frame"] == after["frame"] == boundary and before["seq"] < after["seq"]
        assert snapshot(before) == snapshot(after)
        assert (before["time"], before["clock"], before["budget"]) == (455, [7, 0, 7], [0, 0])
        assert (var(before, 0), var(before, 0, "fvars"), var(before, 1)) == (123, 2.5, 458)
        follow = trace.frame(boundary + 1, seat, 21902)
        assert follow["id"] == old["id"] and follow["time"] == before["time"] + 1 and follow["clock"] == [8, 0, 8]
        assert all(r["id"] == old["id"] for r in trace.select("end", seat=seat, helper=21902))
        preserved.append(dict(seat=seat, id=old["id"], slot=old["slot"], timeAtReset=before["time"], clockAtReset=before["clock"]))
        for helper in FIXTURE_IDS:
            verify_pause(trace, seat, helper, 1, 0, 0 if helper == 21903 else 2, list(range(14, 20)))
            verify_pause(trace, seat, helper, 1, 1, 0 if helper == 21903 else 3, list(range(30, 37)))
            verify_pause(trace, seat, helper, 2, 0, 2 if helper in (21900, 21901) else 0, list(range(479, 485)))
    contact = trace.frame(46, winner, 21903)
    assert contact["hitpause"] == 6 and contact["state"] == 21911 and contact["time"] == 1
    assert trace.frame(51, loser)["life"] == 997
    for i, frame in enumerate(range(47, 53), 1):
        helper = trace.frame(frame, winner, 21903)
        assert (helper["time"], helper["clock"], helper["hitpause"]) == (1, [1, 0, 1], 6-i)
        assert var(helper, 1) == var(contact, 1) and var(helper, 2) == i
        root = trace.frame(frame, winner)
        assert root["hitpause"] == 0 and root["time"] == trace.frame(frame-1, winner)["time"] + 1
    resume = trace.frame(53, winner, 21903)
    assert (resume["time"], resume["clock"], var(resume, 1), var(resume, 2)) == (2, [2, 0, 2], 36, 6)
    hp = [r["frame"] for r in trace.select("end", seat=winner, helper=0, round=1) if r["hitpause"]]
    assert hp == list(range(83, 91))
    for frame in hp:
        for helper in FIXTURE_IDS:
            current = trace.frame(frame, winner, helper)
            assert current["hitpause"] == 0 and current["time"] == trace.frame(frame-1, winner, helper)["time"] + 1
    return dict(measures, rootHitPauseFrames=hp, ownHitPause=[46, 51], retained=preserved,
                pauseR1=[14, 19], superPauseR1=[30, 36], pauseR2=[479, 484])


def mirror_signature(trace, winner):
    fields = ("round", "frame", "helper", "state", "time", "clock", "budget", "paused", "hitpause", "vars", "fvars")
    return sorted(
        (r["frame"], r["seat"] == winner, r["helper"], tuple(r[key] for key in fields))
        for r in trace.select("end") if r["helper"] in FIXTURE_IDS
    )


def source_receipt(archive, engine):
    assert sha(archive) == ARCHIVE
    with zipfile.ZipFile(archive) as z:
        paths = {PurePosixPath(n).name: n for n in z.namelist() if not n.endswith("/")}
        files = {name: z.read(paths[name]) for name in SOURCE_FILES}
    source = files["Terry-2-3.cns"].splitlines()
    spans = ((150, 163, 40000), (165, 180, 7600), (185, 198, 99999), (213, 221, 9900))
    for first, last, helper in spans:
        parameters = b"\n".join(row.split(b";", 1)[0] for row in source[first-1:last])
        assert re.search(rb"(?im)^\s*id\s*=\s*" + str(helper).encode() + rb"\s*$", parameters)
        assert not re.search(rb"(?im)^\s*preserve\s*=", parameters)
    assert b"[begin action 9999]" == files["Terry.air"].splitlines()[6999].strip().lower()
    return dict(
        archiveSha256=ARCHIVE, archiveFiles=len(paths),
        archiveMembers={name: hashlib.sha256(data).hexdigest() for name, data in files.items()},
        defaultPreserveSites={str(helper): [first, last] for first, last, helper in spans},
        ikemenCommit=ENGINE,
        engineGitBlobs={name: git(engine, "rev-parse", f"{ENGINE}:src/{name}").decode().strip() for name in
                        ("anim.go", "bytecode.go", "char.go", "compiler_functions.go", "fightscreen.go", "input.go", "system.go")},
    )


def projected(row):
    flat = row.copy()
    if "helper" in row:
        keys = VARIABLES.get(row["helper"], (0, 1, 2, 3))
        flat["vars"] = {str(k): var(row, k) for k in keys if str(k) in (row["vars"] or {})}
        keys = (1, 2, 4, 5) if row["helper"] == 99999 else (0,)
        flat["fvars"] = {str(k): var(row, k, "fvars") for k in keys if str(k) in (row["fvars"] or {})}
    return flat


def verify(args):
    assert __debug__, "Run verification without optimization"
    receipt = dict(base=BASE, **source_receipt(args.archive, args.engine))
    receipt["engineBinarySha256"] = sha(args.runtime / "Ikemen_GO.exe")
    receipt["inheritedRunnerSha256"] = sha(PARENT_TOOL / "run.py")
    receipt["auditToolSha256"] = {
        p.relative_to(TOOL).as_posix(): sha(p) for p in sorted(TOOL.rglob("*"))
        if p.is_file() and "__pycache__" not in p.parts
    }
    receipt["runs"] = {}
    signatures = []
    args.out.mkdir(parents=True, exist_ok=True)
    with (args.out / "actors.csv").open("w", newline="", encoding="ascii") as actors, (
        args.out / "events.ndjson"
    ).open("w", newline="\n", encoding="ascii") as events:
        writer = csv.DictWriter(actors, FRAME_FIELDS, extrasaction="ignore", lineterminator="\n")
        writer.writeheader()
        for scene in scenarios():
            name = scene["name"]
            source = args.traces / name / "trace.ndjson"
            with source.open(encoding="ascii") as stream:
                trace = Trace([json.loads(line) for line in stream])
            measures = common(trace, scene)
            if "terry" in scene["fighters"]:
                measures = verify_archive(trace, scene, measures)
            else:
                measures = verify_fixture(trace, scene, measures)
                signatures.append(mirror_signature(trace, scene["winner"]))
            receipt["runs"][name] = dict(
                frames=trace.rows[-1]["frame"]+1, records=len(trace.rows), winner=scene["winner"],
                rawSha256=sha(source), **measures,
            )
            for row in trace.rows:
                clean = dict(projected(row), scenario=name)
                if row["event"] == "end":
                    for field in ("score", "clock", "budget", "vars", "fvars"):
                        if field in clean:
                            clean[field] = json.dumps(clean[field], separators=(",", ":"))
                    writer.writerow(clean)
                elif row["event"] != "state" or row.get("helper") != 30000:
                    events.write(json.dumps(clean, separators=(",", ":")) + "\n")
    assert len(signatures) == 2 and signatures[0] == signatures[1], "Fixture timelines differ by winner seat"
    receipt["fixtureMirroredHelperEnds"] = len(signatures[0])
    receipt["evidenceSha256"] = {name: sha(args.out / name) for name in ("actors.csv", "events.ndjson")}
    (args.out / "receipt.json").write_text(json.dumps(receipt, indent=2) + "\n", encoding="ascii", newline="\n")
    runs = receipt["runs"]
    print(f"Verified {len(runs)} scenarios, {sum(r['frames'] for r in runs.values())} frames, "
          f"{sum(r['records'] for r in runs.values())} records")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    for option in ("archive", "engine", "runtime", "traces", "out"):
        parser.add_argument("--" + option, type=Path, required=True)
    verify(parser.parse_args())
