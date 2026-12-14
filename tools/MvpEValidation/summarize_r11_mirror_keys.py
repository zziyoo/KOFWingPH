"""Verify one-shot P2 recordings; never launches the game or retries input."""
import argparse
import hashlib
import json
import re
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--run-id", default="mirror")
    parser.add_argument("--helper-chip", type=int, default=0,
                        help="explicit expected helper guard chip for the recorded package")
    options = parser.parse_args()
    results = []
    for name, expected in (("a", "TerryPowerGeyserWeak3000"),
                           ("c", "TerryPowerGeyserStrong3010"),
                           ("c-overlap-delay", "TerryPowerGeyserStrong3010"),
                           ("missing-down", None),
                           ("a-guard", "TerryPowerGeyserWeak3000"),
                           ("max-single-a", "TerryMaxPowerGeyser3050Weak"),
                           ("max-single-c", "TerryMaxPowerGeyser3050Strong")):
        path = ROOT / f"local-mugen/r11-{options.run_id}-{name}.log"
        text = path.read_text(encoding="utf-8-sig")
        assert "Vulkan " in text and "stance=Manual" in text, name
        rows = [dict(re.findall(r"(\w+)=([^ ]*)", line)) for line in text.splitlines()
                if line.startswith("[MoveAudit]")]
        moves = sorted({row["move"] for row in rows if row["fighter"] == "1" and row["move"] != "-"})
        targets = [row for row in rows if row["fighter"] == "0"]
        hits = []
        for before, after in zip(targets, targets[1:]):
            if int(after["health"]) < int(before["health"]):
                hits.append({"tick": int(after["logic"]), "before_state": before["state"],
                             "after_state": after["state"], "velocity_x": int(after["vx"])/65536,
                             "velocity_y": int(after["vy"])/65536,
                             "damage": int(before["health"])-int(after["health"])})
        if expected is None:
            assert not any("Geyser" in move for move in moves), name
        else:
            assert expected in moves, (name, moves)
            if name.endswith("guard"):
                assert any(row["state"] == "Blockstun" for row in targets), name
                if options.helper_chip:
                    assert hits and all(hit["after_state"] == "Blockstun" and hit["damage"] == options.helper_chip for hit in hits), hits
                else:
                    assert not hits, name
            else:
                assert hits and all(hit["after_state"] == "AirHitstun" for hit in hits), name
                assert all(hit["velocity_x"] < 0 < hit["velocity_y"] for hit in hits), name
        results.append({"case": name, "status": "verified", "actor_seat": 1, "mode": 2,
                        "scope": "Vulkan exported package; real manual-dummy menu and saved P2 key events; no OS timing claim",
                        "moves": moves, "health_changes": hits,
                        "log_sha256": hashlib.sha256(path.read_bytes()).hexdigest(),
                        "arguments": json.loads(path.with_suffix(".args.json").read_text(encoding="utf-8"))})
    out = ROOT / f"docs/mvp-e/e5/r11/{options.run_id}-key-results.json"
    out.write_text(json.dumps(results, ensure_ascii=False, indent=2)+"\n", encoding="utf-8")
    print(f"Verified {len(results)} fixed mirror recordings")


if __name__ == "__main__":
    main()
