import unittest
from mugen_importer.action_bank import header,_foreign_reaction_closure
from mugen_importer.source_ir import build_ir
from mugen_importer.action_bank import compile_site
def build(row):
    return dict(header=header(row['entries'],True),controllers=[compile_site(c,ground_reaction=True) for c in row['controllers']])
class DynamicVictim(unittest.TestCase):
    def test_same_legacy_ctrl_keeps_first(self):
        self.assertEqual('0',header([('type','S'),('movetype','H'),('physics','N'),('ctrl','0'),('ctrl','0')],True)['ctrl']['value'])
        with self.assertRaisesRegex(ValueError,'duplicate'):
            header([('type','S'),('movetype','H'),('physics','N'),('ctrl','0'),('ctrl','1')],True)
    def test_exact_helper_posture_branch_reaches_only_both_foreign_states(self):
        src='[Statedef 1]\ntype=S\nmovetype=A\nphysics=N\n[State 1]\ntype=HitDef\ntrigger1=1\nattr=S,HP\np2stateno=ifelse(p2statetype != A, 2, 3)\np2getp1state=1\n[Statedef 2]\ntype=S\nmovetype=H\nphysics=N\n[Statedef 3]\ntype=A\nmovetype=H\nphysics=N\n[Statedef 4]\ntype=S\nmovetype=H\nphysics=N'
        def closure(s):
            ir=build_ir({'actor':s},'')
            return _foreign_reaction_closure({r['number']:build(r) for r in ir['states']})
        self.assertEqual({2,3},closure(src))
        self.assertEqual(set(),closure(src.replace('p2getp1state=1','p2getp1state=0')))
        self.assertEqual(set(),closure(src.replace('p2statetype != A','random > 500')))
    def test_legacy_conflicting_type_is_not_statetype_axis(self):
        src='[Statedef 2]\ntype=S\nmovetype=H\nphysics=N\n[State 2]\ntype=StateTypeSet\ntrigger1=Pos Y != 0\ntype=a'
        def compile_controller(source,legacy=True):
            row=build_ir({'actor':source},'')['states'][0]['controllers'][0]
            return compile_site(row,legacy_cns=legacy,ground_reaction=True)
        result=compile_controller(src)
        self.assertEqual('null',result['kind'])
        self.assertEqual({},result['values'])
        self.assertIsNone(result['barrier'])
        with self.assertRaisesRegex(ValueError,'duplicate'):
            compile_controller(src,False)
        with self.assertRaisesRegex(ValueError,'duplicate'):
            compile_controller(src+'\nstatetype=A')
    def test_two_frame_white_envcolor_is_bounded(self):
        def c(time,under,color):
            row=build_ir({'actor':f'[Statedef 1]\n[State 1]\ntype=EnvColor\ntrigger1=1\ntime={time}\nvalue={color}\nunder={under}'},'')['states'][0]['controllers'][0]
            return compile_site(row)
        self.assertIsNone(c(2,1,'255,255,255')['barrier'])
        self.assertIsNotNone(c(3,1,'255,255,255')['barrier'])
        self.assertIsNotNone(c(2,0,'255,255,255')['barrier'])
        self.assertIsNotNone(c(2,1,'255,0,255')['barrier'])
    def test_reaction_palette_preserves_explicit_color_and_sin(self):
        src='[Statedef 2]\ntype=S\nmovetype=H\nphysics=N\n[State 2]\ntype=PalFX\ntrigger1=1\ntime=1\ncolor=1\nadd=ceil(39-abs(19.5*sin(gametime*.05))),0,78\nmul=ceil(110-abs(55*sin(gametime*.05))),0,220\nignorehitpause=1'
        def c(s,legacy=True,held=True):
            row=build_ir({'actor':s},'')['states'][0]['controllers'][0]
            return compile_site(row,legacy_cns=legacy,ground_reaction=held)
        out=c(src)
        self.assertIsNone(out['barrier'])
        self.assertEqual('1',out['values']['color']['value'])
        self.assertTrue(out['ignoreHitPause'])
        self.assertIn('sin',str(out['values']['add']))
        self.assertIsNotNone(c(src.replace('color=1','color=0'))['barrier'])
        self.assertIsNotNone(c(src,False)['barrier'])
        self.assertIsNotNone(c(src,True,False)['barrier'])
