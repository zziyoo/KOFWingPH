"""Actual mode2 Geyser A/C/MAX package scenes, with logic-timed saved keyboard edges.

Far cases are range checks: a legal whiff is recorded as such, never counted as a hit-stage pass.
Per-span isolated collision/recovery coverage lives in E5R11GeyserTests.
"""
import argparse
import csv
import hashlib
import json
from pathlib import Path
import re
import subprocess

ROOT = Path(__file__).resolve().parents[2]


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--run-id", required=True)
    parser.add_argument("--bindings", type=Path, required=True)
    parser.add_argument("--case", action="append")
    parser.add_argument("--exclude-case", action="append", default=[])
    parser.add_argument("--distance", choices=("near", "mid", "far", "wall", "far-hit", "last-only"), action="append")
    parser.add_argument("--air-jump-tick", type=int, default=290)
    options = parser.parse_args()
    bindings = json.loads(options.bindings.read_text(encoding="utf-8-sig"))
    pck = hashlib.sha256((ROOT/"build/windows-mvp-e/NewKOF.pck").read_bytes()).hexdigest()
    results = []
    for seat in (0, 1):
      for button in ("A", "C"):
       for maximum in (False, True):
        for distance in options.distance or ("near", "mid", "far", "wall"):
         for pose in ("stand", "crouch", "air", "guard"):
            name = f"p{seat+1}-{button}-{'max' if maximum else 'normal'}-{distance}-{pose}"
            if (options.case and name not in options.case) or name in options.exclude_case: continue
            log = ROOT/f"local-mugen/r11-{options.run_id}-{name}.log"
            if log.exists(): raise FileExistsError(log)
            folder = ROOT/f"docs/mvp-e/e5/r11/{options.run_id}/{name}"
            folder.mkdir(parents=True, exist_ok=True)
            events = []
            forward, back = ("Right", "Left") if seat == 0 else ("Left", "Right")

            def hold(first, last, action, player=seat):
                key = bindings[f"p{player+1}"][action][0]
                events.extend((f"--ui-logic-key={first}:down:{key}", f"--ui-logic-key={last}:up:{key}"))

            if distance == "near": hold(100, 135, forward)
            # DBF contains four actual back-walking ticks. Without this approach,
            # the nominal initial140 becomes152.67, beyond3020's initial reach142.
            if distance == "mid": hold(100, 110, forward)
            # 133.66 after DBF: close to3020's late-span reach135 against neutral air.
            # Existing far cases remain genuine out-of-range controls (~232 units).
            if distance == "far-hit": hold(100, 106, forward)
            if distance == "far": hold(100, 125, back)
            if distance == "wall":
                hold(100, 205, forward)
                hold(100, 205, forward, 1-seat)
            if maximum:
                for action in ("LightPunch", "LightKick", "HeavyPunch"): hold(220, 225, action)
            if pose in ("crouch", "guard"): hold(270, 650, "Down", 1-seat)
            if pose == "guard": hold(270, 650, forward, 1-seat)
            # Jump before SuperPause310..337, so the target is genuinely airborne.
            # A330..337 tap is entirely frozen and must never pass as an air-hit fixture.
            if pose == "air": hold(options.air_jump_tick, options.air_jump_tick+7, "Up", 1-seat)
            hold(300, 304, "Down")
            hold(304, 308, back)
            hold(308, 312, forward)
            hold(308, 312, "LightPunch" if button == "A" else "HeavyPunch")
            args = [str(ROOT/"build/windows-mvp-e/NewKOF.exe"), "--disable-vsync", "--fixed-fps", "60",
                "--log-file", str(log), "--", "--ui-auto-start=pvp", "--ui-mode2",
                "--ui-auto-stage=wing-cathedral", "--power=3000", "--ui-initial-window=1280x720",
                f"--ui-shot-dir={folder}", "--ui-shot-logic=340,355,375,410,460,540,620",
                "--ui-quit-frame=1240", "--move-audit", "--sprite-frame-audit", "--audio-audit",
                "--power-audit", "--projectile-contact-audit", "--scripted-pause-audit", "--visual-audit", "--entity-audit", *events]
            log.with_suffix(".args.json").write_text(json.dumps({"pck_sha256": pck,
                "bindings_sha256": hashlib.sha256(options.bindings.read_bytes()).hexdigest(), "arguments": args}, indent=2)+"\n", encoding="utf-8")
            code = subprocess.run(args, stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL).returncode
            text = log.read_text(encoding="utf-8-sig")
            def rows(tag):
                return [dict(re.findall(r"(\w+)=([^ ]*)", line)) for line in text.splitlines() if line.startswith(tag)]
            moves = rows("[MoveAudit]")
            actor = [r for r in moves if r["fighter"] == str(seat)]
            victim = [r for r in moves if r["fighter"] == str(1-seat)]
            actual = sorted({r["move"] for r in actor if r["move"] != "-"})
            contacts = [r for r in rows("[ProjectileContactAudit]") if r["owner"] == str(seat)]
            expected = ("TerryMaxPowerGeyser3050"+("Weak" if button == "A" else "Strong")) if maximum else (
                "TerryPowerGeyserWeak3000" if button == "A" else "TerryPowerGeyserStrong3010")
            result = {"case": name, "status": "verified", "pck_sha256": pck, "moves": actual,
                "contacts": contacts, "outcome": "whiff" if not contacts else "guard" if pose == "guard" else "hit",
                "log_sha256": hashlib.sha256(log.read_bytes()).hexdigest(),
                "scope": "Vulkan package, real mode2/mode2 PvP roster; saved keyboard ParseInputEvent at fixed logic ticks, not OS hardware timing or realtime FPS"}
            try:
                assert code == 0 and "Vulkan " in text
                assert moves and all(r["id"] == "TerryStrongRisingTackleMode2" for r in moves), {r["id"] for r in moves}
                assert expected in actual, actual
                delivered = re.findall(r"\[UiCapture\] logic=(\d+) target=(\d+) key=", text)
                assert delivered and all(a == b for a,b in delivered), "late keyboard event"
                if distance in ("near", "mid", "wall", "far-hit", "last-only"): assert contacts, "in-range target missed"
                for hit in contacts:
                    if pose == "guard":
                        assert hit["after"] == "Blockstun" and hit["damage"] == "9" and hit["vy"] == "0", hit
                    else:
                        assert hit["launches"] == "True" and hit["after"] == "AirHitstun" and int(hit["vy"]) > 0, hit
                        assert int(hit["vx"])*(1 if seat == 0 else -1) > 0, hit
                if contacts and pose == "air":
                    assert contacts[0]["before"] in ("Airborne", "AirAttack", "AirHitstun"), contacts[0]
                if contacts and pose == "crouch": assert contacts[0]["before"] == "Crouching", contacts[0]
                if contacts and pose != "guard":
                    assert any(r["state"] == "Knockdown" for r in victim), "no knockdown"
                    assert any(r["state"] == "Wakeup" for r in victim), "no wakeup"
            except AssertionError as error:
                result.update(status="FAILED", reason=str(error))
            actions = {r["logic"]: r.get("action") for r in rows(f"[SpriteFrameAudit] fighter={1-seat} ")}
            with (folder/"target-ticks.csv").open("w", newline="", encoding="utf-8") as stream:
                writer = csv.writer(stream)
                writer.writerow(("tick", "move", "state", "x", "y", "vx", "vy", "health", "action"))
                for row in victim:
                    writer.writerow((row["logic"], row["move"], row["state"],
                        *[int(row[k])/65536 for k in ("x", "y", "vx", "vy")], row["health"], actions.get(row["logic"])))
            results.append(result)
            (ROOT/f"docs/mvp-e/e5/r11/{options.run_id}-results.json").write_text(json.dumps(results, ensure_ascii=False, indent=2)+"\n", encoding="utf-8")
            print(name, result["status"], result.get("reason", ""), flush=True)
    if any(r["status"] != "verified" for r in results): raise SystemExit(1)


if __name__ == "__main__": main()
