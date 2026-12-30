"""Read three explicitly selected public contact_match_replay.py fixtures. Never discover files."""
import argparse
from hashlib import sha256
import json
from pathlib import Path
import struct
import subprocess
import sys
from tempfile import TemporaryDirectory

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE.parent / "Credit"))
from test_cli import check, snapshot


def mutations(raw):
    body = raw[:-32]
    check(sha256(body).digest() == raw[-32:] and body[:4] == b"NKMR", "fixture checksum")
    config = 20
    for _ in range(3):
        config += 1 + body[config]
    start = config + 64 + 9
    first = start + 5 + 8 * body[start]
    middle = first + 40 * struct.unpack_from("<i", body, start + 1)[0]
    check(body[start] == 11 and body[start - 1] == 2 and body[middle] == 11, "fixture shape")

    def seal(b):
        return b + sha256(b).digest()

    for name, offset, mask in [
        ("schema", 4, 1), ("core", 8, 1), ("hz", 12, 1), ("state", 16, 1),
        ("fighter", 21, 1), ("configuration", config, 1), ("seed", config + 64, 1),
        ("buffer", start - 2, 255), ("opening", start + 9, 1), ("submitted", first + 4, 1),
        ("reserved", first + 7, 2), ("duplicate", first + 40, 7), ("lastWitness", -1, 1)
    ]:
        b = bytearray(body)
        b[offset] ^= mask
        yield name, seal(b)
    yield "missingRound", seal(body[:start - 1] + bytes([1]) + body[start:middle])
    yield "trailing", seal(body + bytes(1))
    yield "truncated", raw[:-1]
    yield "checksum", raw[:-1] + bytes([raw[-1] ^ 1])


def verify(dll, fixtures, work):
    def invoke(*args, code=0):
        before = snapshot(work)
        res = subprocess.run(["dotnet", dll, "read-recording", *args], cwd=work,
                             stdin=subprocess.DEVNULL, capture_output=True, timeout=180)
        check(snapshot(work) == before, "read modified files")
        check(res.returncode == code and (not code or not res.stdout), ("exit", code, res.returncode))
        check(str(work).encode() not in res.stdout + res.stderr, "path disclosed")
        return res.stdout

    frozen = json.loads((HERE.parents[2] / "docs/ai-recording-evaluation/contact.json").read_bytes())
    results = {}
    candidate = work / "fixture.nkmr"
    bad = work / "bad.nkmr"
    for name, source in zip(("first", "swapped", "mirror"), fixtures, strict=True):
        raw = source.read_bytes()
        check(sha256(raw).hexdigest().upper() == frozen["fixtures"][name]["file"], "unexpected fixture")
        candidate.write_bytes(raw)
        response = invoke(candidate)
        check(response == invoke(candidate), "repeat")
        report = json.loads(response)
        r = report["rewards"]
        origin = r["source"]
        check(origin["sha256"] == sha256(raw).hexdigest().upper() and origin["kind"] == "NKMR"
              and origin["damageSeed"] == 1337 and origin["policySeed"] is None
              and origin["exchangeVersion"] is None and origin["stateVersion"] == 30, "source")
        check(report["version"] == report["recordingVersion"] == r["version"] == 1
              and r["hz"] == 60 and r["coreVersion"] == 23, "version")
        check(r["playerActionLabels"] == report["confirmationHistory"] == "unavailable"
              and report["actorIdentity"] == "unknown" and not r["diagnostics"], "unknown")
        check([x["openingInputs"] for x in report["rounds"]] == [11, 11]
              and r["frames"] == 1322 and r["roundsEnded"] == 2 and r["matchEnded"], "boundary")
        actor, other = ("p2", "p1") if name == "swapped" else ("p1", "p2")
        check(report["outcome"] == actor.upper() + "Win" and r[actor]["score"] == r[other]["score"] == 0,
              "result")
        for seat in (actor, other):
            lines = r[seat]["lines"]
            check(lines["FrozenFrames"]["units"] + lines["UnfrozenFrames"]["units"] == 1322, "frames")
            check(r[seat]["unassignedOutgoingDamage"] == 0, "missing evidence")
        check(r[actor]["lines"]["OrdinaryDamage"]["units"] == r[other]["lines"]["Taken"]["units"] == 2000
              and r[actor]["lines"]["Knockouts"]["units"] == 2
              and r[other]["lines"]["Guards"]["units"] == 8
              and r[actor]["lines"]["Taken"]["units"] == (58 if name == "mirror" else 0), "contact groups")
        paid = json.loads(invoke(candidate, HERE.parent / "Rewards/legacy-example.json"))["rewards"]
        check(paid["evidenceSha256"] == r["evidenceSha256"] and paid["weightsSha256"] != r["weightsSha256"]
              and paid[actor]["score"] == -paid[other]["score"] == (2342 if name == "mirror" else 2400),
              "experimental weights")
        results[name] = dict(file=origin["sha256"], setup=origin["setupSha256"], frames=r["frames"],
                             winner=actor, evidence=r["evidenceSha256"], evaluation=r["evaluationSha256"],
                             experimental=paid["evaluationSha256"])
    rejected = []
    for name, damaged in mutations(raw):
        bad.write_bytes(damaged)
        invoke(bad, code=2)
        rejected.append(name)
    invoke(code=2)
    invoke("https://example.invalid/demo.nkmr", code=2)
    invoke(work / "missing.nkmr", code=3)
    invoke(candidate, candidate, code=2)
    invoke(candidate, "weights", "unexpected", code=2)
    result = dict(version=1, fixtures=results, rejected=rejected, rejectedRequests=5)
    check(result == frozen, "historical evaluation changed")
    return result


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    for arg in ("dll", "first", "swapped", "mirror"):
        parser.add_argument(arg, type=Path)
    opt = parser.parse_args()
    with TemporaryDirectory(prefix="contact-evaluation-") as folder:
        result = verify(opt.dll.resolve(strict=True), [opt.first, opt.swapped, opt.mirror], Path(folder))
        print(json.dumps(result, indent=2))
