"""Compare private 5+5+4 compiler receipts without exporting assets or private paths."""
import argparse
import hashlib
import importlib.util
import json
from pathlib import Path
import subprocess
import sys

BASELINE = "e9a42a676b6d880361762d7815758580ab3eb172"
PREP = "2c7fe75091d15c65c2b991f2fad07c35586ed7b7:tools/R19E/five_case/prepare.py"
MODES = {"standard": 5, "ordered": 5, "neutral": 4}
LAYERS = ("explicitlyUnsupported", "globalControllers", "objectDependencies")


def check(condition, message):
    if not condition:
        raise ValueError(message)


def digest(value):
    return hashlib.sha256(json.dumps(value, sort_keys=True, separators=(",", ":")).encode()).hexdigest()


def run(tree, archive_dir, output):
    """Invoke the pinned preparation logic on the current checkout's inputs."""
    output.mkdir(parents=True, exist_ok=False)
    helper = output / "prepare.py"
    helper.write_bytes(subprocess.check_output(["git", "show", PREP], cwd=tree))
    check(subprocess.check_output(["git", "hash-object", str(helper)], cwd=tree).strip()
          == b"eb373afb2f783e38785edd2790e6888729859fc4", "wrong helper")
    sys.path[:0] = [str(tree / "tools/R19E"), str(tree / "tools/MugenImporter")]
    spec = importlib.util.spec_from_file_location("prepare", helper)
    prep = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(prep)
    prep.ROOT = tree
    check(prep.batch.ROOT == tree, "wrong compiler")

    class Archives:
        def iterdir(self):
            for path in archive_dir.glob("*.zip"):
                if path.stat().st_size in (4977789, 2541062, 7401936, 10934305, 2451195):
                    yield path

    private = tree / "build" / ("private-f3-" + output.name)
    prep.prepare(Archives(), private, False)
    for mode, count in MODES.items():
        manifest = private / (mode + ".json")
        result = prep.batch.audit(manifest)
        check(result["totals"] == dict(compiledCases=count, unmeasuredCases=0, fullyLinkedCases=0,
                                       runtimeVerifiedCases=0, releaseAcceptedCases=0), mode)
        check(result["compilerSha256"] == prep.batch.compiler_fingerprint(), mode)
        check(len(result["cases"]) == count, mode)
        (output / (mode + ".json")).write_text(json.dumps(result, indent=2), encoding="utf-8")
        print(mode, count, "compiled")


def compare(original, changed, report):
    rows = []
    modes = {}
    public = Path(__file__).resolve().parents[3] / "docs/r19-e20-five-case"
    for mode in MODES:
        a, b = [json.loads((folder / (mode + ".json")).read_bytes()) for folder in (original, changed)]
        check(a == b, mode + " differs from baseline")
        snapshot = json.loads((public / (mode + "-receipt.json")).read_bytes())

        def facts(receipt):
            return {k: v for k, v in receipt.items() if k not in ("manifestSha256", "compilerSha256")}

        check(facts(a) == facts(snapshot), mode + " differs from published E20 observations")
        modes[mode] = {"sameFullReceipt": True, "sameE20FactsSha256": digest(facts(a))}
        for case in a["cases"]:
            check(case["status"] == "compiled" and case["compileStatus"] == "incomplete"
                  and not case["missingInputs"] and case["failureStage"] is None
                  and case["expectedArchiveSha256"] == case["archiveSha256"]
                  and not case["wholeSourceLinked"] and not case["releaseAccepted"], case["caseId"])
            gaps = {k: case["gapsByLayer"].get(k, 0) for k in LAYERS}
            check(sum(gaps.values()) == case["gapCount"], mode)
            rows.append(dict(mode=mode, caseId=case["caseId"], unchangedGaps=case["gapCount"], **gaps))
    check(len(rows) == 14, "missing cases")
    report.parent.mkdir(exist_ok=True, parents=True)
    body = dict(base=BASELINE, compileOnly=True, incomplete=14, fullyLinked=0, runtimeVerified=0,
                releaseAccepted=0, modes=modes, rows=rows)
    report.write_bytes((json.dumps(body, indent=2) + "\n").encode())
    print("14/14 same compiler observations")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    sub = parser.add_subparsers(dest="command", required=True)
    audit = sub.add_parser("audit")
    audit.add_argument("archive_dir", type=Path)
    audit.add_argument("output", type=Path)
    comp = sub.add_parser("compare")
    for key in ("original", "changed", "report"):
        comp.add_argument(key, type=Path)
    args = parser.parse_args()
    if args.command == "audit":
        run(Path.cwd(), args.archive_dir.resolve(), args.output.resolve())
    else:
        compare(args.original, args.changed, args.report)
