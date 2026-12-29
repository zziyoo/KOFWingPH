"""Launch the same probe in a fresh Linux Godot data directory per mode."""
from pathlib import Path
import argparse
import json
import os
import subprocess


def capture(engine, dst, renderer, run, jump, palette=True, checks=False, language=None, ember=True):
    folder = dst.resolve()
    folder.mkdir(parents=True)
    user = folder / "user"
    settings = user / "godot/app_userdata/NewKOF/settings.json"
    settings.parent.mkdir(parents=True)
    values = {"schemaVersion": 1, "windowWidth": 640, "windowHeight": 360}
    if run is not None:
        values.update(runBlurPercent=run, hyperJumpBlurPercent=jump)
    if language:
        values.update(language=language, hyperJumpBlurPercent="bad")
    settings.write_text(json.dumps(values))
    render = ["--headless"] if renderer == "headless" else ["--rendering-method", renderer, "--disable-vsync"]
    cmd = [engine, "--path", ".", *render, "--audio-driver", "Dummy", "--fixed-fps", "60",
           "res://tools/MotionBlur/MotionProbe.tscn", "--", "--ui-auto-start=pvp",
           "--ui-auto-stage=wing-twin-dragon-tower", "--ui-initial-window=640x360",
           "--ui-quit-frame=300000", "--out=" + str(folder)]
    if ember:
        cmd.append("--combat-visuals=res://tests/CombatVisuals/ember.json")
    if palette:
        cmd.append("--test-palette")
    if checks:
        cmd.append("--check-motion")
    if language:
        cmd = cmd[:cmd.index("res://tools/MotionBlur/MotionProbe.tscn")] + [
            "res://tools/MotionBlur/MenuProbe.tscn", "--", "--out=" + str(folder)]
    with (folder / "engine.log").open("wb") as log:
        subprocess.run(cmd, env=dict(os.environ, XDG_DATA_HOME=str(user)), timeout=150,
                       check=True, stdout=log, stderr=subprocess.STDOUT)
    trace = (folder / "engine.log").read_text()
    if "ERROR:" in trace or (checks and "[MotionChecks] PASS" not in trace):
        raise RuntimeError(folder / "engine.log")
    if language:
        if "[MotionMenu] PASS" not in trace or not (folder / "settings.png").is_file():
            raise RuntimeError(folder / "engine.log")
        print(dst, "PASS", flush=True)
        return
    d = json.loads((folder / "result.json").read_bytes())
    print(dst, d["run"], len(d["images"]), sum(r["active"] for r in d["rows"]), flush=True)


if __name__ == "__main__":
    p = argparse.ArgumentParser(description=__doc__)
    p.add_argument("engine")
    p.add_argument("out", type=Path)
    p.add_argument("renderer", choices=["forward_plus", "gl_compatibility", "headless"])
    p.add_argument("modes", nargs="+", choices=["base", "off", "on", "run", "jump", "low", "zero", "en", "zh_CN"])
    p.add_argument("--no-palette", action="store_true")
    p.add_argument("--check-motion", action="store_true")
    p.add_argument("--no-sidecar", action="store_true")
    args = p.parse_args()
    controls = dict(base=(None, None), off=(None, None), on=(100, 100), run=(100, 0),
                    jump=(0, 100), low=(30, 30), zero=(0, 0))
    for mode in args.modes:
        language = mode if mode in ("en", "zh_CN") else None
        if language and (args.renderer == "headless" or args.check_motion):
            p.error("settings capture needs a renderer without --check-motion")
        capture(args.engine, args.out / args.renderer / mode, args.renderer,
                *controls.get(mode, (None, None)), palette=not args.no_palette,
                checks=args.check_motion, language=language, ember=not args.no_sidecar)
