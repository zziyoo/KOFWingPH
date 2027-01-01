import unittest
from mugen_importer.action_bank import compile_site
from mugen_importer.source_ir import build_ir
def site(raw):
    row,=build_ir({'actor':'[Statedef 10]\n[State 10]\n'+raw},'')['states'][0]['controllers']
    return compile_site(row)
class KyoSuperTests(unittest.TestCase):
    def test_positive_root_palfx(self):
        row=site('type=PalFX\ntrigger1=AnimElem=5\ntime=27\nadd=230,170,110\nmul=240,180,100')
        self.assertIsNone(row['barrier'])
        self.assertEqual('180',row['values']['mul.2']['value'])
        self.assertIsNotNone(site('type=PalFX\ntrigger1=1\ntime=27\nadd=230,170,110\nmul=240,180,100\ncolor=0')['barrier'])
    def test_indefinite_all_attack_override(self):
        row=site('type=HitOverride\ntrigger1=Time=0\nattr=SCA,NT,ST,HT,NA,SA,HA,NP,SP,HP\nstateno=2025\ntime=-1')
        self.assertIsNone(row['barrier'])
        self.assertEqual('-1',row['values']['time']['value'])
        self.assertIsNotNone(site('type=HitOverride\ntrigger1=1\nattr=SCA,AP\nstateno=2025\ntime=-1')['barrier'])
    def test_white_foreground_hitflash(self):
        row=site('type=EnvColor\ntrigger1=Movehit=1\ntime=1\nvalue=255,255,255\nunder=0')
        self.assertIsNone(row['barrier'])
        self.assertEqual('0',row['values']['under']['value'])
if __name__=='__main__': unittest.main()
