"""Original root-only source: native -3 writes precede -2, not file order."""
import json
from pathlib import Path
import re
import sys
import unittest
import test_r19e5_root_only as e5

MARKER={'schemaVersion':2,'rootOnly':True,'ownMinusThree':True}

def phase_source(source):
    # The provider is physically after -2, and its descriptive label is NOT
    # its Statedef. Both phase-local ordinal zero sites must stay distinct.
    match=re.search(r'(?ms)^\[State -2, real resettable slot writer\].*?(?=^\[)',source)
    assert match
    writer=match.group().replace("var(30)=9","var(30)=8")
    source=source[:match.start()]+source[match.end():]
    mode=re.search(r'(?ms)^\[State -2, actual mode activation\].*?(?=^\[)',source)
    assert mode
    ordinary=mode.group()
    source=source[:mode.start()]+source[mode.end():]
    add='[State -3, bounded addition]\ntype=VarAdd\ntriggerall=var(30)<9\ntrigger1=GameTime>=4\nv=30\nvalue=1\nignorehitpause=1\n'
    return source.replace('[Statedef -1]','[Statedef -3]\n'+writer+ordinary+add+'[Statedef -1]')

class RootPhaseTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        e5.RootOnlyTests.setUpClass()

    @classmethod
    def tearDownClass(cls):
        e5.RootOnlyTests.tearDownClass()

    def compile(self,name,mutate=lambda s:s,marker=MARKER):
        test=e5.RootOnlyTests()
        return test.compile(name,lambda s:mutate(phase_source(s)),
                            lambda d:{**d,'sourceObjects':marker})

    def test_real_own_minus_three_provider_and_local_ordinals(self):
        f,_,r=self.compile('phase')
        self.assertEqual([],r['gaps'])
        plan=r['sourceObjectPlan']
        self.assertIs(True,plan['ownMinusThree'])
        writes=plan['globalControllers']
        first=next(w for w in writes if w['slot']=='var(30)')
        second=next(w for w in writes if w['slot']=='var(20)')
        self.assertEqual(-3,first['phase'])
        self.assertEqual(0,first['order'])
        self.assertNotIn('phase',second)
        self.assertEqual(0,second['order'])
        mode=next(w for w in writes if w['slot']=='var(31)')
        self.assertEqual((-3,1,False),(mode['phase'],mode['order'],mode['ignoreHitPause']))
        add=next(w for w in writes if w['kind']=='VarAdd')
        self.assertEqual((-3,2,'var(30)'),(add['phase'],add['order'],add['slot']))
        self.assertEqual([],plan['definitions'])
        self.assertTrue(f['moves'])

    def test_explicit_source_phase_and_owned_integer_only(self):
        for name,mutate in [
            ('missing',lambda s:s.replace('[Statedef -3]','[Statedef -2]')),
            ('unknown-controller',lambda s:s.replace('[Statedef -3]','[Statedef -3]\n[State -2, jump]\ntype=ChangeState\ntrigger1=1\nvalue=410')),
            ('duplicate',lambda s:s.replace('[Statedef -3]','[Statedef -3]\n[Statedef -3]')),
            ('redirect',lambda s:s.replace('trigger1=GameTime>=4','trigger1=EnemyNear,AnimTime>=4')),
            ('wrong-persistence',lambda s:s.replace('var(30)=8','var(30)=8\npersistent=0')),
        ]:
            with self.subTest(name=name):
                f,_,r=self.compile(name,mutate)
                self.assertNotIn('sourceObjectPlan',r)
                self.assertTrue(r['gaps'])
                self.assertFalse(f['moves'])
        f,_,r=self.compile('unmarked',marker={'schemaVersion':2,'rootOnly':True})
        self.assertNotIn('sourceObjectPlan',r)
        self.assertFalse(f['moves'])
        for name,marker in [('false',{**MARKER,'ownMinusThree':False}),('non-root',{'schemaVersion':2,'ownMinusThree':True})]:
            with self.subTest(name=name),self.assertRaises(ValueError):
                self.compile(name,marker=marker)

if __name__=='__main__':
    if len(sys.argv)==3 and sys.argv[1]=='--emit':
        out=Path(sys.argv[2]);out.mkdir(parents=True,exist_ok=False)
        RootPhaseTests.setUpClass()
        try:
            t=RootPhaseTests()
            f,_,r=t.compile('runtime')
            t.assertEqual([],r['gaps'])
            (out/'fighter.json').write_text(json.dumps(f))
            (out/'source-object-plan.json').write_text(json.dumps(r['sourceObjectPlan']))
        finally:
            RootPhaseTests.tearDownClass()
    else:
        unittest.main()
