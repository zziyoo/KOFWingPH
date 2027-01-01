import unittest
from mugen_importer.action_bank import operands


class LegacyHitDefIgnoredSpellings(unittest.TestCase):
    def test_legacy_unknown_keys_do_not_override_native_defaults(self):
        common = {'attr': 'S,NA', 'pausetime': '7,8'}
        expected = operands('hitdef', dict(common))
        self.assertEqual(operands('hitdef', dict(common, **{
            'fall.recver': '0', 'guardpausetime': '11,9'
        })), expected)

    def test_real_fields_take_precedence(self):
        common = {'attr': 'S,NA', 'fall.recover': '1', 'guard.pausetime': '3,4'}
        expected = operands('hitdef', dict(common))
        self.assertEqual(operands('hitdef', dict(common, **{
            'fall.recver': '0', 'guardpausetime': '11,9'
        })), expected)

    def test_only_bounded_legacy_spellings(self):
        for key,value in [('fall.recver', 'var(0)'), ('guardpausetime', '11'), ('guardpausetime', '11,999999'), ('other', '0')]:
            with self.subTest(key=key,value=value), self.assertRaises(ValueError):
                operands('hitdef', {'attr': 'S,NA', key: value})
        with self.assertRaises(ValueError):
            operands('hitdef', {'attr': 'S,NA', 'fall.recver': '0'}, legacy_cns=False)
