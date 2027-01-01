import unittest
from mugen_importer.action_bank import compile_site
from mugen_importer.source_ir import build_ir


def site(text):
    row, = build_ir({'actor': '[Statedef 10]\n[State 10]\n' + text}, '')['states'][0]['controllers']
    return compile_site(row)


class NamedHelperDefaultIdentity(unittest.TestCase):
    def test_named_native_default(self):
        row=site('type=Helper\ntrigger1=1\nname="Named"\nstateno=9000')
        self.assertIsNone(row['barrier'])
        self.assertEqual('0',row['values']['id']['value'])
        self.assertEqual('Named',row['values']['name']['value'])

    def test_explicit_id_and_unproved_name_remain_distinct(self):
        row=site('type=Helper\ntrigger1=1\nname="Named"\nstateno=9000\nid=123')
        self.assertIsNone(row['barrier'])
        self.assertEqual('123',row['values']['id']['value'])
        self.assertIsNotNone(site('type=Helper\ntrigger1=1\nstateno=9000')['barrier'])
        self.assertIsNotNone(site('type=Helper\ntrigger1=1\nname="Named"')['barrier'])
