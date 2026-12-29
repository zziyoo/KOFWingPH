"""Exercise compact cancellation rows in the real bilingual pause menu, without art."""
import argparse
import json
import os
from pathlib import Path
import subprocess
import sys

from frame_step import ROOT


def run(godot, folder, language, rb2):
    folder.mkdir(parents=True)
    env = dict(os.environ, **{key: str(folder / key) for key in
               ("APPDATA", "LOCALAPPDATA", "XDG_DATA_HOME", "XDG_CONFIG_HOME", "XDG_CACHE_HOME")})
    profile = folder / ("APPDATA/Godot" if sys.platform == "win32" else "XDG_DATA_HOME/godot") / "app_userdata/NewKOF"
    profile.mkdir(parents=True)
    (profile / "settings.json").write_text(json.dumps({"language": language}), encoding="utf8")
    args = [str(godot), "--headless", "--path", str(ROOT), "--fixed-fps", "60",
            "--log-file", str(folder / "engine.log"), "--", "--ui-auto-start=training",
            "--no-preload", "--frozen-default-bindings", "--ui-flow-audit", "--ui-move-list-audit",
            "--ui-quit-frame=840"]
    if rb2:
        args.append("--ui-rb2-p1")
    # Open the pause list. Inspect near A, jumping A and far C, then switch
    # seats with the jumping A details expanded and return to the saved cursor.
    keys = [(405, "Escape"), (415, "Up"), (425, "Up"), (435, "Enter"),
            (460, "Tab"), (490, "Tab"), (496, "Down"), (502, "Down"), (508, "Down"), (520, "Tab"),
            (550, "Tab"), *((555 + i * 5, "Down") for i in range(6)), (590, "Tab"),
            (613, "Enter"), (640, "Tab"), (670, "Tab"), (676, "Down"), (682, "Down"),
            (688, "Down"), (700, "Tab"), (730, "Enter"), (765, "Escape"), (801, "Escape")]
    for frame, key in keys:
        args.extend([f"--ui-key={frame}:down:{key}", f"--ui-key={frame + 1}:up:{key}"])
    with (folder / "console.log").open("wb") as stream:
        subprocess.run(args, cwd=ROOT, env=env, stdout=stream, stderr=subprocess.STDOUT, check=True, timeout=300)


def check(folder, language, rb2):
    text = (folder / "engine.log").read_text(encoding="utf-8-sig")
    errors = [line for line in text.splitlines() if "ERROR:" in line or "Exception:" in line]
    assert not errors, errors[:4]
    strings = json.loads((ROOT / f"data/localization/{language}.json").read_bytes())

    def events(tag):
        return {s["render"]: s for line in text.splitlines() if line.startswith(tag)
                for s in [json.loads(line[len(tag):])]}

    flow = events("[FlowAudit] ")
    tables = events("[MoveListAudit] ")
    assert all(flow[t]["paused"] and flow[t]["logic"] == flow[450]["logic"] for t in tables)
    assert flow[780]["pauseVisible"] and not flow[840]["paused"]
    assert flow[450]["p1"] == "TerryStrongRisingTackle" + ("Mode1" if rb2 else "")
    assert flow[450]["p2"] == "TerryStrongRisingTackleMode2"
    for page in tables.values():
        for label in page["labels"]:
            assert label["neededWidth"] <= label["width"] + 1, label
            assert label["neededHeight"] <= label["height"] + 1, label
    assert not flow[450]["moveExpanded"] and not flow[630]["moveExpanded"]
    assert flow[750]["moveExpanded"] == flow[600]["moveExpanded"]
    assert flow[750]["moveOffset"] == flow[600]["moveOffset"]
    checked = []
    for t, move, column, intervals in [
        (480, "TerryStandLightPunch205", "4–12", ["F5–12", "F4–12", "F4–12"]),
        (540, "TerryAirLightPunch600", "—", []),
        (600, "TerryStandHeavyPunch210", "6–30", ["—", "F6–30", "F6–30"]),
        (660, "TerryStandLightPunch205", "4–12", ["F5–12", "F4–12", "F4–12"]),
        (720, "TerryAirLightPunch600", "—", []),
    ]:
        state, labels = flow[t], tables[t]["labels"]
        assert state["moveSeat"] == int(t >= 660) and state["moveExpanded"] == [move], state
        header, = [l for l in labels if l["text"] == strings["move.col.cancel"]]
        marker, = [l for l in labels if l["text"] == "−"]
        cell, = [l for l in labels if l["x"] == header["x"] and l["y"] == marker["y"]]
        assert cell["text"] == column, cell
        texts = [l["text"] for l in labels]
        assert strings["move.detail.time"] in texts, texts
        if intervals:
            expected = "   ·   ".join(strings["move.cancel" + key] + " " + interval for key, interval
                                      in zip(("Whiff", "Hit", "Block"), intervals, strict=True))
            assert strings["move.detail.cancel"] in texts and expected in texts, texts
        else:
            assert strings["move.cond.air"] in texts, texts
            assert strings["move.detail.cancel"] not in texts, (language, move, "redundant empty cancel row")
        checked.append(dict(seat=state["moveSeat"], move=move, column=column, windows=intervals))
    return dict(fighters=[flow[450]["p1"], flow[450]["p2"]], rows=checked,
                measuredLabels=sum(len(page["labels"]) for page in tables.values()))


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--godot", type=Path, required=True)
    parser.add_argument("--out", type=Path, required=True)
    args = parser.parse_args()
    if sys.platform not in ("linux", "win32"):
        parser.error("Requires isolated Linux or Windows Godot user data")
    out = args.out.resolve()
    out.mkdir(parents=True)
    results = {}
    for language, rb2 in [("zh_CN", False), ("en", True)]:
        run(args.godot.resolve(), out / language, language, rb2)
        results[language] = check(out / language, language, rb2)
    (out / "summary.json").write_text(json.dumps(results, indent=2) + "\n", encoding="utf8")
    print(results)


if __name__ == "__main__":
    main()
