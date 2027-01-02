import unittest
from mugen_importer.source_ir import build_ir
from mugen_importer.action_bank import compile_site
class LegacyHitDefExtra(unittest.TestCase):
    def test_native_ignores_only_proved_projectile_like_fields(self):
        row,=build_ir({'actor':'[Statedef 17]\n[State 17]\ntype=HitDef\ntrigger1=1\nattr=S,HP\nownpal=0\noffset=25,1\nvelocity=4,0\nground.velocity=-3,0'},'')['states'][0]['controllers']
        c=compile_site(row)
        self.assertIsNone(c['barrier'])
        self.assertFalse({'ownpal','offset','velocity'}&c['values'].keys())
        self.assertIn('ground.velocity',c['values'])
        self.assertIsNotNone(compile_site(row,legacy_cns=False)['barrier'])
