"""Black-box offline regression. Run with python3 -B tools/AiExchange/test_cli.py DLL."""
import argparse
import hashlib
import json
from pathlib import Path
import re
import subprocess
import tempfile


ROOT = Path(__file__).resolve().parents[2]
STRING_OR_SPACE = re.compile(rb'"(?:[^"\\]|\\.)*"|(\s)')
SHA256 = re.compile(r"[0-9a-fA-F]{64}")


def check(condition, case):
    if not condition:
        raise AssertionError(case)


def unique_object(pairs):
    result = dict(pairs)
    check(len(result) == len(pairs), "duplicate output key")
    return result


def reject_constant(_):
    raise ValueError("non-finite JSON number")


def read_jsonl(data):
    check(data.endswith(b"\n") and b"\r" not in data and not data.startswith(b"\xef\xbb\xbf"),
          "expected UTF-8 without BOM and LF-terminated rows")
    lines = data[:-1].split(b"\n")
    rows = []
    for line in lines:
        check(line and not any(m[1] for m in STRING_OR_SPACE.finditer(line)), "noncompact row")
        rows.append(json.loads(line.decode("utf-8"), object_pairs_hook=unique_object,
                               parse_constant=reject_constant))
    return lines, rows


def replace_field(line, name, old, new):
    # Keep every unrelated byte, including the writer's escaping and property order.
    def field(value):
        return json.dumps({name: value}, separators=(",", ":")).encode("ascii")[1:-1]

    check(field(old) in line, "missing mutation target " + name)
    return line.replace(field(old), field(new), 1)


def invalid_files(lines, rows):
    header, first = rows[:2]

    # Recompute the public checksum. An intact envelope alone must never
    # make stale rules, fabricated observations or forged outcomes acceptable.
    def sealed(body):
        content = b"\n".join(body) + b"\n"
        digest = hashlib.sha256(content).hexdigest().upper()
        footer = replace_field(lines[-1], "sha256", rows[-1]["sha256"], digest)
        return content + footer + b"\n"

    def changed(index, line):
        if index == len(lines) - 1:
            return b"\n".join(lines[:-1] + [line]) + b"\n"
        return sealed(lines[:index] + [line] + lines[index + 1:-1])

    yield "extra-property", changed(0, b'{"unexpected":0,' + lines[0][1:])
    yield "duplicate-key", changed(0, b'{"seed":42,' + lines[0][1:])
    yield "path-id", changed(0, replace_field(lines[0], "id", header["p1"]["id"], "../Kai"))
    for key, value in (("version", -1 if isinstance(header["version"], int) else "unsupported"),
                       ("validThrough", "2000-01-01"), ("seed", 43)):
        yield key, changed(0, replace_field(lines[0], key, header[key], value))
    for name in ("coreVersion", "stateVersion", "policyVersion", "featureVersion", "hz"):
        yield name, changed(0, replace_field(lines[0], name, header[name], header[name] + 1))
    yield "rules", changed(0, replace_field(lines[0], "wins", 2, 3))
    yield "definition", changed(0, replace_field(lines[0], "sha256", header["p1"]["sha256"], "0" * 64))
    yield "observation", changed(1, replace_field(lines[1], "health", 1000, 999))
    yield "round", changed(1, replace_field(lines[1], "round", 1, 2))
    yield "frame", changed(1, replace_field(lines[1], "frame", 0, 1))
    yield "score", changed(len(lines)-1, replace_field(lines[-1], "p1Wins", rows[-1]["result"]["p1Wins"], 42))
    yield "oversized", changed(1, b" " * 2049)
    yield "unknown-source", changed(0, replace_field(lines[0], "source", header["source"], "remote"))
    yield "ai-taunt", changed(1, replace_field(lines[1], "player2", first["input"]["player2"], 256))
    yield "mask", changed(1, replace_field(lines[1], "player1", first["input"]["player1"], 0x8000))
    for key in ("stateSha256", "eventSha256"):
        digest = first[key]
        altered = ("1" if digest[0] == "0" else "0") + digest[1:]
        yield key, changed(1, replace_field(lines[1], key, digest, altered))
    yield "out-of-order", sealed([lines[0], lines[2], lines[1], *lines[3:-1]])
    yield "missing-frame", sealed(lines[:2] + lines[3:-1])
    yield "bad-digest", changed(len(lines)-1, replace_field(lines[-1], "sha256", rows[-1]["sha256"], "0" * 64))
    yield "missing-footer", b"\n".join(lines[:-1]) + b"\n"
    yield "truncated", changed(len(lines) - 1, lines[-1][:-1])
    yield "bom", changed(0, b"\xef\xbb\xbf" + lines[0])
    yield "whitespace", changed(0, b" " + lines[0])
    yield "crlf", b"\r\n".join(lines) + b"\r\n"


