"""Summarize one S2 run, preserving repeated test names when comparing with S1."""
from argparse import ArgumentParser
from collections import Counter
from hashlib import sha256
import json
from pathlib import Path
from xml.etree import ElementTree as ET

from duel import HERE, require, same

DOC = HERE.parents[1] / "docs/clone-zero-s2"


def read(path):
    return json.loads(path.read_bytes())


def digest(rows):
    return sha256("".join(sorted(rows.elements())).encode()).hexdigest()


def regression(trx):
    raw = trx.read_bytes()
    root = ET.fromstring(raw)
    summary = root.find("{*}ResultSummary")
    counts = summary.find("{*}Counters")
    passed = Counter(x.attrib["testName"] + "\t" + x.attrib["outcome"] + "\n"
                     for x in root.findall(".//{*}UnitTestResult"))
    require(summary.get("outcome") == "Completed" and
            int(counts.get("total")) == int(counts.get("passed")) == passed.total() and
            all(row.endswith("\tPassed\n") for row in passed), "partial run")
    base = read(DOC.parent/"clone-zero-s1/regression.json")
    new = Counter()
    for group, expected in (("SourceMotionProgramBattleTests",22), ("SourceMotionContactTests",30)):
        subset = Counter({k:v for k,v in passed.items()
                          if k.startswith("NewKOF.BattleCore.Tests."+group+".")})
        require(len(subset)==subset.total()==expected, group)
        new.update(subset)
    old = passed-new
    require(old.total()==base["passed"]==6891 and digest(old)==base["outcomesSha256"], "S1 drift")
    return dict(passed=passed.total(), failed=0, skipped=0, s1=old.total(), added=new.total(),
                trxSha256=sha256(raw).hexdigest(), s1Sha256=digest(old), outcomesSha256=digest(passed))


def report(out):
    info = read(out/"private.json")
    info.pop("assets")
    runs = [read(out/f"match{i}.json") for i in range(2)]
    cases = read(out/"cases.json")
    same(runs[0]["events"],runs[1]["events"],"mirrored timing")
    require([r["winner"] for r in runs]==[1,2], "winners")
    for row in runs:
        require(len(row["saves"])==len(row["cuts"])==6 and
                row["suffixSteps"]==sum(row["frames"]-1-start for start in row["cuts"]), "restore count")
    twins = [seat for case in cases["rows"] for seat in case["seats"]]
    require(len(twins)==80 and len(cases["denied"])==6, "incomplete cases")
    summaries = {}
    for case in cases["rows"]:
        a,b = case["seats"]
        for field in ("frames","suffix","outcome"):
            same(a[field],b[field],case["case"]+"."+field)
        summaries[case["case"]] = dict(framesPerSide=a["frames"], suffixPerSide=a["suffix"],
                                      hpAndPower=a["outcome"], framesHash=[a["framesHash"],b["framesHash"]])
    require(len(summaries)==40, "duplicate case")
    return dict(build=info, matches=runs, regression=regression(out/"full.trx"),
                alternatives=dict(arms=len(twins), opening=cases["opening"],
                    steps=sum(s["frames"] for s in twins), suffix=sum(s["suffix"] for s in twins),
                    cuts=sum(s["cuts"] for s in twins), denied=cases["denied"], byCase=summaries,
                    ordinarySha256=cases["ordinarySha256"], casesSha256=sha256((out/"cases.json").read_bytes()).hexdigest()))


if __name__ == "__main__":
    p = ArgumentParser(description=__doc__)
    p.add_argument("out",type=Path)
    p.add_argument("--write",action="store_true")
    args = p.parse_args()
    rec = report(args.out)
    path = DOC/"receipt.json"
    if args.write:
        path.write_text(json.dumps(rec,indent=2)+"\n","ascii",newline="\n")
    expected = read(path)
    # Compiled artifacts and TRX carry local build and run identities.
    for data in (expected,rec):
        data["regression"].pop("trxSha256")
        for role in ("candidate","native"):
            data["build"][role].pop("binary")
    same(rec,expected,"frozen")
    print(rec["regression"],{k:v for k,v in rec["alternatives"].items() if k!="byCase"})
