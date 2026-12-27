"""Actual selected public ordinary ground hit source; bounded animation library."""
import os,tempfile,unittest
from pathlib import Path
from archive import CASES,package
from test_common_guard_hit import hit_inputs
from mugen_importer.combat import archive_inputs
from mugen_importer.common_ground_hit import ACTIONS
def ground_inputs(label):
    f=hit_inputs(label)
    for n in ACTIONS:
        shake=n%10<3
        ticks=(2 if label=='Amber' else 3) if shake else (3 if label=='Amber' else 4)
        f['art.air']+=f'\n[Begin Action {n}]\nClsn2Default:1\nClsn2[0]=-12,-50,12,0\n7,0,0,0,{ticks}\n7,0,0,2,1\n'
    return f
def product(f):
    from mugen_importer.common_states import compile_ground_hit
    root=Path(os.environ['Q8_IKEMEN'])
    with tempfile.TemporaryDirectory() as d:
        p=Path(d)/'actor.zip';package(p,f)
        src,air,gaps,_=archive_inputs(p,ikemen_root=root)
        assert not gaps
        return compile_ground_hit(src,air,root)
class GroundTests(unittest.TestCase):
    def test_actual_source(self):
        for label in CASES:
            q=product(ground_inputs(label));p=q['program']
            self.assertFalse(q['finalLinked'] or q['dependencyClosed'])
            self.assertEqual([464,479],[x['line'] for x in p['functions']])
            self.assertEqual([5000,5001,5010,5011],[x['state'] for x in p['states']])
            self.assertEqual(list(ACTIONS),[x['action'] for x in p['animations']])
            self.assertEqual([499,500,503,510],[x[0] for x in p['states'][0]['instructions']])
            self.assertEqual([524,525,528,531],[x[0] for x in p['states'][2]['instructions']])
    def test_fail_closed(self):
        for n in (5000,5001,5010,5011):
            f=ground_inputs('Amber');f['body.cns']+=f'\n[Statedef {n}]\ntype=S\n'
            with self.assertRaises(ValueError):product(f)
        for old,new in [('[Begin Action 5001]','[Begin Action 5000]'),('7,0,0,2,1','7,0,0,2,-1')]:
            f=ground_inputs('Amber');head,tail=f['art.air'].split('[Begin Action 5000]');f['art.air']=head+'[Begin Action 5000]'+tail.replace(old,new,1)
            with self.assertRaises(ValueError):product(f)
        f=ground_inputs('Amber');f['body.cns']+='\n[Function IkSys_GetHitShaking(lAnim)]\nnull{}\n'
        with self.assertRaises(ValueError):product(f)
if __name__=='__main__':unittest.main()
