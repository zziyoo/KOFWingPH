"""Measure the live training HUD, both settings pages and pause table after resizes."""
import argparse
import json
import os
from pathlib import Path
import struct
import subprocess

from training_menu import IDS, LABELS, ROOT


def legacy_menu(strings, pause, rows):
    # TrainingRows at 9b9e8623 contained 15 commands. Three now belong to Pause.
    old = ("stance guard regen powerP1 powerP2 infinitePower restorePower resetPower scenario "
           "resetPos resetState data hitbox moveList resume").split()
    moved = {"resetState": "pause.reset", "moveList": "move.title", "resume": "pause.resume"}
    general = [row.split(" · ", 1)[0] for row in rows]
    mapping = {}
    for key in old:
        original = strings["train." + key]
        label = strings[moved[key]] if key in moved else original
        expected, other = (pause, general) if key in moved else (general, pause)
        assert expected.count(label) == 1 and label not in other and original not in other, key
        mapping[original] = dict(page="pause" if key in moved else "general",
                                 row=expected.index(label) + 1, label=label)
    assert len(mapping) == 15
    return mapping


def check_layout(labels):
    # Compare text extents, not the full label rectangles used for alignment and clicking.
    placed = []
    for label in labels:
        x, y, w, h = (label[k] for k in ("x", "y", "width", "height"))
        tw, th = label["neededWidth"], label["neededHeight"]
        assert 0 <= x <= 1281 - w and 0 <= y <= 721 - h, label
        assert tw <= w + 1 and th <= h + 1, label
        x += (w - tw) * {"Left": 0, "Center": 0.5, "Right": 1}[label["align"]]
        y += (h - th) / 2
        for left, top, right, bottom, text in placed:
            assert min(right, x + tw) <= max(left, x) or min(bottom, y + th) <= max(top, y), (text, label)
        placed.append((x, y, x + tw, y + th, label["text"]))


def check(path, lang):
    lines = (path / "godot.log").read_text(encoding="utf-8-sig").splitlines()
    errors = [s for s in lines if s.startswith(("ERROR:", "SCRIPT ERROR:", "Unhandled exception"))]
    assert not errors, errors[:5]
    strings = json.loads((ROOT / f"data/localization/{lang}.json").read_bytes())

    def events(tag):
        return {r["render"]: r for s in lines if s.startswith(tag) for r in [json.loads(s[len(tag):])]}

    flow = events("[FlowAudit] ")
    hud = events("[TrainingHud] ")
    settings = events("[TrainingLayout] ")
    moves = events("[MoveListAudit] ")
    assert all(flow[f]["count"] == 3 for f in flow)
    assert len({flow[f]["logic"] for f in range(450, 811, 30)}) == 1
    assert flow[870]["logic"] > flow[810]["logic"]
    assert flow[450]["pauseVisible"] and flow[690]["pauseVisible"] and flow[840]["pauseVisible"]
    assert len(set(flow[450]["pauseItems"])) == len(flow[450]["pauseItems"]) == 6
    assert flow[480]["trainingIndex"] == 0 and flow[510]["trainingIndex"] == len(IDS) - 1
    assert flow[540]["trainingTools"] and flow[570]["slot"] == 1
    assert flow[600]["slot"] == 0 and flow[630]["trainingTools"] and not flow[660]["trainingTools"]
    assert flow[750]["moveExpanded"] and flow[780]["moveSeat"] == 1
    assert flow[810]["moveExpanded"] == flow[750]["moveExpanded"]

    names = [strings["train." + key] for key in LABELS]
    assert len(set(names)) == len(IDS) == len(set(IDS))
    assert not set(names) & {strings["move.title"], strings["pause.reset"]}
    shown = set()
    for frame, page in settings.items():
        state = flow[frame]
        assert state["trainingMenu"] and not state["pauseVisible"] and not state["moveList"]
        assert state["trainingIds"] == IDS
        check_layout(page["labels"])
        if not state["trainingTools"]:
            start = state["trainingScroll"]
            labels = [item["text"] for item in page["labels"]]
            for name in names[start:start + 14]:
                assert labels.count(name) == 1, (name, labels)
                shown.add(name)
    assert shown == set(names)

    cells = [l["text"] for l in moves[750]["labels"]]
    detail = "   ·   ".join(strings["move.cancel" + key] + " F" + interval
                           for key, interval in (("Whiff", "5–12"), ("Hit", "4–12"), ("Block", "4–12")))
    assert detail in cells, cells
    for group in moves.values():
        for l in group["labels"]:
            assert l["neededWidth"] <= l["width"] + 1 and l["neededHeight"] <= l["height"] + 1, l

    # Default 236A has a two-frame authored Active phase but emits on a single frame.
    wave = strings["train.frameValue"].format(15, 1, "36F")
    assert wave in hud[390]["labels"][0]["text"] and "F39" in hud[390]["labels"][0]["text"]
    assert strings["train.airStun"] in hud[390]["labels"][1]["text"]
    for f in (360, 390, 420):
        p1, p2, status, bar = hud[f]["labels"]
        assert strings["spot.throw"] in status["text"] and strings["train.recording"] not in status["text"]
        assert strings["train.recording"] in bar["text"] and bar["lines"] == 1
        assert status["lines"] <= 3 and max(p1["height"], p2["height"]) <= 278
        assert bar["y"] + bar["height"] <= min(p1["y"], p2["y"], status["y"])

    # Godot preserves 16:9 by leaving one physical pixel outside the rendered viewport.
    assert "[WindowAudit] render=580 window=(1366, 768)" in lines
    sizes = {}
    for f in SHOTS:
        file, = path.glob(f"ui-{f:05}*.png")
        size = struct.unpack(">II", file.read_bytes()[16:24])
        assert size == ((640, 360) if f < 580 else (1365, 768) if f < 760 else (1920, 1080)), (f, size)
        sizes[file.name] = size
    legacy = legacy_menu(strings, flow[450]["pauseItems"], flow[480]["trainingRows"])
    return dict(legacy=legacy, settings=len(shown), pages=len(settings), measuredLabels=sum(len(s["labels"]) for s in settings.values()),
                wave=wave, cancel=detail, shots=sizes, devices=next(s for s in lines if s.startswith("[Input] ")))


