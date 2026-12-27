from fractions import Fraction
import unittest

from mugen_importer.expressions import parse_expression, evaluate, trigger_expression, ExpressionError


class SourceExpressionTests(unittest.TestCase):
    def value(self, text, **values):
        return evaluate(parse_expression(text), values)

    def test_precedence_and_exact_arithmetic(self):
        self.assertEqual(Fraction(7, 2), self.value('(1+2)*1.5-1'))
        self.assertEqual(1, self.value('2+3*4 = 14 && !0 || 0'))
        self.assertEqual(1, self.value('1 || 0 && 0 = 1'))

    def test_ranges_include_and_exclude_their_boundaries(self):
        for text, want in [('time = [2,5]',1),('time = (2,5]',0),
                           ('time != [2,5)',0),('time = [1,2)',0)]:
            self.assertEqual(want,self.value(text,time=2),text)

    def test_string_comparison_and_state_symbols(self):
        self.assertEqual(1,self.value('command = "x" && statetype != A',command='x',statetype='S'))

    def test_variables_functions_and_animation_clocks(self):
        context={'var(6)':0,'var(21)':1,'fvar(7)':Fraction(9,2),'animelemtime(3)':-2}
        self.assertEqual(27,evaluate(parse_expression('floor((ifelse(var(6),8,7)-var(21))*fvar(7))'),context))
        self.assertEqual(1,evaluate(parse_expression('AnimElemTime(3) < 0'),context))

    def test_triggerall_and_numbered_or_groups_preserve_repeated_keys(self):
        entries=[('triggerall','power >= 1000'),('trigger1','ctrl'),('trigger1','time=2'),('trigger2','stateno=210')]
        expr=trigger_expression(entries)
        self.assertEqual(0,evaluate(expr,{'power':1000,'ctrl':1,'time':1,'stateno':0}))
        self.assertEqual(1,evaluate(expr,{'power':1000,'ctrl':1,'time':2,'stateno':0}))
        self.assertEqual(1,evaluate(expr,{'power':1000,'ctrl':0,'time':1,'stateno':210}))
        self.assertEqual(0,evaluate(expr,{'power':999,'ctrl':1,'time':2,'stateno':210}))

    def test_unknowns_are_not_zero_and_unsupported_calls_never_execute(self):
        for text in ('var(999)','absent','__import__("os")','var(1) := 2','Helper(40000),var(0)'):
            with self.subTest(text=text),self.assertRaises(ExpressionError):
                self.value(text)

    def test_expression_boolean_is_eager_but_trigger_groups_short_circuit(self):
        for text in ('0 && var(999)','1 || var(999)','ifelse(0,var(999),5)'):
            with self.subTest(text=text),self.assertRaises(ExpressionError):self.value(text)
        self.assertEqual(5,self.value('cond(0,var(999),5)'))
        self.assertEqual(0,evaluate(trigger_expression([('triggerall','0'),('trigger1','var(999)')]),{}))

    def test_integer_division_and_source_exponent_associativity(self):
        self.assertEqual(0,self.value('5/6*5.0'))
        self.assertEqual(-3,self.value('-7/2'))
        self.assertEqual(Fraction(7,2),self.value('7/2.0'))
        self.assertEqual(64,self.value('2**3**2'))
        self.assertEqual('&',parse_expression('var(1) := 2 & 1').value)

    def test_budgets_and_malformed_input_fail_closed(self):
        for text in ('1 trailing','(1','1/0','2**1000','9'*400,'('*100+'1'+')'*100):
            with self.subTest(text=text),self.assertRaises(ExpressionError):self.value(text)

    def test_redirect_binds_to_its_operand_inside_arithmetic_and_or(self):
        expr=parse_expression('command="FF" || helper(99999),var(4) > 0')
        self.assertEqual('||',expr.value)
        self.assertEqual('redirect',expr.args[1].args[0].kind)
        expr=parse_expression('11+(Helper(40000),var(0))')
        self.assertEqual('redirect',expr.args[1].kind)

    def test_legacy_animelem_clause_has_its_own_clock_and_precedence(self):
        context={'animelemtime(3)':0}
        self.assertEqual(1,evaluate(parse_expression('AnimElem = 3'),context))
        self.assertEqual(5,evaluate(parse_expression('AnimElem = 3 + 4'),context))
        self.assertEqual(0,evaluate(parse_expression('AnimElem = 3'),{'animelemtime(3)':1}))
        self.assertEqual(1,evaluate(parse_expression('AnimElem = 3, >= 0'),{'animelemtime(3)':2}))
        with self.assertRaises(ExpressionError):parse_expression('AnimElem = (1+2)')

    def test_legacy_animelem_comma_defaults_to_equality_without_consuming_an_operand(self):
        for offset in (-3,0,5):
            self.assertEqual(parse_expression(f'AnimElem=7,={offset}'),parse_expression(f'AnimElem=7,{offset}'))
            for age in (-4,-3,0,1,5,6):
                self.assertEqual(int(age==offset),evaluate(parse_expression(f'AnimElem=7,{offset}'),{'animelemtime(7)':age}))
        with self.assertRaises(ExpressionError):parse_expression('AnimElem=7,unproved')

    def test_float_arithmetic_rounds_at_source_single_precision_boundaries(self):
        self.assertEqual(Fraction(5033165,16777216),self.value('0.1+0.2'))
        for text in ('1.0 & 1','2147483647+1'):
            with self.subTest(text=text),self.assertRaises(ExpressionError):self.value(text)

    def test_mixed_operands_promote_before_arithmetic_comparison_and_interval(self):
        self.assertEqual(1,self.value('16777217 = 16777216.0'))
        self.assertEqual(0,self.value('16777217 - 16777216.0'))
        self.assertEqual(1,self.value('16777217 = [16777216.0,16777216]'))

    def test_noncontiguous_trigger_groups_are_not_orred_across_a_hole(self):
        with self.assertRaises(ExpressionError):
            trigger_expression([('trigger1','0'),('trigger3','1')])

    def test_abs_preserves_integer_type_for_subsequent_division(self):
        self.assertEqual(3,self.value('abs(-7)/2'))


if __name__=='__main__':unittest.main()
