"""Actual Linux Godot shell test with two independently provided data formats.

The imported-data argument is an authorized local wingph-imports directory;
it is copied only to an isolated temporary profile and never committed.
The ordinary mod is produced by the synthetic example tool. No raw role package
or audio is needed. Run against an already built/imported project.
"""
import argparse
import json
import os
from pathlib import Path
import shutil
import subprocess
import sys
import tempfile

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "tools"))
from external_resources import example


def tap(frame, key):
    return [f"--ui-key={frame}:down:{key}", f"--ui-key={frame+1}:up:{key}"]


def events(text, name):
    prefix = f"[{name}] "
    return [json.loads(line[len(prefix):]) for line in text.splitlines() if line.startswith(prefix)]


def run(opts):
    opts.out.mkdir(parents=True, exist_ok=True)
    if not opts.imported_data.is_dir() or any(p.is_symlink() for p in opts.imported_data.rglob("*")):
        raise ValueError("Use a local imported catalog without symbolic links")
    entries = json.loads((opts.imported_data / "imported-roster.json").read_text(encoding="utf8"))["characters"]
    with tempfile.TemporaryDirectory(prefix="wingph-combined-") as root:
        base = Path(root)
        both = base / "both"
        empty = base / "empty"
        profile = both / "godot/app_userdata/NewKOF"
        example(profile / "mods/signal-demo")
        shutil.copytree(opts.imported_data, profile / "wingph-imports")
        (empty / "godot/app_userdata/NewKOF").mkdir(parents=True)
        def boot(name, data, flags=(), expected=0, frames=1800):
            env = dict(os.environ, HOME=str(base), XDG_CONFIG_HOME=str(base / "config"),
                       XDG_CACHE_HOME=str(base / "cache"), XDG_DATA_HOME=str(data))
            command = [str(opts.godot), "--headless", "--path", str(opts.project),
                       "--fixed-fps", "60", "--quit-after", str(frames), "--", *flags]
            result = subprocess.run(command, env=env, cwd=opts.project,
                                    stdout=subprocess.PIPE, stderr=subprocess.STDOUT,
                                    text=True, errors="replace", timeout=150)
            text = result.stdout
            (opts.out / (name+".log")).write_text(text, encoding="utf8")
            assert result.returncode == expected, (name, result.returncode, text[-4000:])
            assert not any(x.startswith(("ERROR:", "SCRIPT ERROR:", "Unhandled exception"))
                           for x in text.splitlines()), (name,text[-3000:])
            return text

        no_pack = boot("empty", empty, ["--ui-imported-smoke"])
        assert "IMPORTED SHELL NO-PACK PASS" in no_pack and "[ImportedRoster] entries=" not in no_pack
        smoke = boot("both", both, ["--ui-imported-smoke"])
        assert "accepted id=signal-demo" in smoke
        assert f"IMPORTED SHELL PASS entries={len(entries)}" in smoke
        assert smoke.count("IMPORTED SHELL PAIR PASS") == len(entries)
        off = boot("disabled", both, ["--no-mods", "--ui-imported-smoke"])
        assert "policy=disabled packs=0" in off and "IMPORTED SHELL NO-PACK PASS" in off
        assert "[ImportedRoster]" not in off and "signal-demo" not in off

        # Normal menu edges: resources -> main -> standard character picker -> main
        # -> offline network diagnostics -> main; keep all three destinations reachable.
        keys = [*tap(12,"Enter"), *tap(24,"Right"), *tap(50,"Escape"),
                *tap(110,"Enter"),
                *tap(150,"Escape"), *tap(190,"Up"), *tap(210,"Up"),
                *tap(230,"Enter"), *tap(260,"Escape")]
        text = boot("menus",both,["--ui-flow-audit","--ui-menu-audit","--ui-quit-frame=300",*keys])
        states = {r["render"]:r for r in events(text,"FlowAudit")}
        assert states[30]["screen"] == "ResourcePacks"
        assert states[120]["screen"] == "CharacterSelect" and states[120]["count"] == len(entries)
        assert states[180]["screen"] == "MainMenu"
        assert states[240]["screen"] == "Network" and states[240]["netStatus"] == "empty"
        assert states[270]["screen"] == "MainMenu"
        for group in events(text,"MenuAudit"):
            for row in group["labels"]:
                assert row["neededWidth"] <= row["width"]+1 and row["neededHeight"] <= row["height"]+1, row
                assert 0 <= row["x"] <= 1281-row["width"] and 0 <= row["y"] <= 721-row["height"], row

        # From the standard menu enter the real friend-room setup; the
        # headless transition probe never opens a socket and returns to a fresh
        # shell, proving both optional catalogs survive the ordinary round trip.
        netkeys = [*tap(12,"Enter"), *tap(24,"Right"), *tap(50,"Escape"),
                   *tap(70,"Up"), *tap(100,"Up"), *tap(110,"Enter"),
                   *tap(135,"Up"), *tap(155,"Enter")]
        entry = boot("net-menu",both,["--ui-flow-audit","--ui-net-menu-probe",
                    "--ui-quit-frame=350",*netkeys])
        assert "[NetMenu] entered delay=2 window=8 transport=Redundant" in entry
        assert "[NetMenu] back to shell" in entry
        assert entry.count("packs=1 rejected=0") >= 2
        assert "[LAN] bound" not in entry

        # Standard imported practice and old training timeline both work
        # when both resource catalogs are present.
        practice = boot("source-practice", both, ["--ui-imported-practice-smoke"], frames=3000)
        assert f"IMPORTED PRACTICE PASS entries={len(entries)}" in practice
        assert practice.count("IMPORTED PRACTICE PAIR PASS") == len(entries)
        # Direct the legacy training acceptance through the visible Tab toggle.
        capacity = boot("capacity", both, ["--ui-flow-audit", "--no-preload",
                        "--ui-auto-start=training", "--ui-auto-original-roster", "--training-spot=3",
                        "--ui-quit-frame=1320", *tap(1010,"F3"), *tap(1040,"F12"),
                        *tap(1070,"Home"), *tap(1100,"End"),
                        *tap(1160,"Escape"), *tap(1220,"F10")])
        samples = {r["render"]:r for r in events(capacity,"FlowAudit")}
        live = samples[1020]["logic"]
        assert samples[1020]["reviewCount"]==600 and samples[1020]["framePaused"]
        assert samples[1080]["reviewFrame"]==live-600 and samples[1110]["reviewFrame"]==live-1
        assert samples[1080]["reviewVerified"] and samples[1110]["reviewVerified"]
        assert samples[1170]["logic"]==live and not samples[1170]["review"]
        assert samples[1230]["logic"]==live+1

        locked = boot("tournament",both,["--tournament"],frames=150)
        assert "policy=tournament packs=0" in locked and "[ImportedRoster]" not in locked and "signal-demo" not in locked
        refused = boot("tournament-override",both,["--tournament",f"--ui-imported-data={opts.imported_data}"],expected=2,frames=120)
        assert "refusing startup" in refused and "[ImportedRoster]" not in refused
        print(json.dumps(dict(verified_imported_roles=len(entries), ordinary_mod=True,
                            no_pack=True, no_mods=True, menu_coexistence=True, capacity=600,
                            tournament_ignores_both=True),ensure_ascii=False),flush=True)


if __name__ == "__main__":
    p=argparse.ArgumentParser(description=__doc__)
    p.add_argument("--godot",type=Path,required=True)
    p.add_argument("--project",type=Path,required=True)
    p.add_argument("--imported-data",type=Path,required=True)
    p.add_argument("--out",type=Path,required=True)
    opts=p.parse_args()
    opts.godot=opts.godot.resolve()
    opts.project=opts.project.resolve()
    opts.imported_data=opts.imported_data.resolve()
    run(opts)
