"""Run O's KO and training tests on the two relit sets using a built Godot project."""
import argparse
import json
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parents[1] / "CombatVisuals"))
from feature_o import METHODS, audit, capture, clocks, exact, load, rows, screenshots, sidecar


def check(engine, out):
    out.mkdir(parents=True)
    report = {}
    reference = None
    for api, method in METHODS.items():
        for stage in ("alley", "forest"):
            for slow in (False, True):
                key = f"{api}-{stage}-" + ("slow" if slow else "realtime")
                print(key, flush=True)
                folder = out / key
                capture(engine, folder, stage, "duel", "ko", method, sidecar(out, key, slow=slow))
                lines = load(folder)
                events = rows(lines, "VisualAudit")
                assert sum("Type = Knockout," in s and "Type = RoundEnded," in s for s in events) == 2
                if reference is None:
                    reference = events
                assert events == reference and len(events) == 122, key
                lags = []
                for scope in ("1", "2"):
                    poses = [s for s in clocks(lines, 1) if s["scope"] == scope]
                    assert poses[0]["age"] == poses[-1]["age"] == "-1"
                    lag = [int(s["state"]) - int(s["pose"]) for s in poses if s["pose"]]
                    assert min(lag) == 0 and max(lag) == (6 if slow else 0), key
                    assert all(s["ko"] == "True" for s in poses if s["pose"] and s["pose"] != s["state"])
                    lags.append(max(lag))
                report[key] = dict(frames=len(events), visualAuditSha256=audit(lines),
                                   knockouts=2, maxPoseLag=lags, captures=len(screenshots(folder)))

        key = api + "-switch"
        print(key, flush=True)
        folder = out / key
        capture(engine, folder, "alley", "training", "switch", method, "ember")
        lines = load(folder)
        shots = screenshots(folder)
        steps = [int(s.split()[1][6:]) for s in rows(lines, "TrainingStep") if "single=True" in s]
        assert steps == [44, 45]
        exact(shots[372], shots[381])
        exact(shots[390], shots[391])
        report[key] = dict(singleSteps=steps, visualAuditSha256=audit(lines), captures=len(shots),
                           identical=[[372, 381], [390, 391]], reselect="stage3d-forest")
    (out / "summary.json").write_text(json.dumps(report, indent=2) + "\n", encoding="utf8", newline="\n")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("engine", type=Path)
    parser.add_argument("output", type=Path)
    args = parser.parse_args()
    check(args.engine.resolve(), args.output.resolve())
