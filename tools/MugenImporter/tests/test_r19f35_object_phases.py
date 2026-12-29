import json
import unittest
from test_r19f23_component_closure import FIX,fixture
from test_r19f31_winner_root import RAW as WINNER,AIR as WIN_AIR
from mugen_importer.combat import SourceInputs,compile_character

RAW=(FIX.parent/'r19-f35/runtime.cns').read_text()
AIR=WIN_AIR+'\n'+(FIX.parent/'r19-f35/runtime.air').read_text()

def compile_phase(raw=RAW):
    import re
    command=re.search(r'^\[Command\]\s*\n.*?(?=^\[Statedef\s)',WINNER,re.M|re.S)
    sources=SourceInputs({'lantern.cns':(FIX/'lantern.cns').read_text()+'\n'+command[0],
        'winner.cns':WINNER[:command.start()]+WINNER[command.end():],'runtime.cns':raw},
        info={'mugenversion':'1.0','localcoord':'320,240','commandMember':'lantern.cns'},external_palette_fields=(),
        sprite_source=('lantern.sff',fixture.sff()))
    policy=json.loads((FIX/'policy.json').read_text());policy['soundResources']={'9,0':'res://data/characters/owned-runtime/sounds/9-0.wav'}
    return compile_character(sources,AIR,policy,'LanternPilot','owned-runtime',source_domain=json.loads((FIX/'domain.json').read_text()))

class ObjectPhasesTests(unittest.TestCase):
    def test_same_closed_corpus_and_real_effect_sound_and_parent_write_dependencies(self):
        f,b,r=compile_phase();self.assertFalse(r['gaps'],r['gaps'])
        definition,=[d for d in r['sourceObjectPlan']['definitions'] if d['sourceId']==94]
        self.assertEqual(['Battle','RoundOutro','WinnerOutro'],definition['runtimePhases'])
        self.assertEqual([760,761],[definition['program']['state'],definition['states'][0]['program']['state']])
        self.assertIn('sourceExplod_3300',b['clips'])
        self.assertTrue(any(key.startswith('sourceObjectSound_761_') for key in b['moveSounds']))
        self.assertTrue(any(edge['kind']=='writes-exact-root-parent' for edge in r['objectGraph']['edges']))

    def test_unproved_policy_sound_accumulation_or_successor_vetoes_final_link(self):
        for raw in [RAW.replace('value=761','value=99999'),RAW.replace('phases=Battle,RoundOutro,WinnerOutro','phases=RoundOutro'),
                    RAW.replace('id=94\nphases','id=99\nphases'),RAW.replace('value=9,0','value=9,1'),
                    RAW.replace('type=ParentVarSet','type=ParentVarAdd',1),RAW.replace('pos=0,-8','pos=var(4),-8')]:
            with self.subTest(raw=raw):
                f,_,r=compile_phase(raw);self.assertTrue(r['gaps']);self.assertFalse(f['moves']);self.assertNotIn('sourceObjectPlan',r)
