"""Exercise the actual pause menu and Godot Label measurements on isolated preview roster data.

Build NewKOF.csproj and import the R17 preview assets before running. The normal roster, generated
player profiles and player settings are never written. A headless pass does not validate GPU pixels.
"""
from __future__ import annotations

import argparse
import json
import os
from pathlib import Path
import re
import subprocess
import tempfile

ROOT = Path(__file__).resolve().parents[2]


def require(ok, message):
    if not ok:
        raise AssertionError(message)


def make_roster(scratch: Path, edit: bool, second_pair=False):
    roster = json.loads((ROOT / "data/roster.json").read_text(encoding="utf-8-sig"))
    entries = [entry for entry in roster["characters"] if "/fighters/r17/" in entry["fighterPath"]]
    require(len(entries) == 4 and all(e["hidden"] for e in entries), "R17 preview roster changed")
    if second_pair:
        entries = entries[2:] + entries[:2]
    roster["characters"] = entries
    for entry in entries:
        entry["hidden"] = False
    first = entries[0]
    profile = json.loads((ROOT / first["fighterPath"][6:]).read_text(encoding="utf-8-sig"))
    if edit:
        # One data-only edit, unchanged total duration. Prove that the view is not a stale text table.
        profile["moves"][0].update(startupFrames=7, activeFrames=3, recoveryFrames=10, actionBufferFrames=3)
        next(m for m in profile["moves"] if m["commandId"] == "2A").pop("actionBufferFrames")
        path = scratch / "variant.json"
        path.write_text(json.dumps(profile, ensure_ascii=False), encoding="utf-8")
        first["fighterPath"] = path.as_posix()
    path = scratch / ("edited-roster.json" if edit else "roster.json")
    path.write_text(json.dumps(roster, ensure_ascii=False), encoding="utf-8")
    return path, profile


def check_labels(groups, profile):
    # Godot uses a 1280x720 logical canvas. These are resolved theme font extents, not estimates.
    count = 0
    for labels in groups.values():
        for label in labels:
            count += 1
            require(label["neededWidth"] <= label["width"] + 1 and
                    label["neededHeight"] <= label["height"] + 1, f"clipped text: {label}")
            require(0 <= label["x"] <= 1281 - label["width"] and
                    0 <= label["y"] <= 721 - label["height"], f"off-canvas: {label}")
    labels = groups[min(groups)]
    expected = []
    by_command = {move["commandId"]: move for move in profile["moves"]}
    for move in (by_command["5A"], by_command["2A"], by_command["jA"]):
        name = next(l for l in labels if l["text"] == move["displayName"])
        require(name["size"] >= 23, f"small row: {name}")
        cells = sorted((l for l in labels if l["y"] == name["y"] and l["x"] > name["x"]),
                       key=lambda l: l["x"])
        recovery = "至落地" if move["allowedFrom"] == "Airborne" else move["recoveryFrames"]
        facts = [move["startupFrames"], move["activeFrames"], recovery,
                 move.get("actionBufferFrames", 0), "—", "—", "—"]
        require([l["text"] for l in cells] == list(map(str, facts)) and all(l["size"] >= 25 for l in cells),
                f"wrong frame labels for {move['moveId']}: {cells}")
        expected.append(facts)
    return {"labelsMeasured": count, "firstPage": expected}


