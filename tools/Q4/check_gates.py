"""Fail closed on a lost Q3 result, missing D13 test, changed tape or promoted matrix row."""
import argparse
from collections import Counter
import csv
import hashlib
import json
from pathlib import Path
import subprocess
import xml.etree.ElementTree as ET

ROOT = Path(__file__).resolve().parents[2]
Q3 = ROOT / "docs/integration-q3"


def read(path):
    return json.loads(path.read_bytes())


def sha(path):
    with path.open("rb") as stream:
        return hashlib.file_digest(stream, "sha256").hexdigest()


def require(condition, why):
    if not condition:
        raise ValueError(why)


def lineage():
    base = "64eb2b8402fb9f71bef3e5cb84ae16a3cc1c5872"
    begin = "c2da00f763cdfc2e9eaaa07abccf0972b6a0c456"
    end = "b4f6be1d2704bf4145a8eaf79e3d3afb4777fb20"

    def git(*args):
        return subprocess.check_output(["git", *args], cwd=ROOT, text=True).strip()

    require(git("show", "-s", "--format=%P", end) == begin, "D13 parent")
    require(git("merge-base", base, "HEAD") == base and not git("rev-list", "--merges", base + "..HEAD"),
            "expected linear Q3 ancestry")
    paths = git("diff", "--name-only", begin, end).splitlines()
    require(len(paths) == 29, "unexpected D delta")
    own = set(git("diff", "--name-only", base, "HEAD").splitlines())
    local = set()
    audit = []
    for path in paths:
        target = path.replace("/BattleCheckpoint.cs", "/BattleCheckpoint.RootSchemas.cs")
        source = git("rev-parse", end + ":" + path)
        actual = git("rev-parse", "HEAD:" + target)
        audit.append(dict(path=path, source=source, target=target, candidate=actual))
        local.add(target)
    require(local <= own, "missing part of the D13 net delta")
    extra = own - local
    require(all(x.startswith(("tests/BattleCore.Tests/Q4", "docs/integration-q4/", "tools/Q4/"))
                or x == "tests/BattleCore.Tests/R19NormalPursuitTests.cs" for x in extra), "unrelated edit")
    return dict(base=base, start=begin, source=end, coreTree=git("rev-parse", "HEAD:core/BattleCore"),
                unchanged=sum(r["source"] == r["candidate"] for r in audit), files=audit)


def outcomes(trx):
    root = ET.parse(trx)
    return Counter((r.attrib["testName"], r.attrib["outcome"]) for r in root.findall(".//{*}UnitTestResult"))


def core(q3, d13, candidate):
    old = outcomes(q3)
    require(sha(q3) == read(Q3 / "regression.json")["core"][-1]["trxSha256"], "not frozen Q3 TRX")
    added = Counter({k: n for k, n in outcomes(d13).items() if k[0].startswith(
        ("NewKOF.BattleCore.Tests.R19CommandBranchTests.", "NewKOF.BattleCore.Tests.R19CommandProjectileTailTests."))})
    new = outcomes(candidate)
    require((old.total(), added.total()) == (6849, 62) and not old & added, "historical test sets")
    missing = (old + added) - new
    require(not missing, f"lost tests or outcomes: {missing.most_common(10)}")
    require(all(v == "Passed" for _, v in new), "failed or skipped test")
    extra = new - (old + added)
    require(extra.total() == 10 and all(".Q4" in k[0] for k in extra), "unexpected Q4 delta")
    return dict(q3=old.total(), d13=added.total(), q4=extra.total(), passed=new.total(), missing=0,
                failed=0, skipped=0, q3TRX=sha(q3), d13TRX=sha(d13), candidateTRX=sha(candidate),
                outcomesSHA256=hashlib.sha256(json.dumps(sorted(new.elements())).encode()).hexdigest())


def saves(work):
    legacy = read(ROOT / "docs/integration-q/legacy-steps.json")
    require(len(legacy["cases"]) == 52, "old checkpoint set")
    for sample in legacy["cases"]:
        lane = sample["schema"].split("/")[1]
        for suffix in ("before", "input", "after"):
            name = f"{sample['sample']}-{sample['frame']}.{suffix}.json"
            require(sha(work / "old" / lane / "wires" / name) == sample[suffix + "Sha256"], name)
    require(read(work / "branches/summary.json") == read(Q3 / "branch-steps.json"), "D11/D12/F8/F9 wires")
    d13 = read(work / "d13/summary.json")
    require(d13["transitions"] == d13["differentWirePairs"] == 6936 and d13["nextStepRejections"] == 32,
            "D13 restore boundaries")
    return dict(legacyFiles=156, branchDigestsEqual=True, d13=d13)


def throws(folder):
    frozen = read(Q3 / "f-native.json")["checks"]
    result = {}
    for test in ("repeat", "dash"):
        path = folder / (test + ".json")
        require(sha(path) == frozen["standard-" + test]["rawSha256"], test + " Q3 bytes changed")
        result[test + "SHA256"] = sha(path)
    rows = read(folder / "repeat.json")["rows"]
    settlements = [s for r in rows for s in r["settlements"]]
    for r in rows:
        keys = [(s["round"], s["contact"]) for s in r["settlements"]]
        require(len(set(keys)) == r["hits"] == len(keys), "duplicate debit")
    require(all(s["debit"] == s["restored"] for s in settlements), "rollback payment drift")
    blocked = [r for r in rows if any(e["blocked"] and e["tick"] == 215 for e in r["edges"])]
    require(all(r["refused"] == 216 and r["frames"] == 216 for r in blocked), "early input accepted")
    contacts = [sum(e["tick"] == 216 and e["hit"] for e in r["edges"]) for r in rows]
    dash = read(folder / "dash.json")["matches"]
    result.update(pairs=len(rows), frames=sum(r["frames"] for r in rows), payments=len(settlements),
                  blocked215=len(blocked), contacts216=sum(contacts), casesWith216=sum(n > 0 for n in contacts),
                  dashPairs=len(dash), dashFrames=sum(r["frames"] for r in dash),
                  dashPayments=sum(len(r["debits"]) for r in dash), reacquired375=sum(375 in r["contacts"] for r in dash))
    return result


