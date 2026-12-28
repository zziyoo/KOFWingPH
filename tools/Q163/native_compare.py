"""Prove the expanded read-only auxiliary observer did not change prior observations."""
from pathlib import Path
import itertools
import json
import sys

def rows(path, new):
    for line in path.open(encoding="utf-8"):
        if not line.startswith(("Q", "BIRTH ")):
            continue
        if new and line.startswith("Q160EXTRA ") and json.loads(line[10:])["tick"] > 320:
            continue
        yield line

def main(old, new):
    result = []
    assert {p.name for p in old.glob("*.log")} == {p.name for p in new.glob("*.log")}
    for p in sorted(new.glob("*.log")):
        n = 0
        for a, b in itertools.zip_longest(rows(old / p.name, False), rows(p, True)):
            assert a == b, (p.name, n + 1)
            n += 1
        extra = [json.loads(x[10:]) for x in p.open(encoding="utf-8") if x.startswith("Q160EXTRA ")]
        extra = [x for x in extra if x["tick"] > 320]
        assert sorted((x["tick"], x["seat"], x["stage"]) for x in extra) == sorted(
            (t, s, ph) for t in range(321, 330) for s in range(2)
            for ph in ("postUpdate", "preCollision", "postCollision", "postTick"))
        result.append(dict(path=p.name, identicalHistoricalRows=n, additionalAuxiliaryRows=len(extra)))
    print(json.dumps(dict(routes=result, identicalHistoricalRows=sum(x["identicalHistoricalRows"] for x in result),
                          additionalAuxiliaryRows=sum(x["additionalAuxiliaryRows"] for x in result)), indent=2))

if __name__ == "__main__":
    main(Path(sys.argv[1]), Path(sys.argv[2]))
