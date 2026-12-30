"""Compare traced Release TRX files for the L8 parent and the removal candidate.

This is an offline check. It does not consume or certify live room traffic.
"""
import argparse
from collections import Counter
from hashlib import sha256
from pathlib import Path
import re
import xml.etree.ElementTree as ET

from rollback_contact_gate import check_tests
from rollback_l3_summary import require

CONTACT = "RollbackContactTests."
PATHS = {"trade": (134, 94, 18), "points": (40, 12, 12),
         "ttl": (124, 22, 16), "edge": (124, 10, 10)}


def read(path):
    tests, output = Counter(), {}
    for row in ET.parse(path).findall(".//{*}UnitTestResult"):
        name = row.attrib["testName"]
        require(row.attrib["outcome"] == "Passed", f"Not passed: {name}")
        tests[name] += 1
        if CONTACT in name or "LocalMatchTimelineTests." in name:
            short = name.split(".Tests.", 1)[-1]
            require(short not in output, f"Duplicate result: {short}")
            output[short] = row.findtext(".//{*}StdOut", "").strip()
    return tests, output


def compare(parent, candidate):
    check_tests(parent, candidate, projectiles=True)
    before, old = read(parent)
    after, new = read(candidate)
    require(not before - after, f"Lost tests: {before - after}")
    require(sum("sha256=" in trace for trace in old.values()) == 8, "Need all eight old NKMR receipts")
    for name, trace in old.items():
        require(new.get(name) == trace, f"Changed L8 receipt: {name}")
    for name in (CONTACT + "FailedTradeVerificationNeverPublishesACancelCue",
                 "LocalMatchTimelineTests.RemovalFactsAreBoundOnlyToTheLocalReplayWitness"):
        require(name in new, f"Missing {name}")

    digests, receipts = set(), []
    for path, (frames, pictures, events) in PATHS.items():
        for seat in range(2):
            name = CONTACT + f'RemovalAfterLateInputsMatchesIndependentRecording(path: "{path}", caster: {seat})'
            lines = new.get(name, "").splitlines()
            require(len(lines) == 3, f"Missing rounds for {name}")
            for i in (1, 2):
                prefix = f"R{i} P{seat+1} last={frames//2-1} "
                require(lines[i-1].startswith(prefix), f"Wrong round for {name}")
            require(lines[0][2:] == lines[1][2:], f"Round reset changed receipt for {name}")
            summary = f"removal {path} P{seat+1} frames={frames} pictures={pictures} events={events} sha256="
            require(re.fullmatch(summary + "[0-9A-F]{64}", lines[-1]), f"Unexpected receipt: {lines[-1]}")
            digests.add(lines[-1][-64:])
            receipts.append(lines[-1])
            print(lines[-1])
    require(len(digests) == 8, "Expected distinct recordings for every path and seat")
    digest = sha256(("\n".join(sorted(receipts)) + "\n").encode("ascii")).hexdigest()
    print(f"Sorted receipts SHA-256 {digest}")
    print(f"PASS {before.total()} parent tests retained, {after.total()} candidate tests, 8 unchanged NKMR digests")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("parent", type=Path)
    parser.add_argument("candidate", type=Path)
    args = parser.parse_args()
    compare(args.parent, args.candidate)
