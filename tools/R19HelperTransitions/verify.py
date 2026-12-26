"""Verify native traces and write only numeric evidence and source fingerprints."""

import argparse
from collections import Counter, defaultdict
import csv
import hashlib
import json
from pathlib import Path, PurePosixPath
import re
import zipfile

from run import ARCHIVE, ENGINE, PROJECT, TOOL, git, sha


EDGES = {
    "archive_idle_mirror": [],
    "archive_life_edges": [
        (5, 9900, 9901, 315), (45, 9901, 9901, 40), (85, 9901, 9902, 40),
        (125, 9902, 9902, 40), (165, 9902, 9901, 40), (216, 9901, 9901, 51),
        (267, 9901, 9902, 51), (318, 9902, 9900, 51), (323, 9900, 9902, 5),
        (374, 9902, 9900, 51), (379, 9900, 9901, 5),
    ],
    "archive_pause": [(16, 9900, 9901, 318), (67, 9901, 9900, 51)],
    "archive_terry_hits": [(8, 9900, 9901, 318), (59, 9901, 9900, 51)],
    "archive_terry_is_hit": [(11, 9900, 9902, 321), (62, 9902, 9900, 51)],
}
MEMBERS = ("Terry-KOF98.def", "Member.cns", "Terry-2-3.cns", "Terry.air", "Config.cns")
ENGINE_FILES = ("anim.go", "bytecode.go", "char.go", "compiler.go", "compiler_functions.go", "input.go", "system.go")


def source_receipt(archive, engine):
    assert sha(archive) == ARCHIVE, "Unexpected archive"
    with zipfile.ZipFile(archive) as package:
        files = {PurePosixPath(name).name: name for name in package.namelist() if not name.endswith("/")}
        members = {name: package.read(files[name]) for name in MEMBERS}
        count = sum(not name.endswith("/") for name in package.namelist())
    archive_lines = members["Member.cns"].splitlines()
    definitions = [2, 351, 436]
    assert [archive_lines[line - 1].strip().lower() for line in definitions] == [
        f"[statedef {state}]".encode() for state in (9900, 9901, 9902)
    ]
    states = {}
    for state, start, stop in zip((9900, 9901, 9902), definitions, [351, 436, len(archive_lines) + 1]):
        body = archive_lines[start - 1:stop - 1]
        kinds = Counter()
        changes = []
        header = None
        for line, raw in enumerate(body, start):
            code = raw.split(b";", 1)[0].strip().lower()
            if re.fullmatch(rb"\[state\s+.*\]", code):
                header = line
            match = re.fullmatch(rb"type\s*=\s*(\w+)", code)
            if header is not None and match:
                kind = match[1].decode()
                kinds[kind] += 1
                if kind == "changestate":
                    target = int(archive_lines[line + 1].split(b"=", 1)[1])
                    changes.append(dict(line=header, target=target))
        states[state] = dict(line=start, controllerCounts=dict(kinds), changeState=changes)
    assert [[edge["target"] for edge in state["changeState"]] for state in states.values()] == [
        [9901, 9902], [9901, 9902, 9900], [9901, 9902, 9900],
    ]
    air = members["Terry.air"].splitlines()
    assert air[6999].strip().lower() == b"[begin action 9999]"
    assert int(air[7000].split(b",")[4]) == 1
    assert all(not line.strip() for line in air[7001:7002])
    assert air[7002].strip().lower().startswith(b"[begin action")
    assert re.search(rb"(?im)^stateno\s*=\s*9900", members["Terry-2-3.cns"])
    return dict(
        projectCommit=PROJECT, ikemenCommit=ENGINE, archiveSha256=ARCHIVE, archiveFiles=count,
        memberSha256={name: hashlib.sha256(data).hexdigest() for name, data in members.items()},
        engineGitBlobs={name: git(engine, "rev-parse", f"{ENGINE}:src/{name}").decode().strip() for name in ENGINE_FILES},
        states=states, air={"action": 9999, "headingLine": 7000, "ticksBeforeWrap": 1},
    )


def select(rows, event, helper=None):
    return [r for r in rows if r["event"] == event and (helper is None or r.get("helper") == helper)]


