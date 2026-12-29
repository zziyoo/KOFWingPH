"""Selected ACTs must not admit the two unrelated Q6 failures."""
from hashlib import sha256
import os
from pathlib import Path
import sys
import unittest

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / 'tools/R19E'))
import batch_blocker_matrix as matrix
from mugen_importer.combat import archive_inputs, compile_character

RUGAL = '1b5ba6c1281bb735c9a939be18cc5f79e7964c0a4ac9ba4981a3c34b3a19a390'
ZERO = '1fa306b8cf7d74721b6ce294f4696a2e25b0fd5ad743d8c479b333b010bfa4e4'


class RemainingTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.zips = {sha256(p.read_bytes()).hexdigest(): p for p in Path(os.environ['Q7_ARCHIVES']).glob('*.zip')}

    def check(self, digest, label, state, slot):
        source, air, missing, _ = archive_inputs(self.zips[digest], act_request=slot)
        self.assertFalse(missing)
        fighter, binding, report = compile_character(source, air, matrix.policy_for(label, current=True),
            'anonymous', 'anonymous', source_domain=matrix.domain_for('standard'))
        self.assertFalse(fighter['moves'] or binding['moves'] or report.get('sourceObjectPlan') or
                         report['releaseAccepted'] or report.get('objectBirthProducts'))
        group, = [g for g in report['objectComponents']['components'] if state in g['states']]
        self.assertFalse(group['dependencyClosed'] or group['finalLinked'])
        self.assertIn(state, group['incompletePrograms'])
        return report, [group['creators'][i]['site']['line'] for i in group['unloweredCreationSites']]

    def test_dynamic_id_is_never_literalized_from_observed_matches(self):
        for slot in ('def-default', '1', '3'):
            with self.subTest(slot=slot):
                report, lines = self.check(RUGAL, 'Rugal2002', 20000, slot)
                self.assertEqual([1297, 1347], lines)
                self.assertEqual(lines, sorted(g['line'] for g in report['gaps'] if g['field'] == 'id'
                    and g['line'] in lines and g['reason'] == 'dynamic source ID is unresolved'))

    def test_other_palette_does_not_resolve_combat_helper_or_target_animation(self):
        for slot in ('def-default', '1', '7'):
            with self.subTest(slot=slot):
                report, lines = self.check(ZERO, 'CloneZero2000', 9000, slot)
                self.assertEqual([3525], lines)
                self.assertTrue(any(g['field'] == 'ownpal' and g['line'] == 3525 for g in report['gaps']))
                transfers = [t for t in report['targetStateTransfers'] if t['issuerState'] == 1000]
                self.assertEqual([1005, 1006, 1007], [t['dispatch']['state'] for t in transfers])
                self.assertTrue(all(t['status'] == 'unresolved' and t['issues'] and not t['pairLinked']
                                    for t in transfers))
                self.assertTrue(all(any(g.get('state') == n and g['field'] == 'anim' for g in report['gaps'])
                                    for n in (1005, 1006, 1007)))


if __name__ == '__main__':
    unittest.main()
