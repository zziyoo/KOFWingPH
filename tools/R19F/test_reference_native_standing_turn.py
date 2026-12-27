"""Receipt integrity only; the actual extracted functions are run separately with pinned Go inputs."""
import tempfile,unittest
from pathlib import Path
from reference_native_standing_turn import run, verify, EXPECTED

class NativeStandingTurnReceiptTests(unittest.TestCase):
    def test_incomplete_or_extra_native_cases_cannot_be_counted_as_evidence(self):
        self.assertEqual(EXPECTED,verify(dict(EXPECTED)))
        for key in EXPECTED:
            reduced=dict(EXPECTED);del reduced[key]
            with self.assertRaises(ValueError):verify(reduced)
            changed=dict(EXPECTED);changed[key]=0
            with self.assertRaises(ValueError):verify(changed)
        with self.assertRaises(ValueError):verify({**EXPECTED,'unmeasured full engine matches':1})
    def test_evidence_separates_automatic_facing_from_explicit_turn_and_missing_p2(self):
        for case,count in {'auto pose and animation':6,'auto eligibility':6,'live versus saved P2':3,
                           'near-zero and no-z equal X':2,'change-state control order':6}.items():
            self.assertEqual(count,EXPECTED.get(case),case)
    def test_raw_control_and_effective_trigger_are_distinct_native_cases(self):
        self.assertEqual(4, EXPECTED.get('explicit turn without effective ctrl'))
        self.assertEqual(3, EXPECTED.get('raw ctrl before state transition'))
        self.assertEqual(8, EXPECTED.get('unprojected actor X across epsilon'))
        self.assertEqual(8, EXPECTED.get('legacy unprojected actor X across integer'))
    def test_mismatched_public_source_rejected_before_running_compiler(self):
        with tempfile.TemporaryDirectory() as d:
            base=Path(d);(base/'char.go').write_text('package main\n')
            with self.assertRaises((ValueError,AssertionError)):run(base,'unavailable-test-only-compiler')
