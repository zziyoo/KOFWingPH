"""Real selected public State 20 with owned direction velocity and walk AIR."""
import os
from pathlib import Path
import tempfile
import unittest
from archive import CASES,package
from test_posture_entries import full_posture_inputs
from mugen_importer.combat import archive_inputs
from mugen_importer.common_states import compile_walk

def walk_inputs(label):
    f=full_posture_inputs(label)
    v='walk.back=-2.5\nwalk.fwd=3' if label=='Amber' else 'walk.back=-1.5\nwalk.fwd=2.5'
    f['body.cns']=f['body.cns'].replace('[Velocity]','[Velocity]\n'+v)
    for n,t in ((20,2 if label=='Amber' else 3),(21,3 if label=='Amber' else 2)):
        f['art.air']+=f'\n[Begin Action {n}]\nClsn2Default:1\nClsn2[0]=-12,-60,12,0\n7,0,0,0,1\nLoopStart\n7,0,0,1,{t}\n7,0,0,2,2\n'
    return f

def product(f):
    with tempfile.TemporaryDirectory() as d:
        path=Path(d)/'actor.zip';package(path,f)
        src,air,gaps,_=archive_inputs(path,ikemen_root=Path(os.environ['Q8_IKEMEN']))
        assert not gaps
        return compile_walk(src,air)
class CommonWalkTests(unittest.TestCase):
    def test_real_walk_program_and_owner_loop(self):
        for label in CASES:
            p=product(walk_inputs(label))
            self.assertFalse(p['dependencyClosed'] or p['finalLinked'])
            self.assertEqual(0,p['standingProgram']['state'])
            v=p['program']
            self.assertEqual(20,v['state']);self.assertEqual(73,v['line'])
            self.assertEqual([75,80],[b[0] for b in v['instructions']])
            self.assertEqual({0,5,20,21},{a['action'] for a in v['animations']})
            self.assertEqual([1,1],[a['loopStart'] for a in v['animations'] if a['action'] in (20,21)])
            self.assertEqual({'velocity.walk.back.x','velocity.walk.fwd.x','movement.stand.friction'},set(v['constants']))
    def test_local_shadow_invalid_velocity_and_air_rejected(self):
        for old,new in [('walk.back=-2.5','walk.back=2'),('walk.fwd=3','walk.fwd=0'),('walk.fwd=3','walk.fwd=var(0)'),('walk.fwd=3','walk.fwd=3\nwalk.fwd=4')]:
            f=walk_inputs('Amber');f['body.cns']=f['body.cns'].replace(old,new)
            with self.assertRaises(ValueError):product(f)
        f=walk_inputs('Amber');f['body.cns']+='\n[Statedef 20]\ntype=S\n'
        with self.assertRaisesRegex(ValueError,'shadow'):product(f)
        f=walk_inputs('Amber');f['body.cns']+='\n[Statedef 0]\ntype=S\n'
        with self.assertRaisesRegex(ValueError,'standing program'):product(f)
        f=walk_inputs('Amber');f['art.air']=f['art.air'].replace('[Begin Action 21]','[Begin Action 99]')
        with self.assertRaisesRegex(ValueError,'AIR'):product(f)
        f=walk_inputs('Amber');f['art.air']=f['art.air'].replace('LoopStart\n7,0,0,1,2','LoopStart\n7,0,0,1,-1')
        with self.assertRaisesRegex(ValueError,'AIR'):product(f)
if __name__=='__main__':unittest.main()
