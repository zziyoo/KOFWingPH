import unittest
from test_r19f11_object_obligations import authored
from test_r19f7_global_source import compile_owned

def row(kind,predicate,params=''):
    return f'[State 801, authored {kind}]\ntype={kind}\ntrigger1={predicate}\n{params}\n'

class PositionProgram(unittest.TestCase):
    def test_source_order_and_units_are_shared_with_later_controllers(self):
        src=authored('-11,1300',row('PosSet','1','x=root,pos x\ny=20\nignorehitpause=1')+
                     row('PosAdd','pos y=20','x=-7\ny=2')+row('Turn','p2dist x<0'))
        _,_,r=compile_owned(src,native_version="1.0")
        self.assertFalse(r['gaps'])
        d=next(x for x in r['sourceObjectPlan']['definitions'] if x['sourceId']==61)
        cs=d['program']['controllers']
        self.assertEqual(['turn','posset','posadd','turn'],[c['kind'] for c in cs[:4]])
        self.assertEqual('rootpos',cs[1]['values']['x']['kind'])
        self.assertTrue(cs[1]['ignoreHitPause'])
        self.assertEqual('-7',cs[2]['values']['x']['value'])
        self.assertEqual('posy',cs[2]['condition']['args'][0]['value'])
        self.assertEqual('p2behind',cs[3]['condition']['value'])
        self.assertFalse(d['input']['faceOpponent'])

    def test_literal_horizontal_camera_reference_and_z_are_not_claimed_as_world_position(self):
        for params in ['x=30','x=parent,pos x','z=2']:
            _,_,r=compile_owned(authored('3,4',row('PosSet','1',params)))
            self.assertNotIn('sourceObjectPlan',r)
            self.assertTrue(any(g.get('objectState')==801 for g in r['gaps']))
