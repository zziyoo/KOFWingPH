"""Compare a candidate Core TRX with the Q161 frozen result.
Preserve multiplicities of theories whose xUnit display names are truncated.
"""
from collections import Counter, defaultdict
from pathlib import Path
import hashlib
import json
import sys
import xml.etree.ElementTree as ET

def outcomes(path):
    groups = defaultdict(Counter)
    for node in ET.parse(path).iter():
        if node.tag.endswith("}UnitTestResult"):
            groups[(node.attrib["testName"], node.attrib["testId"])][node.attrib["outcome"]] += 1
    return groups

def counts(groups):
    result = Counter()
    for tally in groups.values():
        result.update(tally)
    return dict(result)

def compare(baseline, candidate):
    before, after = outcomes(baseline), outcomes(candidate)
    missing, added, fixed, changed_not_fixed, nonpassing = [], [], [], [], []
    for name, test_id in sorted(before.keys() | after.keys()):
        key = name, test_id
        old, new = before.get(key, Counter()), after.get(key, Counter())
        if not old:
            added.extend([name] * new.total())
            nonpassing.extend([name] * (new.total() - new["Passed"]))
        elif not new:
            missing.extend([name] * old.total())
        elif old.total() != new.total():
            changed_not_fixed.append([name, dict(old), dict(new)])
        elif old != new:
            residual_old, residual_new = old - new, new - old
            if residual_old == Counter(Failed=residual_new.total()) and residual_new == Counter(Passed=residual_old.total()):
                fixed.extend([name] * residual_old.total())
            else:
                changed_not_fixed.append([name, dict(old), dict(new)])
    baseline_counts, candidate_counts = counts(before), counts(after)
    rows = sorted([name, test_id, outcome]
                  for (name, test_id), tally in after.items()
                  for outcome, n in tally.items() for _ in range(n))
    return dict(baseline=baseline_counts, candidate=candidate_counts,
                baselineTotal=sum(baseline_counts.values()), candidateTotal=sum(candidate_counts.values()),
                missing=missing, added=added, fixed=fixed, changedNotFixed=changed_not_fixed,
                newNonpassing=nonpassing,
                outcomeMatrixSHA256=hashlib.sha256(
                    json.dumps(rows, separators=(",", ":"), ensure_ascii=False).encode()
                ).hexdigest())

if __name__ == "__main__":
    result = compare(Path(sys.argv[1]), Path(sys.argv[2]))
    print(json.dumps(result, indent=2, ensure_ascii=False))
    raise SystemExit(bool(result["missing"] or result["changedNotFixed"] or result["newNonpassing"]))
