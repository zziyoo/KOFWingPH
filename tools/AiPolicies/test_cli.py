"""Offline black-box tests. Supply POLICY_DLL MODEL_PATH EXCHANGE_DLL in that order."""
import argparse
from hashlib import sha256
import json
from pathlib import Path
import subprocess
import tempfile


def check(condition, case):
    if not condition:
        raise AssertionError(case)


def inspect_duel(path):
    with path.open("rb") as stream:
        check(json.loads(stream.readline())["source"] == "committed", "exchange source")
        # Keep one line pending so the verified footer is never treated as input.
        pending = stream.readline()
        frames = 0
        for following in stream:
            inputs = json.loads(pending)["input"]
            for key in ("player1", "player2"):
                bits = inputs[key]
                check(type(bits) is int and 0 <= bits <= 0xff, f"{path.name} {key} mask")
            frames += 1
            pending = following
        check(frames > 0, "no duel frames")
        return frames


def run(policy, model, exchange, folder):
    calls = 0

    def invoke(case, expected, dll, *args, creates=None):
        nonlocal calls
        calls += 1
        files = set(folder.iterdir())
        if creates is not None:
            check(creates not in files, case + " pre-existing target")
            files.add(creates)
        result = subprocess.run(["dotnet", dll, *args], cwd=folder, timeout=120,
                                stdin=subprocess.DEVNULL, stdout=subprocess.DEVNULL,
                                stderr=subprocess.DEVNULL)
        check(result.returncode == expected, f"{case} expected {expected}, got {result.returncode}")
        check(set(folder.iterdir()) == files, case + " missing output or leftover files")

    cases = [
        ("imitation", "Kai", "1", "9001"),
        ("reinforcement", "Rei", "2", "9002"),
        ("rules", "Rei", "1", "1"),
        ("untrained", "Kai", "2", "4294967295"),
        ("random", "Rei", "2", "201"),
        ("majority", "Kai", "1", "202"),
        ("head-to-head", "Kai", "1", "9003"),
    ]
    frames = 0
    for args in cases:
        out = folder / (args[0] + ".aix.jsonl")
        invoke(args[0], 0, policy, "duel", model, *args, out, creates=out)
        invoke(args[0] + " verify", 0, exchange, "verify", out)
        frames += inspect_duel(out)

    repeat = folder / "repeat.aix.jsonl"
    invoke("repeat", 0, policy, "duel", model, *cases[0], repeat, creates=repeat)
    check(repeat.read_bytes() == (folder / "imitation.aix.jsonl").read_bytes(), "duel changed")
    sentinel = b"existing output\n"
    repeat.write_bytes(sentinel)
    invoke("overwrite", 3, policy, "duel", model, *cases[0], repeat)
    check(repeat.read_bytes() == sentinel, "existing output modified")

    data = model.read_bytes()
    broken = folder / ("truncated" + model.suffix)
    large = folder / ("oversized" + model.suffix)
    broken.write_bytes(data[:len(data) // 2])
    large.write_bytes(data.ljust(1024 * 1024 + 1, b" "))
    # Re-seal with the public checksum. An incompatible version or context must
    # still be rejected even when the JSON is canonical and the checksum matches.
    def changed(field, value):
        doc = json.loads(data)
        doc["payload"][field] = value
        payload = json.dumps(doc["payload"], separators=(",", ":")).encode()
        doc["sha256"] = sha256(payload).hexdigest().upper()
        path = folder / (field + model.suffix)
        path.write_text(json.dumps(doc, separators=(",", ":")), encoding="ascii")
        return path

    rejected = folder / "rejected.aix.jsonl"
    for name, command, file, seat, seed in [
        ("unknown command", "invalid", model, "1", "9001"),
        ("zero seed", "duel", model, "1", "0"),
        ("seed overflow", "duel", model, "1", "4294967296"),
        ("bad seat", "duel", model, "3", "9001"),
        ("stale version", "duel", changed("version", 0), "1", "9001"),
        ("foreign context", "duel", changed("context", "0" * 64), "1", "9001"),
        ("truncated model", "duel", broken, "1", "9001"),
        ("oversized model", "duel", large, "1", "9001"),
    ]:
        invoke(name, 2, policy, command, file, "imitation", "Kai", seat, seed, rejected)
    return {"calls": calls, "verifiedDuels": len(cases), "frames": frames}


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("policy_dll", type=Path)
    parser.add_argument("model_path", type=Path)
    parser.add_argument("exchange_dll", type=Path)
    args = parser.parse_args()
    with tempfile.TemporaryDirectory(prefix="ai-policies-") as temp:
        counts = run(args.policy_dll.resolve(strict=True), args.model_path.resolve(strict=True),
                     args.exchange_dll.resolve(strict=True), Path(temp))
    print(json.dumps(counts, separators=(",", ":")))
