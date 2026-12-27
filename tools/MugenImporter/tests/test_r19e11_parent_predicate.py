"""Original local predicate / late direct-owner publication fixture."""
import json
from pathlib import Path
import sys
import unittest
import test_r19e10_parent_write as e10

KEY='repeatOwnedRootParentPredicate'
MARKER={**e10.MARKER,KEY:True}
FIRST='trigger1=Time=0\nvar(36)=5'
SECOND='trigger1=Time=2\nvar(36)=2'
CONDITION='triggerall=Time=0\ntrigger1=var(36)=3\ntrigger1=var(30)\ntrigger2=var(30)=9'
def predicates(s):
    return s.replace('[State 781, exact owner publication]',
        '[State 781, local sign]\ntype=VarSet\ntrigger1=1\nvar(30)=-2\n'
        '[State 781, local zero]\ntype=VarSet\ntrigger1=Time=2\nvar(30)=0\n'
        '[State 781, exact owner publication]').replace(FIRST,CONDITION+'\nvar(36)=5').replace(
        SECOND,'trigger1=Time=2 && !var(30)\nvar(36)=2')

class ParentPredicateTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):e10.ParentWriteTests.setUpClass()
    @classmethod
    def tearDownClass(cls):e10.ParentWriteTests.tearDownClass()
    def compile(self,name,mutate=lambda s:s,marker=MARKER):
        return e10.ParentWriteTests().compile(name,lambda s:mutate(predicates(s)),marker=marker)
    def test_own_local_predicates_are_lowered_without_external_reads(self):
        fighter,_,receipt=self.compile('own-local')
        self.assertEqual([],receipt['gaps'])
        plan=receipt['sourceObjectPlan'];self.assertIs(True,plan[KEY])
        body=plan['definitions'][0]['program']
        self.assertEqual(0,body['initialVariables']['var(30)'])
        self.assertEqual(0,body['initialVariables']['var(36)'])
        writes=[r for r in body['controllers'] if r['kind']=='parentvarset']
        self.assertEqual(['5','2'],[r['values']['var(36)']['value'] for r in writes])
        self.assertIn('var(30)',json.dumps(writes[0]['condition']))
        self.assertTrue(fighter['moves'])
    def test_marker_requires_explicit_true_and_parent_scope(self):
        for i,marker in enumerate(({**MARKER,KEY:False},{**MARKER,KEY:1},{k:v for k,v in MARKER.items() if k!='repeatOwnedRootParentWrite'})):
            with self.subTest(i=i),self.assertRaises(ValueError):self.compile('marker-'+str(i),marker=marker)
        _,_,r=self.compile('legacy',marker=e10.MARKER)
        self.assertTrue(r['gaps']);self.assertNotIn('sourceObjectPlan',r)
    def test_raw_predicates_fail_closed_even_in_dead_groups(self):
        for i,expr in enumerate(('var(59)','1 || var(59)','var(30+0)','var(30)&var(36)','var(30)+0=-2','var(var(36))','random','root,var(30)','fvar(30)','var(30):=1','var(30)=2.0','Time=4','Time>0','var(36)<4','var(30)=var(36)','var(030)')):
            with self.subTest(expr=expr):
                _,_,r=self.compile('bad-'+str(i),lambda s:s.replace(CONDITION,'triggerall=1\ntrigger1=1\ntrigger2='+expr))
                self.assertTrue(r['gaps']);self.assertNotIn('sourceObjectPlan',r)
    def test_boolean_literals_and_legal_signed_comparison(self):
        _,_,r=self.compile('signed',lambda s:s.replace('trigger1=var(30)\n','trigger1=var(30)!=0 && -2=var(30)\n'))
        self.assertEqual([],r['gaps'])
    def test_persistence_and_false_branch(self):
        for persist in (0,1):
            _,_,r=self.compile('persistent-'+str(persist),lambda s:s.replace(CONDITION,'trigger1=var(30)\npersistent='+str(persist)))
            self.assertEqual([],r['gaps'])
            row=next(c for c in r['sourceObjectPlan']['definitions'][0]['program']['controllers'] if c['kind']=='parentvarset')
            self.assertEqual(persist,row['persistent'])

if __name__=='__main__':
    if len(sys.argv)==3 and sys.argv[1] in ('--emit-normal','--emit-or','--emit-false'):
        out=Path(sys.argv[2]);out.mkdir(parents=True,exist_ok=False)
        ParentPredicateTests.setUpClass()
        try:
            t=ParentPredicateTests()
            mutate=(lambda s:s.replace('var(30)=-2','var(30)=9').replace('trigger1=var(36)=3','trigger1=var(36)=4')) if sys.argv[1]=='--emit-or' else (lambda s:s.replace('var(30)=-2','var(30)=0')) if sys.argv[1]=='--emit-false' else (lambda s:s)
            f,_,r=t.compile('runtime',mutate)
            t.assertEqual([],r['gaps'])
            (out/'fighter.json').write_text(json.dumps(f))
            (out/'source-object-plan.json').write_text(json.dumps(r['sourceObjectPlan']))
        finally:ParentPredicateTests.tearDownClass()
    else:unittest.main()
