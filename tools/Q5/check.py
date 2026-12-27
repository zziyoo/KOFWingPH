"""Compare a complete Q5 run with pinned Q4, P and O2 evidence."""
import argparse
from collections import Counter
import csv
import hashlib
import json
from pathlib import Path
import subprocess
import sys

from PIL import Image, ImageChops

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "tools/Q4"))
import check_gates as q4
from check_gates import require, sha, read

Q4 = "50fc37a8a436bcac7acae5cebb9b0362f893be16"
BASE = "eefc11b4f28fbb568abe7f22532ec3ec2baa989e"
P = "7130432f14056a89f36938756e5f455ef42a3035"
EVIDENCE = ROOT / "docs/guard-counter-airtech"
FROZEN = read(ROOT / "docs/integration-q4/results.json")


def git(*args):
    return subprocess.check_output(["git", *args], cwd=ROOT, text=True).strip()


def scope():
    require(git("merge-base", Q4, "HEAD") == Q4 and not git("rev-list", "--merges", Q4+"..HEAD"),
            "not a linear candidate on Q4")
    require(git("merge-base", P, Q4) == BASE, "P parent line")
    paths = set(git("diff", "--name-only", BASE, P).splitlines())
    own = set(git("diff", "--name-only", Q4, "HEAD").splitlines())
    require(len(paths) == 42 and paths - own == {"tools/RosterReplay/Program.cs", "docs/guard-counter-airtech/README.md"},
            "review the P selection")
    extra = {"core/BattleCore/Combat/" + name + ".cs" for name in
             ("RootReversalPlan", "SourceObjectCombat", "SourceObjectPlan")}
    extra.update(("core/BattleCore/Simulation/BattleSimulation.SourceObjects.cs",
                  "tests/BattleCore.Tests/Q5MechanicsTests.cs", "tools/O2Replay/ReplayV29.cs"))
    require(all(p in extra or p.startswith(("tools/Q5/", "docs/integration-q5/")) for p in own - paths),
            "unrelated source or roster change")
    require(not git("status", "--porcelain", "--untracked-files=all", "--", "core", "scripts", "data",
                    "tests", "tools", "NewKOF.csproj", "docs/integration-q4", "docs/integration-q3",
                    "docs/integration-q", "docs/feature-o-stage-lighting/results", "docs/guard-counter-airtech", "docs/r19-root-command-first-hit"),
            "dirty implementation or evidence")
    exact = []
    for path in sorted(paths & own):
        if git("rev-parse", P + ":" + path) == git("rev-parse", "HEAD:" + path):
            exact.append(path)
    require(all("docs/guard-counter-airtech/" + p in exact for p in ("frames.json", "replay.json")),
            "altered P evidence")
    return dict(q4=Q4, base=BASE, p=P, core=git("rev-parse", "HEAD:core/BattleCore"),
                exact=len(exact), adapted=sorted((paths & own) - set(exact)), support=sorted(extra))


def inventory(old_path, p_path, new_path):
    require(sha(old_path) == FROZEN["core"]["candidateTRX"], "expected frozen Q4 test run")
    old = q4.outcomes(old_path)
    files = [new_path] if new_path.exists() else sorted((new_path.parent / "parts").glob("*.trx"))
    new = Counter()
    runs = {}
    for trx in files:
        rows = q4.outcomes(trx)
        require(rows and not (new & rows), f"empty or overlapping test run {trx}")
        new.update(rows)
        runs[trx.name] = dict(count=rows.total(), sha256=sha(trx))
    require(old.total() == 6921 and not old-new, f"missing results: {(old-new).most_common(12)}")
    require(all(status == "Passed" for _, status in new), "failed or skipped test")
    added = new-old
    groups = Counter(name.split(".")[3] for name, status in added.elements())
    require(sha(p_path) == "f0b1e343814e0fa5a564f61d4d6e6f8162b3865639d61de4b2fda610c3f31ae5",
            "expected the complete P test run")
    source = q4.outcomes(p_path)
    # Keep Q4's original test name. Its body explicitly runs each P option.
    manual = "NewKOF.BattleCore.Tests.R17RecoveryTests.AirTechUsesExplicitPermissionAndReturnsToNormalAirborneState"
    for mode in (True, False):
        require(source.pop((f"{manual}(playerRules: {mode})", "Passed")) == 1, "R17 inventory")
    require((manual, "Passed") in old and source.total() == 4624, "manual recovery contract")
    p_extra = source - old
    require(p_extra.total() == 41 and not source-new, "missing P checks")
    local = added - p_extra
    require(local.total() == 4 and all(".Q5" in name for name, _ in local),
            "unexpected changes to Core inventory")
    digest = lambda cases: hashlib.sha256(json.dumps(sorted(cases.elements())).encode()).hexdigest()
    require(digest(old) == FROZEN["core"]["outcomesSHA256"], "Q4 test identity")
    return dict(q4=old.total(), p=p_extra.total(), q5=local.total(), manualOptions=2, missing=0, failed=0, skipped=0, added=groups, passed=new.total(),
                priorSHA256=digest(old), resultsSHA256=digest(new), runs=runs)


