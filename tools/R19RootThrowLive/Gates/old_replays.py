"""Create old-side artifacts for the additional F34–F41 configurations of acceptance_suite."""
import hashlib
import json
import os
from pathlib import Path
import subprocess
import sys

BASE = "e9a42a676b6d880361762d7815758580ab3eb172"
FULL = ["--phase-exit", "--full-combat"]
CASES = {
    "f34": ["--explods"],
    "f35": [],
    "f36": ["--phase-exit", "--long-outro"],
    "f38": FULL,
    "f39": [*FULL, "--object-hitdef"],
    "f40": [*FULL, "--object-hitdef", "--root-cmd"],
    "f41": [*FULL, "--object-hitdef", "--root-edge"],
}


def products(folder):
    return {path.relative_to(folder).as_posix(): hashlib.sha256(path.read_bytes()).hexdigest()
            for path in sorted(folder.rglob("*")) if path.is_file()}


def baseline(out):
    if subprocess.check_output(["git", "rev-parse", "HEAD"], text=True).strip() != BASE:
        raise ValueError("run in the exact baseline")
    os.environ["PYTHONPATH"] = str(Path.cwd() / "tools/MugenImporter")
    out.mkdir(parents=True, exist_ok=False)
    for case, flags in CASES.items():
        folder = out / case
        project = "ComponentReplay" if case == "f34" else "RuntimeReplay"
        script = "component_acceptance.py" if case == "f34" else "runtime_acceptance.py"
        extra = ["--effects"] if case == "f34" else (["--full-combat"] if "--full-combat" in flags else [])
        with (out / (case + ".log")).open("w", encoding="utf-8") as log:
            def run(cmd):
                subprocess.run(cmd, stdout=log, stderr=subprocess.STDOUT, check=True)
            gen = folder / "generated"
            run([sys.executable, "tools/R19F/" + script, *flags, "--out", str(folder)])
            before = products(gen)
            run(["dotnet", "run", "--project", "tools/R19F/" + project, "-c", "Release", "--", str(gen), *extra])
            changed = [name for name, value in products(gen).items() if before.get(name) != value]
            if not changed:
                raise ValueError("no runtime receipts for " + case)
            (out / (case + ".json")).write_text(json.dumps(changed), encoding="utf-8")
            print(case, len(changed), "runtime files", flush=True)


def compare(baseline_dir, candidate_dir):
    compared = {}
    for case in CASES:
        a, b = (products(root / case / "generated") for root in (baseline_dir, candidate_dir))
        names = json.loads((baseline_dir / (case + ".json")).read_bytes())
        if not names or a.keys() != b.keys():
            raise ValueError(case + " product inventory changed")
        runtime = {name: a[name] for name in names}
        if runtime != {name: b[name] for name in names}:
            raise ValueError(case + " changed runtime receipt")
        compared[case] = dict(runtimeProducts=len(runtime), allRuntimeProductsEqual=True,
                              digest=hashlib.sha256(json.dumps(runtime, sort_keys=True).encode()).hexdigest())
    return compared


if __name__ == "__main__":
    baseline(Path(sys.argv[1]).resolve())
