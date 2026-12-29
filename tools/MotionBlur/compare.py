"""Check rendered frames and committed states. No timing or FPS inference."""
import argparse
import json
from pathlib import Path

import numpy as np
from PIL import Image


def check(ok, what):
    if not ok:
        raise AssertionError(what)


RUN = set(range(21, 33)) - {25}
JUMP = {f for start in (55, 109, 163) for f in range(start, start+36)} - {174}


def read(folder):
    data = json.loads((folder / "result.json").read_bytes())
    run = data["run"]
    check(run["stage"] == "wing-twin-dragon-tower" and run["drops"] == 0 and
          run["frames"] == run["commits"] == 229 and run["inputs"] == 240, folder)
    check((folder / "released.txt").read_text() == "True" and data["live"] == 0, "round reset")
    rows = {r["id"]: r for r in data["rows"]}
    check(len(data["rows"]) == len(rows) == 230 and rows["225"]["hp"] == 962 and
          rows["33"]["action"] == "RunStop" and rows["225"]["stop"] > 0, "tape")
    check(max(r["ghosts"] for r in rows.values()) == 3, "missing original afterimages")
    return data


def states(base, data, mode):
    check(base["run"] == data["run"], mode + " input, presentation or backend mismatch")
    ids = [v for f in range(12, 241) for v in (("25p", "25r") if f == 25 else (str(f),))]
    check([r["id"] for r in data["rows"]] == ids, "nonconsecutive steps")
    for a, r in zip(base["rows"], data["rows"]):
        f = int(r["id"].rstrip("pr"))
        check(all(a[k] == r[k] for k in a.keys() - {"active", "layers", "bound"}), (mode, r))
        expected = ((f in RUN and mode in ("run", "on", "low")) or
                    (f in JUMP and mode in ("jump", "on", "low")))
        check(r["active"] == expected and r["bound"] == expected, (mode, r))
        check(r["layers"] <= (0 if mode in ("off", "base", "zero") else 1), (mode, r))


def mask(x, y):
    def box(l, r, t, b):
        return (x >= l) & (x < r) & (y >= t) & (y < b)
    return box(6, 18, 0, 9) | box(2, 21, 10, 24) | box(4, 10, 24, 36) | box(15, 21, 24, 36)


def pixels(before, after, r, strength):
    # Check support against independent tape displacements and the fixture mask.
    f = int(r["id"])
    sx, _, _, sy, ox, oy = r["matrix"]
    y, x = np.nonzero((before != after).any(axis=2))
    check(len(x) > 0 and y.min() >= 145 and y.max() < 670, (f, "HUD"))
    u, v = (x+.5-ox)/sx, (y+.5-oy)/sy
    check(not mask(u, v).any(), (f, "changed opaque or half-alpha pixel"))
    if f in RUN:
        dx, dy = 1573/256, 0
    else:
        start = max(s for s in (55, 109, 163) if f >= s)
        dx, dy = (-5.25 if start == 55 else 5.25), -10 + .56*(f-start)
    du, dv = dx * np.sign(sx) * strength, dy * np.sign(sy) * strength
    supported = np.zeros_like(u, dtype=bool)
    for t in np.linspace(0, 1, 129):
        supported |= mask(u+t*du, v+t*dv)
    check(supported.all(), (f, "outside swept body", (~supported).sum()))
    diff = after[y, x].astype(float) - before[y, x]
    check(not ((diff[:, 1] > 5) & (diff[:, 0] < 2) & (diff[:, 2] < 2)).any(), (f, "atlas border"))
    if f in RUN:
        band = (v > 13) & (v < 21)
        check(np.all(diff[band, 2] >= diff[band, 0]), (f, "missing cyan palette"))
        if strength == 1:
            line = np.unique(x[band])
            # F26 has a pre-existing opaque green guard column at an exact
            # fractional sprite edge. It must still occlude the entire trail.
            gap = np.setdiff1d(np.arange(line.min(), line.max()+1), line)
            if len(gap):
                guard = np.array([0, 255, 0, 255])[:before.shape[2]]
                ys = np.unique(y[band])
                check(np.all(before[np.ix_(ys, gap)] == guard) and
                      np.all(after[np.ix_(ys, gap)] == guard), (f, "gap not masked by original sprite"))
            check(len(line) >= 10 and len(np.unique(diff[band, 2])) > 6,
                  (f, "discontinuous or flat trail"))
    return len(x)


def verify(baseline, candidate, renderer):
    base = read(baseline / renderer / "base")
    states(base, base, "base")
    check(len(base["images"]) == 29 and base["run"]["renderer"] == renderer and
          base["run"]["mode"] != "headless", "missing image capture")
    counts = {}
    for mode in ("off", "on", "low"):
        root = candidate / renderer / mode
        data = read(root)
        states(base, data, mode)
        rows = {r["id"]: r for r in data["rows"]}
        check(data["images"].keys() == base["images"].keys(), "capture IDs")
        changes = {}
        for k, old in base["images"].items():
            row = rows[k]
            changed = data["images"][k] != old
            check(changed == row["active"], (renderer, mode, k))
            if changed:
                check(row["paint"], "fixture must have a live palette")
                a = np.array(Image.open(baseline / renderer / "base" / (k+".png")))
                b = np.array(Image.open(root / (k+".png")))
                check(a.shape == b.shape and a.shape[:2] == (720, 1280), "expected 1280x720 viewport readback")
                changes[k] = pixels(a, b, row, 1 if mode == "on" else .30)
        counts[mode] = changes
    check(len(counts["on"]) == 15 and all(0 < counts["low"][k] < n for k, n in counts["on"].items()),
          "lower strength should affect a shorter interval")
    print(renderer, base["run"], counts)


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("baseline", type=Path)
    parser.add_argument("candidate", type=Path)
    parser.add_argument("--logic", type=Path)
    args = parser.parse_args()
    for api in ("gl_compatibility", "forward_plus"):
        verify(args.baseline, args.candidate, api)
    if args.logic:
        root = args.logic / "headless"
        ref = read(root / "off")
        for key in ("off", "on", "run", "jump", "low", "zero"):
            states(ref, read(root / key), key)
        print("independent controls PASS")