def render(directory):
    images = {f.name: sha(f) for f in sorted(directory.glob("*.png"))}
    result = dict(sha256=images)
    for seat in ("p1", "p2"):
        def frame(name):
            with Image.open(directory / f"{seat}-{name}.png") as img:
                require(img.size == (1280, 720), "viewport")
                return img.convert("RGB")
        change = ImageChops.difference(frame("guard"), frame("hidden"))
        x1, y1, x2, y2 = change.getbbox()
        count = sum(n for n, rgb in change.getcolors(1280*720) if rgb != (0, 0, 0))
        result[seat] = dict(overlay=[x1,y1,x2-1,y2-1], deltaPixels=count,
                            pauseArenaIdentical=images[seat+"-pause.png"] == images[seat+"-counter.png"])
    require(result == read(EVIDENCE / "frames.json"), "P image or coverage mismatch")
    return len(images)


def verify(work, old_path, p_path):
    logs = work / "logs"
    def log(key, *messages):
        data = (logs / (key+".log")).read_text(encoding="utf-8-sig")
        require(all(message in data for message in messages), "missing evidence " + key)
        return data

    for key in ("fixed", "render-repeat"):
        data = log(key, "[Mechanics] PASS", "Compatibility")
        require("ERROR:" not in data and "Exception:" not in data, "Godot diagnostics")
    for key in ("ExportRelease", "probe"):
        log("godot-"+key, "Build succeeded.", "0 Error(s)")
    menu = read(work / "menu2/training.json")
    require(len(menu["settings"]) == 22 and menu["scrollOffsets"] == list(range(9)) and
            menu["recordedFrames"] == 85 and len(menu["checkpoints"]) == 36, "menu coverage")
    rendered = dict(frames=[render(work / p) for p in ("fixed", "repeat")],
                    settings=len(menu["settings"]), checks=len(menu["checkpoints"]),
                    recordedFrames=menu["recordedFrames"], shutdown=menu["shutdownDiagnostics"])
    log("rollback", "PASS 16 cases, 768 confirmed frames, 232 replayed frames",
        "Both checkpoint writers restored and stepped.")
    roster = read(logs / "trajectory.json")
    p = read(EVIDENCE / "replay.json")
    require(all(roster[k] == p[k] for k in ("summary", "firstDifferences")) and
            len(roster["rounds"]) == 162 and roster["zeroRise"]["counters"] == 345 and
            roster["explicitRise"]["counters"] == 344, "P trajectory or phase inventory")
    # Q5 records the new live phase separately from O2's old witness schema.
    zero_events = read(ROOT / "docs/feature-o-stage-lighting/results/replay.json")["defaultMultiplierComparison"]["roster"]
    require(roster["zeroRise"]["eventsByType"] == zero_events["eventsByType"] and
            roster["zeroRise"]["counterEvents"] == {
                "Hit.Active.P1": 41, "Hit.Active.P2": 30, "Hit.Startup.P1": 86, "Hit.Startup.P2": 73,
                "ProjectileHit.Active.P1": 8, "ProjectileHit.Active.P2": 2,
                "ProjectileHit.Startup.P1": 58, "ProjectileHit.Startup.P2": 47,
            } and roster["explicitRise"]["counterEvents"] == p["summary"]["defaultCounterEvents"],
            "per-seat counter event drift")
    o2 = read(work / "o2/summary.json")
    require({k:v for k,v in o2.items() if k != "revision"} ==
            {k:v for k,v in FROZEN["o2"].items() if k != "revision"}, "O2 historical files")
    lineage = scope()
    require(git("rev-parse", o2["revision"]+":core/BattleCore") == lineage["core"], "different replay code")
    saves = q4.saves(work / "checked")
    throws = q4.throws(logs)
    matrix = q4.matrix(logs / "matrix.csv")
    for key, actual in (("checkpoint", saves), ("f9", throws), ("matrix", matrix)):
        require(actual == FROZEN[key], "Q4 changed: " + key)
    with (logs / "matrix.csv").open(encoding="ascii") as source:
        matrix["cases"] = [[row["mode"], row["caseId"], int(row["gaps"])] for row in csv.DictReader(source)]
    require(len(matrix["cases"]) == 14, "missing matrix row")
    probes = q4.probes(work, logs)
    require(probes["optIn"] == FROZEN["probes"]["optIn"], "D13 opt-in drift")
    return dict(scope=lineage, core=inventory(old_path, p_path, work / "core.trx"), o2=o2,
                trajectory={k:roster[k] for k in ("zeroRise", "explicitRise")},
                rendering=rendered, rollback=dict(cases=16, confirmed=768, replayed=232),
                d13=probes["optIn"], checkpoint=saves, f9=throws, matrix=matrix)


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    for arg in ("q4-trx", "work", "out"):
        parser.add_argument("--" + arg, type=Path, required=True)
    parser.add_argument("--p-trx", type=Path, default=Path("D:/KOF-P/evidence/complete.trx"))
    args = parser.parse_args()
    result = verify(args.work.resolve(), args.q4_trx, args.p_trx)
    args.out.write_text(json.dumps(result, indent=2) + "\n", encoding="utf8")
    print(result["core"], result["rendering"], result["rollback"])
