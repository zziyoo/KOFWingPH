"""Run the full-carousel Windows candidate from a built project or its NewKOF.exe."""
import argparse
import hashlib
import itertools
import json
from pathlib import Path

from PIL import ImageChops

from check_integration import clocks, exact, frame, load, png, rows, screenshots
from integration import ROOT, capture

METHODS = {"vk": "forward_plus", "gl": "gl_compatibility"}
BLENDS = ("normal", "add", "subtract", "multiply", "screen", "lighten", "color")


def audit(lines):
    records = rows(lines, "VisualAudit")
    assert records
    return hashlib.sha256("\n".join(records).encode()).hexdigest()


def sidecar(out, name, *, blend="screen", slow=True):
    plan = json.loads((ROOT / "tests/CombatVisuals/ember.json").read_bytes())
    wave, = [b for b in plan["blends"] if b["clip"] == "projectile_TerryPowerWave1020"]
    wave["mode"] = blend
    plan["direction"]["koSlow"] = slow
    path = out / (name + ".json")
    path.write_text(json.dumps(plan, indent=2), encoding="utf-8")
    return path


def run(engine, out, group):
    out.mkdir(parents=True)
    report = {}

    def play(name, api, stage, config, mode="duel", case="brief"):
        print(name, flush=True)
        folder = out / name
        capture(engine, folder, stage, mode, case, METHODS[api], config)
        lines = load(folder)
        screens = screenshots(folder)
        assert screens, name
        events = rows(lines, "VisualAudit")
        entry = dict(frames=len(events), visualAuditSha256=audit(lines), captures=len(screens),
                     renderer=api, stage=stage, mode=mode, case=case)
        report[name] = entry
        if case == "brief":
            hits = [s for s in events if "Type = ProjectileHit," in s]
            assert len(hits) == 1 and "Amount = 92," in hits[0] and "p2=908," in hits[0], name
            assert "p2=908," in events[-1], name
            if config != "off":
                samples = list(clocks(lines, 1))
                assert samples[-1]["age"] == "-1"
                active = [int(s["state"]) for s in samples if s["move"] != "-"]
                entry["palFxStates"] = [min(active), max(active)]
            else:
                assert not rows(lines, "CombatVisual")
        return lines, screens

    if group == "stages":
        for api in METHODS:
            for stage, config in (("tower", "off"), ("alley", "ember"), ("forest", "violet"),
                                  ("third-heights", "ember")):
                play(f"{api}-{stage}", api, stage, config)
        assert len({v["visualAuditSha256"] for v in report.values()}) == 1, "arena or renderer changed the duel"

    if group in ("blends", "blends-gl"):
        api = "gl" if group == "blends-gl" else "vk"
        wave = {}
        for name in BLENDS:
            _, shots = play(name, api, "third-heights", sidecar(out, name, blend=name))
            sample, = [p for p in shots.values() if frame(p) == 40]
            wave[name] = png(sample)
        assert len({v["visualAuditSha256"] for v in report.values()}) == 1
        for a, b in itertools.combinations(BLENDS, 2):
            diff = ImageChops.difference(wave[a], wave[b])
            assert not diff.crop((0, 0, 1280, 136)).getbbox(), (a, b, "HUD")
            changed = sum(diff.crop((525, 310, 860, 682)).convert("L").histogram()[2:])
            assert changed > 100, (a, b, changed)
            report[a].setdefault("wavePixelDifferences", {})[b] = changed

    if group == "lifecycle":
        for api in METHODS:
            sequences = []
            for slow in (False, True):
                name = api + ("-slow" if slow else "-realtime")
                lines, shots = play(name, api, "third-heights", sidecar(out, name, slow=slow), case="ko")
                events = rows(lines, "VisualAudit")
                assert sum("Type = Knockout," in s and "Type = RoundEnded," in s for s in events) == 2
                sequences.append(events)
                lags = []
                for scope in ("1", "2"):
                    poses = [s for s in clocks(lines, 1) if s["scope"] == scope]
                    assert poses[0]["age"] == poses[-1]["age"] == "-1"
                    lag = [int(s["state"]) - int(s["pose"]) for s in poses if s["pose"]]
                    assert min(lag) == 0 and max(lag) == (6 if slow else 0), name
                    assert all(s["ko"] == "True" for s in poses if s["pose"] and s["pose"] != s["state"])
                    lags.append(max(lag))
                report[name]["maxPoseLag"] = lags
            assert sequences[0] == sequences[1], api
        lines, shots = play("switch", "vk", "alley", "ember", "training", "switch")
        steps = [int(s.split()[1][6:]) for s in rows(lines, "TrainingStep") if "single=True" in s]
        assert steps == [44, 45]
        exact(shots[372], shots[381])
        exact(shots[390], shots[391])
        report["switch"]["singleSteps"] = steps
        lines, shots = play("team", "gl", "forest", "violet", "team", "handoff")
        assert sum("Type = TimeOver," in s for s in rows(lines, "VisualAudit")) == 3
        slots = [int(s.split("slot=")[-1]) for s in rows(lines, "Palette")]
        assert slots == [2, 8, 8, 2, 0, 0]
        for i, t in enumerate((390, 702, 1055)):
            image = png(shots[t])
            for seat in (0, 1):
                half = image.crop((640*seat, 240, 640*(seat+1), 690))
                counts = {c:n for n,c in half.getcolors(half.width*half.height)}
                for slot, color in ((2, (53,235,201)), (8, (234,129,255))):
                    assert (counts.get(color, 0) > 100) == (slots[2*i+seat] == slot), (t, seat, color)
        report["team"]["slots"] = slots
    (out / "summary.json").write_text(json.dumps(report, indent=2) + "\n", encoding="utf-8")
    print(group, "PASS", flush=True)


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("engine", type=Path)
    parser.add_argument("output", type=Path, help="fresh directory outside the project")
    groups = ("stages", "blends", "blends-gl", "lifecycle")
    parser.add_argument("--group", choices=groups)
    args = parser.parse_args()
    output = args.output.resolve()
    if ROOT == output or ROOT in output.parents:
        parser.error("Use an external evidence directory")
    for group in (args.group,) if args.group else groups:
        run(args.engine.resolve(), output / group, group)
