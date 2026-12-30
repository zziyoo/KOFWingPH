"""Real-time probes. Select a supported display mode separately before running.

The shell MUST be a normal interactive desktop. The --hz assertion reads the actual
display via Godot. --max-fps controls rendering independently. No --fixed-fps.
"""
import argparse
from datetime import datetime
import gzip
import json
import math
from pathlib import Path
from statistics import mean
import subprocess
import sys
import time

from fixed import APIS, STAGES, TOWER
sys.path.insert(0, str(Path(__file__).resolve().parents[2] / "tests/Stage3D"))
from perf_o2 import HostLoad


def check(condition, message):
    if not condition:
        raise ValueError(message)


def schedule(suite):
    low_high = [(stage, low) for stage in STAGES for low in (False, True) if not low or stage != TOWER]
    if suite == "soak":
        # Same high-quality scene and attack schedule on both backends.
        yield STAGES[1], False, "1280x720", 20, 300, 60
        yield STAGES[2], False, "1280x720", 10, 60, 60
    elif suite == "sizes":
        for stage, low, window in [(STAGES[1], False, "1920x1080"),
                                   (STAGES[2], True, "960x540"), (STAGES[3], False, "960x720")]:
            yield stage, low, window, 4, 12, 165
    elif suite == "panel":
        for stage, low in low_high:
            yield stage, low, "1280x720", 4, 12, 165


class Monitor(HostLoad):
    """The laptop may stop reporting discrete GPU load while idle. Keep the gap explicit."""
    def sample(self):
        old_idle, old_total = self.last
        try:
            return super().sample()
        except RuntimeError as exc:
            if "nvmlDeviceGetUtilizationRates" not in str(exc):
                raise
            idle, total = self.last
            return dict(cpuPct=round(100 * (1 - (idle - old_idle)/(total - old_total)), 1),
                        gpuPct=None, gpuError=str(exc))


def godot_count():
    # Only count graphics processes, not their console wrappers.
    import psutil
    return sum(p.info["name"].lower().startswith("godot") and "console" not in p.info["name"].lower()
               for p in psutil.process_iter(["name"]) if p.info["name"])


def baseline(path):
    host = Monitor()
    points = []
    for i in range(20):
        time.sleep(1)
        points.append(dict(second=i+1, godot=godot_count(), **host.sample()))
    path.write_text(json.dumps(points, indent=2) + "\n", encoding="utf8", newline="\n")


def sample(engine, path, api, config, host):
    stage, low, window, neutral, active, cap = config
    output = path / "result.json"
    cmd = [engine, "--path", ".", "--audio-driver", "Dummy", "--rendering-method", api,
           "--rendering-driver", APIS[api], "--disable-vsync", "--max-fps", str(cap),
           "--log-file", path / "engine.log", "res://tools/Task4/TimingProbe.tscn", "--",
           "--ui-auto-start=pvp", "--ui-auto-stage=" + stage, "--ui-initial-window=" + window,
           "--ui-rounds=2", "--ui-round-time=999", "--power=1000", "--no-preload",
           "--ui-quit-frame=300000", "--combat-visuals=res://tests/CombatVisuals/ember.json",
           "--neutral=" + str(neutral), "--active=" + str(active), "--timing=" + str(output)]
    if low:
        cmd.append("--stage3d-low")
    host.last = host.cpu()
    time.sleep(1)
    before = dict(**host.sample(), otherGodot=godot_count())
    path.mkdir(parents=True)
    started = datetime.now().isoformat(timespec="seconds")
    start = time.monotonic()
    running = []
    with (path / "output.txt").open("wb") as out, subprocess.Popen(cmd, stdout=out, stderr=subprocess.STDOUT) as p:
        while p.poll() is None:
            try:
                p.wait(timeout=1)
            except subprocess.TimeoutExpired:
                elapsed = time.monotonic() - start
                running.append(dict(seconds=round(elapsed, 2), **host.sample(), godot=godot_count()))
                if elapsed > active + neutral + 150:
                    p.kill()
                    raise TimeoutError(path)
    check(p.returncode == 0, path / "output.txt")
    return dict(info=json.loads(output.read_bytes()), before=before, load=running,
                started=started,
                engine=(path / "engine.log").read_text(encoding="utf8").splitlines()[:2],
                warnings=[s for s in (path / "engine.log").read_text(encoding="utf8").splitlines()
                          if "WARNING:" in s or "ERROR:" in s])


def metrics(rows):
    # Intervals end at rows[1:] so adjacent sections cannot double-count a long frame.
    intervals = [r[1] for r in rows[1:]]
    count = len(intervals)
    elapsed = sum(intervals) / 1e6
    steps = rows[-1][0] - rows[0][0]
    batches = [b[0] - a[0] for a, b in zip(rows, rows[1:])]
    check(count and min(intervals) >= 0 and elapsed > 0, "invalid wall clock")
    check(min(batches) >= 0 and all(b[3] >= a[3] for a, b in zip(rows, rows[1:])), "clock reset")
    slow = sorted(intervals)
    worst = intervals.index(slow[-1])
    start, end = rows[worst:worst+2]
    flags = [r[4] for r in rows[1:]]
    return dict(start=rows[0][0], end=rows[-1][0], wall=round(elapsed, 5), logicHz=round(steps/elapsed, 4),
                engineSeconds=round(sum(r[2] for r in rows[1:])/1e6, 5), renders=count,
                fps=round(count/elapsed, 2), p95=slow[math.ceil(.95*count)-1]/1000,
                p99=slow[math.ceil(.99*count)-1]/1000, worst=slow[-1]/1000,
                worstInterval=dict(fromFrame=start[0], toFrame=end[0], deltaMs=end[2]/1000,
                                   dropped=end[3]-start[3]),
                low1=round(1e6/mean(slow[-math.ceil(count*.01):]), 2),
                overBudget=sum(x*60 > 1000000 for x in intervals), over2=sum(x*30 > 1000000 for x in intervals),
                repeats=batches.count(0), batched=sum(x > 1 for x in batches), maxBatch=max(batches),
                dropped=rows[-1][3] - rows[0][3], interpolated=sum(bool(f & 2) for f in flags),
                airInterpolated=sum(f & 18 == 18 for f in flags), ghosts=sum(bool(f & 4) for f in flags),
                fire=sum(bool(f & 8) for f in flags))


