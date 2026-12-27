import json,unittest
from test_r19f34_explods import AIR,EFFECT,compile_fx

class HeldExplodTests(unittest.TestCase):
    def test_held_terminal_element_retains_source_timing_without_a_fake_lifetime(self):
        for d in ([2,3,-1],[-1],[2,1,3]):
            with self.subTest(d=d):
                air=AIR.split('[Begin Action 3300]')[0]+'[Begin Action 3300]\n'+''.join(f'1800,{i%3},0,0,{t}\n' for i,t in enumerate(d))
                f,b,r=compile_fx(EFFECT.replace('removetime=5\n',''),air)
                self.assertFalse(r['gaps'],r['gaps'])
                fx=next(c for m in f['moves'] for c in m['sourceProgram']['controllers'] if c['kind']=='explod')['values']
                self.assertEqual(str(sum(max(1,t) for t in d)),fx['length']['value'])
                self.assertEqual('-2',fx['removetime']['value'])
                self.assertEqual(d[-1]==-1,'terminalhold' in fx)
                if d[-1]==-1:self.assertEqual('1',fx['terminalhold']['value'])
                self.assertEqual(d[-1]!=-1,b['clips']['sourceExplod_3300']['loop'])
    def test_nonfinal_minus_one_and_zero_are_not_a_terminal_hold(self):
        for d in ([-1,2],[2,-1,-1],[1,0,-1],[-2],[0],[3600,-1]):
            air=AIR.split('[Begin Action 3300]')[0]+'[Begin Action 3300]\n'+''.join(f'1800,2,0,0,{t}\n' for t in d)
            f,_,r=compile_fx(EFFECT,air)
            self.assertTrue(r['gaps'],d);self.assertFalse(f['moves'],d);self.assertNotIn('sourceObjectPlan',r)

    def test_explicit_loopstart_zero_or_one_never_becomes_an_undeclared_marker(self):
        source=AIR.split('[Begin Action 3300]')[0]
        for timing in ('LoopStart\n1800,0,0,0,2\n1800,2,0,0,-1\n','1800,0,0,0,2\nLoopStart\n1800,2,0,0,-1\n'):
            with self.subTest(timing=timing):
                f,_,r=compile_fx(EFFECT,source+'[Begin Action 3300]\n'+timing)
                self.assertFalse(f['moves'])
                self.assertTrue(any('Explicit LoopStart' in g['reason'] for g in r['gaps']))
                self.assertNotIn('sourceObjectPlan',r)
