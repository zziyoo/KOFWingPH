"""Compare isolated Release TRX against the D10 tree and the A+C2 cause inventory."""
import argparse
from collections import Counter
import csv
import hashlib
from pathlib import Path
import subprocess
import xml.etree.ElementTree as ET

import regression
from native import ROOT, require

D10 = "5d3a30836529da271ac2731bc7729cf41654d6f0"


def old_snapshots(base, candidate):
    for names, digest in [
        (["e20-0.txt", "e20-1.txt"], "05316d8ff6bc6c4aaf80a4b78443ddd7beb62f35defa82b385b0db111e5673dc"),
        (["c2.txt"], "93511bff5ea520fa94d9bb1075bab97c65b6c196baebaee1b9104ce0891887dd")
    ]:
        def read(root):
            return "".join((root / "build" / f).read_text("ascii") for f in names)
        text = read(base)
        require(text == read(candidate) and hashlib.sha256(text.encode()).hexdigest() == digest, "old snapshot drift")
        print(len(text.splitlines()), "historical rows unchanged")


def matrices(base, folders):
    for name in ("coverage.csv", "sites.csv"):
        original = (base / "docs/r19-global-literal-changestate" / name).read_text(encoding="ascii")
        require(all((folder / name).read_text(encoding="ascii") == original for folder in folders),
                "matrix drift in " + name)
        print(name, hashlib.sha256(original.encode("ascii")).hexdigest())
    with (folders[1] / "coverage.csv").open(encoding="ascii") as f:
        rows = list(csv.DictReader(f))
    require(Counter(r["mode"] for r in rows) == dict(standard=5, ordered=5, neutral=4) and
            all(r["runtime"] == "unverified" for r in rows), "incomplete coverage or changed runtime")
    for stage in ("parsed", "locallyGenerated", "dependencyClosed", "finalLinked"):
        print(stage, *(sum(int(row[stage + k]) for row in rows) for k in ("Root", "Object")))


def compare(base, candidate, supplement=False):
    sha = subprocess.check_output(["git", "-C", base, "rev-parse", "HEAD"], text=True).strip()
    require(sha == D10, "wrong D10 tree")
    a, before = regression.core(base)
    b, after = regression.core(candidate)
    with (base / "docs/r19-e20-c2/core-failures.tsv").open(encoding="utf-8") as f:
        causes = {row["testName"]: row["normalizedMessageAndProjectStackSha256"]
                  for row in csv.DictReader(f, delimiter="\t", quoting=csv.QUOTE_NONE)}
    hashes = {n: hashlib.sha256((m+"\n"+s).encode()).hexdigest() for n, (m, s) in before.items()}
    require(len(causes) == 100 and hashes == causes and before == after, "historical failures changed")
    require(a.total() == 6239 and not a-b and (b-a).total() == 13 and
            all(".R19CommandShotTests." in n and status == "Passed" for n, status in b-a),
            "missing, failed or unexpected test")
    print((b-a).total(), "D11 tests passed")
    if supplement:
        for root in (base, candidate):
            rows = ET.parse(root / "build/reg/supp.trx").findall(".//{*}UnitTestResult")
            passed = Counter(r.get("testName") for r in rows if r.get("outcome") == "Passed")
            require(len(rows) == passed.total() == 183 and set(causes) <= set(passed), "missing supplement")
        print("both isolated supplements cover every missing-input failure")
    old_snapshots(base, candidate)


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("base", type=Path)
    parser.add_argument("--supplement", action="store_true")
    parser.add_argument("--matrices", type=Path, nargs=2, metavar=("D10", "D11"))
    args = parser.parse_args()
    compare(args.base.resolve(), ROOT.resolve(), args.supplement)
    if args.matrices:
        matrices(args.base, args.matrices)