SHOTS = [390, 450, 480, 510, 570, 630, 660, 750, 780, 810]


def run(godot, path, lang):
    profile = path / "Godot/app_userdata/NewKOF"
    profile.mkdir(parents=True)
    (profile / "settings.json").write_text(json.dumps({"language": lang}), encoding="utf-8")
    cmd = [godot, "--path", ROOT, "--minimized", "--fixed-fps", "60", "--disable-vsync", "--audio-driver", "Dummy",
           "--log-file", path / "godot.log", "--", "--ui-auto-start=training", "--frozen-default-bindings",
           "--training-spot=3", "--ui-training-guard=after", "--ui-flow-audit", "--ui-move-list-audit",
           "--ui-training-layout-audit", "--ui-initial-window=640x360", "--ui-window-size=580:1366:768",
           "--ui-window-size=760:1920:1080", "--ui-quit-frame=890", f"--ui-shot-dir={path}",
           "--ui-shot-frames=" + ",".join(map(str, SHOTS)), "--ui-mouse=525:Left:599:67",
           "--ui-mouse=550:Left:618:132", "--ui-mouse=647:Right:600:340"]
    for frame, key, *hold in [(335, "F7"), (340, "S", 6), (343, "D", 6), (346, "J", 3), (425, "F7"),
                             (438, "Escape"), (457, "Down"), (469, "Enter"), (490, "Up"), (590, "Left"),
                             (675, "Escape"), (696, "Up"), (702, "Up"), (708, "Up"), (714, "Enter"),
                             (730, "Tab"), (768, "Enter"), (795, "Enter"), (826, "Escape"), (850, "Escape")]:
        cmd.extend([f"--ui-key={frame}:down:{key}", f"--ui-key={frame + (hold or [1])[0]}:up:{key}"])
    env = dict(os.environ, APPDATA=str(path), LOCALAPPDATA=str(path), XDG_DATA_HOME=str(path))
    with (path / "console.log").open("wb") as stream:
        subprocess.run(cmd, env=env, stdout=stream, stderr=subprocess.STDOUT, cwd=ROOT, timeout=180, check=True)


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--godot", required=True, type=Path)
    parser.add_argument("--out", required=True, type=Path)
    args = parser.parse_args()
    root = args.out.resolve()
    for language in ("en", "zh_CN"):
        run(args.godot.resolve(), root / language, language)
    results = {lang: check(root / lang, lang) for lang in ("en", "zh_CN")}
    (root / "summary.json").write_text(json.dumps(results, indent=2, ensure_ascii=False), encoding="utf-8")
    print(results)
