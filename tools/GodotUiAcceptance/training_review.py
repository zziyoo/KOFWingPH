"""Exercise Boot -> Game via normal UI edges. No simulated network or replay data."""
import argparse
import json
import os
from pathlib import Path
import subprocess

ROOT = Path(__file__).resolve().parents[2]


def run(args, name, keys, flags, end, shots):
    folder = args.out.resolve() / name
    folder.mkdir(parents=True, exist_ok=True)
    env = dict(os.environ, **{k: str(folder / k) for k in ("APPDATA", "LOCALAPPDATA", "XDG_DATA_HOME")})
    # Godot uses APPDATA on Windows and lowercase XDG paths on Linux.
    for user in (folder / "APPDATA/Godot/app_userdata/NewKOF",
                 folder / "XDG_DATA_HOME/godot/app_userdata/NewKOF"):
        user.mkdir(parents=True, exist_ok=True)
        (user / "settings.json").write_text(json.dumps({"language": args.language}), encoding="utf8")
    log = folder / "godot.log"
    renderer = ["--headless"] if not args.vulkan else [
        "--minimized", "--rendering-method", "forward_plus", "--rendering-driver", "vulkan",
        "--disable-vsync", "--audio-driver", "Dummy"]
    command = [args.godot.resolve(), "--path", ROOT, *renderer, "--fixed-fps", "60",
               "--log-file", log, "--", "--ui-flow-audit", "--ui-menu-audit", "--frozen-default-bindings",
               f"--ui-quit-frame={end}", *flags]
    if args.vulkan:
        command += [f"--ui-shot-dir={folder}", "--ui-initial-window=1280x720",
                    "--ui-shot-frames=" + ",".join(map(str, shots))]
    else:
        command += ["--no-preload"]
    for frame, key in keys:
        command.extend([f"--ui-key={frame}:down:{key}", f"--ui-key={frame + 1}:up:{key}"])
    result = subprocess.run(command, cwd=ROOT, env=env, timeout=180,
                            stdout=subprocess.DEVNULL, stderr=subprocess.STDOUT)
    text = log.read_text(encoding="utf-8-sig")
    errors = [line for line in text.splitlines() if line.startswith(("ERROR:", "SCRIPT ERROR:", "Unhandled exception"))]
    assert result.returncode == 0 and not errors, (result.returncode, errors[:4])
    if args.vulkan:
        assert "Vulkan " in text and "Forward+" in text
        assert all(list(folder.glob(f"ui-{f:05}*.png")) for f in shots)
    menus = [json.loads(line[12:]) for line in text.splitlines() if line.startswith("[MenuAudit] ")]
    for group in menus:
        for label in group["labels"]:
            if label["text"]:
                assert label["neededWidth"] <= label["width"] + 1, label
                assert label["neededHeight"] <= label["height"] + 1, label
                # Air hitstun is landing-driven. It must not look like a zero-frame countdown.
                assert "STUN 0F" not in label["text"] and "硬直 0F" not in label["text"], label
    rows = [json.loads(line[12:]) for line in text.splitlines() if line.startswith("[FlowAudit] ")]
    return {row["render"]: row for row in rows}


