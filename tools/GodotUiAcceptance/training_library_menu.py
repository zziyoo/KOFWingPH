"""Check both languages, mouse navigation and a full, scrollable recording list."""
import argparse
import json
import os
from pathlib import Path
import subprocess
import sys

from training_layout import ROOT, IDS, check_layout, legacy_menu


def run(godot, folder, lang):
    folder.mkdir(parents=True)
    profile = folder / ("APPDATA/Godot" if sys.platform == "win32" else "XDG_DATA_HOME/godot") / "app_userdata/NewKOF"
    recordings = profile / "training_recordings"
    recordings.mkdir(parents=True)
    (profile / "settings.json").write_text(json.dumps({"language": lang}), encoding="utf8")
    names = [f"{i:02}" + ("W" if lang == "en" else "录") * 22 for i in range(10)]
    for name in names:
        (recordings / (name + ".json")).write_bytes(b'{"schemaVersion":0}')
    env = {**os.environ, **{k: str(folder / k) for k in ("APPDATA", "LOCALAPPDATA", "XDG_DATA_HOME",
                                                        "XDG_CACHE_HOME", "XDG_CONFIG_HOME")}}
    command = [godot, "--headless", "--path", ROOT, "--fixed-fps", "60", "--log-file", folder / "engine.log",
               "--", "--no-preload", "--ui-auto-start=training", "--frozen-default-bindings",
               "--ui-flow-audit", "--ui-training-layout-audit", "--ui-quit-frame=780"]
    for t, key in [(375, "F7"), (410, "F7"), (425, "Escape"), (452, "Down"), (462, "Enter"),
                   (550, "F7"), (560, "F10"), (645, "Tab"), (668, "Right"), (680, "F11"), (695, "Up"),
                   (735, "Escape")]:
        command.extend([f"--ui-key={t}:down:{key}", f"--ui-key={t + 1}:up:{key}"])
    # Click the tab, "Save as", Cancel and Back. Select the last file on the
    # second visit, this time from an empty slot, to trigger version validation.
    for t, x, y in [(488, 850, 65), (525, 500, 169), (580, 755, 416), (615, 943, 68), (706, 600, 559)]:
        command.append(f"--ui-mouse={t}:Left:{x}:{y}")
    with (folder / "console.log").open("wb") as stream:
        subprocess.run(command, cwd=ROOT, env=env, stdout=stream, stderr=subprocess.STDOUT, check=True, timeout=300)
    lines = (folder / "engine.log").read_text(encoding="utf-8-sig").splitlines()
    assert not [s for s in lines if "ERROR:" in s or "Exception:" in s]

    def events(tag):
        return {r["render"]: r for s in lines if s.startswith(tag) for r in [json.loads(s[len(tag):])]}

    flow = events("[FlowAudit] ")
    labels = {t: entry["labels"] for t, entry in events("[TrainingLayout] ").items()}
    strings = json.loads((ROOT / f"data/localization/{lang}.json").read_bytes())
    for page in labels.values():
        check_layout(page)
    assert flow[480]["trainingIds"] == IDS and len(IDS) == 22
    legacy = legacy_menu(strings, flow[450]["pauseItems"], flow[480]["trainingRows"])
    for t in range(450, 751, 30):
        s = flow[t]
        assert s["paused"] and s["logic"] == flow[450]["logic"], s
        assert (s["slot"], s["recordFrames"]) == ((0, 35) if t < 668 else (1, 0)), s
        assert not s["recording"] and not s["playing"]
    for t, key in [(480, "tab"), (510, "title"), (540, "name"), (570, "name"), (600, "save"),
                   (630, "tab"), (660, "tab"), (690, "title"), (720, "Version"), (750, "tab")]:
        assert strings["library." + key] in [item["text"] for item in labels[t]], (lang, t, key)
    assert not flow[630]["trainingTools"] and flow[660]["trainingTools"] and flow[750]["trainingTools"]
    for t, expected in [(510, names[:8]), (720, names[-8:])]:
        assert [l["text"] for l in labels[t] if l["text"] in names] == expected
    assert len(list(recordings.iterdir())) == len(names)
    assert all(p.read_bytes() == b'{"schemaVersion":0}' for p in recordings.iterdir())
    return dict(legacy=len(legacy), settings=len(IDS), pages=len(labels), labels=sum(map(len, labels.values())),
                unchangedFiles=len(names), pausedFrame=flow[450]["logic"])


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--godot", type=Path, required=True)
    parser.add_argument("--out", type=Path, required=True)
    args = parser.parse_args()
    if sys.platform not in ("win32", "linux"):
        raise SystemExit("Use an isolated profile on Linux or Windows.")
    result = {lang: run(args.godot.resolve(), args.out.resolve() / lang, lang) for lang in ("en", "zh_CN")}
    (args.out / "summary.json").write_text(json.dumps(result, indent=2) + "\n", encoding="utf8")
    print(result)
