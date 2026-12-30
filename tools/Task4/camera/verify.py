"""Check post-draw camera traces for the Stage3DProbe two-round script."""
import argparse
import csv
import gzip
import hashlib
import json
import math
from collections import namedtuple
from itertools import groupby, pairwise
from pathlib import Path

APIS = {"forward_plus": ("Vulkan ", "Forward+"), "gl_compatibility": ("OpenGL ", "Compatibility")}
TOWER = "wing-twin-dragon-tower"
SETS = ["stage3d-alley", "stage3d-forest", "stage3d-third-heights"]
SHOT_ZOOMS = {(1, 31): .72, (1, 41): 1.18}
# Pinned authored camera and arena for these four maps, in logical 1280x720 coordinates.
SCALE = 1280 / 442.26
LIMIT = (470 + 2 * 38 - 442.26) / 2
TRACE = {
    60: "6eb7372a1065b7800d82d4be86efd31a08d99fb317f799e116758880e1042617",
    165: "f33a9a97f6ed57508061db4e566976c6674d7e0c274dc28a77c99bd67c5cc666"
}


def require(ok, message):
    if not ok:
        raise ValueError(message)


def load_trace(path, api, stage, size, hz=60):
    log = (path / "engine.log").read_text(encoding="utf8")
    driver, method = APIS[api]
    require(any(s.startswith(driver) and method in s for s in log.splitlines()) and
            "[Stage3D] PASS" in log and "ERROR:" not in log, path)
    report = json.loads((path / "report.json").read_bytes())
    require(report["stage"] == stage and report["expect3D"] == (stage != TOWER)
            and report["replaySha256"].lower() == TRACE[hz] and report["replaySteps"] == 2455
            and report["knockouts"] == 2 and report["inputSource"] == "round-buffer"
            and report["window"] == [1280, 720] and not report["inputDiffs"] and not report["failure"], path)
    with (path / "camera.csv").open(encoding="utf8", newline="") as file:
        reader = csv.reader(file)
        sample = namedtuple("Sample", next(reader))

        def parse(v):
            return v == "True" if v in ("True", "False") else float(v)
        rows = [sample(*(parse(v) for v in line)) for line in reader]
    # The first unpaused draw is F12 at 60 and F11 at 165. Keep every
    # subframe and terminal render, and reject missing or reordered ticks.
    start, held = (12, (163, 145)) if hz == 60 else (11, (446, 397))
    expected = [(n, f) for n, count in ((1, 1581), (2, 876)) for f in range(start, start+count)]
    frames = [(tick, list(group)) for tick, group in groupby(rows, lambda r: (r.round, r.frame))]
    require([tick for tick, _ in frames] == expected, f"Sequence {path}")
    for _, draws in frames:
        r = draws[0]
        counts = (held[int(r.round)-1],) if r.finished else (1,) if hz == 60 else (2, 3)
        require(len(draws) in counts and all(d[:11] == r[:11] for d in draws), f"Repeated tick {path} {r}")
    for i, r in enumerate(rows):
        # TestZoom is applied once. The next draw is at the normal focal length,
        # even when the simulation is still on the same tick.
        injected = stage != TOWER and (i == 0 or rows[i-1][:2] != r[:2])
        factor = SHOT_ZOOMS.get((r.round, r.frame-start), 1) if injected else 1
        require(all(map(math.isfinite, r)) and (r.subW, r.subH) == size and
                abs(r.zoom - SCALE * factor) < 1e-6 and abs(r.zoom - r.scale) < 1e-6
                and abs(r.canvasX) <= LIMIT + .001 and abs(r.floorY - 648) <= .001
                and abs(r.canvasX - r.lensX) * r.scale <= .001 and 0 <= r.projectionError < .001,
                f"Unexpected transform {path} {r}")
    # Stage3DProbe changes the 3D lenses at two explicitly identified frames.
    # All remaining drawn positions and transforms should match 2D exactly.
    normal = [r[:-3] for r in rows if hz == 165 or (r.round, r.frame-start) not in SHOT_ZOOMS]
    return rows, normal, dict(renderSamples=len(rows), subviewport=size,
                              maxProjectionErrorPx=max(r.projectionError for r in rows),
                              cameraCsvSha256=hashlib.sha256((path / "camera.csv").read_bytes()).hexdigest())


