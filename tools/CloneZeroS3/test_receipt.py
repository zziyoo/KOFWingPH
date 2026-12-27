"""Negative controls for S3's frozen candidate receipt."""
from collections import Counter
from hashlib import sha256
from pathlib import Path
import sys
import unittest

sys.path.insert(0, str(Path(__file__).resolve().parent))
from receipt import regression, digest, GROUP


def trx(tests, status="Completed"):
    results = "".join(f'<UnitTestResult testName="{name}" outcome="{outcome}" />' for name, outcome in tests)
    count = len(tests)
    return (f'<TestRun><ResultSummary outcome="{status}"><Counters passed="{count}" total="{count}"/>'
            f'</ResultSummary><Results>{results}</Results></TestRun>').encode()


class ReceiptTests(unittest.TestCase):
    old = [("motion one", "Passed"), ("motion one", "Passed"), ("motion two", "Passed")]
    base = dict(passed=3, outcomesSha256=sha256(b"motion one\tPassed\n"*2+b"motion two\tPassed\n").hexdigest())
    extra = [(GROUP + "left", "Passed"), (GROUP + "right", "Passed")]

    def test_counting_by_method_alone_cannot_drop_a_duplicate(self):
        self.assertEqual(3, regression(trx(self.extra + self.old), self.base, 2)["s2"])
        for bad in (self.old[1:], self.old[:-1] + [self.old[0]], self.old[::-1] + self.old[:1]):
            with self.assertRaises(ValueError):
                regression(trx(self.extra + bad), self.base, 2)
        self.assertNotEqual(digest(Counter("abc")), digest(Counter("aabc")))

    def test_no_skip_abort_or_duplicate_s3_rows(self):
        with self.assertRaises(ValueError):
            regression(trx(self.old + self.extra, "Aborted"), self.base, 2)
        for bad in (self.extra[:1], [self.extra[0]] * 2, self.extra + [("other", "Passed")],
                    [self.extra[0], (GROUP + "right", "NotExecuted")]):
            with self.assertRaises(ValueError):
                regression(trx(self.old + bad), self.base, 2)
