"""Fixed frame tests. Run from an imported acceptance project with local H3 inputs."""
import argparse
import os
from pathlib import Path
import subprocess
import sys

TOWER = "wing-twin-dragon-tower"
STAGES = (TOWER, "stage3d-alley", "stage3d-forest", "stage3d-third-heights")
APIS = {"forward_plus": "vulkan", "gl_compatibility": "opengl3"}


def run(engine, folder, api, arguments):
    folder.mkdir(parents=True)
    print(folder, flush=True)
    command = [engine, "--path", ".", "--audio-driver", "Dummy", "--rendering-method", api,
               "--rendering-driver", APIS[api], "--disable-vsync", "--log-file",
               folder / "engine.log", *arguments]
    with (folder / "output.txt").open("wb") as log:
        subprocess.run(command, stdout=log, stderr=subprocess.STDOUT, check=True,
                       env={**os.environ, "COMBAT_OUTPUT": str(folder)}, timeout=300)


def matrix(engine, root):
    for quality in ("matrix", "low"):
        for stage in STAGES:
            if quality == "low" and stage == TOWER:
                continue
            for api in APIS:
                folder = root / quality / api / stage
                args = ["--fixed-fps", "60", "res://tools/Task4/camera/Camera.tscn", "--",
                        "--ui-auto-start=pvp", "--ui-auto-stage=" + stage, "--ui-shot-dir=" + str(folder),
                        "--ui-rounds=2", "--ui-round-time=99", "--power=1000", "--trace-frames",
                        "--probe-buffer", "--ui-initial-window=1280x720"]
                if stage != TOWER:
                    args.append("--expect-3d")
                if quality == "low":
                    args.append("--stage3d-low")
                run(engine, folder, api, args)


def gpu(engine, root):
    for api in APIS:
        folder = root / "gpu" / api
        run(engine, folder / "combat", api, ["res://tests/CombatVisuals/Probe.tscn"])
        run(engine, folder / "blend", api, ["res://tests/CombatBlend/BlendProbe.tscn", "--",
                                            "--blend-report=" + str(folder / "blend")])
        run(engine, folder / "motion", api, ["res://tests/Stage3D/StageMotionProbe.tscn", "--",
                                             "--motion-stage=stage3d-third-heights",
                                             "--motion-log=" + str(folder / "motion/motion.json")])
        run(engine, folder / "contracts", api, ["res://tests/Stage3D/StageContracts.tscn"])


def life(engine, root):
    sys.path.insert(0, str(Path("tests/Stage3D").resolve()))
    import lifecycle_o2
    from functools import partial
    from unittest.mock import patch
    with patch.object(lifecycle_o2, "capture", partial(lifecycle_o2.capture, extra=["--camera-motion-audit"])):
        lifecycle_o2.check(engine, root / "life")


if __name__ == "__main__":
    p = argparse.ArgumentParser(description=__doc__)
    p.add_argument("engine", type=Path)
    p.add_argument("output", type=Path)
    suites = {"matrix": matrix, "gpu": gpu, "life": life}
    p.add_argument("suite", choices=suites)
    a = p.parse_args()
    suites[a.suite](a.engine.resolve(), a.output.resolve())
