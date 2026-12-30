"""Recreate selected development duels and check their bytes with an independent v1 reader."""
import argparse
from hashlib import sha256
import json
from pathlib import Path
import subprocess
from tempfile import TemporaryDirectory


def run(policy, reader, original, revised, development, folder, *, v3=False):
    def invoke(*args, code=0):
        result = subprocess.run(["dotnet", *args], cwd=folder, stdin=subprocess.DEVNULL,
                                stdout=subprocess.PIPE, timeout=150)
        if result.returncode != code:
            raise AssertionError(f"{args[1]} returned {result.returncode}, expected {code}")
        if code == 0:
            return json.loads(result.stdout)

    report = json.loads(development.read_bytes())
    if report["development"] is not True:
        raise ValueError("Expected the development report")
    command = "duel-v3" if v3 else "duel-v2"
    candidates = [("commands", 14), ("curriculum", 3)] if v3 else [("imitation", 14), ("reinforcement", 3)]
    for mode, index in [("temporal", 0), ("adaptive", 9), *candidates]:
        out = folder / f"{mode}.aix.jsonl"
        record = invoke(policy, command, original, revised, "development", str(index), mode, out)
        row = next(r for r in report["reports"] if r["mode"] == mode)["results"][index]
        if not (sha256(out.read_bytes()).hexdigest().upper() == row["sha256"] == record["sha256"]):
            raise AssertionError("Standalone game diverged from the batch")
        copy = folder / f"{mode}-verified.aix.jsonl"
        if (invoke(reader, "import", out, copy) != record["result"] or
                out.read_bytes() != copy.read_bytes()):
            raise AssertionError("v1 import changed the game")
    broken = folder / "bad.aipolicy.json"
    target = folder / "rejected.aix.jsonl"
    for field, value in [("version", 1), ("context", "0" * 64), ("format", "unknown")]:
        doc = json.loads(revised.read_bytes())
        doc["body"][field] = value
        raw = json.dumps(doc["body"], separators=(",", ":")).encode()
        doc["sha256"] = sha256(raw).hexdigest().upper()
        broken.write_text(json.dumps(doc, separators=(",", ":")), encoding="ascii")
        invoke(policy, command, original, broken, "development", "0", "adaptive", target, code=2)
    for old, new, index in [(original, revised, "16"), (original, revised, "-1"),
                            (original, original, "0"), (revised, revised, "0")]:
        invoke(policy, command, old, new, "development", index, "temporal", target, code=2)
    if target.exists():
        raise AssertionError("Rejected input produced an output")
    print("Four development matches identical with v1, seven malformed requests rejected.")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    for name in ("policy", "reader", "original", "revised", "development"):
        parser.add_argument(name, type=Path)
    parser.add_argument("--v3", action="store_true", help="Use the paired v2 and v3 models")
    options = parser.parse_args()
    v3 = vars(options).pop("v3")
    with TemporaryDirectory(prefix="ai-exchange-") as temp:
        run(*(p.resolve(strict=True) for p in vars(options).values()), Path(temp), v3=v3)
