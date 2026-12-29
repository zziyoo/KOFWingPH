"""Compare separate fixed-delta processes. The regression gate uses JIT counts, never FPS."""
import argparse
import json
from pathlib import Path
import statistics
import subprocess


def check(ok, detail):
    if not ok:
        raise ValueError(detail)


def measure(d):
    rows = {r["Frame"]: r for r in d["rows"]}
    check(list(rows) == list(range(12, 305)) and len(d["rows"]) == d["frames"] == d["commits"] == 293
          and d["inputs"] == 304 and d["drops"] == d["bad"] == 0, "input or commit gap")
    hits = [f for f, r in rows.items() if f > 12 and r["Hp"] < rows[f-1]["Hp"]]
    check(hits == [152, 253] and rows[152]["Hp"] == 908 and rows[253]["Hp"] == 816, hits)
    result = {k: d[k] for k in ("bootMs", "vsMs", "entryMs", "heap", "rss", "allocated")}
    result["unpauseMs"] = rows[12]["Ms"]
    for label, base, hit in (("cold", d["cold"], hits[0]), ("hot", d["hot"], hits[1])):
        for phase, f in (("start", base+8), ("spawn", base+23), ("hit", hit), ("next", hit+1)):
            for key in ("Ms", "JitMs", "Methods"):
                result[f"{label}_{phase}_{key}"] = rows[f][key]
        check(rows[base+23]["Projectile"] and not rows[base+22]["Projectile"], "spawn")
        window = [rows[f] for f in range(base+1, base+61)]
        result[label+"MaxMs"] = max(r["Ms"] for r in window)
        for key in ("Methods", "JitMs", "Ms"):
            result[label+key] = sum(r[key] for r in window)
    return result


def compare(groups):
    runs = [d for group in groups.values() for d in group]
    check(len({(d["sha256"], d["stage"], d["display"], d["method"], d["adapter"]) for d in runs}) == 1,
          "state, input, event, stage or renderer mismatch")
    check(len({tuple(r["Fire"] for r in d["rows"]) for d in runs}) == 1, "changed visual clock")
    out = {k: runs[0][k] for k in ("stage", "display", "method", "adapter", "sha256", "frames", "inputs")}
    for key, group in groups.items():
        samples = [measure(d) for d in group]
        out[key] = {k: round(statistics.median(r[k] for r in samples), 4) for k in samples[0]}
    on, off = out["on"], out["off"]
    check(on["coldMethods"] < off["coldMethods"] * .7,
          f"cold main thread JIT methods off={off['coldMethods']} on={on['coldMethods']}")
    return out


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("engine", type=Path)
    parser.add_argument("output", type=Path)
    parser.add_argument("--repeat", type=int, default=3)
    parser.add_argument("--stage", default="wing-twin-dragon-tower")
    parser.add_argument("--renderer", choices=["headless", "gl_compatibility", "forward_plus"], default="headless")
    parser.add_argument("--ember", action="store_true")
    args = parser.parse_args()
    root = args.output.resolve()
    root.mkdir(parents=True)
    methods = {"off": ["--no-first-move-warmup"], "on": [], "task4": ["--no-preload"]}
    groups = {mode: [] for mode in methods}
    for i in range(args.repeat):
        for mode in (list(methods) if i % 2 == 0 else reversed(methods)):
            path = root / f"{mode}-{i}.json"
            renderer = ["--headless"] if args.renderer == "headless" else ["--rendering-method", args.renderer]
            cmd = [args.engine, "--path", ".", *renderer, "--audio-driver", "Dummy", "--fixed-fps", "60",
                   "res://tools/FirstMove/FirstMoveProbe.tscn", "--", "--ui-auto-start=pvp",
                   "--ui-auto-stage="+args.stage, "--ui-initial-window=1280x720", "--ui-rounds=2",
                   "--ui-round-time=999", "--power=1000", "--ui-quit-frame=300000",
                   "--report="+str(path), *methods[mode]]
            if args.ember:
                cmd.append("--combat-visuals=res://tests/CombatVisuals/ember.json")
            with path.with_suffix(".log").open("wb") as log:
                subprocess.run(cmd, check=True, timeout=180, stdout=log, stderr=subprocess.STDOUT)
            d = json.loads(path.read_bytes())
            check(d["stage"] == args.stage and (d["display"] == "headless" if args.renderer == "headless"
                  else d["display"] != "headless" and d["method"] == args.renderer), path)
            check([r["Frame"] for r in d["rows"] if r["Fire"] == 0] == ([153, 254] if args.ember else []), path)
            print(path, measure(d)["coldMethods"], flush=True)
            groups[mode].append(d)
    report = compare(groups)
    report.update(repeat=args.repeat, ember=args.ember)
    (root / "summary.json").write_text(json.dumps(report, indent=2) + "\n", encoding="utf8")


if __name__ == "__main__":
    main()
