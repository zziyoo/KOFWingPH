"""Original bounded neutral lifecycle: battle-only creators/globals, local-only body."""
import re
import json
from pathlib import Path
import sys
import unittest
import test_r19e15_parent_select as e15

KEY='repeatOwnedLocalRetainedOutro'
MARKER={**e15.MARKER,KEY:True}
PHASES=['Battle','RoundOutro','RetainUntilReset']

def retained_source(s, terminal=1800):
    # All actual negative -3/-2 rows are closed outside the active fight.
    i,j=s.index('[Statedef -2]'),s.index('[Statedef -1]')
    prefix=s[i:j]
    prefix=re.sub(r'(?m)^(type=(?:VarSet|VarAdd|Helper))$',r'\1\ntriggerall=RoundState=2',prefix)
    s=s[:i]+prefix+s[j:]
    # The body may execute after KO, but may not observe or mutate root banks.
    s,n=re.subn(r'(?m)^\[State 781,[^\n]*\]\ntype=ParentVarSet\n[^\[]*?(?=\[State)', '',s)
    assert n==3,n
    assert s.count(e15.TERMINAL)==1
    return s.replace(e15.TERMINAL,e15.TERMINAL.replace('Time=5',f'Time={terminal}'))

class RetainedOutroTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):e15.ParentSelectTests.setUpClass()
    @classmethod
    def tearDownClass(cls):e15.ParentSelectTests.tearDownClass()
    def compile(self,name,mutate=lambda s:s,marker=MARKER,terminal=1800):
        return e15.ParentSelectTests().compile(name,lambda s:mutate(retained_source(s,terminal)),marker)
    def test_guarded_creator_and_local_only_continuation(self):
        f,_,r=self.compile('retained')
        self.assertEqual([],r['gaps'])
        p=r['sourceObjectPlan'];self.assertIs(True,p[KEY])
        self.assertEqual(PHASES,p['definitions'][0]['runtimePhases'])
        self.assertNotIn('parentvarset',[c['kind'] for c in p['definitions'][0]['program']['controllers']])
        self.assertIn('"roundstate"',json.dumps(p['spawnRules'][0]['condition']))
        self.assertTrue(all('"roundstate"' in json.dumps(c['condition']) for c in p['globalControllers']))
        self.assertTrue(f['moves'])
    def test_legacy_and_false_marker_fail_closed(self):
        _,_,r=self.compile('legacy',marker=e15.MARKER)
        self.assertTrue(r['gaps']);self.assertNotIn('sourceObjectPlan',r)
        for i,m in enumerate(({**MARKER,KEY:False},{**MARKER,KEY:1},{k:v for k,v in MARKER.items() if k!=e15.KEY})):
            with self.subTest(i=i),self.assertRaises(ValueError):self.compile('marker-'+str(i),marker=m)
    def test_outro_creation_and_root_writers_not_admitted(self):
        for i,mut in enumerate((
            lambda s:s.replace('type=Helper\ntriggerall=RoundState=2','type=Helper',1),
            lambda s:s.replace('type=Helper\ntriggerall=RoundState=2','type=Helper\ntriggerall=RoundState>=2',1),
            lambda s:s.replace('type=VarSet\ntriggerall=RoundState=2','type=VarSet',1),
            lambda s:s.replace('type=VarSet\ntriggerall=RoundState=2','type=VarSet\ntriggerall=RoundState=2 || GameTime=4',1),
            lambda s:s.replace('stateno=781\nkeyctrl=0','stateno=781\npreserve=1\nkeyctrl=0',1),
            lambda s:s.replace('[State 781, retire]','[State 781, late parent]\ntype=ParentVarSet\ntrigger1=Time=50\nvar(36)=4\n[State 781, retire]',1),
        )):
            with self.subTest(i=i):
                _,_,r=self.compile('bad-'+str(i),mut)
                self.assertTrue(r['gaps']);self.assertNotIn('sourceObjectPlan',r)

if __name__=='__main__':
    if len(sys.argv)==3 and sys.argv[1] in ('--emit','--emit-short','--emit-verdict','--emit-preserve-zero'):
        out=Path(sys.argv[2]);out.mkdir(parents=True,exist_ok=False)
        RetainedOutroTests.setUpClass()
        try:
            t=RetainedOutroTests();mutate=(lambda s:s.replace('type=Helper\ntriggerall=RoundState=2','type=Helper\ntriggerall=RoundState=2\ntriggerall=GameTime=11',1)) if sys.argv[1]=='--emit-verdict' else lambda s:s
            if sys.argv[1]=='--emit-preserve-zero':
                mutate=lambda s:s.replace('stateno=781\nkeyctrl=0','stateno=781\npreserve=0\nkeyctrl=0',1)
            f,b,r=t.compile('runtime',mutate,terminal=16 if sys.argv[1]=='--emit-short' else 1800)
            t.assertEqual([],r['gaps'])
            for name,obj in (('fighter',f),('binding',b),('source-object-plan',r['sourceObjectPlan'])):
                (out/(name+'.json')).write_text(json.dumps(obj))
        finally:RetainedOutroTests.tearDownClass()
    else:unittest.main()
