"""Check recorded follow-up inputs semantically, without rerunning failed samples."""
import hashlib
import json
import re
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
OUT = ROOT / "docs/mvp-e/e5/r11"


def recording(name):
    path = ROOT / f"local-mugen/r11-{name}.log"
    text = path.read_text(encoding="utf-8-sig")
    assert "Vulkan " in text, name
    rows = [dict(re.findall(r"(\w+)=([^ ]*)", line)) for line in text.splitlines()
            if line.startswith("[MoveAudit]")]
    assert rows, name
    return text, rows, {"log": str(path.relative_to(ROOT)),
                        "log_sha256": hashlib.sha256(path.read_bytes()).hexdigest(),
                        "arguments": json.loads(path.with_suffix(".args.json").read_text(encoding="utf-8"))}


def damage(rows, seat):
    targets = [row for row in rows if int(row["fighter"]) == seat]
    return [{"tick": int(after["logic"]), "before_state": before["state"],
             "after_state": after["state"], "before_move": before["move"],
             "before_elapsed": int(before["elapsed"]),
             "damage": int(before["health"])-int(after["health"])}
            for before, after in zip(targets, targets[1:]) if int(after["health"]) < int(before["health"])]


def main():
    early = []
    cases = json.loads((OUT / "early-key-cases.json").read_text(encoding="utf-8"))
    for case in cases:
        seat = case["seat"]
        run = "early-fixed" if seat == 1 and case["mode"] == "default" else "early"
        text, rows, result = recording(f"{run}-{case['name']}")
        actor = [row for row in rows if int(row["fighter"]) == seat]
        expected_id = "TerryStrongRisingTackle" + ("Mode2" if case["mode"] == "mode2" else "")
        assert {row["id"] for row in actor} == {expected_id}, case
        moves = sorted({row["move"] for row in actor if row["move"] != "-"})
        expected = {"236A": "TerryPowerWave1050" if case["mode"] == "mode2" else "TerryPowerWave1000",
                    "623A": "TerryRisingTackle1200", "623C": "TerryRisingTackle1210"}[case["motion"]]
        if case["early"] == 1:
            assert expected in moves, (case, moves)
        else:
            assert expected not in moves, (case, moves)
        early.append({**case, **result, "status": "verified", "actual_fighter_id": expected_id,
                      "moves": moves, "expected_move": expected,
                      "scope": "Vulkan package saved-key events; not OS hardware timing"})
    (OUT / "early-key-results.json").write_text(json.dumps({"verified": early,
        "invalid_initial_roster_cases": [case["name"] for case in cases if case["seat"] == 1 and case["mode"] == "default"],
        "invalid_reason": "Initial training always selected mode2 dummy; those three old recordings are excluded. Fixed fixtures select default P2 in PvP."},
        ensure_ascii=False, indent=2)+"\n", encoding="utf-8")

    waves = []
    for run in ("before", "after-fixed-bindings"):
        for seat in (0, 1):
            text, rows, result = recording(f"wave-cross-{run}-p{seat+1}")
            assert "stance=Manual" in text
            actor = [row for row in rows if int(row["fighter"]) == seat]
            targets = [row for row in rows if int(row["fighter"]) == 1-seat]
            assert any(row["move"] == "TerryPowerWave1050" for row in actor)
            crossed = [row for row in targets if row["move"] == "TerryDodgeForward700" and
                       row["state"] == "Recovery" and int(row["elapsed"]) == 28]
            assert crossed
            at_tick = next(row for row in actor if row["logic"] == crossed[0]["logic"])
            assert (int(crossed[0]["x"])-int(at_tick["x"]))* (1 if seat == 0 else -1) < 0
            hits = damage(rows, 1-seat)
            if run == "before":
                assert len(hits) == 1 and hits[0]["damage"] == 84
                assert hits[0]["before_move"] == "TerryDodgeForward700"
            else:
                assert not hits, hits
            waves.append({"run": run, "actor": seat, **result, "health_changes": hits,
                          "ab_recovery_tick": int(crossed[0]["logic"]),
                          "actor_x": int(at_tick["x"])/65536, "target_x": int(crossed[0]["x"])/65536,
                          "status": "reproduced" if run == "before" else "verified"})
    (OUT / "wave-cross-results.json").write_text(json.dumps({"recordings": waves,
        "excluded": "after-p1/p2 used obsolete mvp-d0 binding backup, did not start wave/AB, and are invalid."},
        ensure_ascii=False, indent=2)+"\n", encoding="utf-8")
    print(f"Verified {len(early)} early-button recordings and {len(waves)} before/after wave recordings")


if __name__ == "__main__":
    main()