def verify_archive(name, rows):
    rs2 = rows[-1]["rs2"]
    ends = select(rows, "end", 9900)
    assert all(r["hitpause"] == 0 and r["pauseBudget"] == 0 and r["anim"] == 9999 for r in ends)
    births = [r for r in select(rows, "after_change", 9900) if r["prev"] == 0]
    assert {(r["frame"], r["seat"]) for r in births} == (
        {(1, 1), (1, 2)} if name == "archive_idle_mirror" else {(1, 1)}
    )
    assert all(r["vars"][6] == 0 for r in births)
    assert all(r["vars"][6] == 1 for r in ends)
    changes = [r for r in select(rows, "after_change", 9900) if r["prev"] != 0]
    assert len(changes) == len(EDGES[name])
    assert all(count == 1 for count in Counter((r["frame"], r["id"]) for r in changes).values())
    by_frame = defaultdict(list)
    for r in rows:
        by_frame[r["frame"]].append(r)
    edges = []
    for change, (offset, source, dest, age) in zip(changes, EDGES[name]):
        frame = change["frame"]
        assert (frame - rs2, change["prev"], change["state"], change["time"]) == (offset, source, dest, 0)
        local = [r for r in by_frame[frame] if r.get("id") == change["id"]]
        before, = select(local, "before_change")
        init, = select(local, "after_init")
        run, = [r for r in select(local, "run") if r["seq"] > init["seq"]]
        end, = select(local, "end")
        assert (before["state"], before["time"]) == (source, age)
        assert before["seq"] < change["seq"] < init["seq"] < run["seq"] < end["seq"]
        assert before["vars"] == change["vars"] == init["vars"]
        assert not any(change["persistent"])
        assert run["state"] == dest and run["time"] == 0 and not run["pending"]
        assert (end["state"], end["time"], end["vars"][3:7]) == (dest, 1, [0, 0, 0, 1])
        if dest == 9900:
            assert init["animClock"] == [0, 0, 0] and change["animClock"] != init["animClock"]
            assert change["vars"][1:3] == end["vars"][1:3]
        else:
            assert init["animClock"] == change["animClock"] == before["animClock"]
        effects = select([r for r in local if r["seq"] > run["seq"]], "effect_controller")
        assert [r["controller"].rsplit(".", 1)[-1] for r in effects] == ["removeExplod", "explod", "explod"]
        if dest in (9901, 9902):
            clears = [r for r in select(local, "var_write") if r["seq"] > run["seq"] and r["var"] in (12, 13, 15)]
            assert [(r["var"], r["value"]) for r in clears] == [(12, 0), (13, 0), (15, 0)]
            assert effects[-1]["seq"] < clears[0]["seq"]
        edges.append(dict(frame=frame, rs2Offset=offset, source=source, dest=dest, sourceTime=age))
    if name == "archive_life_edges":
        before_40, = [r for r in ends if r["frame"] == rs2 + 44]
        assert (before_40["state"], before_40["time"], before_40["vars"][1:4]) == (9901, 40, [980, 1000, 0])
        for offset in (165, 379):
            simultaneous, = [r for r in changes if r["frame"] == rs2 + offset]
            assert simultaneous["state"] == 9901 and simultaneous["vars"][3:5] == [1, 1]
    if name == "archive_pause":
        paused = [r for r in ends if r["paused"]]
        assert [r["frame"] - rs2 for r in paused] == list(range(8, 16))
        assert len({(r["state"], r["time"], tuple(r["animClock"])) for r in paused}) == 1
        assert not [r for r in select(rows, "run", 9900) if r["frame"] in {q["frame"] for q in paused}]
    if name in ("archive_terry_hits", "archive_terry_is_hit"):
        assert not select(rows, "life_stimulus")
        first, second = changes
        frame = first["frame"]
        root, = [r for r in by_frame[frame] if r.get("helper") == 0 and r["seat"] == 1 and r["event"] == "end"]
        opponent, = [r for r in by_frame[frame] if r.get("helper") == 0 and r["seat"] == 2 and r["event"] == "end"]
        assert second["frame"] - frame == 51
        if name == "archive_terry_hits":
            assert root["hitpause"] == 10 and opponent["life"] == 978
        else:
            assert root["life"] == 989 and opponent["hitpause"] == 5
    return edges


def verify_fixture(rows):
    end = {(r["helper"], r["frame"]): r for r in select(rows, "end") if r["helper"] != 0}
    chain = [r for r in select(rows, "after_change", 19900) if r["prev"]]
    assert [(r["frame"], r["prev"], r["state"]) for r in chain] == [
        (12, 19900, 19901), (12, 19901, 19901), (15, 19901, 19902), (18, 19902, 19903)
    ]
    assert all(r["time"] == 0 and not any(r["persistent"]) for r in chain)
    assert end[19900, 12]["vars"][:4] == [3, 7, 0, 2]
    assert end[19900, 12]["time"] == 1
    inits = select(rows, "after_init", 19900)[1:]
    assert [r["animClock"] for r in chain] == [[3, 0, 3], [0, 0, 0], [3, 0, 3], [0, 0, 0]]
    assert [r["animClock"] for r in inits] == [[0, 0, 0], [0, 0, 0], [3, 0, 3], [0, 0, 0]]
    cap, = select(rows, "loop_cap", 19901)
    cap_frame = cap["frame"]
    attempts = [r for r in select(rows, "before_change", 19901) if r["frame"] == cap_frame and r["state"] == 19910]
    accepted = [r for r in select(rows, "after_change", 19901) if r["frame"] == cap_frame and r["prev"] == 19910]
    runs = [r for r in select(rows, "run", 19901) if r["frame"] == cap_frame]
    assert (len(attempts), len(accepted), len(runs), cap["nest"]) == (2501, 2500, 2501, 2500)
    assert end[19901, cap_frame]["vars"][:3] == [2501, 0, 0]
    assert end[19901, cap_frame]["time"] == 1 and end[19901, cap_frame + 1]["state"] == 19911

    hp, = [r for r in select(rows, "after_change", 19902) if r["state"] == 19921]
    assert hp["frame"] == 13 and hp["hitpause"] == 7 and hp["time"] == 0
    assert hp["pending"] and hp["anim"] == 1000 and hp["hpPersistentIndex"] == 3
    assert hp["persistent"] == [0, 2147483647, 1]
    active = [end[19902, frame] for frame in range(13, 20)]
    assert [r["hitpause"] for r in active] == [6, 5, 4, 3, 2, 1, 0]
    assert all(r["time"] == 0 and r["animClock"] == [2, 0, 2] and r["pending"] for r in active)
    assert all(r["vars"][1] == 1 and r["vars"][4] == 0 for r in active)
    assert active[-1]["persistent"] == [0, 0, 0]
    init, = [r for r in select(rows, "after_init", 19902) if r["state"] == 19921]
    assert init["frame"] == 20 and init["anim"] == 1001 and init["animClock"] == [0, 0, 0]
    assert end[19902, 20]["vars"][1] == 2 and end[19902, 20]["vars"][4] == 1
    entry_runs = [r for r in select(rows, "run", 19902) if r["state"] == 19921 and 13 <= r["frame"] <= 19]
    assert Counter(r["frame"] for r in entry_runs) == dict.fromkeys(range(13, 20), 2)
    paused = [r for (helper, _), r in end.items() if helper == 19900 and r["paused"]]
    assert [r["frame"] for r in paused] == list(range(25, 30))
    assert len({(r["time"], tuple(r["animClock"])) for r in paused}) == 1
    return dict(capFrame=cap_frame, selfChanges=len(accepted), selfAttempts=len(attempts),
                bodyRuns=len(runs), hitPauseChangeFrame=hp["frame"], hitPauseInitFrame=init["frame"])