def matrix(path):
    blob = subprocess.check_output(["git", "hash-object", path], cwd=ROOT, text=True).strip()
    require(blob == "b8905dcc1f7a00683f1143580ffe023a6351fbd1", "matrix differs from frozen CSV")
    rows = list(csv.DictReader(path.read_text(encoding="ascii").splitlines()))
    for r in rows:
        require(r["compileStatus"] == "incomplete" and r["runtime"] == "unverified" and
                all(r[k] == "0" for k in ("dependencyClosedRoot", "dependencyClosedObject", "finalLinkedRoot",
                    "finalLinkedObject", "installedMoves", "closedGraphs", "linkedGraphs")), "promoted row")
    return dict(blob=blob, rows=len(rows), groups={mode: dict(rows=len(group), gaps=sum(int(r["gaps"]) for r in group))
                for mode in ("standard", "ordered", "neutral") if (group := [r for r in rows if r["mode"] == mode])})


def probes(work, folder):
    opt = {}
    for lane in ("d12", "off", "on"):
        rows = outcomes(work / "pair-checked" / lane / "pair.trx")
        expected = "Passed" if lane == "on" else "Failed"
        require(rows.total() == 16 and all(s == expected for _, s in rows), "opt-in probe " + lane)
        opt[lane] = dict(accepted=16 if lane == "on" else 0, refused=0 if lane == "on" else 16)
    logs = {}
    for name, snippets in {
        "opt-checked": ["d12 16 blocked", "off 16 blocked", "on 16 accepted"],
        "snapshots": ["111 A2 frames match", "05316d8ff6bc6c4aaf80a4b78443ddd7beb62f35defa82b385b0db111e5673dc"],
        "old": ["matched 32", "matched 20", "matched 240 paired restores and steps"],
        "f9-native": ["Rechecked F7 136 and F8 22 + 8 paired records", "F9 passed 24 paired records"],
        "r19e": ["Ran 78 tests", "OK"],
        "wall": ["Four wall controls verified"],
        "source": ["Verified 205, cancel, guard, jump, authored stops and removal rules."],
        **{"godot-" + k: ["Build succeeded.", "0 Error(s)"] for k in ("Debug", "Release", "Acceptance")},
    }.items():
        log = folder / (name + ".log")
        text = log.read_text(encoding="utf-8-sig")
        require(all(part in text for part in snippets), "probe log " + name)
        if name == "r19e":
            require("skipped" not in text, "incomplete R19E")
        logs[name] = sha(log)
    require(read(folder / "oracle/random.json") == read(ROOT / "docs/r19-root-command-first-hit/random.json"),
            "random projections")
    require(read(folder / "clocks.json") == read(ROOT / "docs/integration-q4/clocks.json"), "Draw evidence drift")
    return dict(optIn=opt, logSHA256=logs)


def raw(work):
    current = read(work / "raw/result.json")
    prior = read(Q3 / "raw-k.json")
    for run in (current, prior):
        for side in ("baseline", "candidate"):
            del run[side]["assembly"]
    require(current == prior, "raw K difference set changed since Q3")
    return dict(sameAsQ3ExceptAssemblies=True, record=current["candidate"]["recordSha"],
                frames=current["frames"], rawShaDifferences=current["rawShaDifferences"],
                nonVersionBusinessDifferences=current["existingFieldDiffFramesExcludingStateVersion"])


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    for arg in ("q3", "d13", "work", "results", "out"):
        parser.add_argument("--" + arg, required=True, type=Path)
    parser.add_argument("--repeat", type=Path, help="optional second O2 and D13 run on the same Core tree")
    args = parser.parse_args()
    work = args.work.resolve()
    folder = args.results.resolve()
    report = dict(delta=lineage(), probes=probes(work, folder),
                  core=core(args.q3, args.d13, work / "core.trx"), checkpoint=saves(work),
                  f9=throws(folder), matrix=matrix(folder / "matrix.csv"), rawK=raw(work),
                  o2=read(work / "o2/summary.json"), fields=read(folder / "fields.json"))
    require(report["o2"]["total"] == 324755 and len(report["o2"]["files"]) == 7, "incomplete O2")
    replay_tree = subprocess.check_output(["git", "rev-parse", report["o2"]["revision"] + ":core/BattleCore"],
                                          cwd=ROOT, text=True).strip()
    require(replay_tree == report["delta"]["coreTree"], "O2 ran on a different Core")
    require(report["fields"]["unguarded"] == report["fields"]["removed"] == 0, "layout drift")
    if args.repeat:
        before = dict(report["o2"])
        after = read(args.repeat / "o2/summary.json")
        revision = after.pop("revision")
        before.pop("revision")
        require(before == after, "second O2 run differs")
        require(read(args.repeat / "d13/summary.json") == report["checkpoint"]["d13"], "second D13 run differs")
        again = subprocess.check_output(["git", "rev-parse", revision + ":core/BattleCore"], cwd=ROOT, text=True).strip()
        require(again == replay_tree, "recheck uses another Core tree")
        report["repeat"] = dict(revision=revision, o2Equal=True, d13Equal=True)
    args.out.write_text(json.dumps(report, indent=2) + "\n", encoding="utf8")
    print(report["core"], report["f9"], report["matrix"])
