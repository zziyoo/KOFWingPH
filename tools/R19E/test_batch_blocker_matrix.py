"""Source-free checks of the E20 audit and public evidence."""
import csv
from pathlib import Path
import sys
import unittest

sys.path.insert(0, str(Path(__file__).resolve().parent))
import batch_blocker_matrix as audit


class BlockerMatrixTests(unittest.TestCase):
    def test_all_registered_counts_and_policy_pins(self):
        with audit.RECORD.open(encoding='ascii', newline='') as stream:
            rows = list(csv.DictReader(stream))
        refs = audit.references()
        self.assertEqual([(mode, label) for mode in refs for label in refs[mode]],
                         [(row['mode'], row['caseId']) for row in rows])
        for row in rows:
            label, mode = row['caseId'], row['mode']
            with self.subTest(case=label, mode=mode):
                pin = refs[mode][label]
                self.assertEqual(pin['policySha256'], audit.config_sha(audit.policy_for(label)))
                self.assertEqual(pin['sourceDomainSha256'], audit.config_sha(audit.domain_for(mode)))
                for phase in audit.PHASES:
                    for role in audit.batch.ROLES:
                        self.assertEqual(pin['phaseCounts'][phase][role], int(row[phase + role.title()]))
                self.assertEqual(pin['gapCount'], int(row['gaps']))
                self.assertEqual(pin['objectGraphs'], int(row['graphs']))
                self.assertEqual('0', row['installedMoves'])
                self.assertEqual('0', row['linkedGraphs'])
                self.assertEqual('unverified', row['runtime'])
                self.assertEqual(label in refs['neutral'], row['state0'] == '1')
                self.assertEqual(label == 'Terry98', row['localObjects'] == '187')
                self.assertGreater(int(row['minus2LiteralSites']), 0)

    def test_source_text_cannot_become_a_diagnostic_code(self):
        self.assertEqual('missing-state-42', audit.diagnostic({'reason': 'missing source state 42 private'}))
        with self.assertRaisesRegex(ValueError, '^unclassified diagnostic, review locally$'):
            audit.diagnostic({'reason': 'private'})

    def test_unreadable_sprite_source_is_not_a_missing_frame(self):
        frame = dict(resolution='missing')
        data = {'animations': {'1': dict(spriteSourceIssue='error', frames=[frame]),
                               '2': dict(spriteSourceIssue=None, frames=[frame, dict(resolution='ambiguous')])}}
        self.assertEqual(dict(animationsWithSffIssue=1, missingSpriteFrames=1, ambiguousSpriteFrames=1),
                         audit.resources(data))

    def test_only_blocked_literal_minus_two_sites_count(self):
        def controller(line, value):
            return dict(type='changestate', file='fixture', line=line, entries=[('value', value)])

        ir = dict(states=[dict(number=-2, controllers=[controller(1, '20'), controller(2, '30'),
                                                      controller(3, 'dynamic'), controller(4, '40')]),
                          dict(number=-3, controllers=[controller(5, '50')])])
        gaps = [dict(field='global', file='fixture', line=i,
                     reason='unconverted global controller or dynamic route: changestate')
                for i in [1, 2, 3, 5]]
        self.assertEqual(dict(minus2LiteralSites=2, targetRootParsed=1),
                         audit.shared_sites(ir, gaps, [20]))
        with self.assertRaises(ValueError):
            audit.shared_sites(ir, [], [20])


if __name__ == '__main__':
    unittest.main()
