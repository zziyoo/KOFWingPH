"""Recompute aggregate reward evidence for the frozen public synthetic cases only."""
import argparse
import json
import subprocess
import sys
from hashlib import sha256
from pathlib import Path
from tempfile import TemporaryDirectory

HERE = Path(__file__).resolve().parent
DOCS = HERE.parents[2] / "docs"
sys.path.insert(0, str(HERE.parent / "Credit"))
from test_cli import check, invalid_files, snapshot


def run(policy, reader, frozen, work):
    def invoke(dll, *args, code=0):
        before = snapshot(work) if dll == policy else None
        result = subprocess.run(["dotnet", dll, *args], cwd=work, stdin=subprocess.DEVNULL,
                                capture_output=True, timeout=240)
        check(result.returncode == code and (not code or not result.stdout),
              (args[0], result.returncode, result.stderr[:120]))
        if before is not None:
            check(snapshot(work) == before, "evaluation modified a file")
        return result.stdout

    def verify(report):
        check(report["version"] == 1 and report["playerActionLabels"] == "unavailable"
              and report["invalidActionIntent"] == "unknown", "contract")
        for seat in ("p1", "p2"):
            lines = report[seat]["lines"]
            check(lines.keys() == report["weights"].keys(), "components")
            check(all(v["units"] * report["weights"][key] == v["points"] for key, v in lines.items()),
                  "line multiplication")
            check(report[seat]["score"] == sum(q["points"] for q in lines.values()), "score")
            check(lines["UnfrozenFrames"]["units"] + lines["FrozenFrames"]["units"] == report["frames"],
                  "clock partition")
            other = "p2" if seat == "p1" else "p1"
            check(lines["OrdinaryDamage"]["units"] + lines["ReturnDamage"]["units"]
                  + report[seat]["unassignedOutgoingDamage"] == report[other]["lines"]["Taken"]["units"],
                  "damage conservation")

    weights = HERE / "legacy-example.json"
    baseline = json.loads(invoke(policy, "reward-study"))
    result = invoke(policy, "reward-study", weights)
    check(result == invoke(policy, "reward-study", weights), "non-repeatable study")
    study = json.loads(result)
    check(len(study["reports"]) == 17 and len(study["delays"]) == 5, "study coverage")
    for zero, paid in zip(baseline["reports"], study["reports"], strict=True):
        verify(zero)
        verify(paid)
        check(zero["evidenceSha256"] == paid["evidenceSha256"] and zero["weightsSha256"] != paid["weightsSha256"]
              and zero["p1"]["score"] == zero["p2"]["score"] == 0, "parameter isolation")
    history = {}
    credit = json.loads((DOCS / "ai-credit-audit/summary.json").read_bytes())["history"]
    for case in json.loads((DOCS / "ai-offline-exchange/summary.json").read_bytes())["matches"]:
        pair = case["p1"] + "-" + case["p2"]
        path = work / "match.aix.jsonl"
        if frozen:
            raw = (frozen / (pair + ".aix.jsonl")).read_bytes()
            check(sha256(raw).hexdigest() == case["sha256"], "unexpected frozen file")
            path.write_bytes(raw)
        else:
            path = work / (pair + ".aix.jsonl")
            invoke(reader, "generate", path, "--p1", case["p1"], "--p2", case["p2"],
                   "--seconds", str(case["seconds"]), "--seed", str(case["seed"]))
        check(sha256(path.read_bytes()).hexdigest() == case["sha256"], "unrecognized v1 input")
        report = json.loads(invoke(policy, "reward-ledger", path, weights))
        verify(report)
        source = report["source"]
        match = case["result"]
        check(source["policySeed"] == case["seed"] and source["sha256"].lower() == case["sha256"]
              and source["exchangeVersion"] == 1 and report["matchEnded"]
              and report["frames"] == match["frames"] and report["roundsEnded"] == match["rounds"], pair)
        # Independent old v3 formula, applicable only when every debit has an established source.
        s1, s2 = credit[pair]["seats"]
        expected = (s1["dealt"] - s2["dealt"] + 100 * (match["p1Wins"] - match["p2Wins"])
                    + {1: 200, 2: -200, 3: 0}[match["outcome"]])
        check(not report["diagnostics"] and report["p1"]["score"] == expected == -report["p2"]["score"], pair)
        for seat, prior in (("p1", s1), ("p2", s2)):
            check(report[seat]["unassignedOutgoingDamage"] == 0
                  and report[seat]["lines"]["OrdinaryDamage"]["units"] == prior["dealt"], pair)
        history[pair] = dict(seed=case["seed"], frames=report["frames"], sha256=source["sha256"],
                             evidence=report["evidenceSha256"], evaluation=report["evaluationSha256"],
                             scores=[expected, -expected])

    bad = work / "invalid.json"
    for _, corrupt in invalid_files(path.read_bytes()):
        bad.write_bytes(corrupt)
        invoke(policy, "reward-ledger", bad, code=2)
    configs = ['{"version":1,"weights":{"OrdinaryDamage":1,"OrdinaryDamage":2}}',
               '{"version":1,"weights":{"Guards":1001}}', '{"version":2,"weights":{}}',
               '{"version":1,"weights":{"PlayerMistake":1}}', '{"version":1,"weights":{"Taken":1.25}}']
    for item in configs:
        bad.write_text(item)
        invoke(policy, "reward-study", bad, code=2)
    invoke(policy, "reward-ledger", "https://example.invalid/duel", code=2)
    invoke(policy, "reward-study", work / "missing", code=3)
    return dict(version=1, weightsSha256=study["reports"][0]["weightsSha256"],
                syntheticSha256=sha256(result.replace(b"\r\n", b"\n")).hexdigest(),
                scenarios=len(study["reports"]), frames=sum(r["frames"] for r in study["reports"]),
                delays=study["delays"], history=history, rejected=dict(resealed=5, configs=len(configs), paths=2))


if __name__ == "__main__":
    p = argparse.ArgumentParser(description=__doc__)
    p.add_argument("policy", type=Path)
    p.add_argument("reader", type=Path)
    p.add_argument("--frozen", type=Path, help="Directory of the four pinned synthetic v1 files")
    opt = p.parse_args()
    with TemporaryDirectory(prefix="reward-check-") as tmp:
        summary = run(opt.policy.resolve(strict=True), opt.reader.resolve(strict=True), opt.frozen, Path(tmp))
    print(json.dumps(summary, indent=2))
