"""F6. Reuse the pinned observers; never export into the F4 reference directory."""
import argparse
import json
import os
from pathlib import Path, PurePosixPath
import re
import shutil
import sys
import zipfile

ROOT = Path(__file__).resolve().parents[3]
sys.path.insert(0, str(ROOT / "tools/R19RootThrowContracts/Native"))
import batch
from capture import FRAMES, capture, pad_tape
import verify_contracts as f4
from native import sha

REFERENCE = json.loads((f4.OUT / "receipt.json").read_bytes())
PUBLISHED = ROOT / "docs/r19-root-throw-real/native.json"
# These four match types used the standard physical copies, including their video settings.
PHYSICAL = {"swap", "triple", "wide", "clock"}
FOCUS = ("swap", "triple", "lethal", "outer", "close")


def verify_inputs(work, archive):
    assert all(REFERENCE[k] == v for k, v in f4.manifest().items())
    assert sha(archive.read_bytes()) == REFERENCE["archive"]
    match = work / "match"
    definition = (match / "definition").read_text()
    assert sha((match / "chars" / definition).read_bytes()) == REFERENCE["definition"]
    with zipfile.ZipFile(archive) as z:
        root, = [PurePosixPath(name).parent for name in z.namelist() if name.lower().endswith(".def")
                 and sha(z.read(name)) == REFERENCE["definition"]]
        originals = [name for name in z.namelist() if not name.endswith("/")]
        for name in originals:
            member = PurePosixPath(name).relative_to(root)
            assert ".." not in member.parts and ":" not in name and "\\" not in name
            assert (match / "chars/cz" / member).read_bytes() == z.read(name)
    for path, key in (("engine", "observer"), ("batch/engine", "longObserver")):
        assert sha((work / path / "Ikemen_GO.exe").read_bytes()) == REFERENCE[key], key
    return len(originals), sha((match / "data/common1.cns.zss").read_bytes())


def private_room(work, name, seat):
    if name in PHYSICAL:
        return  # F4 creates these rooms and the private stage/timing variants itself.
    source = work / "match"
    room = work / f"run-{name}{seat}"

    def link_static(src, dst):
        rel = Path(src).relative_to(source).as_posix()
        if rel.startswith("save/") or rel in ("data/fight.def", "stages/kfm.def"):
            return shutil.copyfile(src, dst)
        os.link(src, dst)
        return dst

    shutil.copytree(source, room, copy_function=link_static)
    config = room / "save/config.ini"
    data, count = re.subn(rb"(?m)^(VSync\s*=\s*)1\b", rb"\g<1>0", config.read_bytes())
    assert count == 1
    config.write_bytes(data)


def run(work, focus):
    # Refuse any earlier captures. Only the static match and the two observers are inputs.
    if (any(work.glob("run-*")) or any(work.glob("*.json")) or
            any(p.name != "engine" for p in (work / "batch").iterdir()) or
            any((work / "match" / p).exists() for p in ("input.json", "trace.jsonl", "sequence.json"))):
        raise ValueError("use a fresh private workspace without raw traces")
    os.environ.update(GOMAXPROCS="2", SDL_AUDIODRIVER="dummy", SDL_VIDEO_MINIMIZE_ON_FOCUS_LOSS="0",
                      PATH=str(work / "mingw64") + os.pathsep + os.environ["PATH"])
    for name in FOCUS if focus else dict.fromkeys((*FOCUS, *FRAMES)):
        for seat in (0, 1):
            private_room(work, name, seat)
            for mode in (0, 1):
                capture(work, name, seat, mode)
    if focus:
        return
    for trial, key, restore in (("solo", "long0", False), ("isolated", "long1", False),
                                ("reload", "long0", True), ("reload1", "long1", True)):
        batch.run(work, [key], trial, restore)
    batch.run(work, ["swap0", "triple0"], "check")


