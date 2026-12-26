"""Time the O2 stage matrix using the existing real-time StageBenchmark (Windows/NVIDIA)."""
import argparse
import ctypes as c
import hashlib
import json
import math
import statistics
import subprocess
import time
from pathlib import Path


class HostLoad:
    """Machine-wide observations, including Godot. They do not establish an idle baseline."""

    def __init__(self):
        self.nv = c.CDLL("nvml.dll")
        self.handle = c.c_void_p()
        self.call("nvmlInit_v2")
        self.call("nvmlDeviceGetHandleByIndex_v2", 0, c.byref(self.handle))
        name = c.create_string_buffer(128)
        self.call("nvmlDeviceGetName", self.handle, name, len(name))
        self.gpu = name.value.decode()
        self.last = self.cpu()

    def call(self, fn, *args):
        code = getattr(self.nv, fn)(*args)
        if code:
            raise RuntimeError(f"{fn}: NVML error {code}")

    @staticmethod
    def cpu():
        idle, kernel, user = c.c_ulonglong(), c.c_ulonglong(), c.c_ulonglong()
        if not c.windll.kernel32.GetSystemTimes(c.byref(idle), c.byref(kernel), c.byref(user)):
            raise c.WinError()
        return idle.value, kernel.value + user.value

    def sample(self):
        old_idle, old_total = self.last
        self.last = idle, total = self.cpu()
        rates = (c.c_uint * 2)()
        self.call("nvmlDeviceGetUtilizationRates", self.handle, rates)
        busy = 100 * (1 - (idle - old_idle) / (total - old_total))
        return {"cpuPct": round(busy, 1), "gpuPct": rates[0]}


def dump(path, obj):
    path.write_text(json.dumps(obj, indent=2) + "\n", encoding="utf8")


def measure(godot, raw, method, driver, stage, low, seconds, monitor):
    command = [str(godot), "--path", ".", "--rendering-method", method, "--rendering-driver", driver,
               "--disable-vsync", "--audio-driver", "Dummy", "--log-file", str(raw.with_suffix(".log")),
               "res://tests/Stage3D/StageBenchmark.tscn", "--", "--ui-auto-start=pvp",
               "--ui-auto-stage=" + stage, "--ui-initial-window=1280x720", "--ui-rounds=2",
               "--ui-round-time=99", "--power=1000", "--ui-quit-frame=300000", "--no-preload",
               "--perf-probe", "--measure=" + str(raw), "--measure-seconds=" + str(seconds)]
    if low:
        command.append("--stage3d-low")
    monitor.last = monitor.cpu()
    time.sleep(.5)
    host = {"gpu": monitor.gpu, "preLaunch": monitor.sample(), "running": []}
    with raw.with_suffix(".txt").open("w") as log:
        start = time.monotonic()
        with subprocess.Popen(command, stdout=log, stderr=subprocess.STDOUT) as proc:
            while True:
                try:
                    code = proc.wait(timeout=.5)
                    break
                except subprocess.TimeoutExpired:
                    elapsed = time.monotonic() - start
                    if elapsed > 180:
                        proc.kill()
                        raise TimeoutError(raw)
                    host["running"].append({"seconds": round(elapsed, 2), **monitor.sample()})
    dump(raw.with_suffix(".load.json"), host)
    if code:
        raise subprocess.CalledProcessError(code, command)


def summarize(raw, driver, stage, low, seconds):
    data = json.loads(raw.read_text(encoding="utf8"))
    host = json.loads(raw.with_suffix(".load.json").read_text(encoding="utf8"))
    log = raw.with_suffix(".log").read_text(encoding="utf8")
    labels = ("Vulkan", "Forward+") if driver == "vulkan" else ("OpenGL", "Compatibility")
    background = [data["sceneWidth"], data["sceneHeight"]]
    if not (all(label in log for label in labels) and "ERROR:" not in log and "[StageBenchmark]" in log
            and data["stage"] == stage and host["gpu"] in data["gpu"] and data["maxFps"] == 0
            and data["window"] == [1280, 720] and data["seconds"] == seconds and data["ticks"]
            and len(data["samples"]) == 24 and background == ([800, 450] if low else [1280, 720])):
        raise ValueError(f"Check engine, GPU, time, resolution or stage in {raw}")
    ms = sorted(1000 * t / data["hz"] for t in data["ticks"])
    elapsed = sum(data["ticks"]) / data["hz"]
    steps = data["end"] - data["start"]
    load = {}
    for metric in ("cpuPct", "gpuPct"):
        values = [row[metric] for row in host["running"]]
        load[metric] = {"mean": round(statistics.mean(values), 1), "max": max(values)}
    return {
        "gpu": data["gpu"], "background": background, "logicRange": [data["start"], data["end"]],
        "elapsedSeconds": round(elapsed, 4), "observedLogicHz": round(steps / elapsed, 2),
        "droppedSteps": data["dropped"], "renderFrames": len(ms), "meanFps": round(len(ms) / elapsed, 2),
        "p50Ms": round(statistics.median(ms), 3), "p95Ms": round(ms[math.ceil(.95 * len(ms)) - 1], 3),
        "p99Ms": round(ms[math.ceil(.99 * len(ms)) - 1], 3), "maxMs": round(max(ms), 3),
        "over16_67ms": sum(t > 1000 / 60 for t in ms),
        "stageDrawCalls": statistics.median(s["setDrawCalls"] for s in data["samples"]),
        "stageTriangles": statistics.median(s["setTriangles"] for s in data["samples"]),
        "hostPreLaunch": host["preLaunch"], "hostRunning": load,
        "rawSha256": hashlib.sha256(raw.read_bytes()).hexdigest(),
        "loadSha256": hashlib.sha256(raw.with_suffix(".load.json").read_bytes()).hexdigest(),
    }


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("godot", type=Path)
    parser.add_argument("output", type=Path)
    parser.add_argument("--seconds", type=int, choices=range(4, 85), default=4, metavar="4..84")
    mode = parser.add_mutually_exclusive_group()
    mode.add_argument("--summarize-only", action="store_true")
    mode.add_argument("--resume", action="store_true")
    args = parser.parse_args()
    folder = args.output.resolve()
    folder.mkdir(parents=True, exist_ok=True)
    monitor = None if args.summarize_only else HostLoad()
    results = {
        "window": [1280, 720], "vsync": False, "audio": "Dummy", "fixedFps": False,
        "warmupSteps": 120, "targetSteps": args.seconds * 60,
        "loadScope": "GetSystemTimes and NVML, 0.5s pre-launch and throughout process including menus, "
                     "Godot and concurrent workloads. No idle-performance claim.",
        "cases": {},
    }
    for stage in ("stage3d-alley", "stage3d-forest"):
        for low in (False, True):
            for method, driver in (("forward_plus", "vulkan"), ("gl_compatibility", "opengl3")):
                name = f"{stage}-{'low' if low else 'high'}-{driver}"
                raw = folder / (name + ".json")
                if monitor and not (args.resume and raw.exists()):
                    if raw.exists():
                        raise FileExistsError(raw)
                    print("Measuring", name, flush=True)
                    measure(args.godot, raw, method, driver, stage, low, args.seconds, monitor)
                row = summarize(raw, driver, stage, low, args.seconds)
                results["cases"][name] = row
                print(name, row, flush=True)
    dump(folder / "summary.json", results)


if __name__ == "__main__":
    main()
