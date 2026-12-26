"""Replay archived F4 generated inputs without carrying forward any expected output files."""
import argparse
import hashlib
import json
import os
from pathlib import Path
import shutil
import subprocess
import sys

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "tools/R19RootThrowLive/Gates"))
from old_replays import CASES

ORIGINAL = {
    "f23": ("ComponentReplay", "core-execution.json"),
    "f25": ("ComponentReplay", "core-execution.json"),
    "f26": ("WinnerOutroReplay", "winner-outro-core-receipt.json"),
    "f29": ("WinnerOutroReplay", "winner-outro-core-receipt.json"),
    "f30": ("WinnerSelectorReplay", "winner-selector-core-receipt.json"),
    **{f"f{i}": ("WinnerRootReplay", "winner-root-core-receipt.json") for i in (31, 32, 33)},
}


def inputs(frozen, live, names):
    for p in frozen.rglob("*"):
        if not p.is_file() or p.suffix not in (".json", ".png"):
            continue
        rel = p.relative_to(frozen)
        if rel.as_posix() not in names:
            (live / rel).parent.mkdir(parents=True, exist_ok=True)
            shutil.copyfile(p, live / rel)


def compare(root, frozen, out):
    out.mkdir(parents=True, exist_ok=False)
    built = {}
    summary = {}
    env = dict(os.environ, DOTNET_PROCESSOR_COUNT="3", UseSharedCompilation="false")
    for case in [*ORIGINAL, "f27", "f10", *CASES]:
        path = out / case
        args = [path]
        archive = frozen / "full/baseline" / case
        if case in ORIGINAL:
            archive /= "generated"
            project, name = ORIGINAL[case]
            names = [name]
        elif case == "f27":
            project = "WinnerOutroReplay"
            names = ["p1/winner-outro-core-receipt.json"]
            args = [path / "p1", path / "p2"]
        elif case == "f10":
            project = "CombatObjectReplay"
            names = []
            args = [path / "canonical", "--f10"]
        else:
            archive = frozen / "full" / case / "generated"
            names = json.loads((frozen / "old" / (case + ".json")).read_bytes())
            project = "ComponentReplay" if case == "f34" else "RuntimeReplay"
            if case == "f34":
                args.append("--effects")
            elif "--full-combat" in CASES[case]:
                args.append("--full-combat")
        inputs(archive, path, names)
        if not path.is_dir() or any((path / n).exists() for n in names):
            raise ValueError("expected archived inputs only: " + case)
        log = out / (case + ".log")
        if project not in built:
            artifacts = out / "build"
            with (out / (project + ".log")).open("w") as f:
                subprocess.run(["dotnet", "build", "tools/R19F/" + project, "-c", "Release",
                                "--artifacts-path", artifacts, "-m:1", "-p:RunAnalyzers=false"],
                               env=env, cwd=root, stdout=f, stderr=subprocess.STDOUT, check=True)
            built[project] = artifacts / "bin" / project / "release" / (project + ".dll")
        with log.open("w") as f:
            subprocess.run(["dotnet", built[project], *args], cwd=root, stdout=f,
                           env=env, stderr=subprocess.STDOUT, check=True)
        def outcomes(file):
            return [s for s in file.read_text(encoding="utf-8-sig").splitlines()
                    if s.startswith(("seat=", "scenario=", "12/12", "26/26"))]
        if case == "f10":
            result = outcomes(log)
            if not result or result != outcomes(archive.with_suffix(".log")):
                raise ValueError("changed object clock")
            summary[case] = {"matchedOutcomeLines": len(result)}
        else:
            if not names or any((archive / n).read_bytes() != (path / n).read_bytes() for n in names):
                raise ValueError("changed replay " + case)
            row = {n: hashlib.sha256((path / n).read_bytes()).hexdigest() for n in names}
            summary[case] = {"runtimeFiles": row}
            if case in ORIGINAL:
                cases = json.loads((path / names[0]).read_bytes())["cases"]
                summary[case].update(cases=len(cases), restored=sum(
                    item.get("exactRestoredFrames", item.get("exact", 0)) for item in cases))
        print(root.name, case, "matches F4", flush=True)
    return summary


if __name__ == "__main__":
    parser = argparse.ArgumentParser()
    parser.add_argument("frozen", type=Path)
    parser.add_argument("out", type=Path)
    args = parser.parse_args()
    old, new = [compare(p, args.frozen.resolve(), args.out.resolve() / p.name)
                for p in (ROOT.parent / "base", ROOT)]
    if (old != new or sum(x.get("cases", 0) for x in new.values()) != 42
            or sum(x.get("restored", 0) for x in new.values()) != 3166
            or sum(len(new[k]["runtimeFiles"]) for k in CASES) != 11):
        raise ValueError("incomplete paired run")
    (ROOT / "docs/r19-root-throw-real/old-graphs.json").write_bytes((json.dumps(new, indent=2)+"\n").encode())
