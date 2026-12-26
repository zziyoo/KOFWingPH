"""Drive real I2 menu inputs and capture matched 2D and 3D presentation frames on Windows."""
import argparse
import hashlib
import json
import os
import re
from pathlib import Path
import subprocess

ROOT = Path(__file__).resolve().parents[2]
PICKS = {2: ("Jade", ["35EBC9", "006F67"], ["E4FFFC","B4FFF5","80FFE8","49E5CA","19C1BE","1497AC","13618E","1C3A61"]),
         8: ("Orchid", ["EA81FF","802D96"], ["FFEFFF","FFB9EA","FE84DF","DB55D9","A042D0","7131AD","412481","2B175E"])}


def presets(work):
    roster = json.loads((ROOT / "data/roster.json").read_bytes())
    for e in roster["characters"]:
        if e.get("hidden"):
            continue
        key, visual = e["fighterId"], e["visualId"]
        raw = (ROOT / f"data/palettes/{visual}.json").read_bytes()
        folder = work / "Godot/app_userdata/NewKOF/palettes/v1" / hashlib.sha256(key.encode()).hexdigest()
        folder.mkdir(parents=True, exist_ok=True)
        for slot, (name, vest, wave) in PICKS.items():
            changes = {}
            for bank in json.loads(raw)["banks"]:
                if bank["id"] in ("body", "wave"):
                    ramp = wave if bank["effect"] else vest
                    changes[bank["id"]] = {str(k): "#" + rgb for k, rgb in zip(bank["groups"][0]["indices"], ramp)}
            preset = dict(schemaVersion=1, fighterId=key, visualId=visual, name=name,
                          resourceVersion=hashlib.sha256(raw).hexdigest(), changes=changes)
            (folder / f"{slot}.json").write_text(json.dumps(preset), encoding="utf-8")


