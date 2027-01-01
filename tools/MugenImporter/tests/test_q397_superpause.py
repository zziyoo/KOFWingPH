import unittest
from mugen_importer.action_bank import compile_site
from mugen_importer.source_ir import build_ir

def compile_controller(raw):
    row,=build_ir({'actor':'[Statedef 10]\n[State 10]\n'+raw},'')['states'][0]['controllers']
    return compile_site(row)

class SuperPauseTests(unittest.TestCase):
    def test_source_explicit_full_movement_and_default_defence(self):
        r=compile_controller('type=SuperPause\ntrigger1=Time=0\nanim=-1\npoweradd=ifelse(var(5)=1&&lifemax/life>4,0,-1000)\nmovetime=32\ntime=32')
        self.assertIsNone(r['barrier'])
        self.assertEqual(['time','movetime','pausebg','endcmdbuftime','darken','anim','poweradd','unhittable'],list(r['values']))
        self.assertNotIn('p2defmul',r['values'])
        self.assertEqual('32',r['values']['time']['value'])
        self.assertEqual('32',r['values']['movetime']['value'])
        self.assertEqual('ifelse',r['values']['poweradd']['value'])
    def test_explicit_terry_defence_and_no_darken(self):
        r=compile_controller('type=SuperPause\ntrigger1=AnimElem=1\ntrigger1=var(11):=1\nanim=-1\ntime=28\nmovetime=28\ndarken=0\np2defmul=1.0')
        self.assertIsNone(r['barrier'])
        self.assertEqual('0',r['values']['darken']['value'])
        self.assertEqual('1.0',r['values']['p2defmul']['value'])
        self.assertEqual('0',r['values']['poweradd']['value'])
    def test_unlinked_shapes_remain_barriers(self):
        base='type=SuperPause\ntrigger1=1\nanim=-1\ntime=32\nmovetime=32'
        for raw in (base+'\nredirectid=1',base+'\nsound=s1,1',base+'\np2defmul=var(0)',base.replace('movetime=32','movetime=33'),base.replace('anim=-1','anim=100')):
            self.assertIsNotNone(compile_controller(raw)['barrier'])

if __name__=='__main__': unittest.main()
