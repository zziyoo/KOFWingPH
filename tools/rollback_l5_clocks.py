"""Additional clocks for a Windows loopback pair. Always run rollback_l4_summary first.

Pair only within the same round and shared QPC domain. Keep telemetry separate from
the baseline. No desktop counter or Godot callback is a per-window Present event.
"""
import argparse
from collections import Counter, defaultdict
import json
from pathlib import Path
from statistics import median

from rollback_l3_summary import rows, require, stats
from rollback_l4_summary import gate


def distribution(data):
    result = stats(data)
    if result["n"]:
        result["ge1667"] = sum(x >= 16.67 for x in data)
        result["ge50"] = sum(x >= 50 for x in data)
    return result


def intersect(a, b):
    """Positive overlap of two time-ordered, disjoint interval lists."""
    i = j = 0
    while i < len(a) and j < len(b):
        left, right = a[i], b[j]
        begin, end = max(left["start"], right["start"]), min(left["end"], right["end"])
        if end > begin and left["round"] == right["round"]:
            yield dict(start=begin, end=end, ms=end-begin, p1=left, p2=right)
        if left["end"] <= right["end"]:
            i += 1
        else:
            j += 1


def read_ticks(path, hz, series):
    previous = None
    gaps, slow = [], []
    for row in rows(path / "ticks.csv"):
        require(int(row["qpcHz"]) == hz and row["postMs"] and row["renderMs"], "Missing clocks")
        start = int(row["qpc"]) * 1000 / hz
        post = float(row["postMs"])
        update = float(row["updateMs"])
        render = float(row["renderMs"])
        require(0 <= update <= post and 0 <= render <= post, "Invalid phase")
        series["updateMs"].append(update)
        series["entryPostMs"].append(post)
        series["prePostMs"].append(render)
        series["updateThreadCpuMs"].append(float(row["threadCpuMs"]))
        if update >= 16.67:
            slow.append(dict(start=start, end=start+update, ms=update,
                             round=int(row["round"]), entryNext=int(row["entryNext"]),
                             confirmed=int(row["confirmed"]), blocked=row["blocked"],
                             **{k: float(row[k]) for k in ("pollApplyMs", "confirmMs", "hashMs",
                                 "confirmedViewMs", "batchMs", "jitMs", "gcMs", "threadCpuMs")}))
        if previous and previous[0] == row["round"]:
            period = start - previous[1]
            after = start - previous[2]
            require(abs(period - float(row["periodMs"])) < .001 and after >= -.001, "QPC mismatch")
            series["entryPeriodMs"].append(period)
            series["postToNextEntryMs"].append(after)
            gaps.append(dict(start=previous[2], end=start, ms=after, period=period,
                             round=int(row["round"]), entryNext=int(row["entryNext"]),
                             blocked=row["blocked"], betweenGcMs=float(row["betweenGcMs"]),
                             betweenJitMs=float(row["betweenJitMs"])))
        previous = row["round"], start, start + post
    return gaps, slow


def arrivals(folder, hz, delay, series):
    """Time from the first application tx to the earliest covering application rx.

    The first four slots may include a neutral delay prefix. Future inputs after
    a terminal are excluded. All in-round input values must match the frame file.
    """
    truth = {(int(r["round"]), int(r["frame"])): (int(r["p1"]), int(r["p2"]))
             for r in rows(folder / "p1/frames.csv") if int(r["frame"]) >= delay}
    paths = Counter()
    clocks = {}
    worst = None
    for seat in (1, 2):
        samples = []
        for w in rows(folder / f"p{seat}/wire.csv"):
            at = int(w["qpc"]) * 1000 / hz
            samples.append(float(w["localUs"]) / 1000 - at)
            if w["op"] not in ("InputBundle", "Input"):
                continue
            sender = seat if w["dir"] == "tx" else 3 - seat
            value = int(w["value"], 16)
            for slot in range(4 if w["op"] == "InputBundle" else 1):
                key = int(w["round"]), int(w["frame"]) - slot
                if key not in truth:
                    continue
                require(((value >> (16*slot)) & 65535) == truth[key][sender-1], f"Wire bits {key}")
                kind = "repair" if w["op"] == "Input" else ("copy" if slot else "head")
                clocks.setdefault((sender, key, w["dir"]), (at, kind, int(w["seq"]), slot))
        offset = median(samples)
        series["clockResidualMs"].extend(abs(s-offset) for s in samples)
    for seat in (1, 2):
        for key in truth:
            tx, _, tx_seq, _ = clocks[seat, key, "tx"]
            rx, kind, rx_seq, slot = clocks[seat, key, "rx"]
            if worst is None or rx-tx > worst["ms"]:
                worst = dict(sender=seat, round=key[0], frame=key[1], ms=rx-tx, tx=tx, rx=rx,
                             txSeq=tx_seq, rxSeq=rx_seq, kind=kind, slot=slot)
            require(rx >= tx, f"Noncausal input {seat} {key}")
            paths[kind] += 1
            series["firstTxToFirstDecodeMs"].append(rx-tx)
    return dict(paths), worst


