"""Actual public 10/11/12 source products with original actor-owned AIR clocks."""
import os
from pathlib import Path
import tempfile
import unittest
from archive import CASES,package
from test_public_jump_host import public_jump_inputs
from mugen_importer.combat import archive_inputs
from mugen_importer.common_states import compile_crouch

def crouch_inputs(label,guard=True):
    f=public_jump_inputs(label)
    friction='.75' if label=='Amber' else '.5'
    threshold='.5' if label=='Amber' else '.25'
    f['body.cns']=f['body.cns'].replace('[Movement]',f'[Movement]\ncrouch.friction={friction}\ncrouch.friction.threshold={threshold}')
    for aid,durations in ((10,(1,2 if label=='Amber' else 3)),(11,(2,-1)),(12,(2,1 if label=='Amber' else 2)),(6,(1,2))):
        if aid==6 and not guard:continue
        f['art.air']+=f'\n[Begin Action {aid}]\nClsn2Default:1\nClsn2[0]=-12,-40,12,0\n'
        f['art.air']+=''.join(f'7,0,0,{i},{t}\n' for i,t in enumerate(durations))
    return f

def product(f):
    with tempfile.TemporaryDirectory() as d:
        path=Path(d)/'actor.zip';package(path,f)
        s,a,gaps,_=archive_inputs(path,ikemen_root=Path(os.environ['Q8_IKEMEN']))
        assert not gaps
        return compile_crouch(s,a)

class CommonCrouchTests(unittest.TestCase):
    def test_real_crouch_source_nested_blocks_and_scope(self):
        for label in CASES:
            for guard in (False,True):
                with self.subTest(label=label,guard=guard):
                    p=product(crouch_inputs(label,guard))
                    self.assertFalse(p['dependencyClosed'] or p['finalLinked'])
                    v=p['program']
                    self.assertEqual([10,11,12],[s['state'] for s in v['states']])
                    self.assertEqual([40,54,65],[s['line'] for s in v['states']])
                    self.assertEqual([[42,45,48],[56,59],[67]],[[b[0] for b in s['instructions']] for s in v['states']])
                    self.assertEqual([11,0],[d['target'] for d in p['dependencies']])
                    self.assertEqual({10,11,12,6} if guard else {10,11,12},{a['action'] for a in v['animations']})
                    self.assertTrue(all(d['finalLinked']==False for d in p['dependencies']))
    def test_shadow_and_unproved_body_rejected(self):
        for state in (10,11,12):
            f=crouch_inputs('Amber');f['body.cns']+=f'\n[Statedef {state}]\ntype=S\n'
            with self.assertRaisesRegex(ValueError,'shadow'):product(f)
        for old,new in [('crouch.friction=.75','crouch.friction=2'),('crouch.friction=.75','crouch.friction=.75\ncrouch.friction=.5'),('crouch.friction.threshold=.5','crouch.friction.threshold=var(1)')]:
            f=crouch_inputs('Amber');f['body.cns']=f['body.cns'].replace(old,new)
            with self.assertRaises(ValueError):product(f)
        f=crouch_inputs('Amber');f['art.air']=f['art.air'].replace('[Begin Action 12]','[Begin Action 99]')
        with self.assertRaisesRegex(ValueError,'AIR'):product(f)
        f=crouch_inputs('Amber');f['art.air']=f['art.air'].replace('[Begin Action 11]\nClsn2Default:1\nClsn2[0]=-12,-40,12,0\n7,0,0,0,2\n7,0,0,1,-1','[Begin Action 11]\n7,0,0,0,2')
        with self.assertRaisesRegex(ValueError,'AIR'):product(f)
if __name__=='__main__':unittest.main()
