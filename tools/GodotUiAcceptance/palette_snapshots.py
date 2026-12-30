"""Compare 740 frame pairs against the historical CSV or a fresh build of the target revision."""
import argparse
import csv
import json
import os
from pathlib import Path
import subprocess
from frame_step import SCENARIOS, STEP, ROOT
from palette_menu import COLORS, fixture


def rows(path):
    log = path.read_text(encoding="utf-8-sig")
    errors = [x for x in log.splitlines() if x.startswith(("ERROR:", "SCRIPT ERROR:", "Unhandled exception"))]
    assert not errors, (path, errors[:3])
    data = STEP.findall(log)
    assert len(data) >= 185, (path, len(data))
    return data[:185]


def run_export(exe, path, case):
    path.mkdir(parents=True)
    profile = path / "Godot/app_userdata/NewKOF"
    roster = json.loads((ROOT / "data/roster.json").read_bytes())
    for entry in roster["characters"]:
        if not entry.get("hidden"):
            fixture(profile, entry, COLORS)
    strokes, flags, _ = SCENARIOS[case]
    cmd = [exe, "--headless", "--fixed-fps", "60", "--log-file", path / "godot.log", "--",
           "--ui-auto-start=training", "--frozen-default-bindings", "--ui-flow-audit", "--training-step-audit",
           "--training-spot=3", *flags, "--ui-quit-frame=900", "--no-preload"]
    for frame, key, duration in strokes:
        cmd += [f"--ui-logic-key={frame+1}:down:{key}", f"--ui-logic-key={frame+1+duration}:up:{key}"]
    taps = [(96, "P"), (97, "L"), (341, "F3"), (357, "F2"), (810, "F3")]
    for f, key in taps + [(391 + 3*i, "F10") for i in range(130)]:
        cmd += [f"--ui-key={f}:down:{key}", f"--ui-key={f+1}:up:{key}"]
    env = dict(os.environ, APPDATA=str(path), LOCALAPPDATA=str(path), XDG_DATA_HOME=str(path))
    with (path / "console.log").open("wb") as log:
        subprocess.run(cmd, check=True, cwd=exe.parent, env=env, timeout=180,
                       stdout=log, stderr=subprocess.STDOUT)
    lines = (path / "godot.log").read_text(encoding="utf-8-sig").splitlines()
    for player, slot in [(1, 2), (2, 8)]:
        assert any(s.startswith(f"[Palette] P{player} member=0 ") and s.endswith(f"slot={slot}") for s in lines)
    return rows(path / "godot.log")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--logs", type=Path, required=True, help="frame_step.py --out directory")
    parser.add_argument("--reference-logs", type=Path,
                        help="Also require full state equality with these independent frame_step logs. "
                             "Report old CSV hash drift separately when the BattleState schema has changed.")
    parser.add_argument("--exe", type=Path, help="also run the isolated Windows export")
    parser.add_argument("--out", type=Path, required=True)
    args = parser.parse_args()
    baseline = ROOT / "docs/movelist-training/results/snapshot-pairs.csv"
    with baseline.open(encoding="utf8") as f:
        original = list(csv.DictReader(f))
    assert len(original) == 740
    summary = {}
    comparisons = []
    args.out.mkdir(exist_ok=True, parents=True)
    for case in SCENARIOS:
        reference = [s for s in original if s["case"] == case]
        assert len(reference) == 185
        continuous, manual = (rows(args.logs / f"{case}-{mode}/godot.log") for mode in ("run", "step"))
        if args.reference_logs:
            base_run, base_step = (rows(args.reference_logs / f"{case}-{mode}/godot.log") for mode in ("run", "step"))
        exported = run_export(args.exe.resolve(), args.out.resolve() / case, case) if args.exe else None
        historical_hashes = 0
        for i, r in enumerate(reference):
            assert r["steppedSHA256"] == r["continuousSHA256"]
            # Still check the old logical frame, input, single-step flag and event order.
            digest = base_step[i][3] if args.reference_logs else r["steppedSHA256"]
            row = (r["frame"], r["manualStep"], r["p1Bits"] + "," + r["p2Bits"], digest, r["events"])
            historical_hashes += int(digest == r["steppedSHA256"])
            if args.reference_logs:
                assert base_step[i] == row and base_run[i] == (row[0], "False", *row[2:]), (case, i, row)
            assert manual[i] == row, (case, i, manual[i], row)
            assert continuous[i] == (row[0], "False", *row[2:]), (case, i, continuous[i], row)
            if exported:
                assert exported[i] == row, (case, i, exported[i], row)
            comparisons.append([case, row[0], r["p1Bits"], r["p2Bits"], row[1], row[4], r["steppedSHA256"],
                                digest, continuous[i][3], manual[i][3], exported[i][3] if exported else ""])
        summary[case] = dict(originalPairs=len(reference), manualSteps=sum(r[1] == "True" for r in manual),
                             historicalHashesMatched=historical_hashes, independentBuild=bool(args.reference_logs),
                             exportedPaletteSlots=[2, 8] if exported else None, lastHash=manual[-1][3])
        print(case, summary[case], flush=True)
    (args.out / "summary.json").write_text(json.dumps(summary, indent=2), encoding="utf8")
    with (args.out / "frames.csv").open("w", newline="", encoding="utf8") as f:
        writer = csv.writer(f, lineterminator="\n")
        writer.writerow(["case", "frame", "p1Bits", "p2Bits", "manualStep", "events", "historical", "reference",
                         "continuous", "stepped", "exported"])
        writer.writerows(comparisons)


if __name__ == "__main__":
    main()
