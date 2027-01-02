import unittest
from mugen_importer.action_bank import expression,compile_site
from mugen_importer.source_ir import build_ir
def lower(body):
    return compile_site(build_ir({'actor':'[Statedef 0]\n[State 0, init]\ntrigger1=time=0\n'+body},'')['states'][0]['controllers'][0])
class Q299Action(unittest.TestCase):
    def test_actor_id_reads_host(self):
        self.assertEqual('id',expression('ID')['value'])
    def test_afterimage_reset_receipt(self):
        r=lower('type=AfterImage\ntime=1')
        self.assertIsNone(r['barrier'])
        self.assertEqual('1',r['values']['time']['value'])
    def test_unknown_afterimage_history_is_not_ignored(self):
        for fields in ['time=random','time=1\nlength=0','time=1\nredirectid=4']:
            self.assertIsNotNone(lower('type=AfterImage\n'+fields)['barrier'])
