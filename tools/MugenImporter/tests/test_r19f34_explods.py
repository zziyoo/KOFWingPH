import json
import unittest
from test_r19f23_component_closure import FIX,fixture
from mugen_importer.combat import SourceInputs,compile_character

EFFECT='''[State 410, original effect]
type=Explod
trigger1=time=0
anim=3300
id=88
pos=4,-20
bindtime=2
removetime=5
ownpal=1
'''
AIR=(FIX/'lantern.air').read_text()+'''\n[Begin Action 3300]
1800,2,0,0,2
LoopStart
1800,3,0,0,2
'''

def compile_fx(effect=EFFECT,air=AIR):
    raw=(FIX/'lantern.cns').read_text().replace('[State 410, source offset bank]',effect+'[State 410, source offset bank]')
    raw=raw.replace('trigger1=time=4\nattr=S, NA','trigger1=time=4 && NumExplod(88)=1\nattr=S, NA',1)
    sources=SourceInputs({'lantern.cns':raw},info={'mugenversion':'1.0','localcoord':'320,240'},
                        sprite_source=('lantern.sff',fixture.sff()),external_palette_fields=())
    return compile_character(sources,air,json.loads((FIX/'policy.json').read_text()),'LanternPilot','owned-fx',
                             source_domain=json.loads((FIX/'domain.json').read_text()))

class ExplodImportTests(unittest.TestCase):
    def test_owned_air_metadata_and_query_share_the_runtime_program(self):
        f,b,r=compile_fx();self.assertFalse(r['gaps'],r['gaps'])
        move=next(m for m in f['moves'] if m['sourceProgram']['state']==410)
        fx=move['sourceProgram']['controllers'][0]
        self.assertEqual('explod',fx['kind'])
        self.assertEqual(('4','2','5'),tuple(fx['values'][k]['value'] for k in ('length','loopstart','removetime')))
        self.assertEqual(3300,b['clips']['sourceExplod_3300']['action'])
        hit=next(c for c in move['sourceProgram']['controllers'] if c['kind']=='hitdef')
        self.assertIn('numexplod',json.dumps(hit['condition']))
        self.assertTrue(all(c['finalLinked'] for c in r['objectComponents']['components']))

    def test_unsupported_operands_and_resources_revoke_linkage(self):
        for source,air in [(EFFECT.replace('id=88\n',''),AIR),
                           (EFFECT.replace('pos=4,-20','pos=var(4),-20'),AIR),
                           (EFFECT.replace('anim=3300','anim=99999'),AIR),
                           (EFFECT.replace('id=88','id=var(4)'),AIR),
                           (EFFECT+'scale=2,2\n',AIR),
                           (EFFECT.replace('bindtime=2','bindtime=-3'),AIR),
                           (EFFECT,AIR.replace('1800,3,0,0,2','1800,3,0,0,-1'))]:
            with self.subTest(source=source,air=air):
                f,_,r=compile_fx(source,air);self.assertTrue(r['gaps']);self.assertFalse(f['moves']);self.assertNotIn('sourceObjectPlan',r)

    def test_creator_scoped_remove_and_helper_effect_lowering(self):
        code=EFFECT+'''[State 410, explicit remove]
type=RemoveExplod
trigger1=time=3 && NumExplod(88)=1
id=88
'''
        f,_,r=compile_fx(code);self.assertFalse(r['gaps'],r['gaps'])
        self.assertTrue(any(c['kind']=='removeexplod' for m in f['moves'] for c in m['sourceProgram']['controllers']))
