"""Run the final set of additional importer tests separately from the full-suite launch."""
from collections import Counter
import json
from pathlib import Path
import sys
import unittest

from gate_paths import check_location

work = check_location(sys.argv[1], "out/gates")
before = Counter(json.loads((work / "base/inventory.json").read_bytes()))
at_launch = Counter(json.loads((work / "live/inventory.json").read_bytes()))
folder = Path.cwd() / "tools/MugenImporter"
sys.path[:0] = [str(folder / "tests"), str(folder)]
all_tests = unittest.defaultTestLoader.discover(str(folder / "tests"))


def flatten(suite):
    for test in suite:
        if isinstance(test, unittest.TestSuite):
            yield from flatten(test)
        else:
            yield test


tests = list(flatten(all_tests))
inventory = Counter(t.id() for t in tests)
if at_launch - inventory or before - inventory or any("_FailedTest" in key for key in inventory):
    raise ValueError("changed historical test inventory")
extra = inventory - before
if not extra or any(key in before for key in extra):
    raise ValueError("additional tests must be separately identifiable")
run = unittest.TestSuite(test for test in tests if test.id() in extra)
result = unittest.TextTestRunner(verbosity=2).run(run)
if not result.wasSuccessful() or result.skipped or result.testsRun != sum(extra.values()):
    raise ValueError("additional source tests require the pinned archive and must all pass")
report = dict(finalAdditionalPass=result.testsRun, afterLaunchPass=sum((inventory - at_launch).values()),
              finalNames=sorted(extra.elements()))
(work / "live/supplement.json").write_bytes((json.dumps(report, indent=2) + "\n").encode())
print(result.testsRun, "additional importer tests passed")
