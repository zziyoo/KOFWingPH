"""Validate paired T4FX readbacks. Requires Python 3.11+ and Pillow. Keep captures local."""
import argparse
import csv
import hashlib
import json
from pathlib import Path

from PIL import Image, ImageChops

STAGES = ("wing-twin-dragon-tower", "stage3d-alley", "stage3d-forest", "stage3d-third-heights")
RENDERERS = {"forward_plus": "Vulkan ", "gl_compatibility": "OpenGL API "}
PASSES = ("control", "ember", "reduced")


def check(ok, *context):
    if not ok:
        raise ValueError(context)


def digest(data):
    return hashlib.sha256(data).hexdigest()


def validate(folder, api, stage, mode):
    log = (folder / "output.txt").read_text(encoding="utf-8", errors="replace")
    check(RENDERERS[api] in log and "[T4FX] hits=3 super=28 frames=563" in log
          and "ERROR:" not in log and "using 2D fallback" not in log and "sidecar ignored" not in log, folder)
    raw = (folder / "trace.json").read_bytes()
    trace = json.loads(raw)
    rows = trace["frames"]
    control = mode == "control"
    reduced = mode == "reduced"
    check(trace["stage"] == stage and trace["control"] == control, folder, "route")
    first = [r for r in rows if r["round"] == 1]
    second = [r for r in rows if r["round"] == 2]
    for round_rows, last in ((first, 497), (second, 88)):
        check([r["frame"] for r in round_rows] == list(range(12, last + 1)), folder, "step continuity")
    changes = [[b["round"], b["frame"], b["hp"]] for a, b in zip(rows, rows[1:]) if a["hp"] != b["hp"]]
    check(changes == [[1, 246, 28], [1, 456, 0], [2, 12, 120], [2, 84, 0]], folder, changes)
    jump_spans = {"HighJump": (28, 63), "HyperHop": (92, 120), "SuperJump": (152, 187)}
    for jump, (start, end) in jump_spans.items():
        check([r["frame"] for r in first if r["air"] and r["jump"] == jump] == list(range(start, end + 1)),
              folder, jump)
    shots = {}
    births = [*range(92, 121, 4), *range(152, 188, 4)]
    lags = []
    for r in rows:
        f = r["frame"]
        ages = [f - birth for birth in births if 0 <= f - birth < 12] if r["round"] == 1 else []
        check(r["ages"] == ages and len(r["boxes"]) == len(ages)
              and r["opacities"] == [.25, .50, .75][3 - len(ages):], folder, f, "ghosts")
        check(r["painted"] == r["burning"] == (r["age"] >= 0), folder, f, "body and flame")
        lag = f - r["pose"] if r["pose"] is not None else 0
        check(0 <= lag <= 6 and (not lag or r["ko"]), folder, f, "lag")
        if r["round"] == 1 and r["ko"]:
            lags.append(lag)
        if r["label"]:
            shots[r["label"]] = r
    check(len(shots) == len(list(folder.glob("*.png"))) == 19, folder, "shot count")
    check(max(lags) == (0 if control else 6) and lags[-1] == 0, folder, "catch-up")
    check(sum(r["freeze"] for r in second) == 28, folder, "SuperPause")
    sparks = [[r["frame"], s["cell"]] for r in second for s in r["fx"]]
    expected = [[43+i, i//2 if i < 20 else i-10] for i in range(28)]
    check(sparks == ([] if reduced else expected) and
          all(s["z"] == -1 and not s["relative"] for r in second for s in r["fx"]), folder, "spark layer")
    fire = [r["frame"] for r in first if r["burning"]]
    check(fire == ([] if control else [*range(247, 277), *range(458, 481)]), folder, "expiry")
    check(max(r["weight"] for r in rows) == (0 if control else .25 if reduced else .95), folder, "weight")
    check(any(r["halo"] for r in rows) == (mode == "ember"), folder, "halo")
    check(sum(r["flash"] for r in rows) == (15 if control else 0 if reduced else 5), folder, "hit flash")
    if not control:
        check({r["age"] for r in first if 247 <= r["frame"] <= 276} == set(range(24)), folder, "age")
        check(all(r["focusTicks"] == 0 and not r["halo"] for r in second if r["frame"] < 43),
              folder, "new round retained focus")
        check(all(r["focusTicks"] == 0 for r in first if 277 <= r["frame"] <= 455), folder, "expiry")
    check(not any(r["burning"] or r["painted"] or r["ages"] for r in second), folder, "round reset")
    stale = [r for r in second if r["frame"] < 43 and r["focusSeat"] == 1 and r["focusTicks"] == 0]
    check(len(stale) == (0 if control else 31), folder, "inactive focus")
    image_hash = hashlib.sha256()
    for label in sorted(shots):
        image_hash.update((folder / f"{label}.png").read_bytes())
    summary = dict(renderer=api, stage=stage, mode=mode, stateInputSha256=trace["sha256"],
                   traceSha256=digest(raw), pngBytesSortedByLabelSha256=image_hash.hexdigest(),
                   frames=len(rows), shots=len(shots), hpEdges=changes, p2FlashFrames=sum(r["flash"] for r in rows),
                   ghostBirths=len(births), ghostVisibleSteps=sum(bool(r["ages"]) for r in rows) if not control else 0,
                   fireSteps=len(fire), maxWeight=max(r["weight"] for r in rows),
                   haloSteps=sum(r["halo"] for r in rows), sparkSteps=len(sparks),
                   maxLag=max(lags), inactiveFocusBeforeSuper=len(stale))
    return rows, shots, summary


def read(path):
    with Image.open(path) as im:
        check(im.size == (1280, 720), path, im.size)
        return im.convert("RGB")


def color_mask(im, rgb):
    bands = [b.point([255 if v == key else 0 for v in range(256)]) for b, key in zip(im.split(), rgb)]
    return ImageChops.darker(ImageChops.darker(bands[0], bands[1]), bands[2])


def max_band(im):
    a, b, c = im.split()
    return ImageChops.lighter(a, ImageChops.lighter(b, c))


def changed(im):
    return im.width * im.height - im.histogram()[0]


def pair(folder, api, stage, captures):
    reference = captures["control"][0]
    for mode, (frames, shots, _) in captures.items():
        same = ("round", "frame", "jump", "ages", "opacities", "boxes", "lens", "label")
        check(all(all(a[k] == b[k] for k in same) for a, b in zip(reference, frames)), folder, mode, "trajectory")
    for label, row in captures["control"][1].items():
        control = read(folder / "control" / f"{label}.png")
        p1 = color_mask(control, (53, 235, 201))
        p2 = color_mask(control, (128, 45, 150))
        for mode in PASSES[1:]:
            test = read(folder / mode / f"{label}.png")
            delta = max_band(ImageChops.difference(control, test))
            ghost_outside = ""
            if label in ("hop", "superjump"):
                outside = delta.copy()
                for box in row["boxes"]:
                    outside.paste(0, tuple(box))
                ghost_outside = changed(outside)
                check(changed(delta) > 10000, folder, mode, label, "missing trail")
            colors = [band.histogram(mask=p2) for band in test.split()]
            # A lagged KO pose can expose scenery in the reference mask.
            # Report RGB only when every covered pixel has that exact color.
            common = ""
            if all(sum(1 for count in h if count) == 1 for h in colors):
                common = "#" + "".join(f"{h.index(max(h)):02X}" for h in colors)
            if label in ("spark5", "spark13") and mode == "reduced":
                check(changed(delta) > 5000, folder, label, "missing spark control")
            if label in ("hit1_7", "hit1_45", "next"):
                check(common and p2.histogram()[255] > 500, folder, label, "orchid sample")
            hud = delta.crop((0, 0, 1280, 136))
            jade_changes = changed(ImageChops.darker(p1, delta))
            if label in ("ordinary", "landed", "hit1_45", "hit2_25", "next"):
                check(delta.getextrema()[1] <= 1, folder, mode, label, "residual delta")
            if label in ("hop", "superjump"):
                check(outside.getextrema()[1] <= 1, folder, mode, label, "trail outside sprite bounds")
            if label != "hit2_18":
                check(not jade_changes, folder, mode, label, "P1 jade")
            check(hud.getextrema()[1] <= 1, folder, mode, label, "HUD band")
            yield dict(renderer=api, stage=stage, mode=mode, label=label, round=row["round"], state=row["frame"],
                       changed=changed(delta), maxChannel=delta.getextrema()[1],
                       overOne=sum(delta.histogram()[2:]), top136Changed=changed(hud),
                       trailOutside=ghost_outside, jade=p1.histogram()[255],
                       jadeChanged=jade_changes,
                       orchid=p2.histogram()[255], orchidSingleRGB=common)


def main(root, out, stages, methods):
    stats, pixels, reference = [], [], {}
    for api in methods:
        for stage in stages:
            folder = root / api / stage
            captures = {m: validate(folder / m, api, stage, m) for m in PASSES}
            for mode, (rows, _, summary) in captures.items():
                check(reference.setdefault(mode, rows) == rows, folder, mode, "cross-scene trajectory")
                stats.append(summary)
            pixels.extend(pair(folder, api, stage, captures))
            print(api, stage, len(pixels), flush=True)
    check(len({s["stateInputSha256"] for s in stats}) == 1, "input or state divergence")
    for mode in PASSES[1:]:
        swatches = [bytes.fromhex(r["orchidSingleRGB"][1:]) for r in pixels
                    if r["mode"] == mode and r["label"] == "hit1_7"]
        check(all(max(c) - min(c) <= 1 for c in zip(*swatches)), mode, "P2 shade differs")
    out.mkdir(parents=True, exist_ok=True)
    (out / "results.json").write_text(json.dumps(stats, indent=2) + "\n", encoding="utf-8", newline="\n")
    # Emit one shared clock only after checking every stage and renderer.
    with (out / "clock.csv").open("w", encoding="utf-8", newline="") as stream:
        writer = csv.writer(stream, lineterminator="\n")
        writer.writerow(["round", "frame", "hp2", "jump1", "ghostAges", "superPause", "ko", "pose",
                         "focusSeat", "focusTicks", "palAge", "fireWeight", "reducedWeight",
                         "controlFlash", "emberFlash", "reducedFlash", "emberSparkCell", "label"])
        for control, ember, reduced in zip(*(reference[m] for m in PASSES)):
            writer.writerow([ember["round"], ember["frame"], ember["hp"], ember["jump"],
                             " ".join(map(str, ember["ages"])), int(ember["freeze"]), int(ember["ko"]),
                             ember["pose"], ember["focusSeat"], ember["focusTicks"], ember["age"],
                             ember["weight"], reduced["weight"], int(control["flash"]), int(ember["flash"]),
                             int(reduced["flash"]), ember["fx"][0]["cell"] if ember["fx"] else "", ember["label"]])
    with (out / "pixels.csv").open("w", encoding="utf-8", newline="") as stream:
        writer = csv.DictWriter(stream, fieldnames=pixels[0].keys(), lineterminator="\n")
        writer.writeheader()
        writer.writerows(pixels)


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("root", type=Path)
    parser.add_argument("out", type=Path)
    parser.add_argument("--stage", action="append", choices=STAGES)
    parser.add_argument("--method", action="append", choices=RENDERERS)
    args = parser.parse_args()
    main(args.root, args.out, args.stage or STAGES, args.method or RENDERERS)
