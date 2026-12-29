"""Both compiler pins and both policy sets are required for a Q audit."""
from pathlib import Path
import sys
import unittest
from unittest.mock import patch

sys.path.insert(0, str(Path(__file__).resolve().parent))
import batch_blocker_matrix as audit


class IntegrationPins(unittest.TestCase):
    def test_extra_importer_and_changed_a2_are_both_rejected(self):
        original = Path.read_bytes
        for name in ('root_throw.py', 'reaction_bindings.py', 'source_ir.py',
                     'root_throw_normal.py', 'root_throw_real.py', '__main__.py'):
            with self.subTest(name=name):
                def modified(path):
                    return original(path) + (b'# drift' if path.name == name else b'')
                with patch.object(Path, 'read_bytes', modified):
                    with self.assertRaisesRegex(ValueError, 'compiler differs from Q integration'):
                        audit.verify_compilers()
        with patch.object(audit, 'C2', '6f874f15f597fa29faf2531cf6574aa18a3082ec'):
            with self.assertRaisesRegex(ValueError, 'compiler differs from integrated A2'):
                audit.verify_compilers()

    def test_clip_drift_rejected_even_when_replaying_c2(self):
        original = audit.read
        def change_air(name):
            data = original(name)
            if name.endswith('rugal-2002.binding.json'):
                data['clips']['air_guard'] = data['clips']['guard_crouch']
            return data
        with patch.object(audit, 'read', change_air):
            for current in (False, True):
                with self.assertRaisesRegex(ValueError, 'Q reaction policy drift'):
                    audit.policy_for('Rugal2002', current=current)

    def test_current_policies_keep_the_source_air_boundary(self):
        for label in ('Rugal2002', 'CloneZero2000', 'KyoOrochiType', 'Krizalid'):
            clips = audit.policy_for(label, current=True)['binding']['clips']
            self.assertEqual(151, clips['guard_crouch']['action'])
            if label in ('Rugal2002', 'CloneZero2000'):
                self.assertNotIn('air_guard', clips)
            else:
                self.assertEqual(152, clips['air_guard']['action'])