def run(dll, folder):
    counts = {"accepted": 0, "overwriteRejected": 0, "invalidFiles": 0, "calls": 0}

    def invoke(case, *args, accept=True):
        result = subprocess.run(["dotnet", dll, *args], cwd=ROOT, timeout=120,
                                stdin=subprocess.DEVNULL, stdout=subprocess.DEVNULL,
                                stderr=subprocess.DEVNULL)
        expected = 0 if accept else (3 if case.endswith(" overwrite") else 2)
        check(result.returncode == expected, f"{case}: exit {result.returncode}, expected {expected}")
        counts["calls"] += 1
        counts["accepted"] += int(accept)

    def write(command, out, *options):
        invoke(command[0], *command, out, *options)
        data = out.read_bytes()
        sentinel = b"preserve existing output\n"
        out.write_bytes(sentinel)
        invoke(command[0] + " overwrite", *command, out, *options, accept=False)
        check(out.read_bytes() == sentinel, "existing output modified")
        counts["overwriteRejected"] += 1
        out.write_bytes(data)
        return data

    replay = folder / "generated.jsonl"
    options = ("--p1", "Kai", "--p2", "Kai", "--seconds", "5", "--seed", "42")
    data = write(("generate",), replay, *options)
    lines, rows = read_jsonl(data)
    check(len(rows) >= 5, "too few rows for frame mutations")
    header = rows[0]
    check({"version", "seed", "validThrough", "p1", "p2", "rules", "coreVersion"} <= header.keys()
          and header["seed"] == 42, "header")
    check(header["validThrough"] is None or re.fullmatch(r"\d{4}-\d{2}-\d{2}", header["validThrough"]),
          "validThrough")
    for seat in ("p1", "p2"):
        player = header[seat]
        check(player["id"].lower() == "kai" and SHA256.fullmatch(player["sha256"]), "player")
    frames = rows[1:-1]
    for row in frames:
        check({"round", "input", "before", "stateSha256", "eventSha256"} <= row.keys()
              and {"frame", "player1", "player2"} <= row["input"].keys()
              and all(SHA256.fullmatch(row[key]) for key in ("stateSha256", "eventSha256")),
              "frame")
    check(isinstance(rows[-1], dict) and "input" not in rows[-1], "footer")
    counts["frames"] = len(frames)
    invoke("verify", "verify", replay)
    repeat = folder / "repeat.jsonl"
    invoke("repeat", "generate", repeat, *options)
    check(repeat.read_bytes() == data, "nondeterministic generation")
    check(write(("import", replay), folder / "imported.jsonl") == data, "import changed bytes")
    for mode in ("imitation", "reinforcement"):
        for seat in ("1", "2"):
            out = folder / f"{mode}-{seat}.jsonl"
            exported = write(("export", replay, mode, seat), out)
            examples = read_jsonl(exported)[1]
            check(len(examples) == len(frames), "export row count")
            for example, frame in zip(examples, frames):
                obs = example["observation"]
                check(set(obs) == {"round","frame","timer","self","opponent"}, "observation keys")
                for actor in (obs["self"], obs["opponent"]):
                    check(set(actor) == {"fighter","wins","health","power","x","y","vx","vy",
                                         "facing","logicState","hitstop","projectiles"}, "feature allowlist")
                check(obs["self"] == frame["before"]["p" + seat] and
                      obs["opponent"] == frame["before"]["p" + str(3 - int(seat))], "seat projection")
                check(example["action"] == frame["input"]["player" + seat], "action")
                if mode == "imitation":
                    check(set(example) == {"observation", "action"}, "imitation leaked extra labels")
                else:
                    check(example["next"]["frame"] == obs["frame"] + 1, "next frame")
            if mode == "reinforcement":
                check(examples[-1]["matchEnded"] and examples[-1]["roundEnded"], "terminal flags")
    check(replay.read_bytes() == data, "source modified")
    bad, out = folder / "bad.jsonl", folder / "rejected.jsonl"
    for case, invalid in invalid_files(lines, rows):
        bad.write_bytes(invalid)
        invoke(case + " verify", "verify", bad, accept=False)
        check(bad.read_bytes() == invalid, case + " modified by verify")
        invoke(case + " import", "import", bad, out, accept=False)
        check(not out.exists() and not out.is_symlink(), case + " created output")
        counts["invalidFiles"] += 1
    with bad.open("wb") as sparse:
        sparse.truncate(64*1024*1024+1)
    invoke("file limit", "verify", bad, accept=False)
    invoke("invalid export", "export", bad, "imitation", "1", out, accept=False)
    check(not out.exists(), "malformed sample exported")
    return counts


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("dll", type=Path)
    args = parser.parse_args()
    with tempfile.TemporaryDirectory(prefix="ai-exchange-") as temp:
        result = run(args.dll.resolve(strict=True), Path(temp))
    print(json.dumps(result, separators=(",", ":")))
