"""Selected public State 40, no local StateDef substitute and no roster credit."""
import os
from pathlib import Path
import tempfile
import unittest
from archive import package,CASES
from test_authored_jump import jump_inputs
from mugen_importer.combat import archive_inputs
from mugen_importer.common_states import compile_jump_start

def common_jump_inputs(label):
    f=jump_inputs(label)
    f['body.cns']=f['body.cns'].split('[Statedef 40]')[0]
    components='jump.neu=0,-6\njump.back=-2\njump.fwd=3\nrunjump.fwd=5,-7' if label=='Amber' else 'jump.neu=0,-5\njump.back=-3.5\njump.fwd=1.5\nrunjump.fwd=4,-8'
    f['body.cns']='[Velocity]\n'+components+'\n'+f['body.cns']
    return f

def product(f):
    with tempfile.TemporaryDirectory() as d:
        path=Path(d)/'actor.zip';package(path,f)
        src,air,gaps,_=archive_inputs(path,ikemen_root=Path(os.environ['Q8_IKEMEN']))
        assert not gaps
        return compile_jump_start(src,air)

class CommonJumpStartTests(unittest.TestCase):
    def test_selected_external_40_typed_nested_product(self):
        for label in CASES:
            p=product(common_jump_inputs(label))
            self.assertFalse(p['dependencyClosed'] or p['finalLinked'])
            v=p['program']
            self.assertEqual(40,v['state'])
            self.assertEqual(92,v['line'])
            self.assertEqual([94,97,102],[b[0] for b in v['instructions']])
            self.assertEqual(3 if label=='Amber' else 4,sum(v['durations']))
            self.assertEqual({'velocity.jump.neu.x','velocity.jump.back.x','velocity.jump.fwd.x','velocity.jump.y','velocity.runjump.fwd.x'},set(v['constants']))
            self.assertEqual(50,p['dependency']['target'])
            self.assertEqual(114,v['instructions'][2][3][-2][0])
    def test_shadow_and_invalid_constants_rejected(self):
        for old,new in [('jump.back=-2','jump.back=var(0)'),('jump.fwd=3','jump.fwd=-3'),('jump.neu=0,-6','jump.neu=0,0'),('runjump.fwd=5,-7','runjump.fwd=5'),('jump.fwd=3','jump.fwd=3\njump.fwd=4')]:
            f=common_jump_inputs('Amber');f['body.cns']=f['body.cns'].replace(old,new)
            with self.assertRaises(ValueError):product(f)
        f=common_jump_inputs('Amber');f['body.cns']+='\n[Statedef 40]\ntype=S\n'
        with self.assertRaisesRegex(ValueError,'shadow'):product(f)
        f=common_jump_inputs('Amber');f['art.air']=f['art.air'].replace('7,0,0,1,2\n','7,0,0,1,-1\n')
        with self.assertRaisesRegex(ValueError,'AIR'):product(f)

if __name__=='__main__':unittest.main()
