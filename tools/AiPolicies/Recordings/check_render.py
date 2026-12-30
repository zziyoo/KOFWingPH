"""Join only the pinned public outputs of projectile_match_ui.py and projectile_match_motion.py."""
import argparse
import json
from pathlib import Path
import subprocess
from tempfile import TemporaryDirectory

from check_priority import PINS, check, digest, snapshot, verify


HOME = Path("XDG_DATA_HOME/godot/app_userdata/NewKOF")
# Negative control only. Same IDs and priorities as first, different movement and attack definitions.
MOTION = ("5F352C386B42D00CA17C837402A1F666C1A2A8F106AC571F04633B0AFD33A5DB",
          "A1C7CD3889FE6E2C98E4E5057A093E8EF44670DA8B757D1D589CD1EE1D87E82D")


def fixture(folder, enabled, expected, setup):
    # Do not look for a user's library or inspect any other entries.
    for stage, blur in (("record", enabled), ("play", not enabled)):
        settings = dict(language="en")
        if blur:
            settings.update(runBlurPercent=100, hyperJumpBlurPercent=100)
        check(json.loads((folder / stage / HOME / "settings.json").read_bytes()) == settings, "local config")
    path = folder / "play" / HOME / "match_replays/test.nkmr"
    check(not path.is_symlink() and path.stat().st_size < 50000, "unexpected synthetic path")
    data = path.read_bytes()
    check(digest(data) == expected, "unexpected synthetic file")
    # Confirm the negative manifest also supplies the true v1 configuration pin.
    offset = 20
    for _ in range(3):
        offset += 1 + data[offset]
    check(data[offset:offset + 64] == setup.encode("ascii"), "unexpected configuration pin")
    return data


def run(dll, output, work):
    def invoke(command, *args, reject=False):
        before = snapshot(work)
        result = subprocess.run(["dotnet", dll, command, *args], cwd=work, stdin=subprocess.DEVNULL,
                                capture_output=True, timeout=180)
        check(snapshot(work) == before, "reader modified scratch directory")
        check(result.returncode == (2 if reject else 0) and not (reject and result.stdout),
              (command, reject, result.returncode))
        check(all(k not in result.stdout + result.stderr for k in (work.name.encode(), b".nkmr", b"manifest.json")),
              "reader disclosed a path")
        return result.stdout

    def index(rows, *args, reject=False):
        path = work / "manifest.json"
        path.write_text(json.dumps(dict(version=1, files=rows)), encoding="utf8")
        return invoke("dataset-index", path, *args, reject=reject)

    frozen = Path(__file__).resolve().parents[3] / "docs/ai-l8-priority/summary.json"
    historical = json.loads(frozen.read_bytes())["fixtures"]
    off, on, motion = [json.loads((output / d / "summary.json").read_bytes())
                       for d in ("off-to-on", "on-to-off", "motion")]
    check(off == on and off["builds"] == motion["builds"], "different runtime or match results")
    check(motion["offToOn"]["twoSeatBlurDrawsByRound"] == [[0, 0], [34, 9], [35, 9]]
          and motion["onToOff"]["twoSeatBlurDrawsByRound"] == [[35, 35], [0, 0], [0, 0]]
          and motion["partialRestarts"] == [18, 105, 145, 44], "missing active motion control")
    originals, reports, rows = {}, {}, []
    for direction, enabled, movement in (("off-to-on", False, "offToOn"), ("on-to-off", True, "onToOff")):
        for name, (sha, setup) in {**PINS, "motion": MOTION}.items():
            negative = name == "motion"
            folder = output / "motion" / movement if negative else output / direction / name
            summary = motion[movement] if negative else off[name]
            check(summary["sha256"].upper() == sha and summary["recorded"] == (330 if negative else 1076)
                  and summary["replayed"] == 2 * summary["recorded"], "missing full playback")
            raw = fixture(folder, enabled, sha, setup)
            check(originals.setdefault(name, raw) == raw, "archive changed across settings")
            copy = work / f"{direction}-{name}.nkmr"
            copy.write_bytes(raw)
            entry = dict(file=copy.name, sha256=sha, setupSha256=setup, split="test")
            result = invoke("read-recording", copy, reject=negative)
            if negative:
                # Both pins are correct. A valid first match must not produce a partial index.
                index([rows[0], entry], reject=True)
                continue
            check(reports.setdefault(name, result) == result, "evaluation changed across settings")
            doc = json.loads(result)
            check(verify(name, doc) == historical[name], "priority evidence changed")
            weights = doc["rewards"]["weights"]
            check(weights and not any(weights.values()), "nonzero weights")
            if name == "equal":
                entry["groupWith"] = PINS["first"][0]  # Same input script, even though F28/F58 differ.
            rows.append(entry)

    n = len(PINS)
    baseline = index(rows[:n])
    doc = json.loads(baseline)
    sha = doc["indexSha256"]
    check(sha == digest(json.dumps(dict(doc, indexSha256=""), separators=(",", ":")).encode("ascii")), "index")
    check(index(rows[n:], sha) == index(rows[::-1], sha) == baseline, "duplicate or order changed index")
    check(doc["confirmationHistory"] == doc["playerActionLabels"] == "unavailable"
          and doc["actorIdentity"] == "unknown", "unsupported metadata")
    check([(p["split"], p["groups"], p["samples"]) for p in doc["partitions"]]
          == [("train", 0, 0), ("validation", 0, 0), ("test", 1, 6456)], "source grouping")
    matches = doc["partitions"][2]["matches"]
    group = digest(("NKMR/group/v1\n" + "\n".join(sorted(sha for sha, _ in PINS.values()))).encode("ascii"))
    for i, (match, name) in enumerate(zip(matches, sorted(PINS, key=PINS.get), strict=True)):
        check(match["groupSha256"] == group and match["firstSample"] == 2152 * i
              and all(match[k + "Sha256"] == historical[name][k]
                      for k in ("file", "setup", "priority", "evidence", "evaluation")), "indexed provenance")
    index([rows[0], dict(rows[n], split="validation")], reject=True)
    index([rows[0], dict(rows[n + 1], split="validation")], reject=True)
    return dict(acceptedCopies=len(rows), uniqueMatches=len(matches), testSamples=6456, groups=1,
                groupSha256=group, indexSha256=sha, rejectedMotionReads=2, rejectedMixedIndices=2,
                rejectedCrossPartitions=2)


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("dll", type=Path)
    parser.add_argument("output", type=Path, help="Fresh synthetic test root with off-to-on, on-to-off and motion.")
    args = parser.parse_args()
    with TemporaryDirectory(prefix="render-test-") as temp:
        print(json.dumps(run(args.dll.resolve(strict=True), args.output.resolve(strict=True), Path(temp)), indent=2))
