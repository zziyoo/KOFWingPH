"""Replay the established full-health match input schedules, then leave Results untouched.

Menu navigation is explicit and stops at Versus (the old auto-start also confirmed Results).
Battle input stops at render3500; captures4000/4200/4400 must
actually show Results. No shortened HP, direct KO, authority injection or result-screen jump.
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
    options = parser.parse_args()
    fingerprint = hashlib.sha256((ROOT/"build/windows-mvp-e/NewKOF.pck").read_bytes()).hexdigest()
    bindings = json.loads(options.bindings.read_text(encoding="utf-8-sig"))
    results = []
    for mode in ("pvp", "cpu", "team"):
        log = ROOT/f"local-mugen/r11-{options.run_id}-{mode}.log"
        if log.exists(): raise FileExistsError(log)
        folder = ROOT/f"docs/mvp-e/e5/r11/full-match-{options.run_id}-{mode}"
        folder.mkdir(parents=True, exist_ok=True)
        args = [str(ROOT/"build/windows-mvp-e/NewKOF.exe"), "--disable-vsync", "--fixed-fps", "60",
                "--log-file", str(log), "--", f"--ui-shot-dir={folder}", "--ui-quit-frame=4500",
                "--ui-logic", "--ui-shot-frames=600,2000,4000,4200,4400"]
        # Exact established schedule, now reproducible without an ignored local args file.
        for start in range(600, 3501, 36):
            for offset, edge, action in ((0, "up", "Right"), (1, "down", "Right"),
                                         (2, "down", "HeavyPunch"), (4, "up", "HeavyPunch")):
                if start+offset <= 3500:
                    args.append(f"--ui-key={start+offset}:{edge}:{bindings['p1'][action][0]}")
        def tap(frame, key):
            args.extend((f"--ui-key={frame}:down:{key}", f"--ui-key={frame+1}:up:{key}"))
        tap(18, "Enter")
        if mode == "pvp":
            tap(36, "Enter")
            select, stage = 54, 72
        elif mode == "cpu":
            tap(36, bindings["p1"]["Down"][0]); tap(54, "Enter")
            select, stage = 72, 90
        else:
            tap(36, bindings["p1"]["Down"][0]); tap(54, bindings["p1"]["Down"][0]); tap(72, "Enter")
            tap(90, bindings["p1"]["LightPunch"][0]); tap(108, bindings["p2"]["LightPunch"][0])
            select, stage = None, 126
        if select is not None:
            tap(select, bindings["p1"]["LightPunch"][0]); tap(select, bindings["p2"]["LightPunch"][0]); tap(select, "Enter")
        tap(stage, "Enter")
        args.append("--ui-initial-window=1280x720")
        log.with_suffix(".args.json").write_text(json.dumps({"pck_sha256": fingerprint, "arguments": args}, indent=2)+"\n", encoding="utf-8")
        code = subprocess.run(args, stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL).returncode
        text = log.read_text(encoding="utf-8-sig")
        rows = [int(v) for v in re.findall(r"\[UiFrame\] render=\d+ logic=(\d+)", text)]
        resets = sum(before > 100 and after < 10 for before,after in zip(rows,rows[1:]))
        match = re.search(r"\[MvpScreen\] Results.*?\[UiFrame\] render=(\d+)", text, re.S)
        result = {"mode": mode, "status": "verified", "pck_sha256": fingerprint,
            "result_render": int(match[1]) if match else None, "round_or_bout_resets": resets,
            "backlog_warnings": [line for line in text.splitlines() if "帧积压" in line],
            "log_sha256": hashlib.sha256(log.read_bytes()).hexdigest(),
            "scope": "actual exported Vulkan package, full-health standard match flow; saved physical-key event schedule; fixed60 simulation, not realtime FPS"}
        try:
            assert code == 0 and "Vulkan " in text and match
            assert int(match[1]) < 4000, "Results not ready for proof frame"
            tail = text[match.end():]
            assert "[MvpScreen]" not in tail, "left Results before proof"
            assert resets >= (2 if mode == "team" else 1), resets
            assert not result["backlog_warnings"]
            proof = next(folder.glob("ui-04000-*.png"))
            result["proof"] = str(proof.relative_to(ROOT))
            result["proof_sha256"] = hashlib.sha256(proof.read_bytes()).hexdigest()
            result["visual_review"] = "pending; log and image existence alone do not certify displayed Results"
        except (AssertionError, StopIteration) as error: result.update(status="FAILED", reason=str(error))
        results.append(result)
        (ROOT/f"docs/mvp-e/e5/r11/{options.run_id}-results.json").write_text(json.dumps(results, ensure_ascii=False, indent=2)+"\n", encoding="utf-8")
        print(mode, result["status"], result.get("reason", ""), flush=True)
    if any(r["status"] != "verified" for r in results): raise SystemExit(1)


if __name__ == "__main__": main()
