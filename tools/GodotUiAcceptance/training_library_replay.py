"""Cross-process recording library verification through the Godot training menus.

Run after importing and building NewKOF. Each pair gets its own new profile.
--palettes requires the authorized local manifests and atlases. By default the
probe verifies stock seat bindings and preservation of both v1 preset files.
"""
import argparse
from concurrent.futures import ThreadPoolExecutor
import csv
from hashlib import sha256
import json
import os
from pathlib import Path
import re
import subprocess
import sys

from frame_step import ROOT, STEP
from training_replay import CLIP, PAIRS

MIRRORS = [("Default", "Default", None, "A"), ("Mode 2", "Mode 2", "D", None),
           ("RB2", "RB2", "A", "D")]
RESET = "[MvpPause] confirm index=2 mode=Training"
FRAMES = 175


def seed(profile, entries, modes):
    """Keep two independent numbered presets even for same-fighter mirrors."""
    missing = set()
    for slot, color, mode in zip((2, 8), ("#35EBC9", "#EA81FF"), modes, strict=True):
        entry = entries[mode]
        fighter, visual = entry["fighterId"], entry["visualId"]
        raw = (ROOT / "data/palettes" / f"{visual}.json").read_bytes()
        bank = next(b for b in json.loads(raw)["banks"] if not b["effect"])
        shade = str(bank["groups"][0]["indices"][0])
        assert bank["colors"][shade] != color
        preset = dict(schemaVersion=1, fighterId=fighter, visualId=visual, name=f"Seat {slot}",
                      resourceVersion=sha256(raw).hexdigest(), changes={bank["id"]: {shade: color}})
        if not any((ROOT / "data" / root / visual / "manifest.json").is_file()
                   for root in ("characters", "imported-characters")):
            missing.add(visual)
        folder = profile / "palettes/v1" / sha256(fighter.encode()).hexdigest()
        folder.mkdir(parents=True, exist_ok=True)
        (folder / f"{slot}.json").write_text(json.dumps(preset), encoding="utf8")
    return missing


def hashes(folder):
    return {p.relative_to(folder).as_posix(): sha256(p.read_bytes()).hexdigest()
            for p in folder.rglob("*") if p.is_file()}


def schedule(pair, reading, custom):
    taps = [(12, "Enter"), (24, "S"), (33, "S"), (42, "S"), (51, "Enter"),
            (88, "J"), (111, "J"), (125, "Enter"), (250, "F7")]
    for t, key in zip((66, 94), pair[2:], strict=True):
        if key:
            taps.append((t, key))
    if custom:
        taps.extend([(76, "P"), (101, "O")])  # Next for slot 02, previous for slot 08.
    if reading:
        # Load after starting an independent process. Back out to pause, then reset.
        taps.extend([(420, "Escape"), (430, "Down"), (440, "Enter"), (450, "F11"),
                     (460, "F7"), (470, "F10"), (490, "Down"), (505, "Enter"),
                     (540, "Escape"), (550, "Escape"), (560, "Down"), (570, "Enter"),
                     (750, "Escape"), (760, "Down"), (770, "Down"), (780, "Enter")])
        starts = (600, 810)
        quit_at = 1410
    else:
        # First a control, then a recording on a separate reset.
        for reset in (450, 660):
            taps.extend([(reset - 30, "Escape"), (reset - 20, "Down"),
                         (reset - 10, "Down"), (reset, "Enter")])
        starts = (480, 690)
        taps.extend([(690, "F7"), (690 + CLIP, "F7"),
                     (840, "Escape"), (850, "Down"), (860, "Enter"), (870, "F11"),
                     (880, "Enter"), (895, "F7"), (905, "F10"), (920, "Enter")])
        quit_at = 970

    for i, begin in enumerate(starts):
        if not reading:
            # P2 236A. Both seats start Down on the same frame.
            taps.extend([(begin + 4, "Down", 6), (begin + 7, "Left", 6), (begin + 10, "Comma", 3)])
        else:
            # No live P2 input during either replay.
            taps.append((begin, "F8"))
        if reading and i == 1:
            # Freeze after 20 commits. Pause-menu keys must not erase or step the clip.
            def tick(index):
                return begin + 3 * index + (120 if index >= 20 else 0)

            taps.extend((tick(j), "F10") for j in range(CLIP))
            taps.extend([(tick(4), "S", 9), (tick(75), "J", 9), (875, "Escape"),
                         (885, "F7"), (910, "F10"), (920, "F9"), (940, "Escape"), (1250, "F3")])
        else:
            taps.extend([(begin + 4, "S", 3), (begin + 75, "J", 3)])
    flags = [f"--ui-quit-frame={quit_at}"]
    for frame, key, *hold in sorted(taps):
        flags.extend([f"--ui-key={frame}:down:{key}", f"--ui-key={frame + (hold or [1])[0]}:up:{key}"])
    return flags