def training(args):
    keys = [(470, "F3"), (485, "F12"), (517, "Pageup"), (545, "Left"), (577, "Right"),
            (608, "F10"), (640, "F2"), (653, "Down"), (674, "Space"), (731, "Space"),
            (760, "Home"), (793, "End"), (821, "Escape"), (852, "F10"), (883, "F3"),
            (906, "Escape"), (915, "Down"), (925, "Enter"), (943, "Tab"), (966, "F12"),
            (997, "Escape"), (1022, "Key2"), (1052, "Key1"), (1088, "Escape"), (1113, "Escape"),
            (1146, "Escape"), (1152, "Escape"), (1170, "F3"), (1235, "Home"), (1241, "Pagedown"),
            (1299, "Escape")]
    flags = ["--ui-auto-start=training", "--training-spot=3", "--ui-mouse=1210:Left:1140:658",
             "--ui-mouse=1270:Left:552:642", "--ui-mouse=1330:Left:735:150"]
    for frame, key, duration in [(44, "K", 3), (51, "S", 6), (54, "D", 6), (57, "J", 3)]:
        flags += [f"--ui-logic-key={frame}:down:{key}", f"--ui-logic-key={frame + duration}:up:{key}"]
    s = run(args, "practice", keys, flags, 1365, [480, 510, 540, 660, 933, 960, 1050, 1260])
    live = s[480]["logic"]
    assert s[480]["framePaused"] and s[480]["meterFrame"] == live - 1
    for t in range(510, 840, 30):
        assert s[t]["review"] and s[t]["reviewVerified"] and s[t]["paused"], s[t]
        assert s[t]["logic"] == live and s[t]["health"] == s[480]["health"]
        assert s[t]["meterFrame"] == live - 1 and s[t]["reviewCount"] == s[480]["reviewCount"]
    contact = s[540]["reviewFrame"]
    assert "P1" in s[540]["reviewEvent"] and s[570]["reviewFrame"] == contact - 1
    assert s[600]["reviewFrame"] == contact and s[630]["reviewFrame"] == contact + 1
    assert s[630]["reviewBoxes"] and not s[660]["reviewBoxes"] and s[660]["reviewSpeed"] == 0.5
    assert s[720]["reviewPlaying"] and s[720]["reviewFrame"] - s[690]["reviewFrame"] == 15
    assert s[780]["reviewFrame"] == live - s[780]["reviewCount"] and s[810]["reviewFrame"] == live - 1
    assert not s[840]["review"] and s[840]["framePaused"] and s[840]["logic"] == live
    assert s[870]["logic"] == live + 1 and s[900]["logic"] > live + 1
    assert s[930]["trainingMenu"] and s[960]["trainingTools"] and s[990]["reviewVerified"]
    assert s[1020]["trainingMenu"] and s[1020]["trainingTools"] and not s[1020]["review"]
    assert s[1050]["moveList"] and s[1050]["moveSeat"] == 1 and s[1080]["moveSeat"] == 0
    assert s[1110]["trainingTools"] and s[1140]["trainingMenu"] and not s[1140]["trainingTools"]
    assert s[1200]["framePaused"] and s[1230]["reviewFrame"] == s[1200]["meterFrame"]
    assert "P1" in s[1260]["reviewEvent"] and s[1290]["reviewFrame"] == s[1260]["reviewFrame"] + 1
    assert s[1320]["framePaused"] and s[1350]["logic"] == s[1320]["logic"] + 1
    return {"live": live, "contact": contact, "first": s[780]["reviewFrame"], "last": s[810]["reviewFrame"]}



def capacity(args):
    # Exercise the actual rolling window, not merely the synthetic ring.
    keys = [(1010, "F3"), (1040, "F12"), (1070, "Home"), (1100, "End"),
            (1160, "Escape"), (1220, "F10")]
    rows = run(args, "capacity", keys,
               ["--ui-auto-start=training", "--training-spot=3"],
               1320, [1050, 1080, 1110])
    live = rows[1020]["logic"]
    assert rows[1020]["reviewCount"] == 600 and rows[1020]["framePaused"]
    assert rows[1080]["reviewFrame"] == live - 600 and rows[1110]["reviewFrame"] == live - 1
    assert rows[1080]["reviewVerified"] and rows[1110]["reviewVerified"]
    assert rows[1170]["logic"] == live and not rows[1170]["review"]
    assert rows[1230]["logic"] == live + 1
    return {"live": live, "first": rows[1080]["reviewFrame"], "last": rows[1110]["reviewFrame"]}


def diagnostics(args):
    keys = [(24, "Enter"), (42, "Up"), (55, "Up"), (79, "Enter")]
    flags = ["--ui-mouse=195:Left:410:410"]
    if args.report:
        flags.append(f"--ui-net-report={args.report.resolve()}")
        keys += [(103, "Down"), (113, "Right"), (130, "Down"), (140, "Right")]
    else:
        keys += [(103, "Down"), (113, "Right")]
    # The modal picker must own Escape, then release the underlying menu.
    flags += ["--ui-mouse=154:Left:175:202"]
    keys += [(181, "Escape"), (220, "Escape")]
    s = run(args, "network", keys, flags, 255, [65, 99, 120, 152])
    assert s[90]["screen"] == "Network" and not s[90]["battle"]
    if args.report:
        assert s[90]["netStatus"] == "match" and s[90]["netRound"] == 1 and s[120]["netRound"] == 2
    else:
        assert s[90]["netStatus"] == "empty" and s[90]["netRound"] is None
    assert s[150]["netDelay"] == s[90]["netDelay"] + 1
    assert s[180]["netPicking"] and not s[210]["netPicking"]
    assert s[210]["netDelay"] == s[150]["netDelay"] + 1
    assert s[240]["screen"] == "MainMenu" and s[240]["mainId"] == "menu.network"
    return {"status": s[90]["netStatus"], "round": s[120]["netRound"]}


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--godot", type=Path, required=True)
    parser.add_argument("--out", type=Path, required=True)
    parser.add_argument("--language", choices=["zh_CN", "en"], default="zh_CN")
    parser.add_argument("--report", type=Path, help="Optional matching two-round FriendRoom report directory")
    parser.add_argument("--vulkan", action="store_true")
    options = parser.parse_args()
    print(json.dumps({"training": training(options), "capacity": capacity(options), "network": diagnostics(options)}, indent=2))
