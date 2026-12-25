from test_r19f7_global_source import compile_owned
from test_r19f8_bank import SOURCE
import unittest

class LocalStateProduct(unittest.TestCase):
    def test_unproved_creator_never_suppresses_complete_local_successor(self):
        bad='''[State -2, intentionally untranslatable, not an initializer]
type=Helper
trigger1=enemy,time=3
id=var(20)
stateno=921
'''
        parent='''
[Statedef 921]
type=A
anim=1803
[State 921, unsupported parent]
type=NotHitBy
trigger1=1
value=SCA
[State 921, actual source edge]
type=ChangeState
trigger1=time=2
value=922
'''
        child='''
[Statedef 922]
type=S
physics=N
anim=1803
velset=0,0
[State 922, align on entry]
type=PosSet
trigger1=time=0
y=0
'''
        src=SOURCE.replace('[Statedef 181]',bad+'\n[Statedef 181]')+parent+child
        f,_,r=compile_owned(src)
        product=r['localObjectStateProducts']['922']
        self.assertEqual('LocalObjectStateProgram',product['kind'])
        self.assertEqual([921],product['incomingObjectStates'])
        self.assertEqual('posset',product['program']['controllers'][0]['kind'])
        self.assertNotIn('id',product);self.assertNotIn('sourceId',product)
        self.assertIn(922,r['phaseCoverage']['locallyGenerated']['object'])
        self.assertNotIn(922,r['phaseCoverage']['dependencyClosed']['object'])
        self.assertFalse(f['moves']);self.assertNotIn('sourceObjectPlan',r)
        component, = [row for row in r['objectComponents']['components'] if 922 in row['states']]
        self.assertEqual([921, 922], component['states'])
        self.assertEqual([921, 922], component['incompletePrograms'])
        self.assertEqual([0], component['unloweredCreationSites'])
        self.assertFalse(component['dependencyClosed'])
        _,_,r=compile_owned(src+'\n[State 922, material presentation obligation]\ntype=Explod\ntrigger1=1\nanim=1803\n')
        self.assertNotIn('922',r['localObjectStateProducts'])
