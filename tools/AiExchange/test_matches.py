"""Repeat the four synthetic duels and compare with the committed summary."""
import argparse
from hashlib import sha256
import json
from pathlib import Path
import subprocess
import tempfile


ROOT = Path(__file__).resolve().parents[2]


def run(dll, expected, folder):
    recorded = folder / "duel.aix.jsonl"
    verified = folder / "verified.aix.jsonl"
    p1, p2 = expected["p1"], expected["p2"]
    for args in [
        ("generate", recorded, "--p1", p1, "--p2", p2, "--seed", str(expected["seed"]),
         "--seconds", str(expected["seconds"])),
        ("verify", recorded),
        ("import", recorded, verified),
    ]:
        result = subprocess.run(["dotnet", dll, *args], cwd=ROOT, check=True,
                                stdin=subprocess.DEVNULL, stdout=subprocess.PIPE, timeout=120)
        if json.loads(result.stdout) != expected["result"]:
            raise AssertionError(f"{p1}/{p2} {args[0]} summary changed")
    data = recorded.read_bytes()
    if verified.read_bytes() != data or sha256(data).hexdigest() != expected["sha256"]:
        raise AssertionError(f"{p1}/{p2} exchange bytes changed")
    print(f'{p1}/{p2} passed {expected["result"]["frames"]} frames')


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("dll", type=Path)
    tool = parser.parse_args().dll.resolve(strict=True)
    summary = ROOT / "docs" / "ai-offline-exchange" / "summary.json"
    cases = json.loads(summary.read_text(encoding="utf-8"))["matches"]
    if len(cases) != 4 or {(c["p1"], c["p2"]) for c in cases} != {
        (a, b) for a in ("Kai", "Rei") for b in ("Kai", "Rei")
    }:
        raise AssertionError("expected all four public seat combinations")
    for case in cases:
        with tempfile.TemporaryDirectory(prefix="ai-match-") as temp:
            run(tool, case, Path(temp))
