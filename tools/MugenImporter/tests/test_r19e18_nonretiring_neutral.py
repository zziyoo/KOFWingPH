"""Nonretiring retained neutral body: only exact-time own integer stores and Null."""
import json
from pathlib import Path
import sys
import unittest
import test_r19e16_retained_outro as e16

KEY='repeatOwnedLocalNonretiringNeutral'
MARKER={**e16.MARKER,KEY:True}
BODY="""[State 781, entry value]
type=VarSet
trigger1=Time=0
var(36)=-3
[State 781, first late]
type=VarSet
trigger1=Time=4
var(36)=2
[State 781, later source order]
type=VarSet
trigger1=Time=4
persistent=0
var(36)=5
[State 781, null marker]
type=Null
trigger1=Time=5
[State 781, late boundary]
type=VarSet
trigger1=Time=3600
var(13)=17
"""
def nonretiring(s):
    head=s.index('[State 781,',s.index('[Statedef 781]'))
    assert 'type=DestroySelf' in s[head:]
    return s[:head]+BODY

class NonretiringNeutralTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):e16.RetainedOutroTests.setUpClass()
    @classmethod
    def tearDownClass(cls):e16.RetainedOutroTests.tearDownClass()
    def compile(self,name,mutate=lambda s:s,marker=MARKER):
        return e16.RetainedOutroTests().compile(name,lambda s:mutate(nonretiring(s)),marker)
    def test_nonretiring_source_has_no_artificial_terminal(self):
        _,_,r=self.compile('nonretiring')
        self.assertEqual([],r['gaps'])
        p=r['sourceObjectPlan'];self.assertIs(True,p[KEY])
        d=p['definitions'][0];self.assertEqual('Persistent',d['lifetime'])
        self.assertEqual(0,d['program']['objectLoopTick'])
        self.assertEqual(e16.PHASES,d['runtimePhases'])
        self.assertEqual(['varset','varset','varset','null','varset'],[c['kind'] for c in d['program']['controllers']])
    def test_explicit_default_reset_uses_same_runtime_wire(self):
        omitted=self.compile('omitted')
        explicit=self.compile('explicit-zero',lambda s:s.replace('stateno=781\nkeyctrl=0','stateno=781\npreserve=0\nkeyctrl=0',1))
        self.assertEqual([],explicit[2]['gaps'])
        self.assertEqual(omitted[2]['sourceObjectPlan'],explicit[2]['sourceObjectPlan'])

    def test_unsupported_shapes_fail_closed(self):
        for i,mut in enumerate((
            lambda s:s.replace('stateno=781\nkeyctrl=0','stateno=781\npreserve=1\nkeyctrl=0',1),
            lambda s:s+'[State 781, retirement]\ntype=DestroySelf\ntrigger1=Time=3600\n',
            lambda s:s.replace('Time=3600','Time=3601'),
            lambda s:s.replace('trigger1=Time=0\nvar(36)','trigger1=Time=0 && var(36)=0\nvar(36)'),
            lambda s:s.replace('var(36)=-3','var(36)=ifelse(parent,TeamSide=1,var(13),var(36))'),
            lambda s:s.replace('type=VarSet\ntrigger1=Time=3600','type=ParentVarSet\ntrigger1=Time=3600'),
            lambda s:s.replace('type=Null\ntrigger1=Time=5','type=Null\ntrigger1=1'),
            lambda s:s.replace('trigger1=Time=4\npersistent=0','trigger1=Time=4\npersistent=2'),
        )):
            with self.subTest(i=i):
                _,_,r=self.compile('unsupported-'+str(i),mut)
                self.assertTrue(r['gaps']);self.assertNotIn('sourceObjectPlan',r)
        _,_,r=self.compile('legacy',marker=e16.MARKER)
        self.assertTrue(r['gaps']);self.assertNotIn('sourceObjectPlan',r)
        for i,m in enumerate(({**MARKER,KEY:False},{**MARKER,KEY:1},{k:v for k,v in MARKER.items() if k!=e16.KEY})):
            with self.assertRaises(ValueError):self.compile('invalid-marker-'+str(i),marker=m)

if __name__=='__main__':
    if len(sys.argv)==3 and sys.argv[1]=='--emit':
        out=Path(sys.argv[2]);out.mkdir(parents=True,exist_ok=False)
        NonretiringNeutralTests.setUpClass()
        try:
            t=NonretiringNeutralTests();f,b,r=t.compile('runtime');t.assertEqual([],r['gaps'])
            for name,obj in (('fighter',f),('binding',b),('source-object-plan',r['sourceObjectPlan'])):
                (out/(name+'.json')).write_text(json.dumps(obj))
        finally:NonretiringNeutralTests.tearDownClass()
    else:unittest.main()
