"""One-shot default-roster Buster A/C matrix with real saved keys in the exported package."""
import argparse
import csv
import hashlib
import json
import re
import subprocess
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--run-id", required=True)
    parser.add_argument("--bindings", type=Path, required=True)
    parser.add_argument("--case", action="append")
    parser.add_argument("--exclude-case", action="append", default=[])
    parser.add_argument("--max-only", action="store_true")
    options = parser.parse_args()
    bindings = json.loads(options.bindings.read_text(encoding="utf-8-sig"))
    pck = hashlib.sha256((ROOT / "build/windows-mvp-e/NewKOF.pck").read_bytes()).hexdigest()
    cases = [(seat, button, False, scenario) for seat in (0, 1) for button in ("A", "C")
             for scenario in ("far-whiff", "mid-hit", "near-hit", "guard", "wall-whiff", "wall-hit", "interrupt")]
    cases += [(seat, button, True, scenario) for seat in (0, 1) for button in ("A", "C")
              for scenario in ("far-whiff", "mid-hit", "guard")]
    results = []
    for seat, button, maximum, scenario in cases:
        name = f"p{seat+1}-{button}-{'max' if maximum else 'normal'}-{scenario}"
        if options.max_only and not maximum:
            continue
        if (options.case and name not in options.case) or name in options.exclude_case:
            continue
        log = ROOT / f"local-mugen/r11-{options.run_id}-{name}.log"
        if log.exists(): raise FileExistsError(log)
        folder = ROOT / f"docs/mvp-e/e5/r11/{options.run_id}/{name}"
        folder.mkdir(parents=True, exist_ok=True)
        events = []
        target = 1-seat
        forward = "Right" if seat == 0 else "Left"
        back = "Left" if seat == 0 else "Right"

        def hold(first, last, action, player=seat):
            key = bindings[f"p{player+1}"][action][0]
            # Roster selection uses UI frames; battle inputs use committed logic frames.
            # Menu/gallery duration must never decide when a fighting motion is delivered.
            for frame, edge in ((first, "down"), (last, "up")):
                prefix = "--ui-key" if frame < 600 else "--ui-logic-key"
                tick = frame if frame < 600 else frame-600
                events.append(f"{prefix}={tick}:{edge}:{key}")

        hold(45, 46, "Left", 1)  # Actual PvP P2 roster selection, mode2 -> default.
        if scenario == "far-whiff":
            hold(700, 775, back)
        elif scenario == "interrupt":
            hold(700, 702, forward)
        elif scenario == "near-hit":
            hold(700, 735, forward)
        elif scenario in ("wall-whiff", "wall-hit"):
            hold(700, 805, back if scenario == "wall-whiff" else forward)
            hold(700, 805, forward, target)
        if scenario == "guard":
            hold(700, 1250, "Down", target)
            hold(900, 1250, forward, target)
        if maximum:
            for action in ("LightPunch", "LightKick", "HeavyPunch"):
                hold(800, 805, action)
        for first, last, action in ((900, 908, "Down"), (904, 912, forward),
                                    (912, 920, "Down"), (916, 924, forward),
                                    (920, 924, "LightPunch" if button == "A" else "HeavyPunch")):
            hold(first, last, action)
        if scenario == "interrupt":
            # Descending air-C interrupts the exposed rush in a simultaneous trade.
            # Fixed timing/spacing is independently checked in R9FeedbackTests for both seats/buttons.
            hold(890, 897, "Up", target)
            hold(951, 955, "HeavyPunch", target)
        args = [str(ROOT / "build/windows-mvp-e/NewKOF.exe"), "--disable-vsync", "--fixed-fps", "60",
                "--log-file", str(log), "--", "--ui-auto-start=pvp", "--ui-auto-stage=wing-cathedral",
                "--power=3000", "--ui-initial-window=1280x720", f"--ui-shot-dir={folder}",
                "--ui-shot-logic=290,335,355,370,410,510,610", "--ui-quit-frame=1900",
                "--move-audit", "--sprite-frame-audit", "--power-audit", "--audio-audit", "--camera-audit", *events]
        log.with_suffix(".args.json").write_text(json.dumps({"pck_sha256": pck,
            "bindings_sha256": hashlib.sha256(options.bindings.read_bytes()).hexdigest(), "arguments": args}, indent=2)+"\n", encoding="utf-8")
        code = subprocess.run(args, stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL).returncode
        text = log.read_text(encoding="utf-8-sig")
        rows = [dict(re.findall(r"(\w+)=([^ ]*)", line)) for line in text.splitlines() if line.startswith("[MoveAudit]")]
        actor = [row for row in rows if int(row["fighter"]) == seat]
        victim = [row for row in rows if int(row["fighter"]) == target]
        moves = sorted({row["move"] for row in actor if row["move"] != "-"})
        rush = "TerryMaxBusterWolf3250" if maximum else "TerryPowerBusterWolf3200"
        explosion = "TerryMaxBusterWolf3255" if maximum else "TerryPowerBusterWolf3205"
        changes = []
        for player, samples in ((seat, actor), (target, victim)):
            for before, after in zip(samples, samples[1:]):
                if int(after["health"]) < int(before["health"]):
                    changes.append({"fighter": player, "tick": int(after["logic"]), "before_state": before["state"],
                        "before_move": before["move"], "before_elapsed": int(before["elapsed"]), "after_state": after["state"],
                        "damage": int(before["health"])-int(after["health"]), "vx": int(after["vx"])/65536,
                        "vy": int(after["vy"])/65536})
        result = {"case": name, "status": "verified", "package_pck_sha256": pck, "moves": moves,
                  "health_changes": changes, "log_sha256": hashlib.sha256(log.read_bytes()).hexdigest(),
                  "scope": "fixed-tick Vulkan package, actual PvP default/default roster; battle logic-timed saved-key events; explicit initial power3000, not an OS timing or realtime FPS test"}
        power = [dict(re.findall(r"(\w+)=([^ ]*)", line)) for line in text.splitlines()
                 if line.startswith("[PowerAudit]")]
        costs = [int(row["delta"]) for row in power if int(row["fighter"]) == seat and int(row["delta"]) < 0]
        result["power_cost_events"] = costs
        sounds = [dict(re.findall(r"(\w+)=([^ ]*)", line)) for line in text.splitlines()
                  if line.startswith("[AudioAudit]")]
        booms = [sound for sound in sounds if sound.get("seat") == str(seat) and
                 sound.get("sound", "").endswith("terry-buster-explosion.wav")]
        result["explosion_sound_events"] = booms
        try:
            assert code == 0 and "Vulkan " in text
            delivered = re.findall(r"\[UiCapture\] logic=(\d+) target=(\d+) key=", text)
            assert delivered and all(actual == target for actual, target in delivered), "late battle key delivery"
            assert all(row["id"] == "TerryStrongRisingTackle" for row in rows), "wrong roster"
            assert rush in moves, moves
            assert costs == ([-1000, -1000] if maximum else [-1000]), costs
            moving = [row for row in actor if row["move"] == rush]
            displacement = abs(int(moving[-1]["x"])-int(moving[0]["x"]))/65536
            result["rush_displacement"] = displacement
            if scenario.endswith("whiff"):
                assert explosion not in moves and not changes
                assert abs(displacement-sum(15*.892**k for k in range(12))) < .01, displacement
                assert "terry-buster-explosion.wav" not in text and "terry-buster-finish.wav" not in text
            elif scenario == "guard":
                guarded = [change for change in changes if change["fighter"] == target]
                assert explosion in moves
                assert len(guarded) == 2 and sum(change["damage"] for change in guarded) == 14, guarded
                assert all(change["after_state"] == "Blockstun" and change["vy"] == 0 for change in guarded), guarded
                assert abs(guarded[0]["vx"]) == 10.5, guarded
                assert not any(row["state"] == "AirHitstun" for row in victim)
            elif scenario == "interrupt":
                interrupted = [change for change in changes if change["fighter"] == seat and change["before_move"] == rush]
                assert interrupted and 35 <= interrupted[0]["before_elapsed"]+1 <= 46, interrupted
                impact = next(row for row in actor if int(row["logic"]) == interrupted[0]["tick"])
                assert (int(impact["x"])-int(moving[0]["x"]))*(1 if seat == 0 else -1) > 65536
                assert explosion not in moves, moves
                traded = [change for change in changes if change["fighter"] == target and change["before_state"] == "AirAttack"]
                assert len(traded) == 1 and traded[0]["damage"] == 215, traded
            else:
                assert explosion in moves and any(change["fighter"] == target and change["after_state"] == "AirHitstun" for change in changes)
                if maximum and scenario == "mid-hit":
                    # Existing player hitstun defense multiplier is97/100, not98/100.
                    assert [change["damage"] for change in changes if change["fighter"] == target] == [261, 253], changes
            if maximum:
                assert "TerryMaxActivate750" in moves, moves
            if explosion in moves:
                assert len(booms) == 1 and booms[0]["gainDb"] == "-6", booms
        except AssertionError as error:
            result["status"] = "FAILED"
            result["reason"] = str(error)
        actions = {data["logic"]: data.get("action") for line in text.splitlines()
                   if line.startswith(f"[SpriteFrameAudit] fighter={seat} ")
                   for data in [dict(re.findall(r"(\w+)=([^ ]*)", line))]}
        with (folder / "ticks.csv").open("w", newline="", encoding="utf-8") as stream:
            writer = csv.writer(stream)
            writer.writerow(("tick", "move", "elapsed", "state", "x", "y", "vx", "vy", "action", "attack_boxes"))
            for row in actor:
                writer.writerow((row["logic"], row["move"], row["elapsed"], row["state"],
                    *[int(row[key])/65536 for key in ("x", "y", "vx", "vy")], actions.get(row["logic"]), row.get("attacks")))
        results.append(result)
        (ROOT / f"docs/mvp-e/e5/r11/{options.run_id}-results.json").write_text(json.dumps(results, ensure_ascii=False, indent=2)+"\n", encoding="utf-8")
        print(name, result["status"], result.get("reason", ""), flush=True)
    if any(result["status"] != "verified" for result in results): raise SystemExit(1)


if __name__ == "__main__":
    main()
