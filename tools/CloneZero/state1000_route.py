"""Additional native controls for the opt-in State 1000 routing fixture."""
import argparse
import json
from pathlib import Path

import state1000 as audit

press = audit.native.press


def routes():
    for motion, buttons in (("6", "x"), ("26", "x"), ("36", "x"), ("23", "x"),
                            ("623", "x"), ("236", "y"), ("236", "a"), ("236", "b")):
        keys = {"2": ["down"], "3": ["down", "right"], "6": ["right"]}
        windows = [press(keys[k], 14 - 2*(len(motion)-i)) for i, k in enumerate(motion)]
        windows[-1]["buttons"] = keys[motion[-1]] + [buttons]
        yield motion + buttons, -30, windows
    for delay in (1, 6, 7, 8, 9):
        yield "late" + str(delay), -30, [press(["down"], 8), press(["down", "right"], 10),
                                       press(["right"], 12, delay), press(["right", "x"], 12+delay)]
    for name, x, first, button in (("hit", -30, ["y"], 16), ("block", -30, ["y"], 16),
                                   ("whiff", 160, ["y"], 20), ("cd", 160, ["y", "b"], 16),
                                   ("six_cancel", -30, ["y"], 16)):
        windows = [press(first, 5)]
        if name == "block":
            windows.append(press(["right"], 3, 40, 1))
        if name != "six_cancel":
            windows += [press(["down"], button-4), press(["down", "right"], button-2)]
        yield name, x, windows + [press(["right", "x"], button)]


def collect(runtime, raw, capture):
    pin = audit.verify_source(runtime, raw)
    baseline = json.loads((audit.DOC / "state1000.json").read_text(encoding="utf-8"))
    audit.require(pin == baseline["provenance"], "native runtime mismatch")
    for label, x, windows in routes():
        name = "cz_route_" + label
        stage, stage_hash = audit.native.ensure_stage(-70, x, 0, 0, True, 0, True)
        spec = dict(audit.payload(name, "route", windows), maxFrames=190 if label in ("hit", "six_cancel") else 170)
        if capture:
            audit.run(runtime, spec, stage, audit.OUT / "normal" / name, False)
        rows, digest, _ = audit.gate(spec)
        frames = audit.select(rows, "before-command")
        audit.require([audit.root(frames[0], i)["x"] for i in (0, 1)] == [-70, x], name)
        changes = []
        for t, frame in enumerate(frames):
            a = audit.root(frame, 0)
            values = [a["st"], a["pw"], *a["contact"]]
            if not changes or values != changes[-1][1:]:
                changes.append([t, *values])
            if (t == 13 and label == "23x") or a["st"] in (1000, 1100, 1200, 1300, 1400, 1500, 260, 265):
                break
        print(label, changes)
        yield dict(scenario=spec, startX=[-70, x], stageSha256=stage_hash, traceSha256=digest,
                   changes=changes)


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--runtime", type=Path, required=True)
    parser.add_argument("--raw", type=Path, required=True)
    parser.add_argument("--capture", action="store_true")
    parser.add_argument("--write", action="store_true")
    args = parser.parse_args()
    data = list(collect(args.runtime.resolve(), args.raw.resolve(), args.capture))
    path = audit.DOC / "state1000-route.json"
    if args.write:
        path.write_text("[\n  " + ",\n  ".join(map(json.dumps, data)) + "\n]" + "\n", encoding="utf-8", newline="\n")
    else:
        audit.require(data == json.loads(path.read_text(encoding="utf-8")), "routing evidence drift")
