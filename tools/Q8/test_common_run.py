"""Selected public State 100 run, with literal owner and explicit AIR loop."""
import os,tempfile,unittest
from pathlib import Path
from archive import CASES,package
from test_common_walk import walk_inputs
from mugen_importer.combat import archive_inputs

def run_inputs(label,threshold=None):
    f=walk_inputs(label)
    run='run.fwd=6' if label=='Amber' else 'run.fwd=4.5'
    f['body.cns']=f['body.cns'].replace('[Velocity]','[Velocity]\n'+run)
    if threshold is not None:f['body.cns']=f['body.cns'].replace('[Movement]','[Movement]\nstand.friction.threshold='+str(threshold))
    f['art.air']+=f'\n[Begin Action 100]\nClsn2Default:1\nClsn2[0]=-12,-60,12,0\n7,0,0,0,1\nLoopStart\n7,0,0,1,{2 if label=="Amber" else 3}\n7,0,0,2,2\n'
    return f

def product(f):
    from mugen_importer.common_states import compile_run
    with tempfile.TemporaryDirectory() as d:
        p=Path(d)/'actor.zip';package(p,f)
        src,air,gaps,_=archive_inputs(p,ikemen_root=Path(os.environ['Q8_IKEMEN']))
        assert not gaps
        return compile_run(src,air)

class CommonRunTests(unittest.TestCase):
    def test_actual_source_tree_and_exit(self):
        for label in CASES:
            q=product(run_inputs(label));p=q['program']
            self.assertFalse(q['dependencyClosed'] or q['finalLinked'])
            self.assertEqual(100,p['state']);self.assertEqual(180,p['line'])
            self.assertEqual([182,183,184],[x[0] for x in p['instructions']])
            self.assertEqual([183,'assertspecial',[['flag','noWalk'],['flag2','noAutoTurn']]],p['instructions'][1])
            self.assertEqual([185,'changestate',[['value',['number','0']]]],p['instructions'][2][3][0])
            self.assertEqual(1,p['animation']['loopStart'])
            self.assertEqual(0,q['standingProgram']['state'])
            self.assertEqual(0,q['dependency']['target'])
            self.assertFalse(q['dependency']['finalLinked'])
            q2=product(run_inputs(label,7))
            self.assertNotEqual(q['standingProgram']['movement']['stand.friction.threshold'],q2['standingProgram']['movement']['stand.friction.threshold'])
    def test_explicit_inert_y(self):
        f=run_inputs('Amber');f['body.cns']=f['body.cns'].replace('run.fwd=6','run.fwd=6,0')
        self.assertEqual(product(run_inputs('Amber'))['program'],product(f)['program'])
    def test_owner_and_shadow_rejected(self):
        for old,new in [('run.fwd=6','run.fwd=-6'),('run.fwd=6','run.fwd=0'),('run.fwd=6','run.fwd=33'),('run.fwd=6','run.fwd=var(0)'),('run.fwd=6','run.fwd=6\nrun.fwd=7'),('run.fwd=6','run.fwd=6,0,1')]:
            f=run_inputs('Amber');f['body.cns']=f['body.cns'].replace(old,new)
            with self.assertRaises(ValueError):product(f)
        for n in (100,0):
            f=run_inputs('Amber');f['body.cns']+=f'\n[Statedef {n}]\ntype=S\n'
            with self.assertRaises(ValueError):product(f)
        for old,new in [('[Begin Action 100]','[Begin Action 101]'),('7,0,0,2,2','7,0,0,2,-1'),('LoopStart\n7,0,0,1,2','7,0,0,1,2')]:
            f=run_inputs('Amber');head,tail=f['art.air'].split('[Begin Action 100]')
            f['art.air']=(head+'[Begin Action 100]'+tail.replace(old,new)) if old!='[Begin Action 100]' else head+new+tail
            with self.assertRaises(ValueError):product(f)
if __name__=='__main__':unittest.main()
