"""Release gate for the hidden S3 candidate. Publish only totals, labels and digests."""
from argparse import ArgumentParser
from collections import Counter
from hashlib import sha256
import json
from pathlib import Path
from xml.etree import ElementTree as ET

from scenarios import ROOT, cases, require, same
from optics import PACK, source
from edges import probes

GROUP = "NewKOF.BattleCore.Tests.SourceDuelProgramTests."
S2 = ROOT / "docs/clone-zero-s2/receipt.json"
DOC = ROOT / "docs/clone-zero-s3/receipt.json"
S3_TESTS = 47


def load(path):
    return json.loads(path.read_bytes())


def digest(rows):
    return sha256("".join(sorted(rows.elements())).encode("utf-8")).hexdigest()


def regression(raw, base, count):
    root = ET.fromstring(raw)
    summary = root.find("{*}ResultSummary")
    counts = summary.find("{*}Counters")
    results = Counter(x.attrib["testName"] + "\t" + x.attrib["outcome"] + "\n"
                      for x in root.findall(".//{*}UnitTestResult"))
    require(summary.get("outcome") == "Completed" and
            int(counts.get("total")) == int(counts.get("passed")) == results.total() and
            all(row.endswith("\tPassed\n") for row in results), "partial or unsuccessful regression")
    new = Counter({key: n for key, n in results.items() if key.startswith(GROUP)})
    old = results - new
    require(new.total() == len(new) == count, "S3 missing or duplicate")
    require(old.total() == base["passed"] and digest(old) == base["outcomesSha256"], "S2 drift")
    return dict(passed=results.total(), failed=0, skipped=0, s2=old.total(), added=new.total(),
                trxSha256=sha256(raw).hexdigest(), s2Sha256=digest(old), outcomesSha256=digest(results))


def image(out):
    blob = (out / "entry.json").read_bytes()
    data = json.loads(blob)
    require(data["hidden"] is True and data["version"] == 3, "invalid image")
    return dict(hidden=True, bytes=len(blob), sha256=sha256(blob).hexdigest(),
                states=len(data["states"]), animations=len(data["air"]), commands=len(data["commands"]),
                controllers=sum(len(v["rows"]) for v in data["states"].values()),
                dispatch=len(data["dispatch"]), effects=len(data["effectTicks"]), runtimeImages=1)


def camera(out):
    digest = sha256()
    tags = [("match", 0), ("match", 1), ("intro", 0)]
    tags.extend((c[0], seat) for c in cases() for seat in (0, 1))
    tags.extend((p.name, seat) for p in probes() for seat in (0, 1))
    count = 0
    for tag, side in tags:
        blob = source(out / "camera", tag, side).read_bytes()
        require(len(blob) % PACK.size == 0 and blob, tag)
        count += len(blob) // PACK.size
        digest.update(blob)
    return dict(frames=count, sha256=digest.hexdigest())


def deciders(out):
    result = load(out / "decider.json")
    same(len(result), 2, "deciding sides")
    expected = [
        ("076f77a2ba9c305be8d1d9a06f53fb44946ebaf59ee2995d693daf63b6fbf390",
         "2d2d42e35ebbef4a11da9c9a1b7211cebaa795dd5d1266a9f356e786d2b0bd25"),
        ("bdf15568ed8f03f0e39416f43902d42fb90c9d60355900c80a920e754637b576",
         "e554571d447583ab1c94a84c3ad492f8c89fc562dda4f071532e996fe46befb0")]
    for side, row in enumerate(result):
        same((row["source"], row["inputs"]), expected[side], "deciding source or inputs")
        same([row["frames"], row["winner"], row["terminalRejected"]], [4690, side+1, True], "terminal")
        same(row["cuts"], [1151, 1622, 2685, 3156, 4219], "deciding cuts")
        same(row["suffix"], sum(4689 - cut for cut in row["cuts"]), "deciding suffix")
        same(row["resets"], [[1622, *([240, 1500] if side else [1500, 240])], [3156, 1740, 1740]],
             "deciding reset")
        same(row["scores"], [[1160, 1-side, side], [2694, 1, 1], [4228, 2-side, 1+side]], "deciding scores")
        bits = source(out / "decider", "decider", side).read_bytes()
        require(len(bits) == row["frames"] * PACK.size, "missing deciding camera")
        same(row["camera"], sha256(bits).hexdigest(), "deciding camera drift")
    return result


def summary(out):
    s2 = load(S2)
    baseline = s2["alternatives"]
    result = load(out / "verification.json")
    same(len(result["matches"]), 2, "match sides")
    for current, old in zip(result["matches"], s2["matches"], strict=True):
        for key in ("winner", "frames", "events", "immediate", "cuts", "terminalRejected"):
            same(current[key], old[key], key)
        for key, other in (("source", "sha256"), ("inputs", "inputSha256"), ("suffix", "suffixSteps")):
            same(current[key], old[other], key)
    same(result["opening"], baseline["opening"], "opening")
    same(result["source"], baseline["ordinarySha256"], "arms source")
    same(result["denied"], baseline["denied"], "rejection gate")
    same(result["badPackets"], 7, "packets")
    same(result["alternatives"], dict(frames=baseline["steps"], suffix=baseline["suffix"],
                                     immediate=baseline["cuts"]), "arms totals")
    same(list(result["byCase"]), list(baseline["byCase"]), "arms selection")
    for name, pair in result["byCase"].items():
        old = baseline["byCase"][name]
        same(len(pair), 2, name)
        for row in pair:
            same([row["frames"], row["suffix"], row["hpAndPower"]],
                 [old["framesPerSide"], old["suffixPerSide"], old["hpAndPower"]], name)
    edges = load(out / "edges.json")
    same(list(edges), [p.name for p in probes()], "probes")
    for probe in probes():
        pair = edges[probe.name]
        same(len(pair), 2, probe.name)
        for row in pair:
            same([row["frames"], row["cuts"], row["suffix"]],
                 [abs(probe.walk) + probe.frames, len(probe.cuts),
                  sum(probe.frames - i - 1 for i in probe.cuts)], probe.name)
    totals = {k: sum(row[k] for pair in edges.values() for row in pair) for k in ("frames", "cuts", "suffix")}
    bits = camera(out)
    same(bits["frames"], sum(x["frames"] for x in result["matches"]) + baseline["steps"] +
         baseline["opening"] + totals["frames"], "supplement coverage")
    return dict(baseline="4c140e8669bbbc1086361f01780474a0c3dad4e2", camera=bits,
                s2Receipt=sha256(S2.read_bytes().replace(b"\r\n", b"\n")).hexdigest(), program=image(out),
                regression=regression((out / "full.trx").read_bytes(), s2["regression"], S3_TESTS),
                frozen=result, edges=edges, edgeTotals=totals, deciders=deciders(out))


if __name__ == "__main__":
    parser = ArgumentParser(description=__doc__)
    parser.add_argument("out", type=Path)
    parser.add_argument("--write", action="store_true")
    args = parser.parse_args()
    data = summary(args.out.resolve())
    if args.write:
        DOC.parent.mkdir(exist_ok=True)
        DOC.write_text(json.dumps(data, indent=2) + "\n", "ascii", newline="\n")
    expected = load(DOC)
    # TRX includes machine, run ID and elapsed times. Test names, outcomes and repetitions remain pinned.
    for item in (expected, data):
        item["regression"].pop("trxSha256")
    same(data, expected, "S3")
    print(data["regression"], data["frozen"]["alternatives"], data["edgeTotals"])
