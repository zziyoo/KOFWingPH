"""Verify a fresh one-shot early-key manifest; never retries or substitutes old recordings."""
import argparse
import hashlib
import json
from pathlib import Path
import re

ROOT = Path(__file__).resolve().parents[2]


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--run-id", required=True)
    options = parser.parse_args()
    output = ROOT/"docs/mvp-e/e5/r11"
    cases = json.loads((output/f"{options.run_id}-key-cases.json").read_text(encoding="utf-8"))
    results = []
    for case in cases:
        path = ROOT/f"local-mugen/r11-{options.run_id}-{case['name']}.log"
        text = path.read_text(encoding="utf-8-sig")
        assert "Vulkan " in text
        actor = [dict(re.findall(r"(\w+)=([^ ]*)", line)) for line in text.splitlines()
                 if line.startswith("[MoveAudit]") and f"fighter={case['seat']} " in line]
        identity = "TerryStrongRisingTackle"+("Mode2" if case["mode"] == "mode2" else "")
        assert actor and {r["id"] for r in actor} == {identity}, (case, {r["id"] for r in actor})
        moves = sorted({r["move"] for r in actor if r["move"] != "-"})
        expected = {"236A": "TerryPowerWave1050" if case["mode"] == "mode2" else "TerryPowerWave1000",
                    "623A": "TerryRisingTackle1200", "623C": "TerryRisingTackle1210"}[case["motion"]]
        assert (expected in moves) == (case["early"] == 1), (case, moves)
        results.append({**case, "status": "verified", "actual_fighter_id": identity,
            "expected_move": expected, "actual_moves": moves, "log_sha256": hashlib.sha256(path.read_bytes()).hexdigest(),
            "scope": "exported Vulkan package, saved-key Godot events; not OS hardware timing"})
    (output/f"{options.run_id}-key-results.json").write_text(json.dumps(results, indent=2)+"\n", encoding="utf-8")
    print(f"Verified {len(results)} fresh early-key recordings")


if __name__ == "__main__": main()
