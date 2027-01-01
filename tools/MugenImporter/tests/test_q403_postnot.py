import unittest
from mugen_importer.ordered_selection import expression
from mugen_importer.expressions import parse_expression, ExpressionError
class LegacyPostNot(unittest.TestCase):
    def test_native_post_not_bare_target_count(self):
        self.assertEqual(expression('NumTarget!'),expression('!NumTarget'))
    def test_native_post_not_literal_target(self):
        self.assertEqual(expression('NumTarget(13)!'),expression('!NumTarget(13)'))
    def test_native_double_not_bare_target_count(self):
        self.assertEqual(expression('NumTarget!!'),expression('!!NumTarget'))
    def test_strict_parser_keeps_invalid_postfix(self):
        with self.assertRaises(ExpressionError):
            parse_expression('NumTarget!')
    def test_non_admitted_token_sequence_remains_unsupported(self):
        self.assertEqual(expression('NumTarget! 13')['kind'],'unsupported')
if __name__=='__main__': unittest.main()
