"""Own -3/-2 bank with independently born, non-input local helper."""
import json
from pathlib import Path
import sys
import unittest
import test_r19e5_root_only as e5
from test_r19e6_root_phase import phase_source

MARKER={'schemaVersion':2,'ownMinusThreeWithRootCreators':True}
CREATOR="""[State -2, observe new pass]
type=Helper
triggerall=var(32)=9
trigger1=GameTime=4
helpertype=normal
id=81
stateno=781
keyctrl=0
pausemovetime=0
supermovetime=0
"""
BODY="""[Statedef 781]
type=S
movetype=I
physics=N
anim=2201
[State 781, same indexed cell belongs to this helper]
type=VarSet
trigger1=1
var(30)=3
[State 781, retire]
type=DestroySelf
trigger1=Time=3
"""

def before_copy(s):
    return s.replace(CREATOR,'').replace('[Statedef -2]','[Statedef -2]\n'+CREATOR)

def object_source(s):
    s=phase_source(s)
    return s.replace('[Statedef -3]',CREATOR+'[Statedef -3]')+'\n'+BODY

class ObjectPhaseTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):e5.RootOnlyTests.setUpClass()
    @classmethod
    def tearDownClass(cls):e5.RootOnlyTests.tearDownClass()
    def compile(self,name,mutate=lambda s:s,marker=MARKER,patch=None):
        return e5.RootOnlyTests().compile(name,lambda s:mutate(object_source(s)),
             lambda d:{**d,'sourceObjects':marker,**(patch or {})})
    def test_actual_minus_three_before_global_helper_birth(self):
        f,_,r=self.compile('own-helper')
        self.assertEqual([],r['gaps'])
        plan=r['sourceObjectPlan']
        self.assertIs(True,plan['ownMinusThreeWithRootCreators'])
        self.assertNotIn('rootOnly',plan)
        self.assertNotIn('ownMinusThree',plan)
        self.assertEqual(1,len(plan['definitions']))
        self.assertEqual(81,plan['definitions'][0]['sourceId'])
        self.assertNotIn('input',plan['definitions'][0])
        self.assertEqual(1,len(plan['spawnRules']))
        rule=plan['spawnRules'][0]
        self.assertEqual('GlobalTick',rule['phase'])
        copy=next(w for w in plan['globalControllers'] if w['slot']=='var(32)')
        self.assertLess(copy['order'],rule['order'])
        self.assertTrue(any(w.get('phase')==-3 and w['slot']=='var(30)' for w in plan['globalControllers']))
        self.assertTrue(f['moves'])
    def test_creator_before_copy_retains_authored_minus_two_order(self):
        f,_,r=self.compile('early-creator',before_copy)
        self.assertEqual([],r['gaps'])
        plan=r['sourceObjectPlan']
        copy=next(w for w in plan['globalControllers'] if w['slot']=='var(32)')
        self.assertGreater(copy['order'],plan['spawnRules'][0]['order'])
    def test_fail_closed(self):
        for name,mutate in [
            ('broad-birth',lambda s:s.replace('trigger1=GameTime=4','trigger1=GameTime>=4')),
            ('creator-hitpause',lambda s:s.replace('keyctrl=0','keyctrl=0\nignorehitpause=1')),
            ('root-reads',lambda s:s.replace('var(30)=3','var(30)=root,var(30)')),
            ('helper-input',lambda s:s.replace('keyctrl=0','keyctrl=1')),
            ('helper-player',lambda s:s.replace('helpertype=normal','helpertype=player')),
            ('movable',lambda s:s.replace('pausemovetime=0','pausemovetime=1')),
            ('minus-three-creator',lambda s:s.replace(CREATOR,'').replace('[Statedef -1]',CREATOR+'[Statedef -1]')),
            ('child-creator',lambda s:s.replace(BODY,BODY+CREATOR)),
            ('parent-write',lambda s:s.replace('type=VarSet\ntrigger1=1\nvar(30)=3','type=ParentVarSet\ntrigger1=1\nvar(30)=3')),
            ('extra-minus-four',lambda s:'[Statedef -4]\n[State -4, write]\ntype=VarSet\ntrigger1=1\nvar(30)=2\n'+s),
            ('foreign-read',lambda s:s.replace('trigger1=GameTime=4','trigger1=EnemyNear,Time=4')),
            ('object-global-read',lambda s:s.replace('trigger1=GameTime>=4','trigger1=NumHelper(81)>0')),
            ('no-object',lambda s:s.replace(CREATOR,'').replace(BODY,'')),
            ('controller',lambda s:s.replace('type=DestroySelf\ntrigger1=Time=3','type=ChangeState\ntrigger1=Time=3\nvalue=410')),
        ]:
            with self.subTest(name=name):
                f,_,r=self.compile(name,mutate)
                self.assertNotIn('sourceObjectPlan',r)
                self.assertFalse(f['moves'])
                self.assertTrue(r['gaps'])
        for name,marker in [('false',{'schemaVersion':2,'ownMinusThreeWithRootCreators':False}),('mixed',{**MARKER,'rootOnly':True}),('native',{**MARKER,'targetStateRuntime':True})]:
            with self.subTest(name=name),self.assertRaises(ValueError): self.compile(name,marker=marker)
if __name__=='__main__':
    if len(sys.argv)==3 and sys.argv[1] in ('--emit','--emit-before-copy'):
        out=Path(sys.argv[2]);out.mkdir(parents=True,exist_ok=False)
        ObjectPhaseTests.setUpClass()
        try:
            t=ObjectPhaseTests();f,_,r=t.compile('runtime',before_copy if sys.argv[1]=='--emit-before-copy' else lambda s:s)
            t.assertEqual([],r['gaps'])
            (out/'fighter.json').write_text(json.dumps(f))
            (out/'source-object-plan.json').write_text(json.dumps(r['sourceObjectPlan']))
        finally:ObjectPhaseTests.tearDownClass()
    else:unittest.main()
