"""Check only the three explicit public projectile_match_ui.py recordings."""
import argparse
from hashlib import sha256
import json
from pathlib import Path
import subprocess
from tempfile import TemporaryDirectory

from check_dataset import SPLITS
from check_recording import check, mutations, snapshot


# File and setup hashes from the regular Godot menu. Fighter IDs alone are identical.
PINS = {
    "first": ("B0CCAB1E1462A69AFC38A654C0FA8E2EF36C9825288D65F77EAEBD1B4247C722",
              "339AF3295A3FA53296F8999288B22FFF0782F88128CC3BAA27D5DB8157E28C7E"),
    "swapped": ("7037358DC52474A06C4C5D9EBDD9B680413B9E9498BE28CFF17FA9B006727340",
                "D342B564D848D80B2FCA401625D09696364E4A33AA317766365D8C14EE2C2B16"),
    "equal": ("4D0D9F1966819C187B275DF1BBE81F2B146596C214B22B3735D307DC64D9E13D",
              "563A5E6EB68CF306833A1E57094F60D7AE85FD65FA1B9C9CD8AC782675EC3BAD"),
}


def digest(data):
    return sha256(data).hexdigest().upper()


def verify(name, report):
    file, setup = PINS[name]
    r, priority = report["rewards"], report["priority"]
    source = r["source"]
    check(report["profile"] == "public-priority/v1" and source["kind"] == "NKMR"
          and (source["sha256"], source["setupSha256"], source["damageSeed"]) == (file, setup, 1337), "pins")
    check(report["actorIdentity"] == "unknown" and report["confirmationHistory"] == r["playerActionLabels"]
          == "unavailable" and not r["diagnostics"], "unexpected metadata or diagnostics")
    check(r["frames"] == 1076 and r["roundsEnded"] == 2 and r["matchEnded"]
          and [(x["openingInputs"], x["frames"], x["maskedFrames"]) for x in report["rounds"]]
          == [(11, 538, 0)] * 2, "rounds")
    clashes, turns = (2, 0) if name == "equal" else (4, 2)
    check((priority["version"], priority["clashes"], priority["reflections"]) == (1, clashes, turns), "projectile events")
    winner = "p2" if name == "swapped" else "p1"
    check(report["outcome"] == winner.upper() + "Win", "winner")
    for seat in ("p1", "p2"):
        result = r[seat]
        check(result["score"] == result["unassignedOutgoingDamage"] == result["responsesWithoutConfirmedTurn"]
              == 0 and all(line["points"] == 0 for line in result["lines"].values()), "zero weights and attribution")
        # Only the losing seat reflects. Both return paths end in a clash without damage.
        units = {k: line["units"] for k, line in result["lines"].items()}
        expected = (2000, 0, 70, 0, 2, 0, 0, 0) if seat == winner else (0, 2000, 0, 2, 0, 2, turns, 0)
        check(tuple(units[k] for k in ("OrdinaryDamage", "Taken", "HitContacts", "Guards", "Knockouts",
                                      "KnockedOut", "OwnershipChanges", "ReturnDamage")) == expected, "seat evidence")
    return dict(file=file, setup=setup, frames=r["frames"], clashes=clashes, reflections=turns,
                knockouts=2, damage=2000, returnDamage=0, priority=priority["sha256"],
                evidence=r["evidenceSha256"], evaluation=r["evaluationSha256"])


def run(dll, paths, work):
    rejected = 0

    def invoke(case, *args, code=0):
        nonlocal rejected
        before = snapshot(work)  # Only the newly created scratch profile.
        res = subprocess.run(["dotnet", dll, *args], cwd=work, stdin=subprocess.DEVNULL,
                             capture_output=True, timeout=180)
        check(snapshot(work) == before, case + " modified files")
        check(res.returncode == code and (not code or not res.stdout), (case, code, res.returncode))
        check(all(k not in res.stdout + res.stderr for k in (work.name.encode(), b".nkmr", b"manifest.json")), "path")
        rejected += int(code != 0)
        return res.stdout

    def index(files, *args, code=0, **options):
        path = work / "manifest.json"
        path.write_text(json.dumps(dict(version=1, files=files, **options)), encoding="utf8")
        return invoke("index", "dataset-index", path, *args, code=code)

    rows, results = [], {}
    for name, path in zip(PINS, paths, strict=True):
        file, setup = PINS[name]
        raw = path.read_bytes()
        check(digest(raw) == file, "unexpected synthetic recording")
        copy = work / (name + ".nkmr")
        copy.write_bytes(raw)
        rows.append(dict(file=copy.name, sha256=file, setupSha256=setup))
        output = invoke(name, "read-recording", copy)
        check(output == invoke(name, "read-recording", copy), "unstable evaluation")
        results[name] = verify(name, json.loads(output))

    # Exact lane grouping yields two families. The v1 seed places them in buckets 8 and 1.
    seed = 0xABCDEF12
    raw = index(rows, seed=seed)
    doc = json.loads(raw)
    sha = doc["indexSha256"]
    check(sha == digest(json.dumps(dict(doc, indexSha256=""), separators=(",", ":")).encode("ascii"))
          and index(rows[::-1], sha, seed=seed) == raw, "unstable index")
    parts = doc["partitions"]
    check([p["split"] for p in parts] == SPLITS and [p["groups"] for p in parts] == [1, 1, 0]
          and [p["samples"] for p in parts] == [2152, 4304, 0], "two groups cannot fill three splits")
    for part, names in zip(parts, (["equal"], ["swapped", "first"], []), strict=True):
        group = digest(("NKMR/group/v1\n" + "\n".join(results[n]["file"] for n in names)).encode("ascii"))
        for i, (match, name) in enumerate(zip(part["matches"], names, strict=True)):
            check(match["groupSha256"] == group and match["firstSample"] == i * 2152
                  and all(match[k + "Sha256"] == results[name][k] for k in ("file", "setup", "priority", "evidence", "evaluation")),
                  "index membership")

    first, swapped, equal = [dict(row, split="train") for row in rows]
    index([first, dict(swapped, split="test"), dict(equal, split="validation")], code=2)
    # The equal-point control is also script-derived. Bind it explicitly for a leakage-safe selection.
    linked = json.loads(index([first, swapped, dict(equal, groupWith=first["sha256"])]))
    check([(p["groups"], p["samples"]) for p in linked["partitions"]] == [(1, 6456), (0, 0), (0, 0)], "link")
    index([first, dict(equal, split="test", groupWith=first["sha256"])], code=2)
    index([first], "0" * 64, code=2)
    for key in ("sha256", "setupSha256"):
        index([dict(first, **{key: swapped[key]})], code=2)
    bad = work / "altered.nkmr"
    for kind, data in mutations((work / first["file"]).read_bytes()):
        if kind in ("configuration", "lastWitness"):
            bad.write_bytes(data)
            invoke(kind, "read-recording", bad, code=2)
            index([dict(first, file=bad.name, sha256=digest(data))], code=2)
    return dict(version=1, fixtures=results, samples=6456, groups=2, nonemptyPartitions=2, rejected=rejected,
                indexSha256=sha, linkedIndexSha256=linked["indexSha256"])


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    for arg in ("dll", *PINS):
        parser.add_argument(arg, type=Path)
    args = parser.parse_args()
    with TemporaryDirectory(prefix="priority-test-") as tmp:
        print(json.dumps(run(args.dll.resolve(strict=True), [getattr(args, k) for k in PINS], Path(tmp)), indent=2))