FRAME_FIELDS = (
    "scenario", "frame", "round", "rs2", "seat", "id", "helper", "state", "time",
    "life", "pause", "paused", "hitpause", "pending", "anim", "animClock", "vars", "seq",
)


def verify(args):
    if not __debug__:
        raise RuntimeError("Run verification without Python optimization")
    suites = json.loads((TOOL / "scenarios.json").read_text(encoding="utf-8"))
    receipt = source_receipt(args.archive, args.engine)
    receipt["engineBinarySha256"] = sha(args.runtime / "Ikemen_GO.exe")
    receipt["auditToolSha256"] = {
        path.relative_to(TOOL).as_posix(): sha(path)
        for path in sorted(TOOL.rglob("*")) if path.is_file() and "__pycache__" not in path.parts
    }
    receipt["runs"] = {}
    args.out.mkdir(parents=True, exist_ok=True)
    with (args.out / "frames.csv").open("w", newline="", encoding="ascii") as frames, (
        args.out / "events.ndjson"
    ).open("w", newline="\n", encoding="ascii") as events:
        writer = csv.DictWriter(frames, FRAME_FIELDS, extrasaction="ignore", lineterminator="\n")
        writer.writeheader()
        for scenario in suites:
            name = scenario["name"]
            trace = args.traces / name / "trace.ndjson"
            rows = [json.loads(line) for line in trace.read_text(encoding="utf-8").splitlines()]
            assert [row["seq"] for row in rows] == list(range(1, len(rows) + 1))
            assert (rows[-1]["event"], rows[-1]["frame"]) == ("done", scenario["frames"] - 1)
            assert {r["frame"] for r in select(rows, "end")} == set(range(scenario["frames"]))
            if name == "original_fixture":
                result = verify_fixture(rows)
            else:
                result = {"edges": verify_archive(name, rows)}
            receipt["runs"][name] = dict(frames=scenario["frames"], records=len(rows),
                                         rawSha256=sha(trace), firstRoundState2=rows[-1]["rs2"], **result)
            # Keep action phases around transitions and selected boundary cases.
            interesting = {r["frame"] for r in rows if r["event"] in ("after_change", "life_stimulus")}
            if name == "original_fixture":
                interesting.update(range(11, 21))
            for row in rows:
                if row["event"] == "end":
                    fields = dict(row, scenario=name)
                    fields["rs2"] = row["frame"] - rows[-1]["rs2"]
                    for key in ("animClock", "vars"):
                        fields[key] = " ".join(map(str, row.get(key, [])))
                    writer.writerow(fields)
                    continue
                if row["frame"] not in interesting and row["event"] != "done":
                    continue
                if (name == "original_fixture" and row["frame"] == result["capFrame"] and
                        row.get("helper") == 19901 and 3 < row.get("nest", 0) < 2498):
                    continue
                events.write(json.dumps(dict(row, scenario=name), separators=(",", ":")) + "\n")
    receipt["evidenceSha256"] = {name: sha(args.out / name) for name in ("frames.csv", "events.ndjson")}
    (args.out / "receipt.json").write_text(json.dumps(receipt, indent=2) + "\n", encoding="ascii", newline="\n")
    print(f"Validated {len(suites)} scenarios, {sum(r['frames'] for r in receipt['runs'].values())} logical frames")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    for option in ("archive", "engine", "runtime", "traces", "out"):
        parser.add_argument("--" + option, type=Path, required=True)
    verify(parser.parse_args())
