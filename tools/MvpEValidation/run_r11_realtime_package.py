"""Isolated real-time Vulkan package checks without screenshot readback or fixed-fps.

Run only after other render/build/replay jobs finish. Reports all FPS samples and all backlog
warnings; the fight FPS window starts at the first real battle key at logic100.
"""
import argparse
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
    parser.add_argument("--extra-user-arg", action="append", default=[])
    options = parser.parse_args()
    bindings = json.loads(options.bindings.read_text(encoding="utf-8-sig"))
    package = ROOT/"build/windows-mvp-e"
    fingerprint = hashlib.sha256((package/"NewKOF.pck").read_bytes()).hexdigest()
    results = []
    for fps in (30, 60):
      for mode2 in (False, True):
        name = f"{fps}-{'mode2-geyser' if mode2 else 'default-buster'}"
        if options.case and name not in options.case: continue
        log = ROOT/f"local-mugen/r11-{options.run_id}-{name}.log"
        if log.exists(): raise FileExistsError(log)
        folder = ROOT/f"docs/mvp-e/e5/r11/{options.run_id}/{name}"
        folder.mkdir(parents=True, exist_ok=True)
        events = []
        def hold(first, last, action):
            key = bindings["p1"][action][0]
            events.extend((f"--ui-logic-key={first}:down:{key}", f"--ui-logic-key={last}:up:{key}"))
        hold(100, 115, "Right")
        for start in (300, 700):
            if mode2:
                for first,last,action in ((0,4,"Down"),(4,8,"Left"),(8,12,"Right"),(8,12,"LightPunch")):
                    hold(start+first,start+last,action)
            else:
                for first,last,action in ((0,8,"Down"),(4,12,"Right"),(12,20,"Down"),(16,24,"Right"),(20,24,"LightPunch")):
                    hold(start+first,start+last,action)
        args = [str(package/"NewKOF.exe"), "--disable-vsync", "--max-fps", str(fps), "--print-fps",
            "--log-file", str(log), "--", "--ui-auto-start=pvp", "--ui-auto-stage=wing-cathedral",
            "--power=3000", "--ui-initial-window=1280x720", f"--ui-maxfps={fps}",
            f"--ui-quit-frame={555+fps*25}", f"--ui-shot-dir={folder}",
            "--audio-audit", "--power-audit", "--projectile-contact-audit", *events]
        if mode2: args.append("--ui-mode2")
        else:
            key = bindings["p2"]["Left"][0]
            args += [f"--ui-key=45:down:{key}", f"--ui-key=46:up:{key}"]
        args += options.extra_user_arg
        log.with_suffix(".args.json").write_text(json.dumps({"pck_sha256": fingerprint,
            "arguments": args}, indent=2)+"\n", encoding="utf-8")
        code = subprocess.run(args, stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL).returncode
        text = log.read_text(encoding="utf-8-sig")
        samples, fighting = [], []
        in_fight = False
        for line in text.splitlines():
            if re.match(r"\[UiCapture\] logic=\d+ target=100 key=", line): in_fight = True
            if match := re.search(r"Project FPS: (\d+)", line):
                value = int(match[1]); samples.append(value)
                if in_fight: fighting.append(value)
        warnings = [line for line in text.splitlines() if "帧积压" in line]
        expected = "TerryPowerGeyserWeak3000" if mode2 else "TerryPowerBusterWolf3200"
        result = {"case": name, "status": "verified", "pck_sha256": fingerprint,
            "all_fps": samples, "fight_fps": fighting, "backlog_warnings": warnings,
            "scope": "real wall-clock Vulkan1280x720, no fixed-fps, no image readback; fight FPS after logic100, backlog checked over entire process",
            "log_sha256": hashlib.sha256(log.read_bytes()).hexdigest()}
        try:
            assert code == 0 and "Vulkan " in text
            assert expected in text, "requested move never observed"
            expected_selection = "p1=1 p2=1 ready=True/True" if mode2 else "p1=0 p2=0 ready=True/True"
            assert expected_selection in text, "wrong selected roster"
            assert len(fighting) >= 15 and min(fighting) >= fps-5, fighting
            assert not warnings, warnings
            assert "[FrameCapture]" not in text and not list(folder.glob("*.png"))
            if mode2: assert "[ProjectileContactAudit]" in text, "no Geyser contact"
            else: assert "TerryPowerBusterWolf3205" in text, "no Buster contact followup"
        except AssertionError as error: result.update(status="FAILED", reason=str(error))
        assert fingerprint == hashlib.sha256((package/"NewKOF.pck").read_bytes()).hexdigest()
        results.append(result)
        (ROOT/f"docs/mvp-e/e5/r11/{options.run_id}-results.json").write_text(json.dumps(results, ensure_ascii=False, indent=2)+"\n", encoding="utf-8")
        print(name, result["status"], fighting, result.get("reason", ""), flush=True)
    if any(r["status"] != "verified" for r in results): raise SystemExit(1)


if __name__ == "__main__": main()
