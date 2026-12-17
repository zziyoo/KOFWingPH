import sys
import unittest
from pathlib import Path
sys.path.insert(0,str(Path(__file__).resolve().parent))
from build_dunk import ROOT,build,inspect,migrate,MODES,mid,read_json

class PowerDunk(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.source,_,_=inspect(ROOT/'local-mugen/terry.zip')

    def test_all_source_timings(self):
        checked={1400:(6,10,29,43,60),1410:(9,16,34,52,71),1450:(10,12,33,47,64),1460:(11,13,36,54,73)}
        for n,r in self.source['motion'].items():
            self.assertEqual(tuple(r[k] for k in ('takeoff','descent','drop','landing','total')),checked[n])
            self.assertEqual(sum(x['frames'] for x in r['hurtboxes']),r['total'])
            self.assertTrue(all(x['timing']['start']+x['timing']['length']<=r['landing'] for x in r['hits']))
            self.assertEqual(all(x['diveSlam'] for x in r['hits'] if x['group']==3),True)
        self.assertEqual(self.source['forcedDefender']['states'],[5610,5613,5614,5615,5692,5693])
        self.assertEqual(self.source['brake']['execute'],[7,9])
        self.assertEqual(self.source['explod']['bindTicks'],9)

    def test_repeat_is_idempotent_with_existing_charge_candidates(self):
        for mode,ids in MODES.items():
            with self.subTest(mode=mode):
                d=ROOT/'data/characters'/f'terry98-mvp-d-{mode}'
                f,b=read_json(d/f'{mode}.fighter.json'),read_json(d/'binding.json')
                self.assertEqual((f,b),build(f,b,mode,self.source))
                own=[m for m in f['moves'] if m['moveId'].startswith('TerryPowerDunk')]
                self.assertEqual(set(m['moveId'] for m in own),{mid(n) for n in (*ids,*([1455] if mode=='mode2' else []))})
                self.assertEqual([m['moveId'] for m in own if m.get('inputFollowUp')],[mid(1450)] if mode=='mode2' else [])
                self.assertTrue(all(m['actionBufferFrames']==(0 if m.get('isFollowUp') else 5) for m in own))
