import unittest
from mugen_importer.expressions import parse_expression
from mugen_importer.finite_guard_domain import animation_candidates

def cond(s):return parse_expression(s).document()

class FiniteGuardDomainTests(unittest.TestCase):
    def test_guarded_affine_reference(self):
        r=animation_candidates('anim+10',cond('Anim=[5050,5052] && SelfAnimExist(anim+10)'))
        self.assertEqual(r.values,(5060,5061,5062))
        self.assertEqual(r.presence_required,(5060,5061,5062))

    def test_union_and_remainder(self):
        r=animation_candidates('5140+(anim%10)',cond('(Anim=[5111,5119] || Anim=[5171,5179]) && SelfAnimExist(5140+(anim%10))'))
        self.assertEqual(r.values,tuple(range(5141,5150)))
        self.assertEqual(r.presence_required,r.values)

    def test_or_unconstrained_never_narrows(self):
        self.assertIsNone(animation_candidates('anim+10',cond('Anim=[5050,5059] || Time=0')))
        r=animation_candidates('anim+10',cond('Anim=[5050,5050] && (SelfAnimExist(anim+10) || Time=0)'))
        self.assertEqual(r.values,(5060,))
        self.assertEqual(r.presence_required,())

    def test_boolean_upper_bound_without_condition(self):
        r=animation_candidates('2108+(GetHitVar(animtype)=[4,5])',cond('Time=0'))
        self.assertEqual(r.values,(2108,2109))
        self.assertEqual(r.presence_required,())

    def test_guarded_hit_animtype(self):
        r=animation_candidates('5047+GetHitVar(animtype)',cond('GetHitVar(animtype)=[4,5] && SelfAnimExist(5047+GetHitVar(animtype))'))
        self.assertEqual(r.values,(5051,5052))
        self.assertEqual(r.presence_required,r.values)

    def test_conditional_values_intersect_and_unknowns_remain(self):
        r=animation_candidates('ifelse(time=0,10,20)+anim',cond('anim=[1,5] && anim=[4,4]'))
        self.assertEqual(r.values,(14,24))
        self.assertIsNone(animation_candidates('var(2)',cond('time=0')))
        self.assertIsNone(animation_candidates('var(2)',cond('var(2)=3')))
        self.assertIsNone(animation_candidates('anim',cond('anim=[0,5000]')))
        self.assertIsNone(animation_candidates('anim+2147483647',cond('anim=1')))
        self.assertIsNone(animation_candidates('anim%10',cond('anim=[-1,1]')))

if __name__=='__main__':unittest.main()
