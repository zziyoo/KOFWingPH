import json,tempfile,unittest
from pathlib import Path
from reference_helper_button_commands import BLOB,PIN,build

class ReferenceHelperButtonTests(unittest.TestCase):
    def test_rejects_non_pinned_input_even_if_named_input_go(self):
        with tempfile.TemporaryDirectory() as temp:
            path=Path(temp)/'input.go';path.write_text('package main\n',encoding='utf-8')
            with self.assertRaisesRegex(ValueError,'blob mismatch'):build(path)

    def test_receipt_has_all_native_observations_and_independent_reset_release(self):
        p=Path(__file__).with_name('helper_button_command_reference_evidence.json')
        data=json.loads(p.read_bytes());self.assertEqual((PIN,BLOB,'native-function-measured'),(data['reference'],data['blob'],data['evidenceGrade']))
        definitions=data['definitions'];rows=data['samples'];self.assertEqual((9,117),(len(definitions),len(rows)))
        self.assertEqual(len(definitions),len({x['id'] for x in definitions}))
        for row in rows:
            self.assertEqual(9,len(row['timers']));self.assertEqual(9,len(row['active']));self.assertEqual(row['active'],[n>0 for n in row['timers']])
        self.assertEqual([0,0,2,0,0,2,0,0,0],rows[0]['timers'])
        self.assertTrue(any(row['hp'] and row['pause'] for row in rows))
        self.assertTrue(any(row['extra']==2 for row in rows))
