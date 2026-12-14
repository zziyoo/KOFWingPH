"""Run all archived authority partitions against one immutable Debug build fingerprint."""
import argparse
from concurrent.futures import ThreadPoolExecutor
import hashlib
import json
import re
from pathlib import Path
import subprocess
import sys

ROOT = Path(__file__).resolve().parents[2]


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--run-id", required=True)
    parser.add_argument("--godot", required=True, type=Path)
    parser.add_argument("--workers", type=int, default=4)
    args = parser.parse_args()
    directory = ROOT/".godot/mono/temp/bin/Debug"
    def fingerprint():
        return {name: hashlib.sha256((directory/name).read_bytes()).hexdigest()
                for name in ("NewKOF.dll", "NewKOF.BattleCore.dll")}
    build = fingerprint()
    commit = subprocess.check_output(["git", "rev-parse", "HEAD"], cwd=ROOT, text=True).strip()
    jobs = []
    if not 1 <= args.workers <= 8: parser.error("--workers must be1..8")
    for suffix in ("13C", *(str(stage) for stage in range(14, 27))):
        stages = (suffix,)
        output = ROOT/f"local-mugen/r11-{args.run_id}-{suffix}"
        log = output.with_suffix(".log")
        if output.exists() or log.exists(): raise FileExistsError(output)
        command = [sys.executable, "tools/Stage27Validation/frozen_replay.py", "--godot", str(args.godot),
            "--archive", "local-mugen/mvp-a-frozen-archive", "--headless-authority", "--unthrottled-headless",
            "--pruned-archive-images", "--strip-command-audit-dirs", "--output", str(output),
            *[item for stage in stages for item in ("--stage", stage)]]
        jobs.append({"stages": stages, "output": str(output.relative_to(ROOT)), "log": str(log.relative_to(ROOT)), "arguments": command})
    manifest = {"source_commit": commit, "build": build, "runs": jobs,
                "scope": "fixed60 authority-only headless replay, no realtime Vulkan FPS claim"}
    path = ROOT/f"docs/mvp-e/e5/r11/locked-run-{args.run_id}.json"
    path.write_text(json.dumps(manifest, indent=2)+"\n", encoding="utf-8")
    def run(job):
        with (ROOT/job["log"]).open("wb") as stream:
            code = subprocess.run(job["arguments"], cwd=ROOT, stdout=stream, stderr=subprocess.STDOUT).returncode
        return code
    with ThreadPoolExecutor(max_workers=args.workers) as pool:
        futures = [pool.submit(run, job) for job in jobs]
        for job, future in zip(jobs, futures):
            job["exit_code"] = future.result()
            job["log_sha256"] = hashlib.sha256((ROOT/job["log"]).read_bytes()).hexdigest()
            if build != fingerprint(): raise RuntimeError("Debug build changed during locked replay")
            path.write_text(json.dumps(manifest, indent=2)+"\n", encoding="utf-8")
            print(job["stages"], job["exit_code"], flush=True)
    if any(job["exit_code"] for job in jobs): raise SystemExit(1)
    stages = []
    stage13c = None
    retries = 0
    for job in jobs:
        log_text = (ROOT/job["log"]).read_text(encoding="utf-8-sig")
        retries += log_text.count("Retrying one Godot Mono shutdown error:")
        if match := re.search(r"Matched (\d+) role/entity frames and (\d+) cancel frames", log_text):
            stage13c = {"role_entity": int(match[1]), "cancel": int(match[2])}
        for match in re.finditer(r"Matched Stage (\d+): (\d+) pairs, (\d+) logic frames, (\d+) authority rows", log_text):
            stages.append(dict(zip(("stage", "pairs", "frames", "rows"), map(int, match.groups()))))
    assert stage13c == {"role_entity": 323, "cancel": 69}, stage13c
    assert sorted(s["stage"] for s in stages) == list(range(14, 27)), stages
    totals = {key: sum(s[key] for s in stages) for key in ("pairs", "frames", "rows")}
    assert totals == {"pairs": 542, "frames": 65069, "rows": 538586}, totals
    summary = {"source_commit": commit, "build": build, "stage13c": stage13c,
               "totals": totals, "stages": sorted(stages, key=lambda s: s["stage"]),
               "mono_shutdown_retries": retries, "locked_manifest": str(path.relative_to(ROOT))}
    (ROOT/f"docs/mvp-e/e5/r11/frozen-results-{args.run_id}.json").write_text(
        json.dumps(summary, indent=2)+"\n", encoding="utf-8")
    print("All frozen authority gates matched:", totals, "shutdown retries:", retries, flush=True)


if __name__ == "__main__": main()
