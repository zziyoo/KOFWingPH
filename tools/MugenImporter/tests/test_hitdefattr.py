"""Literal CNS HitDefAttr uses native masks, not scalar equality or a comma redirect."""
import unittest

from mugen_importer.combat_profile import ast_document, lower_expression, runtime_document
from mugen_importer.expressions import ExpressionError, evaluate, parse_expression
from mugen_importer.source_ir import build_ir


class HitDefAttrTests(unittest.TestCase):
    def value(self, text, facts=None, **variables):
        return evaluate(parse_expression(text), variables, hitdef_facts=facts)

    def test_reference_native_bit_patterns_and_alias_intersections(self):
        # Real pinned bytecode.go bits; independent of importer spelling tables.
        attacks = {'NA': 64, 'NT': 128, 'NP': 256, 'SA': 512, 'ST': 1024, 'SP': 2048,
                   'HA': 4096, 'HT': 8192, 'HP': 16384, 'AA': 4672, 'AT': 9344, 'AP': 18688,
                   'N': 448, 'S': 3584, 'H': 28672, 'A': 28672}
        for token, expected in attacks.items():
            for i in range(6,15):
                with self.subTest(token=token, bit=i):
                    # Include signed native post-contact marker; not an attack property.
                    facts = {'self': ('A', -2**31 + 1 + (1 << i))}
                    self.assertEqual(bool(expected & (1 << i)), self.value('HitDefAttr = S,' + token, facts))
        self.assertEqual(0,self.value('HitDefAttr = SCA', {'self': ('A',65)}))
        self.assertEqual(0,self.value('HitDefAttr = SCA, AA', {'self': ('A',0)}))

    def test_binding_and_nested_commas(self):
        facts = {'self': ('A', 1 | 64), ('enemynear',0): ('H', 1 | 64), ('enemynear',1): ('A', 1 | 64)}
        self.assertEqual(6,self.value('cond(!enemynear(var(2)),hitdefattr = sc, na, 6, 8)', facts, **{'var(2)':0}))
        self.assertEqual(8,self.value('cond(!enemynear(var(2)),hitdefattr = sc, na, 6, 8)', facts, **{'var(2)':1}))
        self.assertEqual(1,self.value('!hitdefattr != "SC, NA" && 1', facts))
        self.assertEqual(1,self.value('(hitdefattr = S, NT, NA) || 0', facts))

    def test_grouped_attribute_clause_is_not_confused_with_open_interval(self):
        f = {'self': ('A', 65)}
        self.assertEqual(1,self.value('2 = (!HitDefAttr = S, NT) + 1', f))
        self.assertEqual(1,self.value('1 = (0, (HitDefAttr = SC, NA)]', f))
        self.assertEqual(1,self.value('3 = (1+2) && 1 = [0,1]', f))

    def test_no_external_constant_can_approve_a_dynamic_runtime_read(self):
        for text in ('HitDefAttr = S, NA','!EnemyNear(var(0)),HitDefAttr != SC, NA'):
            expr = parse_expression(text)
            with self.assertRaisesRegex(ExpressionError, 'HitDefAttr'):
                evaluate(expr, {'var(0)':1,'hitdefattr':65}, hitdef_facts={})
            with self.assertRaisesRegex(ValueError, 'HitDefAttr'):
                lower_expression(expr, {'hitdefattr':65}, {}, {'enemynear,hitdefattr':65})
            with self.assertRaises(ValueError): runtime_document(expr, {}, predicate=True)
        for invalid in ({'self': ('Q',65)}, {'self': ('A',True)}, {'self': ('A',1<<33)}):
            with self.assertRaises(ExpressionError): self.value('HitDefAttr = S, NA', invalid)

    def test_bare_native_attribute_cannot_be_supplied_by_scalar_configuration(self):
        scalar = {'hitdefattr':'S, NA','root,hitdefattr':'S, NA'}
        for text in ('"S, NA" = HitDefAttr','(HitDefAttr) = "S, NA"',
                     '(root,HitDefAttr) = "S, NA"','"S, NA" = (root,HitDefAttr)'):
            with self.subTest(text=text):
                expr = parse_expression(text)
                with self.assertRaises(ExpressionError):
                    evaluate(expr, scalar, hitdef_facts={'self':('A',65)})
                with self.assertRaisesRegex(ValueError, 'HitDefAttr'):
                    lower_expression(expr, scalar, {}, scalar)
        with self.assertRaisesRegex(ValueError, 'HitDefAttr'):
            runtime_document(parse_expression('HitDefAttr'), {'hitdefattr':{'min':0,'max':1}}, predicate=False)

    def test_quoted_prefix_continues_mask_and_uses_real_redirect_arity(self):
        f = {'self':('A',1|4096),('enemynear',0):('A',65)}
        for mask in ('S,NT,HA','"S, NT", HA'):
            self.assertEqual(6,self.value('cond(HitDefAttr='+mask+',6,7)',f))
        self.assertEqual(1,self.value('HitDefAttr="S", HA',f))
        for mask in ('"S, NT", A','S, NT, A'):
            with self.assertRaises(ExpressionError):
                self.value('cond(HitDefAttr='+mask+',7)',f)
        self.assertEqual(1,self.value('EnemyNear,HitDefAttr=S,NA',f))
        self.assertEqual(1,self.value('EnemyNear(0),HitDefAttr=S,NA',f))
        with self.assertRaises(ExpressionError):
            self.value('EnemyNear(),HitDefAttr=S,NA',f)

    def test_unknown_or_incomplete_masks_are_not_redirects(self):
        for text in ('HitDefAttr=S,NA,BAD','HitDefAttr=S,','HitDefAttr = "S,ZZ"','HitDefAttr=var(0)'):
            with self.subTest(text=text),self.assertRaisesRegex(ExpressionError,'HitDefAttr'):
                parse_expression(text)

    def test_source_ir_parses_controller_but_does_not_claim_runtime(self):
        src = "[Statedef 8]\n[State 8, tap]\ntype = VarSet\ntrigger1 = !EnemyNear(var(2)),HitDefAttr=AS,NA,ST\nv = 1\nvalue = 2\n"
        ir = build_ir({'owned.cns':src}, '')
        self.assertEqual([],ir['parseIssues'])
        self.assertFalse(ir['runtimeComplete'])
        expr = ast_document(ir['states'][0]['controllers'][0]['condition'])
        self.assertEqual(0,evaluate(expr, {'var(2)':2}, hitdef_facts={('enemynear',2):('A',4|1024)}))