def launch(godot, folder, pair, fighters, reading, custom, missing):
    run = folder / ("read" if reading else "write")
    run.mkdir()
    env = dict(os.environ, **{key: str(folder / key) for key in
              ("APPDATA", "LOCALAPPDATA", "XDG_DATA_HOME", "XDG_CONFIG_HOME", "XDG_CACHE_HOME")})
    args = [str(godot), "--path", str(ROOT), "--headless", "--fixed-fps", "60",
            "--log-file", str(run / "engine.log"), "--", "--no-preload", "--frozen-default-bindings",
            "--ui-flow-audit", "--ui-palette-audit", "--training-step-audit", "--training-spot=3",
            "--training-stance=Manual", *schedule(pair, reading, custom)]
    (run / "args.json").write_text(json.dumps(args, indent=2), encoding="utf8")
    with (run / "console.log").open("wb") as stream:
        subprocess.run(args, cwd=ROOT, env=env, stdout=stream, stderr=subprocess.STDOUT, check=True, timeout=240)
    log = (run / "engine.log").read_text(encoding="utf-8-sig")
    errors = [line for line in log.splitlines() if "ERROR:" in line or "Exception:" in line or
              line.startswith("Unhandled exception")]
    assert not errors, (run, errors[:5])
    # The clean checkout has no atlas manifests. Expect exactly those missing
    # assets to be disabled by the game, never silently drop bad preset warnings.
    warnings = [line for line in log.splitlines() if line.startswith("WARNING: [Palette]")]
    assert sorted(warnings) == sorted(
        f"WARNING: [Palette] {v} disabled: Incompatible sprite palette description." for v in missing
    ), (run, warnings, missing)
    flow = {s["render"]: s for s in (json.loads(line[12:]) for line in log.splitlines()
                                      if line.startswith("[FlowAudit] "))}
    assert flow[240]["intro"] and flow[270]["intro"] and not flow[270]["recording"]
    first = flow[390]
    assert first["screen"] == "Battle" and first["mode"] == "Training" and not first["paused"]
    assert [first["p1"], first["p2"]] == fighters and first["recordFrames"] == 0, first
    applied = re.findall(r"\[Palette\] P(\d) member=0 fighter=(\S+) slot=(\d)", log)
    slots = ("2", "8") if custom else ("0", "0")
    assert applied == [(str(i + 1), fid, slots[i]) for i, fid in enumerate(fighters)] * 3, applied
    if custom:
        selected = re.findall(r"\[PaletteSelect\] seat=(\d) member=0 fighter=(\S+) slot=(\d)", log)
        assert selected == [(str(i), fid, slots[i]) for i, fid in enumerate(fighters)], selected
    if reading:
        assert "[MvpTraining] record-start" not in log
        assert log.count(f"playback-start loop=false frames={CLIP} mode=Relative") == 2
        for t in (480, 510, 540):
            s = flow[t]
            assert s["paused"] and s["trainingMenu"] and s["logic"] == flow[480]["logic"], s
            assert s["recordFrames"] == (0 if t == 480 else CLIP) and not s["playing"], s
        assert flow[600]["recordFrames"] == CLIP and flow[630]["playing"] and not flow[720]["playing"]
        frozen = flow[870]
        assert frozen["preview"] == 20 and frozen["framePaused"] and frozen["playing"], frozen
        for t in (900, 930, 960, 990):
            s = flow[t]
            assert s["paused"] == (t <= 930) and s["framePaused"] and s["playing"], s
            for name in ("preview", "logic", "meterFrame", "meterCount", "recordFrames"):
                assert s[name] == frozen[name], (t, name, s[name], frozen[name])
        assert flow[1230]["logic"] == frozen["logic"] + CLIP - 20 and not flow[1230]["playing"]
    else:
        assert log.count("[MvpTraining] record-start") == 1
        assert f"record-stop frames={CLIP} full=false" in log and flow[720]["recording"]
        for t in (900, 930, 960):
            s = flow[t]
            assert s["paused"] and s["trainingMenu"] and not s["recording"] and s["recordFrames"] == CLIP, s
            assert s["logic"] == flow[900]["logic"]
    segments = log.split(RESET)[1:]
    assert len(segments) == 2, run
    return [STEP.findall(segment) for segment in segments]