def capture(godot, out, stage, mode, case, method, config, extra=()):
    out = Path(out).resolve()
    if stage == "tower" and mode == "training":
        raise ValueError("The tower belongs to the competitive stage list")
    if (case == "switch" and (mode, stage) != ("training", "alley") or
            (case == "handoff") != (mode == "team") or
            case in ("guard", "reverse", "ko") and mode != "duel"):
        raise ValueError("Use training/alley for switch, team for handoff and duel for guard, reverse or KO")
    if ROOT == out or ROOT in out.parents:
        raise ValueError("Use an empty external evidence directory")
    out.mkdir(parents=True, exist_ok=False)
    work = out / "profile"
    presets(work)
    args = ["--ui-initial-window=1280x720", "--visual-audit", "--ui-palette-audit",
            "--training-step-audit", "--combat-visual-audit", "--ui-logic", f"--ui-shot-dir={out}", *extra]
    def tap(t, keys):
        for key in keys.split():
            args.extend([f"--ui-key={t}:down:{key}", f"--ui-key={t+1}:up:{key}"])
    practice = mode == "training"
    taps = {12:"Enter", 24:"S", 33:"S", 42:"S", 51:"Enter", 65:"P", 76:"J", 86:"A", 96:"O", 106:"J"} if practice else {
        12:"Enter", 24:"Enter", 46:"Left", 60:"P L", 76:"J Comma"}
    if mode == "team":
        taps = {12:"Enter",24:"S",36:"S",48:"Enter",60:"Left",72:"P L",84:"S Down",
                95:"A",103:"O Apostrophe",112:"S Down",121:"Left",137:"J Comma"}
        args += ["--ui-round-time=1"]
    for t, key in taps.items():
        tap(t,key)
    # In the full carousel the 2D tower is the duel/team default. The next
    # stop is Underground Lab, followed by the sorted stage3d-*.json entries.
    if stage != "tower":
        times = {"team": (152,161,170,178), "training": (120,129,135), "duel": (98,106,115,124)}
        count = (1 if practice else 2) + ("alley","forest","third-heights").index(stage)
        for frame in times[mode][:count]:
            tap(frame, "D")
    tap(184 if mode == "team" else 140,"Enter")
    if config != "off":
        path = config if isinstance(config, Path) else ROOT / f"tests/CombatVisuals/{config}.json"
        args.append(f"--combat-visuals={path.resolve()}")
    steps = "10:down:S 13:down:D 16:up:S 17:down:J 21:up:D 21:up:J"
    end = 536
    shots = [10,31,*range(34,82),100,120]
    if case != "normal":
        shots = [30,36,37,40,43,45,48,54,60,65,67,75,85,115]
    if case == "brief":
        shots = [30,37,40,43,45,48,51,60,67,75]
    if case == "switch":
        for frame,key in {368:"F3",389:"F10",395:"F10",402:"F3",410:"Escape",
                          424:"S",433:"S",442:"S",451:"Enter",470:"J",485:"J",
                          500:"D",507:"D",515:"Enter"}.items():
            tap(frame,key)
        args += ["--ui-shot-frames=372,381,391,398,412,458,497,528,698,720,740,757,776,790"]
        end = 855
    if mode == "team":
        steps = ""
        end = 1255
        args += ["--ui-shot-frames=132,203,390,428,702,733,1010,1055,1210"]
        shots = [13,45]
    if case == "guard":
        steps += " 39:down:Right 65:up:Right"
    elif case == "ko":
        args += ["--hp=1"]
        end = 800
        shots += [135,150]
        args += ['--ui-shot-frames=392,440,521,596,645,712,756']
    elif case == "reverse":
        steps = "10:down:Down 13:down:Left 16:up:Down 17:down:Comma 21:up:Left 21:up:Comma"
    elif case == "reduced":
        args += ["--reduce-combat-flashes"]
    elif case == "jump":
        steps += " 90:down:S 93:up:S 94:down:D 94:down:W 101:up:W 102:up:D"
        shots += list(range(95,131,3))
    for step in steps.split():
        args.append("--ui-logic-key="+step)
    args += [f"--ui-quit-frame={end}", "--ui-shot-logic="+",".join(map(str,shots))]
    exported = godot.name.lower() == "newkof.exe"
    engine = [str(godot.resolve())] if exported else [str(godot.resolve()), "--path", str(ROOT)]
    cmd = [*engine, "--rendering-method", method, "--disable-vsync", "--audio-driver",
           "Dummy", "--fixed-fps", "60", "--log-file", str(out / "engine.log"), "--", *args]
    (out / "command.json").write_text(json.dumps(cmd,indent=2))
    with (out / "output.log").open("wb") as log:
        subprocess.run(cmd, cwd=godot.resolve().parent if exported else ROOT, check=True, timeout=360, stdout=log, stderr=subprocess.STDOUT,
                       env=dict(os.environ, APPDATA=str(work), LOCALAPPDATA=str(work)))
    if exported:
        (out / "output.log").write_bytes((out / "engine.log").read_bytes())
    log = (out / "output.log").read_text(encoding="utf-8",errors="replace")
    assert "ERROR:" not in log and "Exception:" not in log and "sidecar ignored" not in log, out
    assert "[Palette] P1 member=0 fighter=TerryStrongRisingTackle slot=2" in log, out
    assert "[Palette] P2 member=0 fighter=TerryStrongRisingTackle slot=8" in log, out
    expected = "wing-twin-dragon-tower" if stage == "tower" else f"stage3d-{stage}"
    assert f"[MvpStage] id={expected} " in log and "[VisualAudit]" in log, out
    assert (f"[Stage3D] id={expected} " in log) == (stage != "tower"), out
    assert "using 2D fallback" not in log and "[BlendEffect]" not in log, out
    renderer = "Vulkan " if method == "forward_plus" else "OpenGL API "
    assert renderer in log, out
    # A focus change can release a held direction even when the input schedule
    # itself is complete. Reject a run that produced a different move.
    if mode == "team":
        assert re.findall(r"\[Palette\] P\d .* slot=(\d+)", log) == ["2","8","8","2","0","0"], out
        assert "[MvpScreen] Results" in log, out
    elif case == "guard":
        assert "Type = ProjectileBlocked" in log and "move=TerryPowerWave1020 age=" not in log, out
    else:
        victim = 0 if case == "reverse" else 1
        assert f"Type = ProjectileHit, SourceFighterId = {1-victim}, TargetFighterId = {victim}, MoveId = TerryPowerWave1020" in log, out
        if config != "off":
            assert re.search(rf"seat={victim} .*move=TerryPowerWave1020 age=0 ", log), out
            assert not re.search(rf"seat={1-victim} .*move=TerryPowerWave1020 age=", log), out
            if case == "jump":
                assert "ghosts=3" in log, out
            if case == "ko":
                assert "ko=True" in log and "[CombatVisual] scope=2" in log, out
        if case == "switch":
            assert "[Stage3D] id=stage3d-forest" in log and log.count("single=True") == 2, out


if __name__ == "__main__":
    p = argparse.ArgumentParser()
    p.add_argument("godot",type=Path)
    p.add_argument("output",type=Path)
    p.add_argument("stage",choices=["tower","alley","forest","third-heights"])
    p.add_argument("mode",choices=["training","duel","team"])
    p.add_argument("case", choices=["normal","guard","ko","reverse","jump","switch","handoff","reduced","brief"])
    p.add_argument("config", choices=["off","body","ember","violet"])
    p.add_argument("--gl",action="store_true")
    a=p.parse_args()
    capture(a.godot,a.output,a.stage,a.mode,a.case,"gl_compatibility" if a.gl else "forward_plus",a.config)
