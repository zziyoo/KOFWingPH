"""Cross-check the six synthetic confirmation tests with explicit menu and CLI receipts.

This reads only TRX and summary files, never a player's directory or an NKMR.
Run the real recording checks first. This joins their evidence by the frozen file
digest, without attributing transport history to NKMR or to the offline reader.
"""
import argparse
from hashlib import sha256
from pathlib import Path
import re
import xml.etree.ElementTree as ET

from rollback_l3_summary import require
from rollback_l4_summary import read


def confirmed(trx):
    results = {}
    for case in ET.parse(trx).findall(".//{*}UnitTestResult"):
        name = case.attrib["testName"]
        if "PriorityRollbackTests." not in name:
            continue
        require(case.attrib["outcome"] == "Passed", "Failed or skipped confirmation case")
        tail = "TerminalRetryPreservesConfirmedRecordingAndIndex" in name
        log = case.findtext(".//{*}StdOut") or ""
        pins = re.findall(r"sha256=([0-9A-F]{64}) index=([0-9A-F]{64}) events=(\d+)", log)
        require(len(pins) == 1, "Expected one recording and index witness")
        digest, index, events = pins[0]
        require((digest, tail) not in results, "Duplicate confirmation case")
        rounds = re.findall(r"R(\d+) replayed=(\d+) lostBundles=(\d+) hashCopies=(\d+) droppedCopies=(\d+)", log)
        require([tuple(map(int, row)) for row in rounds] ==
                [(rd, 16, 14, 82 if tail else 80, 2 if tail else 1) for rd in (1, 2)],
                "Changed rollback or copy coverage")
        received = re.findall(r"held=P(\d+) F548 requests=2 replies=2 received=2", log)
        require(received == (["1", "2"] if tail else []), "Missing mirrored terminal retry")
        results[digest, tail] = index, int(events)
    require(len(results) == 6, "Need all three recordings with and without a delayed terminal hash")
    return results


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    for flag in ("credit", "ui", "build", "priority", "render", "old-index"):
        parser.add_argument("--" + flag, type=Path, required=True)
    args = parser.parse_args()
    pairs = confirmed(args.credit)
    docs = Path(__file__).resolve().parents[1] / "docs"
    for source, pin in ((args.priority, "ai-l8-priority/summary.json"),
                        (args.render, "ai-l8-priority/render.json"),
                        (args.old_index, "ai-dataset-index/summary.json")):
        reference = docs / pin
        require(not source.samefile(reference) and source.read_bytes() == reference.read_bytes(),
                f"Expected a fresh matching receipt for {pin}")
    ui = read(args.ui / "off-to-on/summary.json")
    require(ui == read(args.ui / "on-to-off/summary.json"), "Cross-blur menu receipts differ")
    builds = {n: sha256((args.build / n).read_bytes()).hexdigest()
              for n in ("NewKOF.dll", "NewKOF.BattleCore.dll")}
    require(builds == ui["builds"] == read(args.ui / "motion/summary.json")["builds"],
            "Menu, motion and supplied builds differ")
    for name, pin in read(args.priority)["fixtures"].items():
        digest = pin["file"]
        entry = ui[name]
        require(entry["sha256"].upper() == digest and entry["recorded"] == pin["frames"] == 1076
                and entry["replayed"] == 2152, f"{name} menu evidence changed")
        require((digest, True) in pairs and pairs[digest, True] == pairs.get((digest, False))
                and pairs[digest, True][1] == (294 if name == "equal" else 304),
                f"{name} index or event count changed")
        print(name, digest, "single-match index", pairs[digest, True][0])
    print("PASS L9 confirmation, menu, rendering and offline index receipts")


if __name__ == "__main__":
    main()
