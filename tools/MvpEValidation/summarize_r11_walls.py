"""Verify the recorded wall action, authoritative bounds and current visual envelopes."""
import argparse
import hashlib
import json
import re
from pathlib import Path

from run_r11_wall_keys import CASES

ROOT = Path(__file__).resolve().parents[2]


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--run-id", required=True)
    options = parser.parse_args()
    results = []
    expected_moves = {"ab-left": "TerryDodgeBack710", "normal-right": "TerryStandHeavyPunch215",
                      "throw-right": "TerryHeavyPunchThrow800", "wave-right": "TerryPowerWave1050",
                      "geyser-right": "TerryPowerGeyserWeak3000"}
    expected_states = {"run-right": {"Running", "RunStop"}, "backdash-left": {"BackDash", "BackDashLanding"},
                       "jump-left": {"PreJump", "Airborne"}, "normal-right": {"Hitstun"},
                       "throw-right": {"Thrown", "AirHitstun", "Knockdown", "Wakeup"},
                       "wave-right": {"Hitstun"}, "geyser-right": {"AirHitstun", "Knockdown", "Wakeup"}}
    for name in CASES:
        path = ROOT / f"local-mugen/r11-{options.run_id}-{name}.log"
        text = path.read_text(encoding="utf-8-sig")
        assert "Vulkan " in text and "stance=Manual" in text
        rows = [dict(re.findall(r"(\w+)=([^ ]*)", line)) for line in text.splitlines() if line.startswith("[MoveAudit]")]
        assert rows
        states = {row["state"] for row in rows}
        moves = {row["move"] for row in rows if row["move"] != "-"}
        if name in expected_moves:
            assert expected_moves[name] in moves, (name, moves)
        assert expected_states.get(name, set()) <= states, (name, states)
        assert all(-190 <= int(row["x"])/65536 <= 190 for row in rows), name
        final = [next(row for row in reversed(rows) if int(row["fighter"]) == seat) for seat in (0, 1)]
        positions = [int(row["x"])/65536 for row in final]
        if name == "both-left": assert positions == [-190, -160]
        if name in ("both-right", "push-right", "run-right"): assert positions == [160, 190]
        if name == "quick248-left":
            assert any("jump=HyperHop" in line for line in text.splitlines() if line.startswith("[MovementAudit]"))
        if name == "normal-right": assert positions[0] < 160 and positions[1] == 190
        cameras = [line for line in text.splitlines() if line.startswith("[CameraAudit]")]
        for line in cameras:
            left, right = map(float, re.search(r" visualPixels=([^, ]+),([^ ]+)", line).groups())
            assert -.01 <= left < right <= 1280.01, (name, line)
        assert cameras
        changes = []
        for seat in (0, 1):
            fighter = [row for row in rows if int(row["fighter"]) == seat]
            for before, after in zip(fighter, fighter[1:]):
                if int(after["health"]) < int(before["health"]):
                    changes.append({"fighter": seat, "tick": int(after["logic"]),
                                    "state": after["state"], "damage": int(before["health"])-int(after["health"]),
                                    "vx": int(after["vx"])/65536, "vy": int(after["vy"])/65536})
        if name in ("normal-right", "throw-right", "wave-right", "geyser-right"):
            assert changes, name
        results.append({"case": name, "status": "verified", "moves": sorted(moves), "states": sorted(states),
                        "final_positions": positions, "health_changes": changes, "camera_samples": len(cameras),
                        "last_camera": cameras[-1], "log_sha256": hashlib.sha256(path.read_bytes()).hexdigest(),
                        "scope": "saved-key Vulkan package wall scenario; running case pushes opponent at190 and stops actor at160"})
    out = ROOT / f"docs/mvp-e/e5/r11/{options.run_id}-results.json"
    out.write_text(json.dumps(results, ensure_ascii=False, indent=2)+"\n", encoding="utf-8")
    print(f"Verified {len(results)} wall scenarios, actions and visible envelopes")


if __name__ == "__main__":
    main()
