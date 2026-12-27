"""Selected native grounded guard reactions, local external hit observations."""
import os,tempfile,unittest
from pathlib import Path
from archive import CASES,package
from test_public_guard_host import guard_host_inputs
from mugen_importer.combat import archive_inputs

def hit_inputs(label):
    f=guard_host_inputs(label)
    for n in (150,151):
        f['art.air']+=f'\n[Begin Action {n}]\nClsn2Default:1\nClsn2[0]=-12,-50,12,0\n7,0,0,0,{2 if n==150 else 3}\n7,0,0,2,-1\n'
    return f

def product(f):
    from mugen_importer.common_states import compile_guard_hit
    root=Path(os.environ['Q8_IKEMEN'])
    with tempfile.TemporaryDirectory() as d:
        p=Path(d)/'actor.zip';package(p,f)
        src,air,gaps,_=archive_inputs(p,ikemen_root=root)
        assert not gaps
        return compile_guard_hit(src,air,root)
class GuardHitTests(unittest.TestCase):
    def test_actual_functions_and_headers(self):
        for label in CASES:
            q=product(hit_inputs(label));p=q['program'];self.assertFalse(q['finalLinked'] or q['dependencyClosed'])
            self.assertEqual([254,349,357],[x['line'] for x in p['functions']])
            self.assertEqual([150,151,152,153],[s['state'] for s in p['states']])
            self.assertEqual([374,383,389,398],[s['line'] for s in p['states']])
            self.assertEqual([150,151],[a['action'] for a in p['animations']])
            self.assertEqual([350,351,354],[x[0] for x in p['functions'][1]['instructions']])
            self.assertEqual([358,361,364,367,368],[x[0] for x in p['functions'][2]['instructions']])
    def test_shadow_missing_and_wrong_air(self):
        for n in (150,151,152,153):
            f=hit_inputs('Amber');f['body.cns']+=f'\n[Statedef {n}]\ntype=S\n'
            with self.assertRaises(ValueError):product(f)
        for old,new in [('[Begin Action 151]','[Begin Action 150]'),('7,0,0,2,-1','7,0,0,2,1')]:
            f=hit_inputs('Amber');head,tail=f['art.air'].split('[Begin Action 150]');f['art.air']=head+'[Begin Action 150]'+tail.replace(old,new,1)
            with self.assertRaises(ValueError):product(f)
        f=hit_inputs('Amber');f['body.cns']+='\n[Function IkSys_GuardShaking(anim)]\nnull{}\n'
        with self.assertRaises(ValueError):product(f)
if __name__=='__main__':unittest.main()
