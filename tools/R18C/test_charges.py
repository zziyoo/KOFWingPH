from copy import deepcopy
import sys,unittest
from pathlib import Path
sys.path.insert(0,str(Path(__file__).resolve().parent))
from build_charges import ROOT, inspect, mid, build, read_json

class Charges(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.rows,cls.actions,_,_=inspect(ROOT/'local-mugen/terry.zip')
    def test_bounds_and_source_side(self):
        for num,target in [(1500,(11,15,34)),(1510,(16,20,44))]:
            row=self.rows[num]
            self.assertEqual((row['entry'],row['end'],sum(row['durations'])),target)
            self.assertEqual(row['boxes'],[[27,-76,59,-28]])
            self.assertEqual(row['inputTime'],20)
    def test_migration_is_idempotent_and_keeps_old_moves(self):
        d=ROOT/'data/characters/terry98-mvp-d-default'
        old=(read_json(d/'default.fighter.json'),read_json(d/'binding.json'))
        before=deepcopy(old); once=build(*old,self.rows,self.actions)
        self.assertEqual(once,build(*once,self.rows,self.actions));self.assertEqual(old,before)
        ids={mid(s) for s in self.rows}
        def other(doc):
            x=deepcopy(doc);x['commands']=[c for c in x['commands'] if c['commandId'] not in ids]
            x['moves']=[m for m in x['moves'] if m['moveId'] not in ids]
            for m in x['moves']:
                for key,sub in [('cancels','targetMoveId'),('reservedCancels','commandId')]:
                    if m.get(key) is not None:m[key]=[r for r in m[key] if r[sub] not in ids]
            return x
        self.assertEqual(other(old[0]),other(once[0]))
