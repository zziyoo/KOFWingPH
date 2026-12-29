"""Original source fixture for conditional, literal, own-helper stores."""
import json
from pathlib import Path
import sys
import unittest
import test_r19e10_parent_write as e10
import test_r19e11_parent_predicate as e11

KEY='repeatOwnedLocalPredicateStore'
MARKER={**e11.MARKER,KEY:True}
OLD='[State 781, own same-index cell]\ntype=VarSet\ntrigger1=1\nvar(36)=3\n'+e10.PARENT
BODY="""[State 781, pre-write publication]
type=ParentVarSet
trigger1=Time=0 && !var(36)
var(36)=4
[State 781, first owned store]
type=VarSet
trigger1=Time=0 && !var(36)
var(36)=-1
[State 781, second owned store]
type=VarSet
trigger1=Time=0 && var(36)=-1
var(36)=-3
[State 781, post-write publication]
type=ParentVarSet
trigger1=Time=0 && var(36)=-3
var(36)=5
[State 781, never-written cell]
type=VarSet
trigger1=var(36)=9
var(35)=7
[State 781, earlier same-tick writer]
type=VarSet
triggerall=Time=2
trigger1=var(36)
trigger1=!var(35)
trigger2=var(36)=9
var(30)=2
[State 781, later same-tick writer]
type=VarSet
trigger1=Time=2 && var(30)=2
var(36)=2
[State 781, later publication]
type=ParentVarSet
trigger1=Time=2 && var(36)=2 && var(30)
var(36)=2
"""
def fixture(s):
    assert s.count(OLD)==1
    base='[State 781, same indexed cell belongs to this helper]\ntype=VarSet\ntrigger1=1\nvar(30)=3\n'
    assert s.count(base)==1
    return s.replace(base,'').replace(OLD,BODY)
class LocalStoreTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):e10.ParentWriteTests.setUpClass()
    @classmethod
    def tearDownClass(cls):e10.ParentWriteTests.tearDownClass()
    def compile(self,name,mutate=lambda s:s,marker=MARKER):
        return e10.ParentWriteTests().compile(name,lambda s:mutate(fixture(s)),marker=marker)
    def test_conditional_only_cells_start_native_zero_and_preserve_order(self):
        f,_,r=self.compile('local-store')
        self.assertEqual([],r['gaps'])
        p=r['sourceObjectPlan'];self.assertIs(True,p[KEY])
        body=p['definitions'][0]['program']
        self.assertEqual({'var(30)':0,'var(35)':0,'var(36)':0},body['initialVariables'])
        local=[c for c in body['controllers'] if c['kind']=='varset']
        self.assertEqual(['-1','-3','7','2','2'],[next(iter(c['values'].values()))['value'] for c in local])
        self.assertTrue(f['moves'])
    def test_legacy_and_marker_dependencies(self):
        _,_,r=self.compile('old',marker=e11.MARKER)
        self.assertTrue(r['gaps']);self.assertNotIn('sourceObjectPlan',r)
        for i,marker in enumerate(({**MARKER,KEY:False},{**MARKER,KEY:1},{k:v for k,v in MARKER.items() if k!='repeatOwnedRootParentPredicate'})):
            with self.subTest(i=i),self.assertRaises(ValueError):self.compile('marker-'+str(i),marker=marker)
    def test_raw_dead_predicates_fail_closed(self):
        old='trigger1=Time=0 && var(36)=-1'
        for i,expr in enumerate(('var(59)','var(30+0)','random','fvar(30)','var(36)+1=0','var(30)&var(36)','var(36)=3.0','Time=4','var(030)','var(30)=var(36)','root,var(36)','var(36):=1')):
            with self.subTest(expr=expr):
                _,_,r=self.compile('bad-'+str(i),lambda s:s.replace(old,'trigger1=1\ntrigger2='+expr))
                self.assertTrue(r['gaps']);self.assertNotIn('sourceObjectPlan',r)
    def test_local_store_authority_remains_literal_canonical_and_nonretired(self):
        for i,mut in enumerate((
            lambda s:s.replace('var(36)=-3','var(36)=var(30)',1),
            lambda s:s.replace('var(36)=-3','var(36)=3.5',1),
            lambda s:s.replace('var(35)=7','var(035)=7'),
            lambda s:s.replace('var(35)=7','var(60)=7'),
            lambda s:s.replace('type=VarSet\ntrigger1=var(36)=9','type=VarAdd\ntrigger1=var(36)=9'),
            lambda s:s.replace('type=VarSet\ntrigger1=var(36)=9','type=VarSet\nignorehitpause=1\ntrigger1=var(36)=9'),
            lambda s:s.replace('type=VarSet\ntrigger1=var(36)=9','type=VarSet\npersistent=2\ntrigger1=var(36)=9'),
            lambda s:s+'\n[State 781, after retire]\ntype=VarSet\ntrigger1=1\nvar(35)=1\n',
        )):
            with self.subTest(i=i):
                _,_,r=self.compile('authority-'+str(i),mut)
                self.assertTrue(r['gaps']);self.assertNotIn('sourceObjectPlan',r)
    def test_persistent_conditional_store_is_preserved(self):
        for persist in (0,1):
            _,_,r=self.compile('persist'+str(persist),lambda s:s.replace('trigger1=Time=0 && var(36)=-1','trigger1=Time=0 && var(36)=-1\npersistent='+str(persist)))
            self.assertEqual([],r['gaps'])
            c=next(c for c in r['sourceObjectPlan']['definitions'][0]['program']['controllers'] if c['kind']=='varset' and c['values'].get('var(36)',{}).get('value')=='-3')
            self.assertEqual(persist,c['persistent'])

if __name__=='__main__':
    if len(sys.argv)==3 and sys.argv[1] in ('--emit','--emit-or','--emit-false'):
        out=Path(sys.argv[2]);out.mkdir(parents=True,exist_ok=False)
        LocalStoreTests.setUpClass()
        try:
            t=LocalStoreTests()
            mutate=(lambda s:s.replace('trigger1=var(36)\ntrigger1=!var(35)','trigger1=var(36)=9\ntrigger1=!var(35)').replace('trigger2=var(36)=9','trigger2=var(36)=-3')) if sys.argv[1]=='--emit-or' else (lambda s:s.replace('trigger1=var(36)\ntrigger1=!var(35)','trigger1=var(36)=9\ntrigger1=!var(35)')) if sys.argv[1]=='--emit-false' else (lambda s:s)
            f,_,r=t.compile('runtime',mutate);t.assertEqual([],r['gaps'])
            (out/'fighter.json').write_text(json.dumps(f));(out/'source-object-plan.json').write_text(json.dumps(r['sourceObjectPlan']))
        finally:LocalStoreTests.tearDownClass()
    else:unittest.main()
