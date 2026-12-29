"""Verify mouse, keyboard, seat persistence and measured row extents on a real Godot canvas."""
import argparse
import json
import os
from pathlib import Path
import struct
import subprocess

ROOT = Path(__file__).resolve().parents[2]


def run(godot, out, rb2):
    out.mkdir(parents=True, exist_ok=True)
    keys = [(405, "Escape"), (415, "Up"), (425, "Up"), (435, "Enter")]
    extra = []
    if rb2:
        keys += [(470, "Left"), *[(500 + 6 * i, "Down") for i in range(8)], (570, "Tab"),
                 (615, "Down"), (636, "Tab")]
        extra.append("--ui-rb2-p1")
        shots = [490, 595, 660]
    else:
        keys += [(520, "F2"), (550, "F2"), (610, "Right"), (640, "Tab"), (705, "Tab"),
                 (732, "Enter"), (764, "Enter"), (820, "Right"), (895, "Down"), (903, "Down"),
                 (912, "Down"), (920, "Enter"), (995, "Up"), (1025, "Escape"), (1040, "Escape")]
        mouse = [(462, "Left", 84, 180), (495, "WheelDown", 820, 360),
                 (583, "Left", 500, 35), (670, "Left", 1065, 35), (800, "Left", 500, 35),
                 (850, "Left", 301, 180), (880, "Right", 600, 350),
                 (946, "Left", 987, 306), (970, "WheelDown", 498, 389)]
        extra += [f"--ui-mouse={f}:{b}:{x}:{y}" for f, b, x, y in mouse]
        extra += ["--ui-window-size=790:1920:1080", "--ui-window-size=887:960:540", "--ui-window-size=949:1280:720"]
        shots = [450, 480, 540, 600, 660, 690, 720, 840, 870, 939, 960, 1010]
    log = out / "godot.log"
    cmd = [godot, "--path", ROOT, "--minimized", "--rendering-method", "forward_plus", "--rendering-driver", "vulkan",
           "--audio-driver", "Dummy", "--fixed-fps", "60", "--disable-vsync", "--log-file", log,
           "--", "--frozen-default-bindings", "--ui-auto-start=training", "--ui-initial-window=1280x720",
           "--ui-flow-audit", "--ui-move-list-audit", f"--ui-shot-dir={out}", *extra,
           "--ui-shot-frames=" + ",".join(map(str, shots)), "--ui-quit-frame=700" if rb2 else "--ui-quit-frame=1100"]
    for f, key in keys:
        cmd += [f"--ui-key={f}:down:{key}", f"--ui-key={f+1}:up:{key}"]
    env = dict(os.environ, **{k: str(out / k) for k in ("APPDATA", "LOCALAPPDATA", "XDG_DATA_HOME")})
    result = subprocess.run(cmd, cwd=ROOT, env=env, timeout=150, stdout=subprocess.DEVNULL, stderr=subprocess.STDOUT)
    text = log.read_text(encoding="utf-8-sig")
    errors = [x for x in text.splitlines() if x.startswith(("ERROR:", "SCRIPT ERROR:", "Unhandled exception"))]
    assert result.returncode == 0 and not errors, (result.returncode, errors[:4])
    flow = {s["render"]: s for s in (json.loads(l[12:]) for l in text.splitlines() if l.startswith("[FlowAudit] "))}
    tables = {s["render"]: s["labels"] for s in (json.loads(l[16:]) for l in text.splitlines()
              if l.startswith("[MoveListAudit] "))}
    assert tables and len({flow[f]["logic"] for f in tables}) == 1
    assert all(flow[f]["paused"] and not flow[f]["pauseVisible"] for f in tables)
    for labels in tables.values():
        header = ["指令", "招式", "起手", "生效", "收招", "预输入", "取消帧", "打防硬直", "命中硬直"]
        # A partly scrolled row may have the same un-clipped Y as the heading.
        assert [l["text"] for l in labels if l["y"] == 73 and l["text"] in header] == header
        for label in labels:
            assert label["neededWidth"] <= label["width"] + 1, label
            assert label["neededHeight"] <= label["height"] + 1, label
    if rb2:
        assert any("3050 Strong" in l["text"] and l["height"] > 44 for l in tables[480])
        assert len([l for l in tables[600] if l["text"] == "发射"]) == 5
        assert any("144/46" in l["text"] for l in tables[660])
    else:
        assert not flow[450]["moveExpanded"] and flow[480]["moveExpanded"]
        assert flow[510]["moveOffset"] > 0 and flow[540]["moveClosed"] == [0] and not flow[570]["moveClosed"]
        assert flow[600]["moveCategory"] == 1 and flow[660]["moveCategory"] == 2
        assert flow[690]["moveSeat"] == 1 and not flow[690]["moveExpanded"] and flow[720]["moveExpanded"]
        assert flow[750]["moveSeat"] == 0 and flow[750]["moveExpanded"] == flow[660]["moveExpanded"]
        assert flow[840]["moveSeat"] == 1 and flow[840]["moveCategory"] == 2
        assert len(flow[870]["moveExpanded"]) == 2
        assert flow[930]["trainingMenu"] and flow[960]["trainingIndex"] == 5
        assert flow[990]["trainingScroll"] > 0 and not flow[1080]["paused"]
        assert "powerRegen=1" in text
    sizes = {}
    for f in shots:
        png = next(out.glob(f"ui-{f:05d}-*.png"))
        size = struct.unpack(">II", png.read_bytes()[16:24])
        expected = (1920, 1080) if 790 <= f < 887 else (960, 540) if f == 939 else (1280, 720)
        assert size == expected, (f, size)
        sizes[png.name] = size
    return dict(measuredLabels=sum(map(len, tables.values())), sizes=sizes)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--godot", type=Path, required=True)
    parser.add_argument("--out", type=Path, required=True)
    args = parser.parse_args()
    summary = {name: run(args.godot.resolve(), args.out.resolve() / name, rb2)
               for name, rb2 in (("seats", False), ("rb2", True))}
    (args.out / "summary.json").write_text(json.dumps(summary, indent=2), encoding="utf8")
    print(summary)


if __name__ == "__main__":
    main()