def span(values):
    return max(values) - min(values)


def traverse(leg, sign):
    shifts = [sign * (b.canvasX - a.canvasX) * SCALE for a, b in pairwise(leg)]
    arrival = next(i for i, r in enumerate(leg) if sign * r.canvasX >= LIMIT - .0001)
    contact = next(i for i, r in enumerate(leg) if max(sign * r.x1, sign * r.x2) == 235)
    drift = span([r.canvasX for r in leg[contact:]]) * SCALE
    require(min(shifts) >= -.001 and sum(shifts) > 300 and 0 < arrival < contact and drift < .001,
            f"Wall travel or hold at {leg[0].frame}")
    changes = sum(a.frame == b.frame and abs(a.canvasX - b.canvasX) * SCALE > .001 for a, b in pairwise(leg))
    return dict(first=int(leg[0].frame), last=int(leg[-1].frame), atLimit=int(leg[arrival].frame),
                draws=len(leg), sameTickCameraMoves=changes,
                contact=int(leg[contact].frame), travelPx=sum(shifts), maxStepPx=max(shifts),
                maxStepChangePx=max(abs(a - b) for a, b in pairwise(shifts)),
                reversals=sum(d < -.001 for d in shifts), contactToEndDriftPx=drift)


def follow(first, hz):
    # Use both displayed origins, including any interpolated ground movement.
    # Stop before the first attack, while presentation shake is absent.
    errors, lag = [], []
    for a, r in pairwise(first):
        midpoint = (r.draw1 + r.draw2) / 2 - 640
        target = max(-LIMIT, min(LIMIT, r.canvasX + midpoint / r.scale))
        predicted = target + (a.canvasX - target) * .5 ** (35 / hz)
        errors.append(abs(predicted - r.canvasX) * r.scale)
        if abs(target) < LIMIT:
            lag.append(abs(midpoint))
    # The follow algorithm snaps its last 0.002 world units to the target.
    require(max(errors) < .002 * SCALE + .001, "Unexpected follow response")
    return dict(maxResidualPx=max(errors), samples=len(errors), unclampedSamples=len(lag),
                maxUnclampedMidpointErrorPx=max(lag))


