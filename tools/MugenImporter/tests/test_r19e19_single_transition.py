"""Original two-state neutral Helper: exact single edge, no destination transitions."""
import json
from pathlib import Path
import sys
import unittest
import test_r19e18_nonretiring_neutral as e18
import test_r19e5_root_only as e5

KEY='repeatOwnedLocalSingleTransition'
MARKER={**e18.MARKER,KEY:True}
BODY="""[State 781, entry]
type=VarSet
trigger1=Time=0
var(36)=-3
[State 781, pre-edge]
type=VarSet
trigger1=Time=4
var(36)=5
[State 781, transfer]
type=ChangeState
trigger1=Time=4
persistent=0
value=782
[State 781, unreachable after transfer]
type=VarSet
trigger1=Time=4
var(36)=99
[Statedef 782]
type=S
movetype=I
physics=N
anim=2202
[State 782, entry]
type=VarSet
trigger1=Time=0
persistent=0
var(13)=17
[State 782, same local bank later]
type=VarSet
trigger1=Time=4
var(36)=11
[State 782, null]
type=Null
trigger1=Time=5
"""
def transition(s):
    return s[:s.index('[State 781,',s.index('[Statedef 781]'))]+BODY

class SingleTransitionTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):e18.NonretiringNeutralTests.setUpClass()
    @classmethod
    def tearDownClass(cls):e18.NonretiringNeutralTests.tearDownClass()
    def compile(self,name,mutate=lambda s:s,marker=MARKER):
        key='Neutral/lantern.air'
        old=e5.RootOnlyTests.members[key]
        e5.RootOnlyTests.members[key]=old.replace(b'[Begin Action 2202]\n1800,3,0,0,2\nLoopStart\n1800,2,0,0,2\n',b'[Begin Action 2202]\n1800,3,0,0,2\n1800,2,0,0,1\n')
        try:return e18.NonretiringNeutralTests().compile(name,lambda s:mutate(transition(s)),marker)
        finally:e5.RootOnlyTests.members[key]=old
    def test_exact_two_state_wire_retains_controller_order_and_bank(self):
        _,_,r=self.compile('single-transition')
        self.assertEqual([],r['gaps'])
        d=r['sourceObjectPlan']['definitions'][0]
        self.assertIs(True,r['sourceObjectPlan'][KEY])
        self.assertEqual('Persistent',d['lifetime'])
        self.assertEqual(['varset','varset','changestate','varset'],[c['kind'] for c in d['program']['controllers']])
        a,b=d['program'],d['states'][0]['program']
        self.assertEqual((781,782),(a['state'],b['state']))
        self.assertEqual({'var(13)':0,'var(36)':0},a['initialVariables'])
        self.assertEqual(a['initialVariables'],b['initialVariables'])
        self.assertEqual(0,a['objectLoopTick']);self.assertEqual(0,b['objectLoopTick'])
    def test_reject_unproved_graph(self):
        for i,mut in enumerate((
            lambda s:s.replace('value=782','value=781'),
            lambda s:s.replace('type=ChangeState','type=SelfState'),
            lambda s:s.replace('trigger1=Time=4\npersistent=0','trigger1=Time>=4\npersistent=0'),
            lambda s:s.replace('value=782','value=783'),
            lambda s:s.replace('value=782','value=782\nctrl=1'),
            lambda s:s.replace('anim=2202\n[State 782','[State 782',1),
            lambda s:s.replace('anim=2202','anim=2201'),
            lambda s:s.replace('trigger1=Time=4\npersistent=0','trigger1=Time=0\npersistent=0'),
            lambda s:s+'[State 782, loop]\ntype=ChangeState\ntrigger1=Time=5\nvalue=781\n',
            lambda s:s.replace('var(13)=17','var(13)=var(36)'),
            lambda s:s.replace('var(13)=17','var(13)=ifelse(parent,TeamSide=1,var(36),var(36))'),
            lambda s:s.replace('trigger1=Time=0\npersistent=0','trigger1=Time=0\npersistent=2'),
        )):
            with self.subTest(i=i):
                _,_,r=self.compile('invalid-'+str(i),mut)
                self.assertTrue(r['gaps']);self.assertNotIn('sourceObjectPlan',r)
        _,_,r=self.compile('old-marker',marker=e18.MARKER)
        self.assertTrue(r['gaps']);self.assertNotIn('sourceObjectPlan',r)
    def test_marker_dependency(self):
        for i,marker in enumerate(({**MARKER,KEY:False},{**MARKER,KEY:1},{k:v for k,v in MARKER.items() if k!=e18.KEY})):
            with self.assertRaises(ValueError):self.compile('bad-marker-'+str(i),marker=marker)

if __name__=='__main__':
    if len(sys.argv)==3 and sys.argv[1] in ('--emit','--emit-outro'):
        out=Path(sys.argv[2]);out.mkdir(parents=True,exist_ok=False)
        SingleTransitionTests.setUpClass()
        try:
            t=SingleTransitionTests()
            mutate=(lambda s:s[:s.index('[Statedef 781]')]+s[s.index('[Statedef 781]'):s.index('[Statedef 782]')].replace('Time=4','Time=8')+s[s.index('[Statedef 782]'):]) if sys.argv[1]=='--emit-outro' else lambda s:s
            f,b,r=t.compile('runtime',mutate);t.assertEqual([],r['gaps'])
            for name,obj in (('fighter',f),('binding',b),('source-object-plan',r['sourceObjectPlan'])):
                (out/(name+'.json')).write_text(json.dumps(obj))
        finally:SingleTransitionTests.tearDownClass()
    else:unittest.main()
