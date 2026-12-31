import os,runpy,tempfile,unittest
from pathlib import Path
from mugen_importer.action_bank import compile_bank

ENGINE=os.environ.get('SOURCE_ACTION_ENGINE')
ROOT=Path(__file__).resolve().parents[3]
@unittest.skipUnless(ENGINE,'select pinned private engine')
class NativePowerProbe(unittest.TestCase):
    def test_literal_power_follows_pinned_def_dialect(self):
        q=runpy.run_path(str(ROOT/'tools/SourceActionRunner/fixtures.py'))
        code='''[Statedef 0]
type = S
movetype = I
physics = N
anim = 0
ctrl = 1
[State 0, version probe]
type = VarSet
trigger1 = 1
var(0) = 2**9
[State 0, wrapped integer]
type = VarSet
trigger1 = 1
var(1) = 2**31
[State 0, unresolved dynamic]
type = VarSet
trigger1 = time = 2
var(2) = 2**var(0)
'''
        with tempfile.TemporaryDirectory() as d:
            for version,expected,wrap in [('1.0',512,-2147483648),('06,14,2003',4096,-2147483648)]:
                a=q['archive'](Path(d)/(str(expected)+'.zip'),code=code,version=version)
                product=compile_bank(a,Path(ENGINE))
                rows=next(s['controllers'] for s in product['states'] if s['state']==0)
                self.assertIsNone(rows[0]['barrier'])
                self.assertEqual(str(expected),rows[0]['values']['var(0)']['value'])
                self.assertEqual(str(wrap),rows[1]['values']['var(1)']['value'])
                self.assertIsNotNone(rows[2]['barrier'])
