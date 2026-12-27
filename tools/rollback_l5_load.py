"""Inventory L5 trials, including rejected attempts. Never treat missing samples as zero."""
import argparse
import csv
from pathlib import Path
from rollback_l4_summary import gate, rows


def inventory(base, prefix):
    runs = set()
    for top in base.glob(prefix + "*"):
        if top.is_dir():
            runs.update(f.parent for f in top.rglob("load.csv"))
    for folder in sorted(runs, key=lambda p: (p/"load.csv").stat().st_mtime_ns):
        raw = list(rows(folder/"load.csv"))
        phase = "regression" if any(r["phase"] == "regression" for r in raw) else "pair"
        result = gate(folder, phase)
        started = bool((folder/"host.log").exists() or (folder/"stdout.log").exists())
        for key, s in result.items():
            group = [r for r in raw if r["phase"] == key]
            yield dict(run=folder.name, phase=key, firstUtc=group[0]["utc"] if group else None,
                       started=started, n=s["n"], mean=s.get("mean"), p95=s.get("p95"),
                       maximum=s.get("max"), foreign=s["foreign"], passed=s["passed"],
                       both=all(t["passed"] for t in result.values()))


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--proof", type=Path, default=Path(r"D:\KOF-L4\proof"))
    parser.add_argument("--prefix", default="l5-")
    parser.add_argument("--out", type=Path, required=True)
    args = parser.parse_args()
    report = list(inventory(args.proof, args.prefix))
    if not report:
        raise SystemExit("No load records")
    with args.out.open("x", newline="", encoding="utf-8") as f:
        writer = csv.DictWriter(f, fieldnames=list(report[0]), lineterminator="\n")
        writer.writeheader()
        writer.writerows(report)
    for phase in ("pre", "pair", "regression"):
        cases = [r for r in report if r["phase"] == phase and r["n"]]
        print(phase, len(cases), "accepted", sum(r["passed"] for r in cases),
              "samples", sum(r["n"] for r in cases), "foreign", sum(r["foreign"] for r in cases))