def analyze(rows, hz):
    start = int(rows[0].frame)
    first = [r for r in rows if r.round == 1 and r.frame-start <= 605]
    margin = min(min(r.draw1, r.draw2, 1280-r.draw1, 1280-r.draw2) for r in rows)
    require(margin >= 38*SCALE - .001, "Fighter origin outside the authored inset")
    ko = []
    for n in (1, 2):
        sequence = [r for r in rows if r.round == n]
        opening = sequence[0]
        require(opening.hp1 == opening.hp2 == 1000 and not opening.outro and not opening.finished and
                opening.x1 == -70 and opening.x2 == 70 and abs(opening.canvasX) < .001 and
                abs((opening.draw1 + opening.draw2) / 2 - 640) < .001, f"Opening {n}")
        pause = [r for r in sequence if r.super]
        outro = 36 * hz // 60
        require(len(pause) == 28*hz//60 and span([r.canvasX for r in pause]) == 0, f"Super {n}")
        tail = sequence[next(i for i, r in enumerate(sequence) if r.hp2 == 0):]
        drift = span([r.canvasX for r in tail]) * SCALE
        require(all(r.hp2 == 0 and (r.outro or r.finished) for r in tail)
                and sum(r.outro for r in tail) == outro and all(r.finished for r in tail[outro:])
                and drift < .001, f"KO {n}")
        ko.append(dict(round=n, zeroHp=int(tail[0].frame), end=int(tail[-1].frame),
                       outroDraws=outro, drawsAtEnd=len(tail)-outro, driftPx=drift))
    return dict(left=traverse([r for r in first if 128 <= r.frame-start <= 279], -1),
                right=traverse([r for r in first if 438 <= r.frame-start <= 605], 1), ko=ko,
                minFighterOriginMarginPx=margin,
                maxCanvasVsLensPx=max(abs(r.lensX-r.canvasX)*r.scale for r in rows),
                maxGroundErrorPx=max(abs(r.floorY-648) for r in rows),
                follow=follow(first, hz))


def trace_inputs(path, rows, hz):
    # Bind each draw group to its committed public state, rehash the original
    # input/state bytes and retain both input masks for the cross-cadence check.
    digest = hashlib.sha256()
    inputs = []
    with gzip.open(path, "rb") as trace:
        for (n, f), group in groupby(rows, lambda r: r[:2]):
            raw_input, raw_state = trace.readline(), trace.readline()
            digest.update(raw_input.rstrip(b"\n"))
            digest.update(raw_state.rstrip(b"\n"))
            keys, state = json.loads(raw_input), json.loads(raw_state)
            a, b = state["Fighters"]
            actual = (a["Health"], b["Health"], state["RoundOutro"]["IsActive"],
                      state["Round"]["IsFinished"], state["SuperPause"]["IsActive"],
                      *(fighter[k]["RawValue"]/65536 for k in ("PositionX", "PositionY") for fighter in (a, b)))
            require(keys["Frame"]+1 == f == state["Frame"] and actual == next(group)[2:11], f"State R{n} F{f}")
            inputs.append((n, keys["Player1"], keys["Player2"], *actual))
        require(not trace.read(1) and digest.hexdigest() == TRACE[hz], f"Trace {path}")
    return inputs


def verify(root, output):
    entries, baseline, inputs, raw = {}, {}, {}, {}
    for api in APIS:
        for quality in ("matrix", "low", "fast"):
            hz = 165 if quality == "fast" else 60
            stages = [TOWER, *SETS] if quality == "matrix" else SETS if quality == "low" else [SETS[0]]
            for stage in stages:
                size = (0, 0) if stage == TOWER else (800, 450) if quality == "low" else (1280, 720)
                name = f"{quality}/{api}/{stage}"
                rows, normal, entries[name] = load_trace(root/name, api, stage, size, hz)
                path = root / name / "trace.ndjson.gz"
                packed = hashlib.sha256(path.read_bytes()).hexdigest()
                require(raw.setdefault(hz, packed) == packed, f"Trace changed {name}")
                if hz not in baseline:
                    inputs[hz] = trace_inputs(path, rows, hz)
                base, reference = baseline.setdefault(hz, (rows, normal))
                require(reference == normal and analyze(rows, hz) == analyze(base, hz), f"Camera change {name}")
    tower = baseline[60][0]
    require(inputs[60] == inputs[165], "Input or logical poses at equal script offsets")
    first = {int(r.frame): r for r in tower if r.round == 1}
    data = dict(replaySha256=TRACE, traceGzipSha256=raw, matchedRelativeInputsAndPoses=len(inputs[60]),
                commonDrawsPerRun={hz: len(ref) for hz, (_, ref) in baseline.items()},
                results={hz: analyze(rows, hz) for hz, (rows, _) in baseline.items()},
                midpointOffsetPx60={f: (first[f].draw1+first[f].draw2)/2-640
                                    for f in [32, 174, 180, 186, 191, 291, 536, 595]}, runs=entries)
    output.mkdir(exist_ok=True, parents=True)
    (output/"summary.json").write_text(json.dumps(data, indent=2)+"\n", encoding="utf8", newline="\n")
    with (output/"travel.csv").open("w", encoding="utf8", newline="") as file:
        writer = csv.writer(file, lineterminator="\n")
        writer.writerow("frame x1 x2 draw1 draw2 lensX canvasX".split())
        for r in tower:
            if r.round == 1 and r.frame <= 617:
                writer.writerow([int(r.frame), r.x1, r.x2, r.draw1, r.draw2, r.lensX, r.canvasX])


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("root", type=Path)
    parser.add_argument("output", type=Path)
    args = parser.parse_args()
    verify(args.root, args.output)
