"""Make a fresh 1-second v1 recording with the specified built b988f8d project."""
import argparse
from hashlib import sha256
import json
from pathlib import Path
import subprocess
import sys
from tempfile import TemporaryDirectory

ROOT = Path(__file__).resolve().parents[3]
sys.path.insert(0, str(ROOT / "tools/GodotUiAcceptance"))
import local_match_replay as game
from local_match_compatibility import decode


def run(engine, project, dll, out):
    game.ROOT = project
    ids = ("ContactGroupExample", "R17EditorExample")
    config = out / "roster.json"
    roster = [dict(fighterId=name, displayName=name, subtitle="Public synthetic", mode="Default",
                   fighterPath=(ROOT / "docs/examples" / (name + ".fighter.json")).as_posix(),
                   portrait="res://icon.svg", fullBody="res://icon.svg", visualId=name) for name in ids]
    config.write_text(json.dumps(dict(schemaVersion=1, characters=roster)), encoding="utf8")
    menu = [(12, "Enter"), (40, "Enter"), (76, "J"), (97, "Comma"), (125, "F7"), (160, "Enter"), (1170, "F7")]
    moves = [(22, "D", 27), (22, "Left", 27), (53, "U", 2), (65, "U", 2)]
    flags = ["--ui-roster=" + str(config), "--ui-rounds=2", "--match-time=1", "--ui-round-time=1",
             "--ui-quit-frame=1250", *game.keys(menu), *game.keys(moves, "ui-logic-key")]
    folder, log, flow = game.launch(engine, out, "record", flags, "en")
    assert folder.is_relative_to(out)
    path, = folder.glob("*.nkmr")  # only this new, temporary synthetic profile
    raw = path.read_bytes()
    digest = sha256(raw).hexdigest()
    assert digest == "fc8a0be9620f5a9de997203361bb1e4e259c98a2c0f23090aa9f758c9e3123f2"
    events = game.steps(log)
    actual, setup, seed, seconds, buffer = decode(raw, events)
    assert actual == (*ids, "wing-twin-dragon-tower") and (seed, seconds, buffer) == (1337, 1, 255)
    assert flow[1200]["matchSaved"] and flow[1200]["wins1"] == 2
    play = ["--ui-roster=" + str(config), "--ui-quit-frame=500",
            *game.keys([(12, "Enter"), (40, "F11"), (89, "Enter"), (440, "Escape")])]
    second, watched, screen = game.launch(engine, out, "rate-60", play, "en")
    assert second == folder and game.steps(watched) == events and screen[420]["matchEnded"]
    report = json.loads(subprocess.check_output(["dotnet", dll, "read-recording", path], cwd=out, timeout=180))
    r = report["rewards"]
    assert r["frames"] == len(events) == 120 and r["roundsEnded"] == 2 and report["outcome"] == "P1Win"
    assert r["p1"]["lines"]["OrdinaryDamage"]["units"] == r["p2"]["lines"]["Taken"]["units"] == 116
    assert r["playerActionLabels"] == "unavailable" and r["source"]["policySeed"] is None
    assert r["source"]["sha256"] == digest.upper() and r["source"]["setupSha256"] == setup.decode()
    assert path.read_bytes() == raw and r["p1"]["score"] == r["p2"]["score"] == 0
    return dict(file=digest.upper(), frames=len(events), setup=setup.decode(), evidence=r["evidenceSha256"],
                evaluation=r["evaluationSha256"])


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    for arg in ("godot", "old_project", "dll"):
        parser.add_argument(arg, type=Path)
    opt = parser.parse_args()
    if not __debug__:
        parser.error("This probe requires standard Python assertions.")
    with TemporaryDirectory(prefix="legacy-contact-") as tmp:
        print(json.dumps(run(opt.godot.resolve(), opt.old_project.resolve(), opt.dll.resolve(), Path(tmp).resolve()), indent=2))
