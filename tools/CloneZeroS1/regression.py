"""Validate complete runs or an explicitly selected low-space group against S0."""
from argparse import ArgumentParser
from collections import Counter
from hashlib import sha256
import json
from pathlib import Path
import xml.etree.ElementTree as ET

BASE = "8d7ca176f5214c303250493490d0d8c191b060049c8f5f42fe32abb8485af514"
PREFIX = "NewKOF.BattleCore.Tests.SourceMotion"


def digest(rows):
    return sha256("".join(sorted(rows.elements())).encode()).hexdigest()


def summarize(paths, group_base=None):
    all_rows = Counter()
    parts = []
    for path in paths:
        raw = path.read_bytes()
        root = ET.fromstring(raw)
        summary = root.find("{*}ResultSummary")
        counts = summary.find("{*}Counters")
        rows = Counter(r.attrib["testName"] + "\t" + r.attrib["outcome"] + "\n"
                       for r in root.findall(".//{*}UnitTestResult"))
        if (summary.attrib["outcome"] != "Completed" or not rows or
                rows.total() != int(counts.attrib["total"]) or rows.total() != int(counts.attrib["passed"]) or
                any(not row.endswith("\tPassed\n") for row in rows)):
            raise ValueError(f"incomplete or failing run {path}")
        all_rows.update(rows)
        parts.append(dict(file=path.name, trxSha256=sha256(raw).hexdigest(), passed=rows.total(),
                          outcomesSha256=digest(rows)))
    movement = Counter({s: n for s, n in all_rows.items() if s.startswith(PREFIX)})
    old = all_rows - movement
    expected, count = BASE, 6856
    if group_base:
        s0 = ET.parse(group_base).getroot()
        previous = Counter(r.attrib["testName"] + "\t" + r.attrib["outcome"] + "\n"
                           for r in s0.findall(".//{*}UnitTestResult"))
        if digest(previous) != BASE:
            raise ValueError("not the frozen S0 result")
        group = Counter({k: v for k, v in previous.items()
                         if not any(tag in k for tag in ("R19C", "R19E", "R19F"))})
        expected, count = digest(group), group.total()
    if old.total() != count or digest(old) != expected or movement.total() != 35 or len(movement) != 35:
        raise ValueError("missing or duplicated regression group")
    return dict(s0Sha256=BASE, parts=parts, passed=all_rows.total(), s1=movement.total(), old=old.total(),
                remaining=6856 - count, coveredBaseSha256=expected,
                failed=0, skipped=0, outcomesSha256=digest(all_rows))


if __name__ == "__main__":
    parser = ArgumentParser(description=__doc__)
    parser.add_argument("trx", nargs="+", type=Path)
    parser.add_argument("--rest-only", type=Path, help="S0 TRX, for the group excluding R19C/E/F only")
    parser.add_argument("--output", type=Path)
    args = parser.parse_args()
    result = summarize(args.trx, args.rest_only)
    if args.output:
        args.output.write_text(json.dumps(result, indent=2) + "\n", "ascii", newline="\n")
    print(result)
