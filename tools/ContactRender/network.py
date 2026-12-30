"""Give each run a fresh profile. Compare confirmed state bytes from the in-process peer probe."""
import argparse
import json
import os
from pathlib import Path
import subprocess


def exercise(engine, root, enabled):
    profile = root / ("on" if enabled else "off")
    settings = profile / "godot/app_userdata/NewKOF/settings.json"
    settings.parent.mkdir(parents=True)
    if enabled:
        settings.write_text(json.dumps(dict(schemaVersion=1, runBlurPercent=100, hyperJumpBlurPercent=100)))
    command = [engine, "--headless", "--path", ".", "--audio-driver", "Dummy", "--quit-after", "180",
               "res://tools/ContactRender/NetworkRenderProbe.tscn", "--", "--hp=35"]
    if enabled:
        command.append("--expect-blur")
    log = profile / "run.log"
    with log.open("wb") as stream:
        result = subprocess.run(command, env=dict(os.environ, XDG_DATA_HOME=str(profile)),
                                timeout=180, stdout=stream, stderr=subprocess.STDOUT)
    trace = log.read_text()
    pairs = [line for line in trace.splitlines() if line.startswith("[NetworkPair]")]
    if result.returncode or "ERROR:" in trace or "NETWORK_RENDER_PASS training=5 pairs=4" not in trace or len(pairs) != 4:
        raise RuntimeError(f"{log}\n{trace[-1800:]}")
    return pairs


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("engine")
    parser.add_argument("output", type=Path)
    args = parser.parse_args()
    root = args.output.resolve()
    root.mkdir(parents=True, exist_ok=False)
    off = exercise(args.engine, root, False)
    on = exercise(args.engine, root, True)
    if off != on:
        raise RuntimeError(f"Confirmed checkpoints differ\n{off}\n{on}")
    print(*off, "NETWORK_RENDER_MATCH off=on", sep="\n")