def run(godot, mode, out, scratch, env, vulkan=False):
    nested = mode == "nested"
    roster, profile = make_roster(scratch, mode == "edited", mode == "second-pair")
    keys = [(540, "Escape"), (550, "Up"), (557, "Up"), (577, "Enter"), (610, "Down"), (641, "Enter"),
            (668, "Right"), (707, "Left"), (742, "Enter"), (771, "Escape"), (812, "Escape")]
    if nested:
        keys = [(530, "Escape"), (546, "Down"), (563, "Enter"), (788, "Escape"), (825, "Escape")]
    start = "training" if mode in ("nested", "edited", "second-pair") else mode
    renderer = (["--minimized", "--rendering-method", "forward_plus", "--rendering-driver", "vulkan",
                 "--audio-driver", "Dummy"] if vulkan else ["--headless"])
    args = [godot, *renderer, "--path", str(ROOT), "--fixed-fps", "60", "--disable-vsync",
            "--log-file", str(out / f"{mode}.godot.log"), "--", f"--ui-auto-start={start}",
            "--ui-quit-frame=940", "--ui-maxfps=60", "--ui-flow-audit", "--ui-move-list-audit",
            f"--ui-roster={roster.as_posix()}", "--frozen-default-bindings"]
    for frame, key in keys:
        args.extend([f"--ui-key={frame}:down:{key}", f"--ui-key={frame + 1}:up:{key}"])
    proc = subprocess.run(args, cwd=ROOT, capture_output=True, env=env, text=True, encoding="utf-8",
                          creationflags=getattr(subprocess, "CREATE_NO_WINDOW", 0), timeout=120)
    text = proc.stdout + "\n" + proc.stderr
    (out / f"{mode}.log").write_text(text, encoding="utf-8")
    errors = [line for line in text.splitlines() if "ERROR:" in line or "Exception:" in line]
    # Record the known headless shutdown diagnostic separately. Never ignore gameplay exceptions.
    if vulkan:
        require("Vulkan " in text and "Forward+" in text, "Expected Vulkan Forward+")
    shutdown = [] if vulkan else [line for line in errors if re.match(r"^ERROR: \d+ resources still in use at exit ", line)]
    require(proc.returncode == 0 and errors == shutdown, f"{mode} failed ({proc.returncode}): {errors[:6]}")

    def events(key):
        for line in text.splitlines():
            if line.startswith(key):
                yield json.loads(line[len(key):])

    flow = {event["render"]: event for event in events("[FlowAudit] ")}
    groups = {event["render"]: event["labels"] for event in events("[MoveListAudit] ")}
    first = 540 if nested else 570
    actual_mode = {"training": "Training", "pvp": "Duel", "cpu": "Cpu", "team": "Team"}[start]
    require(flow[first]["mode"] == actual_mode and flow[first]["pauseVisible"], f"no pause: {mode}")
    if start == "training":
        expected = [e["fighterId"] for e in json.loads(roster.read_bytes())["characters"][:2]]
        require([flow[first]["p1"], flow[first]["p2"]] == expected, f"unexpected preview seats: {mode}")
    require(all(flow[t]["paused"] and flow[t]["logic"] == flow[first]["logic"]
                for t in range(first, 811, 30)), f"battle advanced while paused: {mode}")
    require(not flow[840]["paused"] and flow[840]["logic"] > flow[first]["logic"], f"no resume: {mode}")
    if not nested:
        require(groups and all(flow[t]["moveList"] and not flow[t]["pauseVisible"] for t in groups),
                f"move list hidden or overlapping: {mode}")
    if nested:
        require(flow[570]["trainingMenu"] and flow[720]["trainingMenu"] and flow[810]["pauseVisible"],
                "training settings must return to pause")
        require(not any("出招表" in row or "重置状态" in row for row in flow[570]["trainingRows"]), "duplicate training rows")
        return {"mode": mode, "settingsReturnVerified": True, "shutdownDiagnostics": shutdown}
    else:
        require(flow[600]["moveList"] and flow[630]["moveScroll"] == 1 and flow[660]["moveSeat"] == 1 and
                flow[690]["moveCategory"] == 1 and flow[720]["moveCategory"] == 0 and
                flow[750]["moveSeat"] == 0 and flow[750]["moveScroll"] == 1, f"navigation: {mode}")
        require(flow[780]["pauseVisible"] and not flow[780]["moveList"], "Esc resumed prematurely")
    return {"mode": mode, "seats": [flow[first]["p1"], flow[first]["p2"]],
            **check_labels(groups, profile), "shutdownDiagnostics": shutdown}


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--godot", required=True, help="Godot 4.7.2 Mono binary")
    parser.add_argument("--out", type=Path, required=True, help="Directory for isolated test logs")
    parser.add_argument("--vulkan", action="store_true", help="Use minimized Vulkan instead of the headless dummy renderer")
    args = parser.parse_args()
    out = args.out.resolve()
    out.mkdir(parents=True, exist_ok=True)
    with tempfile.TemporaryDirectory() as temp:
        scratch = Path(temp)
        env = os.environ.copy()
        for key in ("XDG_DATA_HOME", "XDG_CONFIG_HOME", "XDG_CACHE_HOME", "APPDATA", "LOCALAPPDATA"):
            env[key] = str(scratch / key)
        results = []
        for mode in ("training", "second-pair", "pvp", "cpu", "team", "nested", "edited"):
            result = run(args.godot, mode, out, scratch, env, args.vulkan)
            results.append(result)
            print(json.dumps(result, ensure_ascii=False), flush=True)
        (out / "summary.json").write_text(json.dumps(results, indent=2), encoding="utf-8")


if __name__ == "__main__":
    main()
