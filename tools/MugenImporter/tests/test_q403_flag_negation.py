import unittest
from mugen_importer.expressions import parse_expression, evaluate, ExpressionError
class FlagNegation(unittest.TestCase):
    def test_typed_native_prefix_negation(self):
        for native,explicit,context in [
            ('!P2StateType = A','!(P2StateType = A)',{'p2statetype':'S'}),
            ('!StateType != C','!(StateType != C)',{'statetype':'C'}),
            ('!P2MoveType = H','!(P2MoveType = H)',{'p2movetype':'H'}),
            ('!MoveType = I && ctrl','!(MoveType = I) && ctrl',{'movetype':'A','ctrl':1})
        ]:
            with self.subTest(native=native):
                self.assertEqual(parse_expression(explicit),parse_expression(native))
                self.assertEqual(evaluate(parse_expression(explicit),context),evaluate(parse_expression(native),context))
    def test_numeric_prefix_precedence_unchanged(self):
        self.assertEqual(parse_expression('(!var(0)) = 1'),parse_expression('!var(0) = 1'))
    def test_unknown_flag_operand_not_silently_coerced(self):
        with self.assertRaises(ExpressionError):
            evaluate(parse_expression('!P2StateType = 123'),{'p2statetype':'S'})

class CommandNegation(unittest.TestCase):
    def test_prefix_command_not_consumes_native_named_predicate(self):
        for native,explicit in [('!command = "holdback"','!(command = "holdback")'),
                                ('!Command != "drive" && ctrl','!(Command != "drive") && ctrl')]:
            self.assertEqual(parse_expression(explicit),parse_expression(native))
    def test_named_command_not_is_literal_and_case_preserving(self):
        self.assertEqual(parse_expression('!(Command = "Hurricane Upper_x")'),parse_expression('!Command = "Hurricane Upper_x"'))

if __name__=='__main__': unittest.main()
