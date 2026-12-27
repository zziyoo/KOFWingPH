import unittest

from test_r19f7_global_source import compile_owned
from test_r19f8_bank import SOURCE


def install_formula(value):
    return SOURCE.replace('[State 801, arm genuine edge]', f'''[State 801, initialize a source slot]
type=VarSet
trigger1=1
var(23)=6
[State 801, authored integer calculation]
type=VarSet
trigger1=1
var(24)={value}
[State 801, arm genuine edge]''')


class ObjectExpressions(unittest.TestCase):
    def test_constant_folding_uses_def_dialect_and_mixed_numeric_comparison(self):
        src=install_formula('(-3)**2 + 12/5 = 11.0')
        _,_,report=compile_owned(src,native_version='1.0')
        self.assertFalse(report['gaps'])
        program=next(x for x in report['sourceObjectPlan']['definitions'] if x['sourceId']==61)['program']
        write=next(c for c in program['controllers'] if 'var(24)' in c['values'])
        self.assertEqual({'kind':'number','value':'1','args':[]},write['values']['var(24)'])
        _,_,report=compile_owned(src,native_version='0.9')
        self.assertTrue(any('proved source dialect' in gap['reason'] for gap in report['gaps']))

    def test_divisor_overflow_and_undeclared_slot_stay_blocking(self):
        for value,message in [
            ('12/var(23)','divisor may be zero'),
            ('2147483647+var(23)','cannot be proved safe'),
            ('var(58)+3','unresolved source variable'),
            ('var(23)+1.25','dynamic floating-point'),
        ]:
            with self.subTest(value=value):
                _,_,report=compile_owned(install_formula(value),native_version='1.0')
                self.assertNotIn('sourceObjectPlan',report)
                self.assertTrue(any(message in gap['reason'] for gap in report['gaps']),report['gaps'])