def exercise(godot, folder, entries, pair, custom, rows):
    if sys.platform not in ("linux", "win32"):
        raise SystemExit("This test isolates Godot profiles on Linux and Windows only.")
    folder.mkdir()
    profile = folder / ("APPDATA/Godot" if sys.platform == "win32" else "XDG_DATA_HOME/godot") / "app_userdata/NewKOF"
    fighters = [entries[m]["fighterId"] for m in pair[:2]]
    missing = seed(profile, entries, pair[:2])
    assert not custom or not missing, ("--palettes needs authorized local manifests and atlases", missing)
    before = hashes(profile / "palettes")
    assert len(before) == 2
    live, record = launch(godot, folder, pair, fighters, False, custom, missing)
    assert hashes(profile / "palettes") == before
    library = profile / "training_recordings"
    saved = hashes(library)
    assert len(saved) == 1 and next(iter(saved)).endswith(".json"), ("expected one saved clip", library, saved)
    payload = json.loads((library / next(iter(saved))).read_bytes())
    assert [payload["playerId"], payload["dummyId"]] == fighters
    assert payload["startLogicFrame"] == 30 and payload["frameCount"] == CLIP
    assert [f[0] for f in payload["frames"]] == [int(row[2].split(",")[1]) for row in record[30:30 + CLIP]]
    replay, stepped = launch(godot, folder, pair, fighters, True, custom, missing)
    assert hashes(library) == saved and hashes(profile / "palettes") == before

    paths = (live, record, replay, stepped)
    assert min(map(len, paths)) >= FRAMES, [len(p) for p in paths]
    assert all(row[1] == "False" for path in paths[:3] for row in path)
    assert [int(row[0]) for row in stepped if row[1] == "True"] == list(range(30, 30 + CLIP))
    for i, row in enumerate(live[:FRAMES]):
        assert int(row[0]) == i, row
        for other in paths[1:]:
            # Every committed logic frame, both input words, post-state digest and ordered event kinds.
            assert (row[0], *row[2:]) == (other[i][0], *other[i][2:]), (i, row, other[i])
        rows.append([*pair[:2], i, *row[2].split(","), stepped[i][1], row[4], *(p[i][3] for p in paths)])
    assert [live[i][2] for i in (34, 37, 40, 105)] == ["2,2", "0,6", "0,20", "16,0"]
    events = [e for row in live[:FRAMES] for e in row[4].split(",") if e]
    assert events[:2] == ["MoveStarted", "ProjectileHit"], events
    return dict(fighters=fighters, clipFrames=CLIP, pausedPreview=20, steps=CLIP,
                snapshotsPerPath=FRAMES, snapshotPairs=3 * FRAMES, events=events, recording=saved,
                paletteSlots=[2, 8] if custom else [0, 0], missingManifests=sorted(missing),
                unchangedPaletteFiles=before)


def compare_stock(stock, colored):
    """Check every commit, including the portions outside the aligned 175-frame windows."""
    matrix = (colored / "snapshot-pairs.csv").read_bytes()
    assert matrix == (stock / "snapshot-pairs.csv").read_bytes()
    a, b = [json.loads((root / "summary.json").read_bytes()) for root in (stock, colored)]
    assert len(a) == 6 and a.keys() == b.keys()
    cases = {}
    for case in a:
        assert a[case]["paletteSlots"] == [0, 0] and b[case]["paletteSlots"] == [2, 8]
        assert a[case]["fighters"] == b[case]["fighters"]
        clip, = a[case]["recording"].values()
        assert list(b[case]["recording"].values()) == [clip]
        counts = {}
        for phase in ("write", "read"):
            log = Path(case) / phase / "engine.log"
            before, after = [STEP.findall((root / log).read_text(encoding="utf-8-sig"))
                             for root in (stock, colored)]
            assert len(before) >= 2 * FRAMES and before == after, (case, phase)
            counts[phase] = len(before)
        cases[case] = dict(clipSha256=clip, matchedSteps=counts)
    result = dict(matrixSha256=sha256(matrix).hexdigest(), matchedRows=len(matrix.splitlines()) - 1,
                  matchedSteps=sum(sum(c["matchedSteps"].values()) for c in cases.values()), cases=cases)
    (colored / "stock-vs-custom.json").write_text(json.dumps(result, indent=2) + "\n", encoding="utf8")
    print("Identical commits across palettes:", result["matchedSteps"])


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--godot", required=True, type=Path)
    parser.add_argument("--out", required=True, type=Path)
    parser.add_argument("--palettes", action="store_true", help="Use verified atlases and select slots 02 and 08")
    parser.add_argument("--compare-stock", type=Path, help="Compare with the original stock run directory")
    parser.add_argument("--jobs", type=int, default=1, choices=range(1, 7), help="Independent profiles in parallel")
    args = parser.parse_args()
    if args.compare_stock and not args.palettes:
        parser.error("--compare-stock requires --palettes")
    out = args.out.resolve()
    out.mkdir(parents=True)
    roster = json.loads((ROOT / "data/roster.json").read_bytes())
    entries = {c["mode"]: c for c in roster["characters"] if not c.get("hidden")}
    results = {}
    rows = [["playerMode", "dummyMode", "frame", "p1Bits", "p2Bits", "manualStep", "events",
             "liveSHA256", "recordSHA256", "replaySHA256", "stepReplaySHA256"]]
    def run(pair):
        name = "-".join(pair[:2]).replace(" ", "").lower()
        frames = []
        result = exercise(args.godot.resolve(), out / name, entries, pair, args.palettes, frames)
        return name, result, frames

    with ThreadPoolExecutor(max_workers=args.jobs) as pool:
        for name, result, frames in pool.map(run, PAIRS + MIRRORS):
            results[name] = result
            rows.extend(frames)
            print(name, result, flush=True)
    with (out / "snapshot-pairs.csv").open("w", encoding="utf8", newline="") as stream:
        csv.writer(stream, lineterminator="\n").writerows(rows)
    (out / "summary.json").write_text(json.dumps(results, indent=2) + "\n", encoding="utf8")
    if args.compare_stock:
        compare_stock(args.compare_stock, out)


if __name__ == "__main__":
    main()
