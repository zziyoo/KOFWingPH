"""Offline credit audit regression. Supply AiPolicies.dll and the old AiExchange.dll."""
import argparse
from hashlib import sha256
import json
from pathlib import Path
import subprocess
import tempfile


def check(condition, case):
    if not condition:
        raise AssertionError(case)


def snapshot(folder):
    files = {}
    for path in folder.iterdir():
        check(not path.is_symlink() and path.is_file(), f"unexpected entry {path.name}")
        stat = path.stat()
        files[path.name] = (stat.st_ino, stat.st_mtime_ns, stat.st_mode, path.read_bytes())
    return files


def invalid_files(data):
    # Change one field, retaining the writer's original property order and escaping.
    lines = data.splitlines(keepends=True)
    header, frame, footer = map(json.loads, (lines[0], lines[1], lines[-1]))
    check(sha256(data[:-len(lines[-1])]).hexdigest().upper() == footer["sha256"], "source digest")

    def replace(line, field, old, new):
        def token(value):
            return json.dumps({field: value}, separators=(",", ":")).encode("ascii")[1:-1]
        check(old != new and line.count(token(old)) == 1, f"mutation target {field}")
        return line.replace(token(old), token(new), 1)

    def reseal(index, field, old, new):
        body = lines[:-1]
        body[index] = replace(body[index], field, old, new)
        content = b"".join(body)
        digest = sha256(content).hexdigest().upper()
        return content + replace(lines[-1], "sha256", footer["sha256"], digest)

    yield "expired", reseal(0, "validThrough", header["validThrough"], "2000-01-01")
    yield "version", reseal(0, "version", header["version"], 0)
    bits = frame["input"]["player1"]
    yield "input", reseal(1, "player1", bits, bits ^ 0x10)
    for field in ("eventSha256", "stateSha256"):
        old = frame[field]
        yield field, reseal(1, field, old, ("1" if old[0] == "0" else "0") + old[1:])


def run(policy, reader, folder):
    def invoke(case, expected, dll, *args):
        result = subprocess.run(["dotnet", dll, *args], cwd=folder, timeout=120,
                                stdin=subprocess.DEVNULL, capture_output=True)
        check(result.returncode == expected,
              f"{case} expected exit {expected}, got {result.returncode}, stderr={result.stderr[:300]!r}")
        check(not expected or result.stdout == b"", case + " stdout on rejection")
        return result.stdout

    def audit(case, source, expected=0):
        before = snapshot(folder)
        output = invoke(case, expected, policy, "audit-credit", source)
        check(snapshot(folder) == before, case + " changed files")
        return output

    pairs = (("Kai", "Kai"), ("Rei", "Rei"), ("Kai", "Rei"), ("Rei", "Kai"))
    total_frames = 0
    for p1, p2 in pairs:
        case = f"{p1}-{p2}"
        replay = folder / f"{case}.jsonl"
        generated = invoke(case, 0, reader, "generate", replay, "--p1", p1, "--p2", p2,
                           "--seconds", "5", "--seed", "63501")
        frames = json.loads(generated)["frames"]
        check(type(frames) is int and frames > 0 and frames == replay.read_bytes().count(b"\n") - 2,
              case + " generated frame count")
        total_frames += frames
        output = audit(case, replay)
        check(audit(case + " repeat", replay) == output, case + " nondeterministic audit")
        report = json.loads(output)
        check(type(report["version"]) is int and report["version"] == 1, case + " version")
        check(type(report["frames"]) is int and report["frames"] == frames, case + " frames")
        check(isinstance(report["seats"], list) and len(report["seats"]) == 2, case + " seats")
        for seat in report["seats"]:
            fields = ("dealt", "moveDamage", "unresolvedDamage", "blockDamage")
            check(all(type(seat[k]) is int and seat[k] >= 0 for k in fields), case + " damage values")
            check(seat["dealt"] == seat["moveDamage"] + seat["unresolvedDamage"], case + " damage sum")
            check(seat["blockDamage"] == 0, case + " block damage")

    bad = folder / "bad.jsonl"
    rejected = 0
    for case, data in invalid_files((folder / "Kai-Rei.jsonl").read_bytes()):
        bad.write_bytes(data)
        audit(case, bad, 2)
        rejected += 1
    audit("missing", folder / "missing.jsonl", 3)
    audit("URL", "https://example.invalid/replay.jsonl", 2)
    return {"duels": len(pairs), "frames": total_frames, "audits": 2 * len(pairs),
            "resealedRejected": rejected, "pathsRejected": 2}


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("policy_dll", type=Path)
    parser.add_argument("oldreader_dll", type=Path)
    args = parser.parse_args()
    with tempfile.TemporaryDirectory(prefix="ai-credit-") as temp:
        counts = run(args.policy_dll.resolve(strict=True), args.oldreader_dll.resolve(strict=True),
                     Path(temp).resolve())
    print(json.dumps(counts, separators=(",", ":")))