def verify(work, originals, common, mode):
    result = dict(engine=REFERENCE["engine"], archive=REFERENCE["archive"], definition=REFERENCE["definition"],
                  observer=REFERENCE["observer"], longObserver=REFERENCE["longObserver"],
                  originals=originals, common1=common, cases={}, plainOnly={}, missing=[], crossCheck=[])
    for key, name, seat, spec in f4.samples():
        available = mode == "progress" or (mode == "focus" and name not in FOCUS)
        raw, restored = f4.paths(work, name, seat)
        expected = REFERENCE["cases"][key]
        if available and not raw.exists() and not restored.exists():
            result["missing"].append(key)
            continue
        rows, h0 = f4.load(raw, spec)
        assert h0 == expected["rawSha256"][0] and sha(f4.lines(rows)) == expected["traceSha256"], key
        for k, value in f4.check_case(name, seat, spec, rows).items():
            assert value == expected[k], (key, k)
        if name == "long":
            assert json.loads((raw.parent / "input.json").read_bytes()) == pad_tape(spec)
        ko = next((r[0] for r in rows if r[1] == "end" and r[4] == 5150 and r[10] == 0), None)
        evidence = dict(frames=spec["frames"], rows=len(rows), payments=sum(r[1] == "paid" for r in rows),
                        pauses=sum(r[1] == "pause" for r in rows),
                        afterKO=0 if ko is None else spec["frames"] - 1 - ko)
        if available and not restored.exists():
            result["plainOnly"][key] = dict(evidence, rawSha256=h0)
            continue
        replay, h1 = f4.load(restored, spec)
        assert h1 == expected["rawSha256"][1] and sha(f4.lines(replay)) == expected["restoredTraceSha256"], key
        room = restored.parent if name == "long" else work / ("run-" + key)
        assert json.loads((room / "input.json").read_bytes()) == pad_tape(spec, True), key
        assert replay == list(f4.with_loads(rows)), key
        # A fresh digest over both private captures. Keep the raw files outside the repository.
        evidence.update(loaded=len(replay)-len(rows), pairSha256=sha(raw.read_bytes() + restored.read_bytes()))
        assert evidence["loaded"] == 2 * spec["frames"], key
        result["cases"][key] = evidence
        cross_file = work / "batch/check" / (key + ".json")
        if key in REFERENCE["batchCrossCheck"] and (mode == "all" or cross_file.exists()):
            tape = pad_tape(spec)
            command = "input.json" if key == "swap0" else "sequence.json"
            assert json.loads((cross_file.parent / command).read_bytes()) == (tape if key == "swap0" else [tape])
            cross, digest = f4.load(cross_file, spec)
            assert cross == rows and digest == REFERENCE["batchCrossCheck"][key]["rawSha256"], key
            result["crossCheck"].append(key)
        print(f"{key}: {len(rows)} rows, {evidence['loaded']} reloaded roots")
    result["pairedTotals"] = {field: sum(case[field] for case in result["cases"].values())
                              for field in ("frames", "rows", "loaded", "payments", "pauses", "afterKO")}
    assert result["cases"] or result["plainOnly"]
    if mode == "all":
        assert len(result["cases"]) == 38 and set(result["crossCheck"]) == {"swap0", "triple0"}
        assert result["pairedTotals"]["frames"] == REFERENCE["frames"] == REFERENCE["restoredFrames"]
    output = work / "native.json"
    output.write_bytes((json.dumps(result, indent=2) + "\n").encode())
    if PUBLISHED.exists():
        previous = json.loads(PUBLISHED.read_bytes())
        if mode == "all":
            assert result == previous, "F6 native evidence changed"
        else:
            for key, case in result["cases"].items():
                assert previous["cases"][key] == case, key
    print(output, len(result["cases"]), "paired", len(result["plainOnly"]), "ordinary only", result["pairedTotals"])


if __name__ == "__main__":
    if not __debug__:
        raise RuntimeError("do not disable assertions")
    parser = argparse.ArgumentParser()
    parser.add_argument("work", type=Path)
    parser.add_argument("archive", type=Path)
    group = parser.add_mutually_exclusive_group()
    parser.add_argument("--run", action="store_true", help="capture on a fresh workspace before checking")
    group.add_argument("--focus", dest="mode", action="store_const", const="focus",
                       help="require both seats and both streams of five priority scenarios")
    group.add_argument("--available", dest="mode", action="store_const", const="progress",
                       help="inventory completed captures only; no minimum coverage gate")
    parser.set_defaults(mode="all")
    args = parser.parse_args()
    work = args.work.resolve()
    originals, common = verify_inputs(work, args.archive)
    if args.run:
        if args.mode == "progress":
            parser.error("use --available only on existing captures")
        run(work, args.mode == "focus")
    verify(work, originals, common, args.mode)
