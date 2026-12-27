"""Selected public backward hop 105/106 with actual owner vectors and body."""
import os,tempfile,unittest
from pathlib import Path
from archive import CASES,package
from test_descending_flight import descent_inputs
from mugen_importer.combat import archive_inputs

def backdash_inputs(label,variant=False):
    f=descent_inputs(label)
    f['body.cns']=f['body.cns'].replace('[Velocity]','[Velocity]\nrun.back='+('-6,-3' if label=='Amber' else '-4.5,-2'))
    if variant:
        f['body.cns']=f['body.cns'].replace('yaccel=.5','yaccel='+('.75' if label=='Amber' else '.375')).replace('run.back=-6,-3','run.back=-6,-2.75').replace('run.back=-4.5,-2','run.back=-4.5,-2.25')
        if label=='Slate':f['body.cns']=f['body.cns'].replace('[Movement]','[Movement]\nstand.friction.threshold=7')
    f['art.air']+=f'\n[Begin Action 105]\nClsn2Default:1\nClsn2[0]=-12,-45,12,0\n7,0,0,0,1\nLoopStart\n7,0,0,2,{2 if label=="Amber" else 3}\n7,0,0,3,2\n'
    return f

def product(f):
    from mugen_importer.common_states import compile_backdash
    with tempfile.TemporaryDirectory() as d:
        p=Path(d)/'actor.zip';package(p,f)
        src,air,gaps,_=archive_inputs(p,ikemen_root=Path(os.environ['Q8_IKEMEN']))
        assert not gaps
        return compile_backdash(src,air)

class BackdashTests(unittest.TestCase):
    def test_selected_105_106_real_tree(self):
        for label in CASES:
            q=product(backdash_inputs(label));p=q['program']
            self.assertFalse(q['dependencyClosed'] or q['finalLinked'])
            self.assertEqual([105,106],[s['state'] for s in p['states']])
            self.assertEqual([190,203],[s['line'] for s in p['states']])
            self.assertEqual([192,197],[op[0] for op in p['states'][0]['instructions']])
            self.assertEqual([205,208],[op[0] for op in p['states'][1]['instructions']])
            self.assertEqual(212,p['states'][1]['instructions'][1][4][0][3][0][0])
            self.assertEqual([105,47],[a['action'] for a in p['animations']])
            self.assertEqual([(105,106),(106,0)],[(d['source'],d['target']) for d in q['dependencies']])
    def test_invalid_owner_or_state(self):
        for old,new in [('run.back=-6,-3','run.back=6,-3'),('run.back=-6,-3','run.back=-6,0'),('run.back=-6,-3','run.back=-6'),('run.back=-6,-3','run.back=-6,-3,0'),('run.back=-6,-3','run.back=-6,var(0)'),('run.back=-6,-3','run.back=-6,-3\nrun.back=-5,-2'),('yaccel=.5','yaccel=.01')]:
            f=backdash_inputs('Amber');self.assertIn(old,f['body.cns']);f['body.cns']=f['body.cns'].replace(old,new,1)
            with self.assertRaises(ValueError):product(f)
        for n in (0,105,106):
            f=backdash_inputs('Amber');f['body.cns']+=f'\n[Statedef {n}]\ntype=S\n'
            with self.assertRaises(ValueError):product(f)
        for n in (105,47):
            f=backdash_inputs('Amber');f['art.air']=f['art.air'].replace(f'[Begin Action {n}]',f'[Begin Action {n+500}]')
            with self.assertRaises(ValueError):product(f)
if __name__=='__main__':unittest.main()
