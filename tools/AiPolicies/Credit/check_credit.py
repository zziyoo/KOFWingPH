"""Rebuild the four frozen synthetic v1 files and compare both audit reports."""
import argparse
from hashlib import sha256
import json
from pathlib import Path
import subprocess
from tempfile import TemporaryDirectory

DOCS = Path(__file__).resolve().parents[3] / "docs"


def invoke(*args):
    result = subprocess.run(["dotnet", *args], stdin=subprocess.DEVNULL, stdout=subprocess.PIPE,
                            check=True, timeout=180)
    return json.loads(result.stdout)


def check(policy, reader):
    cases = json.loads((DOCS / "ai-offline-exchange/summary.json").read_bytes())["matches"]
    expected = json.loads((DOCS / "ai-credit-audit/summary.json").read_bytes())
    history = {}
    for case in cases:
        with TemporaryDirectory(prefix="synthetic-credit-") as tmp:
            p1, p2 = case["p1"], case["p2"]
            path = Path(tmp) / "duel.aix.jsonl"
            result = invoke(reader, "generate", path, "--p1", p1, "--p2", p2,
                            "--seed", str(case["seed"]), "--seconds", str(case["seconds"]))
            if result != case["result"] or sha256(path.read_bytes()).hexdigest() != case["sha256"]:
                raise AssertionError("Frozen v1 bytes changed")
            audit = invoke(policy, "audit-credit", path)
            if audit["frames"] != result["frames"] or audit["flags"] or any(
                    s["dealt"] != s["commandDamage"] or s["blockDamage"] for s in audit["seats"]):
                raise AssertionError("Unexpected historical attribution")
            history[f"{p1}-{p2}"] = audit
    if len(history) != 4 or history != expected["history"]:
        raise AssertionError("Historical replay audit changed")
    data = invoke(policy, "credit-control")
    trials = data["reports"]
    if len(trials) != 4 or data != expected["control"]:
        raise AssertionError("Control audit changed")
    if not any(t["exactTransfer"] > 0 for t in trials):
        raise AssertionError("Missing positive control")
    for trial in trials:
        s = trial["audit"]["seats"][trial["seat"] - 1]
        if (trial["adjustedReward"] != trial["originalReward"] or s["blockDamage"] != s["dealt"]
                or trial["audit"]["flags"]):
            raise AssertionError("Unproven or nonconserving credit")
    print("Matched four v1 reports and all four fixed policy controls.")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("policy", type=Path)
    parser.add_argument("reader", type=Path)
    args = parser.parse_args()
    check(args.policy.resolve(strict=True), args.reader.resolve(strict=True))
