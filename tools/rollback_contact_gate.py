"""Offline gate for the fixed L8 demonstration and synthetic segment tests.

Use fresh TRX and --net-auto proof directories. The general history reader
and the L7 comparison tool still support their original formats.
"""
import argparse
from pathlib import Path
import xml.etree.ElementTree as ET

from rollback_l3_summary import require, rows
from rollback_l4_summary import matrix, read
from rollback_l8_audit import audit, ROUNDS, SEATS
from rollback_l8_pair import check_sounds


def check_tests(baseline, candidate, projectiles=False):
    old, new = matrix(baseline), matrix(candidate)
    require(old["cases"] == new["cases"], "L8 per-round hashes, events or replay counts changed")
    results = ET.parse(candidate).findall(".//{*}UnitTestResult")
    name = "RollbackContactTests."
    cases = {row.attrib["testName"].split(name)[1] for row in results if name in row.attrib["testName"]
             and row.attrib["outcome"] == "Passed"}
    expected = {"ProtocolTwoSeparatesMasksAndSeatsWithoutChangingTheLegacyVector",
                "AChangedSegmentAloneStopsConfirmationBeforePublishingTheFrame"}
    duel = "DelayedGuardRevokesPredictedKoAndOnlyConfirmedCommitsReachTheRecording"
    expected.update(f"{duel}(attacker: {seat})" for seat in (0, 1))
    if projectiles:
        expected.update({
            "ProtocolTwoKeepsDefaultProjectileWords",
            "ReflectionMetadataIsBoundToTheSpecificProjectile",
            'AChangedProjectileStopsBeforeCommit(frame: 3, field: "RemainingClashHits", value: 1)',
            'AChangedProjectileStopsBeforeCommit(frame: 7, field: "ReflectionDamageUnits", value: 1500001)',
        })
        expected.update(
            f'ProjectileCorrectionsOnlyRecordConfirmedFrames(scenario: "{scenario}", caster: {seat})'
            for scenario in ("retry", "reflect", "guard") for seat in (0, 1)
        )
    require(expected <= cases, f"Missing contact tests {expected - cases}")
    print("L8 matrix", new["totals"], "contact tests", len(expected))


def check_terminal(folder, seat):
    # A copy can complete verification but must never authorize Seal before
    # the reliable terminal hash. Compare sequence numbers on the same peer.
    target = {("rx", "HashCopy", "1149"), ("rx", "Hash", "1149"), ("tx", "Seal", "0")}
    positions = {}
    for row in rows(folder / seat / "wire.csv"):
        key = row["dir"], row["op"], row["frame"]
        if row["round"] == "1" and key in target:
            positions.setdefault(key, int(row["seq"]))
    require(positions.keys() == target, f"{seat} missing a terminal receipt")
    require(positions["rx", "HashCopy", "1149"] < positions["rx", "Hash", "1149"] < positions["tx", "Seal", "0"],
            f"{seat} expected the terminal copy, then original, then Seal")


def check_replayed(base, report):
    """Every rollback step belongs to a batch, never to a second confirmation."""
    lengths = {rd: [] for rd in ROUNDS}
    expected = []
    for batch in rows(base / "batches.csv"):
        rd, start, length = (int(batch[key]) for key in ("round", "start", "length"))
        require(rd in ROUNDS and 1 <= length <= 8 and 0 <= start <= ROUNDS[rd] - length,
                f"{base} invalid rollback interval")
        lengths[rd].append(length)
        expected.extend((rd, frame) for frame in range(start, start + length))
    actual = [(int(row["round"]), int(row["frame"])) for row in rows(base / "replay.csv")]
    require(actual == expected, f"{base} replay steps differ from rollback batches")
    for r in report["rounds"]:
        group = lengths[r["round"]]
        require((len(group), sum(group), max(group, default=0)) ==
                (r["RollbackCount"], r["ReplayedFrames"], r["MaxRollbackLength"]),
                f"{base} rollback counts differ from trace")
    return len(actual)


def check_pair(folder, terminal):
    # The historical audit also accepts L7 for offline comparison. Only v3
    # counts as a live L8 witness in this particular gate.
    for i, seat in enumerate(SEATS):
        meta = read(folder / seat / "report.json")
        require(meta.get("wireVersion") == 3 and meta.get("snapshotProtocol") == 2,
                f"{seat} incompatible wire or snapshot version")
        require((meta["Seat"], meta["Delay"], meta["Window"], meta["transport"]) == (i, 2, 8, "Redundant"),
                f"{seat} incompatible seat or duel configuration")
    raw, info = audit(folder)
    require(info["l7ReferenceMatched"], "Unsegmented reference changed")
    steps = 0
    for seat in SEATS:
        report = read(folder / seat / "report.json")
        steps += check_replayed(folder / seat, report)
        if terminal:
            target = info["seats"][seat]["targetFromOriginalTx"]
            require(target and (target["round"], target["frame"], target["holdMs"]) == (1, 1134, 950),
                    f"{seat} expected a 950 ms terminal hold from R1 F1134")
            check_terminal(folder, seat)
    if terminal:
        check_sounds(folder)
    print(folder.name, info["scope"], info["sha256"], "replayed", steps,
          "terminal draws", info["terminalPostDrawVerified"])
    return raw


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--baseline", type=Path, required=True, help="Original a087f28 matrix TRX")
    parser.add_argument("--candidate", type=Path, required=True, help="Joint matrix and contact tests TRX")
    parser.add_argument("--projectiles", action="store_true",
                        help="Require the ten additional projectile hash and two-seat rollback tests")
    parser.add_argument("--terminal", type=Path, required=True, help="F1134 hold with --sound-probe")
    parser.add_argument("runs", type=Path, nargs="+", help="Other full L8 proof directories")
    args = parser.parse_args()
    require(not args.baseline.samefile(args.candidate), "Use an independent baseline")
    check_tests(args.baseline, args.candidate, args.projectiles)
    reference = check_pair(args.terminal, True)
    for folder in args.runs:
        require(not folder.samefile(args.terminal), "Use an independent comparison run")
        require(reference == check_pair(folder, False), f"{folder.name} replay bytes changed")


if __name__ == "__main__":
    main()
