import unittest
from mugen_importer.action_bank import operands


class PositiveRootPlayerPush(unittest.TestCase):
    def test_legacy_boolean_values(self):
        for value in ('0', '1'):
            with self.subTest(value=value):
                self.assertEqual(operands('playerpush', {'value': value}), {
                    'value': {'kind': 'number', 'value': value, 'args': []}
                })

    def test_unlinked_parameters_remain_refused(self):
        for key, value in [('priority', '1'), ('affectteam', 'B'), ('redirectid', '2')]:
            with self.subTest(key=key), self.assertRaises(ValueError):
                operands('playerpush', {'value': '1', key: value})
        with self.assertRaises(ValueError):
            operands('playerpush', {'priority': '1'})

    def test_zss_outside_recovery_remains_refused(self):
        with self.assertRaises(ValueError):
            operands('playerpush', {'value': '0'}, legacy_cns=False)