def summarize(data, api, config, hz):
    d = data["info"]
    stage, low, window, neutral, active, cap = config
    check(d["stage"] == stage and d["window"] == list(map(int, window.split("x"))), "scene or window")
    check(d["method"] == api and d["driver"] == APIS[api] and d["cap"] == cap and d["vsync"] == "Disabled",
          "wrong backend or pacing")
    scale = min(d["window"][0] / 1280, d["window"][1] / 720) * (.625 if low else 1)
    sub = [0, 0] if stage == TOWER else [n * round(80 * scale) for n in (16, 9)]
    check(d["sub"] == sub, d["sub"])
    if stage != TOWER:
        check(d["msaa"] == ("Disabled" if low else "Msaa4X"), d["msaa"])
    check(all(abs(d[k] - hz) < .55 for k in ("refresh", "finalRefresh")), "display mode changed")
    check(not any("ERROR:" in w for w in data["warnings"]), data["warnings"])
    rows = d["rows"]
    check(d["badInputs"] == 0 and d["commits"] == rows[-1][0] - rows[0][0], "input/step mismatch")
    check(120 <= rows[0][0] < 130 and d["active"] == 120 + neutral*60 and
          d["end"] == d["active"] + active*60 and rows[-1][0] >= d["end"], "duration")
    cut = next(i for i, r in enumerate(rows) if r[0] >= d["active"])
    high = hz > 60 and cap > 60
    check(all(bool(r[4] & 1) == high for r in rows), "high-refresh flag changed")
    check(not any(r[4] & 2 for r in rows) or high, "unexpected interpolation")
    check(any(r[4] & 4 for r in rows[cut:]) and any(r[4] & 8 for r in rows[cut:]),
          "combat sequence missed afterimages or fire")
    load = data["load"]
    gpu = [x["gpuPct"] for x in load if x["gpuPct"] is not None]
    item = {k:v for k,v in d.items() if k not in ("rows", "memory")}
    item.update(before=data["before"], started=data["started"], preRollDropped=rows[0][3],
                hostCpu=round(mean(x["cpuPct"] for x in load), 1),
                hostGpu=round(mean(gpu), 1) if gpu else None, missingGpu=len(load)-len(gpu),
                maxConcurrent=max(x["godot"] for x in load) - 1, warnings=data["warnings"],
                idle=metrics(rows[:cut+1]), combat=metrics(rows[cut:]))
    if active >= 60:
        item["memory"] = d["memory"]
        item["minutes"] = []
        for i in range(1, active//60 + 1):
            nxt = next(j for j,r in enumerate(rows) if r[0] >= d["active"] + 3600*i)
            item["minutes"].append(metrics(rows[cut:nxt+1]))
            cut = nxt
    return item


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("engine", type=Path)
    parser.add_argument("output", type=Path, help="external log directory")
    parser.add_argument("evidence", type=Path, help="portable results directory")
    parser.add_argument("suite", choices=["desktop", "panel", "sizes", "soak"])
    parser.add_argument("--hz", type=int, required=True)
    parser.add_argument("--summarize-only", action="store_true")
    parser.add_argument("--resume", action="store_true")
    args = parser.parse_args()
    args.evidence.mkdir(parents=True, exist_ok=True)
    if args.suite == "desktop":
        path = args.evidence / "desktop.json"
        check(not args.summarize_only and not path.exists(), path)
        baseline(path)
        return
    host = None if args.summarize_only else Monitor()
    results = {}
    for index, config in enumerate(schedule(args.suite)):
        stage, low = config[:2]
        for api in (reversed(APIS) if index % 2 else APIS):
            name = f"{args.suite}-{args.hz}-{stage}-{'low' if low else 'high'}-{APIS[api]}"
            target = args.evidence / (name + ".json.gz")
            if not args.summarize_only and not (args.resume and target.exists()):
                check(not target.exists(), target)
                print(datetime.now(), name, flush=True)
                data = sample(args.engine, args.output.resolve() / name, api, config, host)
                target.write_bytes(gzip.compress(json.dumps(data, separators=(",", ":")).encode(), mtime=0))
            data = json.loads(gzip.decompress(target.read_bytes()))
            results[name] = row = summarize(data, api, config, args.hz)
            print(row["combat"], flush=True)
    dest = args.evidence / f"{args.suite}-{args.hz}.json"
    dest.write_text(json.dumps(results, indent=2) + "\n", encoding="utf8", newline="\n")


if __name__ == "__main__":
    main()