def windows(path, hz, span, series, shared):
    if not path.exists():
        return None
    result = {}
    stream = list(rows(path))
    require(stream and all(int(r["hz"]) == hz for r in stream), "Missing sampler clock")
    lo, hi = span
    selected = [r for r in stream if lo <= int(r["dwmBegin"])*1000/hz <= hi]
    require(selected, "Window sampler did not cover the traced pair")
    for seat in ("p1", "p2"):
        valid = [r for r in selected if r[seat+"End"]]
        states = Counter()
        for gap in shared:
            part = [r for r in valid if int(r[seat+"Begin"])*1000/hz >= gap["start"]
                    and int(r[seat+"End"])*1000/hz <= gap["end"]]
            # Each query has a duration. Do not count a query straddling an endpoint.
            info = gap[seat]
            info["windowSamples"] = len(part)
            info["states"] = dict(Counter(r[seat+"State"] for r in part))
            info["waitReasons"] = dict(Counter(r[seat+"Reason"] for r in part if r[seat+"Reason"]))
            if len(part) >= 2 and len({r[seat+"Tid"] for r in part}) == 1:
                info["cpuDeltaMs"] = (int(part[-1][seat+"Cpu100ns"])-int(part[0][seat+"Cpu100ns"]))/10000
        for r in valid:
            states[r[seat+"State"]] += 1
            series["stateQueryMs"].append((int(r[seat+"End"])-int(r[seat+"Begin"]))*1000/hz)
        result[seat] = dict(observed=len(valid), missing=len(selected)-len(valid), states=dict(states))
    result["dwmErrors"] = sum(r["hresult"] != "0" for r in selected)
    result["desktopPresentChanges"] = 0
    previous = None
    for r in selected:
        if previous:
            series["heartbeatMs"].append((int(r["p1Begin"])-int(previous["p1Begin"]))*1000/hz)
            if r["hresult"] == previous["hresult"] == "0" and r["desktopPresent"] != previous["desktopPresent"]:
                result["desktopPresentChanges"] += 1
                dt = int(r["composeQpc"]) - int(previous["composeQpc"])
                if dt > 0:
                    series["desktopComposeChangeMs"].append(dt*1000/hz)
        previous = r
    return result


def analyse(folder):
    hz = int(next(rows(folder / "p1/ticks.csv"))["qpcHz"])
    report = json.loads((folder / "p1/report.json").read_text(encoding="utf-8-sig"))
    require(report["transport"] == "Redundant", "Expected redundant input")
    series = defaultdict(list)
    (a, slow1), (b, slow2) = [read_ticks(folder / f"p{seat}", hz, series) for seat in (1, 2)]
    both = list(intersect(a, b))
    series["postGapOverlapMs"] = [g["ms"] for g in both]
    shared = sorted((g for g in both if g["ms"] >= 33.333), key=lambda g: -g["ms"])
    span = min(a[0]["start"], b[0]["start"]), max(a[-1]["end"], b[-1]["end"])
    # Keep the two kinds of overlap separate. Long updates can by themselves
    # lengthen the next entry period without lengthening the post-draw gap.
    paired = [dict(g, p1=g["p1"].copy(), p2=g["p2"].copy())
              for g in intersect(slow1, slow2) if g["ms"] >= 16.67]
    sampler = windows(folder / "windows.csv", hz, span, series, shared + paired)
    inputs, worst = arrivals(folder, hz, report["Delay"], series)
    return dict(name=folder.name, qpcHz=hz, load=gate(folder), firstDecode=inputs,
                slowestInput=worst, slowUpdates=dict(p1=slow1, p2=slow2), sharedUpdates=paired,
                sampler=sampler, longest=[max(stream, key=lambda g: g["ms"]) for stream in (a,b)],
                shared=shared, stats={k: distribution(v) for k, v in series.items()})


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--require-windows", action="store_true", help="Fail when either game window had no samples")
    parser.add_argument("folders", nargs="+", type=Path)
    parser.add_argument("--out", required=True, type=Path)
    args = parser.parse_args()
    with args.out.open("x", encoding="utf-8") as dest:
        data = [analyse(f) for f in args.folders]
        json.dump(data, dest, indent=2, allow_nan=False)
    for d in data:
        if args.require_windows:
            require(d["sampler"] and all(d["sampler"][seat]["observed"] for seat in ("p1", "p2")),
                    f"Missing window telemetry: {d['name']}")
        print(d["name"], "idle", all(p["passed"] for p in d["load"].values()), "first decode",
              d["firstDecode"], "paired gaps >=33.333 ms", len(d["shared"]),
              "paired updates >=16.67 ms", len(d["sharedUpdates"]))
