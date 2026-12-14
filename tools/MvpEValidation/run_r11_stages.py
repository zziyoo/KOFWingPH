"""Run and verify opposite-wall Vulkan package scenes on every shipped player stage."""
import argparse
import hashlib
import json
import re
import subprocess
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--run-id", required=True)
    options = parser.parse_args()
    pck = hashlib.sha256((ROOT / "build/windows-mvp-e/NewKOF.pck").read_bytes()).hexdigest()
    results = []
    for path in sorted((ROOT / "data/stages").glob("*.json")):
        stage = json.loads(path.read_text(encoding="utf-8-sig"))
        if stage.get("category") not in ("training", "competitive"):
            continue
        name = stage["stageId"]
        log = ROOT / f"local-mugen/r11-{options.run_id}-{name}.log"
        if log.exists():
            raise FileExistsError(log)
        shots = ROOT / f"docs/mvp-e/e5/r11/{options.run_id}/{name}"
        shots.mkdir(parents=True, exist_ok=True)
        args = [str(ROOT / "build/windows-mvp-e/NewKOF.exe"), "--fixed-fps", "60",
                "--log-file", str(log), "--", "--ui-auto-start=pvp", "--ui-all-stage-fixtures",
                f"--ui-auto-stage={name}", "--ui-e5=walls", f"--ui-shot-dir={shots}",
                "--ui-quit-frame=1100", "--camera-audit", "--ui-initial-window=1280x720"]
        log.with_suffix(".args.json").write_text(json.dumps({"pck_sha256": pck, "arguments": args}, indent=2)+"\n", encoding="utf-8")
        code = subprocess.run(args, stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL).returncode
        assert code == 0, (name, code)
        text = log.read_text(encoding="utf-8-sig")
        assert "Vulkan " in text
        cameras = [line for line in text.splitlines() if line.startswith("[CameraAudit]")]
        assert cameras and (shots / "r11-both-walls.png").is_file(), name
        last = cameras[-1]
        assert f"stage={name} " in last, last
        low, high, p1, p2 = map(float, re.search(r" min=([^ ]+) max=([^ ]+) p1=([^ ]+) p2=([^ ]+)", last).groups())
        assert (low, high) == (p1, p2), last
        left, right = map(float, re.search(r" visualPixels=([^, ]+),([^ ]+)", last).groups())
        assert -.01 <= left < right <= 1280.01, last
        results.append({"stage": name, "category": stage["category"], "status": "verified opposite walls",
                        "pck_sha256": pck, "camera": last, "log_sha256": hashlib.sha256(log.read_bytes()).hexdigest(),
                        "screenshot": str((shots / "r11-both-walls.png").relative_to(ROOT)),
                        "screenshot_sha256": hashlib.sha256((shots / "r11-both-walls.png").read_bytes()).hexdigest(),
                        "scope": "both outward walls only; wall action matrix uses separate representative training recordings"})
        out = ROOT / f"docs/mvp-e/e5/r11/{options.run_id}-results.json"
        out.write_text(json.dumps(results, ensure_ascii=False, indent=2)+"\n", encoding="utf-8")
        print(name, "verified", flush=True)
    assert len(results) == 22 and sum(item["category"] == "competitive" for item in results) == 19
    print("Verified actual catalog: 19 competitive + 3 training stages")


if __name__ == "__main__":
    main()
