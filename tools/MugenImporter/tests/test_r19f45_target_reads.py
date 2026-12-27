import unittest
from mugen_importer.expressions import parse_expression
from mugen_importer.combat_profile import lower_expression, runtime_document


class TargetExpressionTests(unittest.TestCase):
    def lower(self, text):
        return lower_expression(parse_expression(text), {}, {}, {})

    def test_literal_count_and_redirect_use_typed_live_nodes(self):
        for text, kind, prop, args in [
            ('NumTarget', 'numtarget', '', [-1]), ('NumTarget(-7)', 'numtarget', '', [-7]),
            ('NumTarget(27)', 'numtarget', '', [27]),
            ('Target,Life', 'targetread', 'life', [-1, 0]),
            ('Target(27),StateNo', 'targetread', 'stateno', [27, 0]),
            ('Target(27,2),Pos Y', 'targetread', 'posy', [27, 2])]:
            with self.subTest(text=text):
                value = self.lower(text)
                self.assertEqual((kind, prop, args), (value.kind, value.value, [int(a.value) for a in value.args]))
                self.assertEqual(kind, runtime_document(value, {})['kind'])

    def test_target_move_and_state_types_are_strings_in_real_predicates(self):
        for prop, value in [('MoveType', 'H'), ('StateType', 'A')]:
            doc = runtime_document(self.lower(f'(Target(27),{prop})={value}'), {}, predicate=True)
            self.assertEqual('targetread', doc['args'][0]['kind'])

    def test_dynamic_or_unproved_selection_and_property_fail_explicitly(self):
        for text in ['NumTarget(var(0))', 'NumTarget(1,2)', 'Target(var(0)),Life',
                     'Target(1,-1),Life', 'Target(1,2,3),Life', 'Target,Pos X',
                     'Target,Var(0)', 'Target,NumTarget']:
            with self.subTest(text=text), self.assertRaises(ValueError):
                runtime_document(self.lower(text), {})

    def test_targetdrop_default_and_keep_all_matching_have_literal_contract(self):
        from mugen_importer.source_targets import drop_values
        self.assertEqual({'excludeid': '-1', 'keepone': '1'}, {k:v['value'] for k,v in drop_values({}).items()})
        self.assertEqual({'excludeid': '9', 'keepone': '0'}, {k:v['value'] for k,v in drop_values({'excludeid':'9','keepone':'0'}).items()})
        for fields in [{'excludeid':'9'}, {'excludeid':'9','keepone':'1'}, {'keepone':'2'},
                       {'excludeid':'var(0)'}, {'redirectid':'3'}, {'keepone':'random'}]:
            with self.subTest(fields=fields), self.assertRaises(ValueError):drop_values(fields)
