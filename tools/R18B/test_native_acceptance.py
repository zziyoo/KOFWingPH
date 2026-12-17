"""Regression checks for R18-B contact reporting, independent of Godot assets."""
from pathlib import Path
import sys
import unittest

sys.path.insert(0, str(Path(__file__).resolve().parent))
from native_acceptance import verify_contacts


def event(frame, kind, amount, seat=0, move='TerryCrackShoot1310'):
    return (f'[VisualAudit] scope=1 frame={frame} events=BattleEvent {{ Frame = {frame}, '
            f'EventId = {frame*16}, Type = {kind}, SourceFighterId = {seat}, '
            f'TargetFighterId = {1-seat}, MoveId = {move}, Amount = {amount}, ThrowId =  }}\n')


class ContactReportTests(unittest.TestCase):
    def test_hits_are_not_misreported_as_missing_contact(self):
        trace = event(77, 'Hit', 84) + event(91, 'Hit', 37)
        with self.assertRaisesRegex(AssertionError, 'Wrong contact outcome.*F77:Hit.*F91:Hit.*879'):
            verify_contacts(trace, 0, 1310, 'guard', 879)

    def test_missing_contact_and_missing_damage_are_distinct(self):
        with self.assertRaisesRegex(AssertionError, 'Expected contact absent'):
            verify_contacts(event(77, 'HitstunStarted', 19), 0, 1310, 'hit', 1000)
        with self.assertRaisesRegex(AssertionError, 'health unchanged'):
            verify_contacts(event(77, 'Blocked', 0), 0, 1310, 'guard', 1000)

    def test_mixed_contacts_and_unrelated_moves_or_seats_fail(self):
        for trace in (event(77, 'Blocked', 7) + event(91, 'Hit', 37),
                      event(77, 'Blocked', 7, seat=1),
                      event(77, 'Blocked', 7, move='TerryCrackShoot1300')):
            with self.subTest(trace=trace), self.assertRaises(AssertionError):
                verify_contacts(trace, 0, 1310, 'guard', 993)

    def test_two_mirrored_blocks_and_clean_whiff(self):
        trace = event(77, 'Blocked', 7, 1) + event(91, 'Blocked', 7, 1)
        self.assertEqual(['F77:Blocked(7)', 'F91:Blocked(7)'],
                         verify_contacts(trace, 1, 1310, 'guard', 986))
        self.assertEqual([], verify_contacts('[VisualAudit] scope=1 frame=77 events=', 0, 1310, 'whiff', 1000))
        with self.assertRaises(AssertionError):
            verify_contacts(trace, 1, 1310, 'whiff', 1000)


if __name__ == '__main__':
    unittest.main()
