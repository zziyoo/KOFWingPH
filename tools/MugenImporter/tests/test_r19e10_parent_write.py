"""Original direct-owner late parent publication with existing bounded integer."""
import json
from pathlib import Path
import sys
import unittest
import test_r19e5_root_only as e5
import test_r19e8_repeat_creator as e8
import test_r19e9_repeat_clock as e9

MARKER={**e9.MARKER,'repeatOwnedRootParentWrite':True}
PARENT="""[State 781, exact owner publication]
type=ParentVarSet
trigger1=Time=0
var(36)=5
[State 781, later owner publication]
type=ParentVarSet
trigger1=Time=2
var(36)=2
"""
def roots(s):
    early="""[State -3, declared parent cell minimum]
type=VarSet
trigger1=GameTime=0
var(36)=0
[State -3, declared parent cell maximum]
type=VarSet
trigger1=GameTime=1
var(36)=7
[State -3, observe previous late publication reset]
type=VarSet
trigger1=1
var(37)=0
[State -3, observe previous late publication]
type=VarSet
trigger1=var(36)=5
var(37)=1
"""
    late=early[early.index('[State -3, observe previous late publication reset]'):].replace('State -3','State -2').replace('var(37)','var(38)')
    return s.replace('[Statedef -3]','[Statedef -3]\n'+early).replace('[Statedef -3]',late+'[Statedef -3]',1).replace(
        'triggerall=var(33)=9 && NumHelper(81)=1','triggerall=var(33)=9 && NumHelper(81)=1 && var(36)=7')
def source(s,parent=True):
    s=roots(e9.clocks(e8.repeat_source(s))).replace('damage=var(33),1','damage=var(36)+1,1')
    return s.replace('[State 781, retire]',('[State 781, own same-index cell]\ntype=VarSet\ntrigger1=1\nvar(36)=3\n'+(PARENT if parent else '')+'[State 781, retire]'))

def signed_parent(s):
    return s.replace('&& var(36)=7','&& var(36)<0').replace('trigger1=var(36)=5','trigger1=var(36)<0').replace('var(36)=7','var(36)=-7').replace('var(36)=5','var(36)=-5').replace('var(36)=2','var(36)=-2').replace('damage=var(36)+1,1','damage=var(33),1')

class ParentWriteTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):e5.RootOnlyTests.setUpClass()
    @classmethod
    def tearDownClass(cls):e5.RootOnlyTests.tearDownClass()
    def compile(self,name,mutate=lambda s:s,marker=MARKER,parent=True,reset=False):
        return e5.RootOnlyTests().compile(name,lambda s:mutate(source(s,parent)).replace('var(36)','var(29)') if reset else mutate(source(s,parent)),
            lambda d:{**d,'sourceObjects':marker,'rootIntegerSlots':d['rootIntegerSlots']+[34,35,29 if reset else 36,37,38]})
    def test_explicit_parent_literal_writes(self):
        f,_,r=self.compile('parent')
        self.assertEqual([],r['gaps'])
        p=r['sourceObjectPlan'];self.assertIs(True,p['repeatOwnedRootParentWrite'])
        program=p['definitions'][0]['program']
        self.assertEqual(0,program['initialVariables']['var(36)'])
        writes=[c for c in program['controllers'] if c['kind']=='parentvarset']
        self.assertEqual(['5','2'],[w['values']['var(36)']['value'] for w in writes])
        self.assertTrue(f['moves'])
    def test_parent_write_rejects_nonliteral_copy_add_and_outside_bank(self):
        for name,mut in [
            ('range',lambda s:s.replace('var(36)=5\n[State 781','var(36)=8\n[State 781')),
            ('dynamic',lambda s:s.replace('var(36)=5\n[State 781','var(36)=var(36)\n[State 781')),
            ('copy-source',lambda s:s.replace('var(36)=5\n[State 781','var(30)=5\n[State 781')),
            ('copy-destination',lambda s:s.replace('var(36)=5\n[State 781','var(32)=5\n[State 781')),
            ('missing',lambda s:s.replace('var(36)=5\n[State 781','var(39)=5\n[State 781')),
            ('add',lambda s:s.replace('type=ParentVarSet','type=ParentVarAdd')),
            ('root-add',lambda s:s.replace('[State -3, declared parent cell maximum]','[State -3, add]\ntype=VarAdd\ntrigger1=var(36)<7\nvar(36)=1\n[State -3, declared parent cell maximum]')),
            ('ignore',lambda s:s.replace('type=ParentVarSet','type=ParentVarSet\nignorehitpause=1')),
            ('redirect',lambda s:s.replace('trigger1=Time=2\nvar(36)=2','trigger1=root,Time=2\nvar(36)=2')),
            ('post-terminal',lambda s:s.replace(PARENT,'')+PARENT)]:
            with self.subTest(name=name):
                f,_,r=self.compile(name,mut)
                self.assertTrue(r['gaps']);self.assertNotIn('sourceObjectPlan',r);self.assertFalse(f['moves'])
        f,_,r=self.compile('legacy',marker=e9.MARKER)
        self.assertTrue(r['gaps']);self.assertNotIn('sourceObjectPlan',r)
    def test_negative_literal_root_and_parent_stores_are_exact(self):
        f,_,r=self.compile('signed-parent',signed_parent)
        self.assertEqual([],r['gaps'])
        program=r['sourceObjectPlan']['definitions'][0]['program']
        self.assertEqual(['-5','-2'],[w['values']['var(36)']['value'] for w in program['controllers'] if w['kind']=='parentvarset'])
        self.assertTrue(f['moves'])
    def test_always_literal_store_preserves_authored_persistence(self):
        for persistent in (0,1):
            f,_,r=self.compile('always-'+str(persistent),lambda s:s.replace('type=ParentVarSet\ntrigger1=Time=0',f'type=ParentVarSet\ntrigger1=1\npersistent={persistent}'))
            self.assertEqual([],r['gaps'])
            row=next(w for w in r['sourceObjectPlan']['definitions'][0]['program']['controllers'] if w['kind']=='parentvarset')
            self.assertEqual({'kind':'number','value':'1','args':[]},row['condition'])
            self.assertEqual(persistent,row['persistent'])
    def test_marker_dependencies(self):
        for i,marker in enumerate(({**MARKER,'repeatOwnedRootParentWrite':False},{**MARKER,'repeatOwnedRootParentWrite':1},{k:v for k,v in MARKER.items() if k!='repeatOwnedRootCreatorClock'})):
            with self.assertRaises(ValueError):self.compile('marker-'+str(i),marker=marker)

if __name__=='__main__':
    if len(sys.argv)==3 and sys.argv[1] in ('--emit','--emit-old','--emit-reset','--emit-signed'):
        out=Path(sys.argv[2]);out.mkdir(parents=True,exist_ok=False)
        ParentWriteTests.setUpClass()
        try:
            t=ParentWriteTests();old=sys.argv[1]=='--emit-old'
            f,_,r=t.compile('runtime',mutate=signed_parent if sys.argv[1]=='--emit-signed' else lambda s:s,marker=e9.MARKER if old else MARKER,parent=not old,reset=sys.argv[1]=='--emit-reset')
            t.assertEqual([],r['gaps'])
            (out/'fighter.json').write_text(json.dumps(f))
            (out/'source-object-plan.json').write_text(json.dumps(r['sourceObjectPlan']))
        finally:ParentWriteTests.tearDownClass()
    else:unittest.main()
