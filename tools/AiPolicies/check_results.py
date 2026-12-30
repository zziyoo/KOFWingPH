"""Check a fresh local run against the frozen aggregate results. No training or uploads."""
import argparse
from hashlib import sha256
import json
from pathlib import Path


def check(model, train, evaluate, duration):
    root = Path(__file__).resolve().parents[2]
    expected = json.loads((root / "docs/ai-policy-baselines/summary.json").read_bytes())
    digest = sha256(model.read_bytes()).hexdigest().upper()
    for name, path in (("train", train), ("evaluate", evaluate), ("duration", duration)):
        observed = json.loads(path.read_bytes())
        if observed != expected[name] or observed["modelSha256"] != digest:
            raise SystemExit(f"{name} or model differs from reference")
    print(f"Matched model {digest}, training curve and paired evaluation.")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("model", type=Path)
    parser.add_argument("train", type=Path)
    parser.add_argument("evaluate", type=Path)
    parser.add_argument("duration", type=Path)
    args = parser.parse_args()
    check(args.model, args.train, args.evaluate, args.duration)
