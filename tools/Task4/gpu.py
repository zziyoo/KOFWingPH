"""Summarize the existing GPU and stage contract probes without committing local textures."""
import argparse
from collections import Counter
import csv
import hashlib
import json
from pathlib import Path
import re

from fixed import APIS


def check(ok, detail):
    if not ok:
        raise ValueError(detail)


def review(root, api):
    folder = root / api
    result = {}
    for job in ("combat", "blend", "motion", "contracts"):
        log = (folder / job / "engine.log").read_text(encoding="utf8")
        check(("Forward+" if api == "forward_plus" else "Compatibility") in log, folder)
        check("ERROR:" not in log and "Exception:" not in log, job)
        warnings = [s for s in log.splitlines() if s.startswith("WARNING:")]
        if job == "contracts":
            check("[StageContracts] PASS" in log, job)
            result["contractWarnings"] = len(warnings)
        elif job == "motion":
            check("[StageMotionProbe] PASS" in log and not warnings, job)
            motion = json.loads((folder / job / "motion.json").read_bytes())
            check(len(motion["nodes"]) == 6 and motion["periodTicks"] == 249 and motion["pauseTicks"] == 30, job)
            result["motion"] = motion
        elif job == "blend":
            path = folder / job / "samples.csv"
            with path.open(encoding="utf-8-sig") as f:
                rows = list(csv.DictReader(f))
            count = Counter(r["mode"].split("-")[0] for r in rows)
            max_error = max(int(r["error_8bit"]) for r in rows)
            check("[BlendProbe] samples=316 failures=0" in log and len(rows) == 316 and max_error <= 1, job)
            check(len(warnings) == (5 if api == "forward_plus" else 0) and
                  all("needs destination alpha" in w for w in warnings), warnings)
            result["blend"] = dict(samples=len(rows), byMode=count, maxError=max_error,
                                   negativeAlphaWarnings=[w.split()[2] for w in warnings],
                                   csvSha256=hashlib.sha256(path.read_bytes()).hexdigest())
        else:
            lines = [s[14:] for s in log.splitlines() if s.startswith("[CombatProbe] ")]
            errors = [int(e) for e in re.findall(r"maxError=(\d+)", log)]
            check(not warnings and lines[-1] == "PASS" and len(errors) == 15 and max(errors) <= 1, job)
            result["combat"] = lines
    return result


if __name__ == "__main__":
    p = argparse.ArgumentParser(description=__doc__)
    p.add_argument("root", type=Path)
    p.add_argument("output", type=Path)
    args = p.parse_args()
    results = {api: review(args.root, api) for api in APIS}
    args.output.write_text(json.dumps(results, indent=2) + "\n", encoding="utf8", newline="\n")
