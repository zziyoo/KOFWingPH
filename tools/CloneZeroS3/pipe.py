"""The candidate process receives only three private programs, physical masks and slot operations."""
import json
import os
from pathlib import Path
import shutil
import subprocess
from tempfile import TemporaryDirectory

BIN = Path(__file__).resolve().parent / "Run/bin/Release/net8.0"
ASSEMBLIES = {"Run.dll", "NewKOF.BattleCore.dll"}


def check_dependencies(deps):
    allowed = {"Run", "NewKOF.BattleCore", "NewKOF.BattleCore.Reference"}
    targets = deps["targets"]
    if len(targets) != 1:
        raise ValueError("Unexpected runtime target count")
    files = set()
    for name, spec in next(iter(targets.values())).items():
        if name.split("/")[0] not in allowed or set(spec) & {"native", "runtimeTargets"}:
            raise ValueError(f"Unexpected dependency {name}")
        files.update(spec.get("runtime", {}))
    if files != ASSEMBLIES:
        raise ValueError(f"Unexpected runtime assemblies {files}")


def stage(out, folder):
    check_dependencies(json.loads((BIN / "Run.deps.json").read_bytes()))
    for name in ASSEMBLIES | {"Run.deps.json", "Run.runtimeconfig.json"}:
        os.link(BIN / name, folder / name)
    paths = []
    for version, name in zip(("s0", "s1", "s3"), ("s0-final", "s1", out.name), strict=True):
        path = folder / f"{version}.json"
        os.link(out.parent / name / "entry.json", path)
        paths.append(path)
    return paths


class Core:
    def __init__(self, out):
        self.temp = TemporaryDirectory(prefix="host-", dir=out)
        try:
            folder = Path(self.temp.name).resolve()
            work = folder / "empty"
            work.mkdir()
            paths = stage(out, folder)
            dotnet = Path(shutil.which("dotnet")).resolve()
            self.log = out / "core.err"
            keep = {"TEMP", "TMP", "TMPDIR", "SYSTEMROOT", "WINDIR", "LOCALAPPDATA", "APPDATA",
                    "DOTNET_CLI_HOME", "DOTNET_ROOT", "DOTNET_NOLOGO", "DOTNET_CLI_TELEMETRY_OPTOUT",
                    "DOTNET_PROCESSOR_COUNT", "DOTNET_MULTILEVEL_LOOKUP"}
            env = {k: v for k, v in os.environ.items() if k.upper() in keep}
            env["PATH"] = str(dotnet.parent)
            with self.log.open("wb") as err:
                self.process = subprocess.Popen([dotnet, folder / "Run.dll", *paths], cwd=work, env=env,
                                                stdin=subprocess.PIPE, stdout=subprocess.PIPE, stderr=err,
                                                creationflags=getattr(subprocess, "CREATE_NO_WINDOW", 0))
            if json.loads(self.read()).get("Hidden") is not True:
                raise RuntimeError("Expected hidden program")
        except Exception:
            self.close()
            raise

    def read(self):
        value = self.process.stdout.readline()
        if not value:
            raise RuntimeError(self.log.read_text("utf-8", errors="replace")[-2000:])
        return value.rstrip(b"\r\n")

    def call(self, command):
        self.process.stdin.write((command + "\n").encode("ascii"))
        self.process.stdin.flush()
        return self.read()

    def close(self):
        if hasattr(self, "process"):
            self.process.stdin.close()
            self.process.wait(15)
            self.process.stdout.close()
        self.temp.cleanup()

    def __enter__(self):
        return self

    def __exit__(self, exc, value, tb):
        self.close()
        if exc is None and self.process.returncode != 0:
            raise RuntimeError("Candidate exited abnormally")
