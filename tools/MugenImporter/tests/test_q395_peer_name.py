import unittest
from mugen_importer.action_bank import expression, compile_site
from mugen_importer.source_ir import build_ir

class PeerNameTests(unittest.TestCase):
    def test_positive_peer_name_condition(self):
        raw='[Statedef 1042]\n[State 1042]\ntype=NotHitBy\ntriggerall=P2Name = "krizalid"\ntrigger1=P2StateNo=1030||P2StateNo=1035\nvalue=SCA\ntime=1'
        row,=build_ir({'actor':raw},'')['states'][0]['controllers']
        site=compile_site(row)
        self.assertIsNone(site['barrier'])
        self.assertEqual('p2name',expression('P2Name = "krizalid"')['args'][0]['value'])
    def test_peer_name_is_not_numeric(self):
        for raw in ('P2Name + "krizalid"', 'P2Name = 1'):
            with self.assertRaises(ValueError):
                expression(raw)

if __name__=='__main__':
    unittest.main()
