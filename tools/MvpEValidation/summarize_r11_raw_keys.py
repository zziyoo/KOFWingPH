"""Summarize saved R11 package keyboard fixtures without replaying or retrying them."""
import csv
import hashlib
import json
import re
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
OUT = ROOT / "docs/mvp-e/e5/r11"


def main():
    results = []
    for path in sorted((ROOT / "local-mugen").glob("r11-raw-*.log")):
        text = path.read_text(encoding="utf-8-sig", errors="replace")
        rows = [dict(re.findall(r"(\w+)=([^ ]*)", line)) for line in text.splitlines()
                if line.startswith("[MoveAudit]")]
        if not rows:
            continue
        name = path.stem.removeprefix("r11-raw-")
        fixed = name.startswith("fixed-")
        if fixed:
            name = name.removeprefix("fixed-")
        actor = [row for row in rows if row["fighter"] == "0"]
        target = [row for row in rows if row["fighter"] == "1"]
        hits = []
        for before, after in zip(target, target[1:]):
            if int(after["health"]) < int(before["health"]):
                hits.append({"tick": int(after["logic"]), "before_state": before["state"],
                             "after_state": after["state"], "damage": int(before["health"])-int(after["health"]),
                             "velocity_x": int(after["vx"])/65536, "velocity_y": int(after["vy"])/65536})
        moves = sorted({row["move"] for row in actor if row["move"] != "-"})
        blocked = any(row["state"] == "Blockstun" for row in target)
        invalid_guard = name in ("buster-c-guard", "mode2-geyser-a-guard")
        known_defect = name == "buster-c-crouch-guard" and not fixed
        result = {"case": name, "scope": "exported Vulkan package; Godot key events using saved player bindings; not OS hardware input",
                  "log": str(path.relative_to(ROOT)), "log_sha256": hashlib.sha256(path.read_bytes()).hexdigest(),
                  "moves": moves, "hits": hits, "blocked": blocked,
                  "status": "invalid fixture: standing guard walked out of reach" if invalid_guard else
                            "pre-fix defect: blocked rush followed by unguardable explosion" if known_defect else "verified",
                  "fixed_package": fixed}
        args = path.with_suffix(".args.json")
        if args.exists():
            result["arguments"] = json.loads(args.read_text(encoding="utf-8-sig"))
        if not invalid_guard and not known_defect:
            if "missing-down" in name:
                assert not any("Geyser" in move for move in moves), name
            elif name.startswith("buster"):
                assert "TerryPowerBusterWolf3200" in moves, name
                if name.endswith("whiff"):
                    assert "TerryPowerBusterWolf3205" not in moves and not hits and not blocked, name
                else:
                    assert "TerryPowerBusterWolf3205" in moves, name
                if name.endswith("guard"):
                    assert blocked and all(hit["after_state"] == "Blockstun" for hit in hits), name
            else:
                assert any("TerryPowerGeyser" in move for move in moves), name
                if name.endswith("guard"):
                    assert blocked and all(hit["after_state"] == "Blockstun" for hit in hits), name
                else:
                    assert hits and hits[0]["after_state"] == "AirHitstun", name
                    assert hits[0]["velocity_y"] == 12.5, name
                    if name.endswith("crouch"):
                        assert hits[0]["before_state"] == "Crouching", name
                    if name.endswith("air"):
                        assert hits[0]["before_state"] == "Airborne", name
        if name.startswith("buster"):
            moving = [row for row in actor if row["move"] == "TerryPowerBusterWolf3200"]
            delta = (int(moving[-1]["x"])-int(moving[0]["x"]))/65536
            result["body_displacement"] = delta
            if name.endswith("whiff"):
                expected = sum(15*.892**index for index in range(12))
                result["source_displacement"] = expected
                assert abs(delta-expected) < .01, result
            actions = {}
            for line in text.splitlines():
                if line.startswith("[SpriteFrameAudit] fighter=0 "):
                    data = dict(re.findall(r"(\w+)=([^ ]*)", line))
                    actions[data["logic"]] = data.get("action", "")
            with (OUT / f"{'fixed-' if fixed else ''}{name}-ticks.csv").open("w", newline="", encoding="utf-8") as stream:
                writer = csv.writer(stream)
                writer.writerow(("tick", "elapsed", "state", "move", "x", "y", "vx", "vy", "action", "attack_boxes"))
                for row in actor:
                    writer.writerow([row["logic"], row["elapsed"], row["state"], row["move"],
                                     *[int(row[key])/65536 for key in ("x", "y", "vx", "vy")],
                                     actions.get(row["logic"], ""), row.get("attacks", "")])
        results.append(result)
    (OUT / "raw-key-results.json").write_text(json.dumps(results, ensure_ascii=False, indent=2)+"\n", encoding="utf-8")
    print(json.dumps({"verified": sum(row["status"] == "verified" for row in results),
                      "invalid_fixtures": sum(row["status"] != "verified" for row in results)}, indent=2))


if __name__ == "__main__":
    main()
