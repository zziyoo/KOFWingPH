"""Original, independent finite target tests, not copies of role source."""
import unittest
from collections import Counter
from mugen_importer.finite_dependencies import finite_ints, audit_state_targets, prove_own_integer_slot
from mugen_importer.source_ir import build_ir

class Ranges(unittest.TestCase):
    def test_branches_are_not_pruned_by_unknown_predicates(self):
        self.assertEqual(finite_ints('ifelse(var(8)>5,71,ifelse(random<10,72,73))'),[71,72,73])
    def test_posture_partition(self):
        self.assertEqual(finite_ints('80 + 7*(statetype = C) + 11*(statetype = A)'),[80,87,91])
    def test_redirect_does_not_bind_foreign_posture_to_self(self):
        self.assertEqual(finite_ints('80 + 7*(statetype = C) + 11*(root,statetype = A)'),[80,87,91,98])
    def test_random_remainder(self):
        self.assertEqual(finite_ints('900 + 3*(random%3)'),[900,903,906])
    def test_safe_boolean_results(self):
        self.assertEqual(finite_ints('44+2*(!var(6))'),[44,46])
    def test_arithmetic_unknown_indices(self):
        self.assertIsNone(finite_ints('44+var(6)'))
        self.assertIsNone(finite_ints('ifelse(var(6),44,var(5))'))
    def test_unsupported_numeric_and_overflow(self):
        for e in ('4.1','1/2','random%0','2147483647+1','4 + root,var(5)','random*1000000'):
            self.assertIsNone(finite_ints(e),e)
    def test_assignments_and_parse_invalid(self):
        self.assertIsNone(finite_ints('ifelse((var(0):=1),2,3)'))
        self.assertIsNone(finite_ints('ifelse(var(0),2,3'))
    def test_unknown_conditions_dont_impersonate_execution(self):
        self.assertEqual(finite_ints('ifelse(numhelper(55)>0,6,7)'),[6,7])
    def test_fresh_own_bank_writer_proof(self):
        src={'test.cns':"""
[Statedef -2]
[State -2, first]
type = VarSet
trigger1 = 1
var(7) = 11
[State -2, second]
type = ParentVarSet
trigger1 = 1
v = 7
value = 12
[State -2, reset]
type = VarRangeSet
trigger1 = 1
value = 0
[State -2, unrelated]
type = VarAdd
trigger1 = 1
v = 8
value = 1
"""}
        src['test.cns']+="""
[State -2, random elsewhere]
type = VarRandom
trigger1 = 1
v = 9
range = 0,var(8)
"""
        p=prove_own_integer_slot(build_ir(src,''),7)
        self.assertEqual(p['values'],[0,11,12])
        self.assertEqual(p['writes'],3)
        self.assertEqual(finite_ints('900+var(7)',{7:p['values']}),[900,911,912])
        self.assertIsNone(finite_ints('900+(enemy,var(7))',{7:p['values']}))
        self.assertIsNone(prove_own_integer_slot(build_ir(src,''),8))
        poisoned=dict(src);poisoned['b.cns']="""
[Statedef -1]
[State -1, x]
type = VarSet
trigger1 = 1
v = var(1)
value = 4
"""
        self.assertIsNone(prove_own_integer_slot(build_ir(poisoned,''),7))
        assignment=dict(src);assignment['b.cns']="""
[Statedef -1]
[State -1, x]
type = Null
trigger1 = (var(7):=2)
"""
        self.assertEqual(prove_own_integer_slot(build_ir(assignment,''),7)['values'],[0,2,11,12])
        assignment['b.cns']=assignment['b.cns'].replace('var(7):=2','var(var(3)):=2')
        self.assertIsNone(prove_own_integer_slot(build_ir(assignment,''),7))
    def test_owner_graph_roles(self):
        src={'test.cns':'''
[Statedef -1]
[State -1, selector]
type = ChangeState
trigger1 = 1
value = ifelse(var(2),10,20)
[Statedef 10]
[State 10, 1]
type = Helper
trigger1 = 1
stateno = ifelse(var(3),10,20)
id = ifelse(var(3),60,61)
[State 10, 2]
type = SelfState
trigger1 = 1
value = ifelse(var(3),10,0)
[State 10, 3]
type = HitDef
trigger1 = 1
p2stateno = ifelse(var(3),10,20)
p2getp1state = 0
[State 10, 4]
type = ChangeState
trigger1 = 1
value = var(4)
[Statedef 20]
[State 20, 1]
type = Null
trigger1 = 1
'''}
        product=audit_state_targets(build_ir(src,''))
        rows=product['rows'];self.assertFalse(product['runtimeComplete'])
        by={(r['controller'],r['field']):r for r in rows if r['rangeStatus']=='bounded'}
        self.assertEqual(by['changestate','value']['candidates'],[10,20])
        self.assertEqual(by['helper','stateno']['resolvedHere'],[10,20])
        self.assertEqual(by['selfstate','value']['ownerDomain'],'receiver-own')
        self.assertEqual(by['selfstate','value']['resolvedHere'],[])
        self.assertEqual(by['hitdef','p2stateno']['ownerDomain'],'receiver-own')
        self.assertEqual(by['helper','id']['ownerDomain'],'object-id')
        self.assertTrue(any(r['rangeStatus']=='unresolved' for r in rows))
    def test_ambiguity_and_duplicate_fields_dont_link(self):
        s={'a.cns':'''
[Statedef -1]
[State -1, a]
type = ChangeState
trigger1 = 1
value = ifelse(var(0),10,20)
[State -1, b]
type = ChangeState
trigger1 = 1
value = 10
value = 20
[Statedef 10]
[Statedef 20]
[Statedef 20]
'''}
        r=audit_state_targets(build_ir(s,''))['rows']
        self.assertEqual(r[0]['resolvedHere'],[10])
        self.assertEqual(r[0]['ambiguousHere'],[20])
        self.assertEqual(r[1]['rangeStatus'],'unresolved')

if __name__=='__main__':unittest.main()
