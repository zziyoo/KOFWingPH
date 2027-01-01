import unittest
from mugen_importer.action_bank import expression, _POWER_LEGACY


class NativeFloatPower(unittest.TestCase):
    def test_decimal_base_dynamic_integer_exponent(self):
        for legacy in (False, True):
            token = _POWER_LEGACY.set(legacy)
            try:
                self.assertEqual(expression('0.5**var(6)'), {
                    'kind': 'call', 'value': 'native-float-power',
                    'args': [
                        {'kind': 'number', 'value': '0.5', 'args': []},
                        {'kind': 'symbol', 'value': 'var(6)', 'args': []}
                    ]
                })
                with self.assertRaises(ValueError):
                    expression('2**var(6)')
            finally:
                _POWER_LEGACY.reset(token)
