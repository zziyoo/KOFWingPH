import unittest
from mugen_importer.ordered_selection import controller
from mugen_importer.state200 import read_sections
from mugen_importer.action_bank import _constants,expression

class NativeDiagnosticData(unittest.TestCase):
    def test_native_go_unquote_common_escapes(self):
        row=controller(read_sections(r'''[State -2,diag]
type=DisplayToClipboard
trigger1=1
text="x=%d\n"
params=(var(1):=2),random
''')[0])['effect']
        self.assertEqual("displaytoclipboard",row['kind'])
        self.assertEqual("x=%d\n",row['text'])
        self.assertEqual(2,len(row['params']))
    def test_bound_native_attack_defence(self):
        for data,expected in [('[Data]\nattack=81\ndefence=127',(81,127)),('[Data]\nlife=900',(100,100))]:
            p=_constants({'cns':data},'cns')['profile']
            self.assertEqual(expected,(p['dataAttack'],p['dataDefence']))
        for field in ('attack','defence'):
            self.assertEqual('data.'+field,expression(f'const(data.{field})')['value'])
