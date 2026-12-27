"""Original bounded repeat creation: same-seat count before and after birth."""
import json
from pathlib import Path
import sys
import unittest
import test_r19e5_root_only as e5
import test_r19e7_object_phase as e7

MARKER={**e7.MARKER,'repeatOwnedRootCreator':True}
CREATOR=e7.CREATOR.replace('trigger1=GameTime=4','trigger1=NumHelper(81)=0')

def observe(slot):
    return f"""[State -2, observe count reset {slot}]
type=VarSet
trigger1=1
var({slot})=0
[State -2, observe own live helper {slot}]
type=VarSet
trigger1=NumHelper(81)=1
var({slot})=1
"""

def repeat_source(s):
    s=e7.object_source(s).replace(e7.CREATOR,observe(34)+CREATOR+observe(35))
    # Real CMD routes require the count as well as the previously proved bank.
    return s.replace('triggerall=var(33)=9','triggerall=var(33)=9 && NumHelper(81)=1')

class RepeatCreatorTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):e5.RootOnlyTests.setUpClass()
    @classmethod
    def tearDownClass(cls):e5.RootOnlyTests.tearDownClass()
    def compile(self,name,mutate=lambda s:s,marker=MARKER):
        return e5.RootOnlyTests().compile(name,lambda s:mutate(repeat_source(s)),
            lambda d:{**d,'sourceObjects':marker,'rootIntegerSlots':d['rootIntegerSlots']+[34,35]})
    def test_actual_repeat_creator_and_ordered_counts(self):
        f,_,r=self.compile('repeat')
        self.assertEqual([],r['gaps'])
        p=r['sourceObjectPlan']
        self.assertIs(True,p['repeatOwnedRootCreator'])
        self.assertIs(True,p['ownMinusThreeWithRootCreators'])
        self.assertEqual(81,p['definitions'][0]['sourceId'])
        rule=p['spawnRules'][0]
        writes=p['globalControllers']
        self.assertLess(max(w['order'] for w in writes if w['slot']=='var(34)'),rule['order'])
        self.assertGreater(min(w['order'] for w in writes if w['slot']=='var(35)'),rule['order'])
        self.assertIn('"numhelper"',json.dumps(p['commandGuards']))
        self.assertTrue(f['moves'])
    def test_mandatory_literal_owned_count(self):
        for name,repl in [('wrong','NumHelper(82)=0'),('generic','NumHelper(0)=0'),('dynamic','NumHelper(var(30))=0'),
                          ('not-zero','NumHelper(81)=1'),('or','NumHelper(81)=0 || GameTime=4'),
                          ('split-groups','NumHelper(81)=0\ntrigger2=GameTime=4'),('no-count','GameTime=4'),('duplicate','NumHelper(81)=0 && NumHelper(81)=0')]:
            with self.subTest(name=name):
                f,_,r=self.compile(name,lambda s:s.replace('trigger1=NumHelper(81)=0','trigger1='+repl))
                self.assertTrue(r['gaps'])
                self.assertNotIn('sourceObjectPlan',r)
                self.assertFalse(f['moves'])
        f,_,r=self.compile('old-marker',marker=e7.MARKER)
        self.assertTrue(r['gaps']);self.assertNotIn('sourceObjectPlan',r)
        for index,marker in enumerate(({**MARKER,'repeatOwnedRootCreator':False},{'schemaVersion':2,'repeatOwnedRootCreator':True},{**MARKER,'repeatOwnedRootCreator':1})):
            with self.assertRaises(ValueError):self.compile('bad-marker-'+str(index),marker=marker)
    def test_before_after_and_cmd_cannot_read_non_owned_id(self):
        for name,sub in [('foreign-writer','NumHelper(82)=1'),('generic-writer','NumHelper(0)=1')]:
            with self.subTest(name=name):
                f,_,r=self.compile(name,lambda s:s.replace('NumHelper(81)=1',sub,1))
                self.assertTrue(r['gaps']);self.assertNotIn('sourceObjectPlan',r)

if __name__=='__main__':
    if len(sys.argv)==3 and sys.argv[1] in ('--emit','--emit-moving'):
        out=Path(sys.argv[2]);out.mkdir(parents=True,exist_ok=False)
        RepeatCreatorTests.setUpClass()
        try:
            t=RepeatCreatorTests();f,_,r=t.compile('runtime',
                (lambda s:s.replace('trigger1=time=2\nx=7','trigger1=time=0\nx=7')) if sys.argv[1]=='--emit-moving' else lambda s:s)
            t.assertEqual([],r['gaps'])
            (out/'fighter.json').write_text(json.dumps(f))
            (out/'source-object-plan.json').write_text(json.dumps(r['sourceObjectPlan']))
        finally:RepeatCreatorTests.tearDownClass()
    else:unittest.main()
