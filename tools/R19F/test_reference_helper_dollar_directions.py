import json,unittest
from pathlib import Path
from reference_helper_button_commands import PIN,BLOB

class NativeDollarDirectionEvidenceTests(unittest.TestCase):
    def test_receipt_covers_four_relative_cardinals_conflicts_and_name_union(self):
        data=json.loads(Path(__file__).with_name('helper_dollar_direction_reference_evidence.json').read_bytes())
        self.assertEqual((PIN,BLOB,'native-function-measured'),(data['reference'],data['blob'],data['evidenceGrade']))
        defs=data['definitions'];rows=data['samples'];names=[d['id'] for d in defs]
        self.assertEqual((10,136),(len(defs),len(rows)))
        self.assertEqual({(dir,hold) for dir in (1,2,4,8) for hold in (True,False)},
                         {(d['dir'],d['hold']) for d in defs if d['dir']})
        self.assertEqual([0,1,0,1,0,1,1,0,1,0,0,0],[r['timers'][3] for r in rows[:12]])
        self.assertEqual([0,1,1,1,1,1,1,1,1,0,0,0],[r['timers'][7] for r in rows[:12]])
        for r in rows:
            self.assertEqual(10,len(r['timers']))
            self.assertEqual([any(t>0 for n,t in zip(names,r['timers']) if n==name) for name in names],r['active'])
            for i in range(4):
                cls=(r['directionAges']>>(4*i))&15
                self.assertIn(cls,(1,2) if r['dirs']&(1<<i) else (3,4))
        self.assertTrue(any(r['hp'] and r['pause'] for r in rows))
        self.assertTrue(any(r['extra']==2 for r in rows))
