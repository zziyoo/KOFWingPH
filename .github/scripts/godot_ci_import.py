"""Run a full cold/warm editor import, serializing only Godot's asset importer.

CI worktrees are disposable and exclusive. The editor ignores override.cfg; the
pinned 4.7.2 engine reads the project setting below. Restore tracked settings
byte for byte before any game or presentation subprocess is launched.
"""
import argparse
from pathlib import Path
import subprocess


def run(engine: str, root: Path, log: Path) -> int:
    root = root.resolve()
    project = root / "project.godot"
    original = project.read_bytes()
    with log.open("wb") as output:
        try:
            project.write_bytes(original + b"\n[editor]\nimport/use_multiple_threads=false\n")
            result = subprocess.run([engine, "--headless", "--editor", "--import", "--path", str(root)],
                                    stdout=output, stderr=subprocess.STDOUT)
        finally:
            project.write_bytes(original)
    code = result.returncode
    status = 128 - code if code < 0 else code
    print(f"Godot full editor import (serial; no retry), {root.name}: exit {status}; {log}")
    if status:
        # The artifact still contains the complete original stdout and stderr.
        print("\n".join(log.read_text(errors="replace").splitlines()[-8:]))
    return status


if __name__ == "__main__":
    p = argparse.ArgumentParser(description=__doc__)
    p.add_argument("--godot", required=True)
    p.add_argument("--project", type=Path, required=True)
    p.add_argument("--log", type=Path, required=True)
    a = p.parse_args()
    raise SystemExit(run(a.godot, a.project, a.log))
