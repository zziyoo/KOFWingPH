import unittest
from mugen_importer.air import select_equivalent_air_blocks, parse_air


class FirstCompleteVisualAnimation(unittest.TestCase):
    def test_different_collision_free_definitions_keep_first(self):
        source = '[Begin Action 80]\n80,0,0,0,2\n80,1,0,0,3\n[Begin Action 80]\n80,0,0,0,7\n'
        selected, proof = select_equivalent_air_blocks(source)
        actions, diagnostics = parse_air(selected)
        self.assertEqual([], diagnostics)
        self.assertEqual([2, 3], [f['time'] for f in actions[0]['frames']])
        self.assertEqual('valid-visual-first-air-definition', proof['rule'])
        self.assertEqual([4], proof['actions'][0]['suppressedLines'])

    def test_differing_collision_or_malformed_definitions_remain_refused(self):
        variants = [
            '[Begin Action 80]\nClsn2Default: 1\nClsn2[0]=-1,-1,1,1\n80,0,0,0,3\n',
            '[Begin Action 80]\nCopy Action 81\n',
            '[Begin Action 80]\nInterpolate Offset\n80,0,0,0,2\n'
        ]
        first = '[Begin Action 80]\n80,0,0,0,2\n'
        for other in variants:
            with self.subTest(other=other):
                self.assertEqual((first+other,None), select_equivalent_air_blocks(first+other))
