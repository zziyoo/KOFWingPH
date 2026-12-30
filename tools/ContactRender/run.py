"""Controlled Linux run. Use the isolated synthetic overlay described in README.md."""
import argparse
import hashlib
import json
import os
from pathlib import Path
import subprocess

import numpy as np
from PIL import Image


def capture(args, mode):
    folder = (args.output / args.api / mode).resolve()
    folder.mkdir(parents=True)
    settings = folder / "user/godot/app_userdata/NewKOF/settings.json"
    settings.parent.mkdir(parents=True)
    config = dict(schemaVersion=1, windowWidth=640, windowHeight=360)
    if mode == "on":
        config.update(runBlurPercent=100, hyperJumpBlurPercent=100)
    settings.write_text(json.dumps(config))
    video = ["--headless"] if args.api == "headless" else ["--rendering-method", args.api, "--disable-vsync"]
    command = [args.engine, "--path", ".", *video, "--audio-driver", "Dummy", "--fixed-fps", "60",
               "res://tools/ContactRender/ContactRenderProbe.tscn", "--", "--ui-auto-start=training",
               "--ui-auto-stage=interactive-training", "--ui-initial-window=640x360", "--ui-quit-frame=3000",
               "--combat-visuals=res://tests/CombatVisuals/ember.json", "--out=" + str(folder)]
    if mode == "cold":
        command.append("--no-first-move-warmup")
    log = folder / "engine.log"
    with log.open("wb") as stream:
        result = subprocess.run(command, env=dict(os.environ, XDG_DATA_HOME=str(folder / "user")),
                                stdout=stream, stderr=subprocess.STDOUT, timeout=720)
    trace = log.read_text()
    if result.returncode or "ERROR:" in trace or "CONTACT_RENDER rows=" not in trace:
        raise RuntimeError(f"{log}\n{trace[-1500:]}")
    data = json.loads((folder / "result.json").read_bytes())
    rows = data["rows"]
    if args.api != "headless":
        assert data["renderer"] == args.api and len(list(folder.glob("*.png"))) == 99
    assert len(rows) == len({r["id"] for r in rows}) == 203 and not data["errors"]
    assert bool(any(r["blur"] for r in rows)) == (mode == "on")
    print(folder, data["renderer"], data["adapter"], len(rows), "rows", flush=True)


def read_rgb(path):
    with Image.open(path) as image:
        assert image.size == (1280, 720), path
        return np.asarray(image.convert("RGB"))


def check_projectiles(folder):
    # The synthetic Orb uses the asymmetric amber polygon. Its centroid
    # is shifted toward the tip even on the first reflected frame.
    def amber(image):
        return np.nonzero((abs(image.astype(int) - [255, 188, 91]) <= 2).all(axis=2))[1]

    for key in ("0-birth-0", "0-birth-1", "0-birth-1-hold", "1-repeat-1",
                "1-repeat-11", "8-birth-0", "8-birth-1"):
        image = read_rgb(folder / (key + ".png"))
        assert not len(amber(image)), key
        white = (image[451:510, 610:670] > 240).all(axis=2).sum()
        assert (white > 150) == (key.endswith("-1") or key.endswith("-hold")), key
    for index, facing in ((2, 1), (3, -1)):
        for frame in (25, 26, 32):
            path = folder / f"{index}-reflect-{frame}.png"
            x = amber(read_rgb(path))
            assert len(x) > 1500 and x.max() - x.min() < 110, path
            direction = -facing if frame == 26 else facing
            assert direction * (x.mean() - (x.min() + x.max()) / 2) > 1, path


def compare(output, api):
    base = output / api

    def load(mode):
        data = json.loads((base / mode / "result.json").read_bytes())
        rows = data["rows"]
        assert not data["errors"] and len(rows) == len({r["id"] for r in rows}) == 203, mode
        if api != "headless":
            assert data["renderer"] == api, (mode, data["renderer"])
        return rows

    reference = load("off")
    assert load("cold") == reference
    active = load("on")
    assert [dict(row, blur=None) for row in active] == reference
    # e94c8ed, before the presentation-only training fix. Also catches drift
    # shared by all three switches, including a change to the core snapshots.
    digest = hashlib.sha256(b"".join(bytes.fromhex(row["digest"]) for row in reference)).hexdigest()
    assert digest == "979d3ec10ba3df6f580e110fa34c143b82e165155e7154441ba64fc94b34a29e", digest
    assert any(r["action"] == "RunStop" and not r["blur"] for r in active)
    for label in ("run", "jump"):
        assert any(label in r["id"] and r["blur"] and r["shots"] for r in active)
    assert any(r["blur"] and r["ghosts"] and r["shots"] for r in active)
    assert [r["id"] for r in active if r["blur"]] == [
        "6-run-11", *(f"6-run-{i}" for i in range(13, 22)), *(f"7-jump-{i}" for i in range(9, 20))]
    if api == "headless":
        return
    check_projectiles(base / "off")
    images = {f.name for f in (base / "off").glob("*.png")}
    assert len(images) == 99
    for mode in ("cold", "on"):
        assert {f.name for f in (base / mode).glob("*.png")} == images
    changed = set()
    pixels = 0
    for row in active:
        filename = row["id"] + ".png"
        if filename not in images:
            assert not row["blur"]
            continue
        original_file = base / "off" / filename
        assert original_file.read_bytes() == (base / "cold" / filename).read_bytes(), filename
        original, on = read_rgb(original_file), read_rgb(base / "on" / filename)
        y, x = np.nonzero(np.any(original != on, axis=2))
        if not len(y):
            assert original_file.read_bytes() == (base / "on" / filename).read_bytes(), filename
            continue
        assert row["blur"], filename
        x0, y0, x1, y1 = row["blur"]
        # Only the transformed shutter quad may differ. The bars and the
        # bottom training meter are outside the test fighter's motion path.
        assert x.min() >= x0 and x.max() < x1 and y.min() >= y0 and y.max() < y1, filename
        assert y.min() >= 166 and y.max() < 650, filename
        # The jumper passes behind the translucent training panel. Its
        # background can change, but the text and the projectile must not.
        panel = ((x < 388) | (x >= 892)) & (y < 446)
        for frame in (original, on):
            delta_pixels = frame[y, x].astype(int)
            assert not (delta_pixels[panel] > 110).any(), filename
            assert not (abs(delta_pixels - [255, 188, 91]) <= 2).all(axis=1).any(), filename
        changed.add(row["id"])
        pixels += len(y)
    assert changed == {r["id"] for r in active if r["blur"]}
    assert any(r["id"] in changed and r["ghosts"] and r["shots"] for r in active)
    print(api, len(images), "frames", len(changed), "local differences", pixels, "changed pixels")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("engine")
    parser.add_argument("output", type=Path)
    parser.add_argument("api", choices=["headless", "gl_compatibility", "forward_plus"])
    parser.add_argument("modes", nargs="+", choices=["off", "cold", "on", "compare"])
    options = parser.parse_args()
    for item in options.modes:
        if item == "compare":
            compare(options.output, options.api)
        else:
            capture(options, item)
