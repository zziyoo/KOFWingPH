"""A narrow local State 40: finite preparation and literal departure."""
import test_common_air
from test_common_air import air_inputs,air_domain
from archive import CASES,policy
import unittest
from mugen_importer.combat import apply_archive_gaps

HOST='controlled-standing-authored-jump-v1'
def jump_domain():return {**air_domain(),'commonRootHost':HOST}
def jump_policy(label):
    p=policy();p['fighter']['movement']['preJumpFrames']['numerator']=3 if label=='Amber' else 4
    return p

def jump_inputs(label):
    f=air_inputs(label)
    velocity=6 if label=='Amber' else 5
    f['body.cns']+=f"""
[Statedef 40]
type=S
movetype=I
physics=S
ctrl=0
anim=40
[State 40, departure]
type=VelSet
trigger1=AnimTime=0
x=0
y=-{velocity}
[State 40, transfer]
type=ChangeState
trigger1=AnimTime=0
value=50
ctrl=1
"""
    f['art.air']+=f"""
[Begin Action 40]
Clsn2Default:1
Clsn2[0]=-12,-48,12,0
7,0,0,0,1
7,0,0,1,{2 if label=='Amber' else 3}
"""
    return f

class AuthoredJumpTests(unittest.TestCase):
    def compile(self,f,label='Amber'):
        return test_common_air.CommonAirTests().compile(f,label,scope=jump_domain(),rules=jump_policy(label))
    def test_authored_40_links_before_external_50(self):
        for label,(state,*_) in CASES.items():
            f,_,r=self.compile(jump_inputs(label),label)
            self.assertEqual([],r['gaps'])
            self.assertEqual([0,40,50,52,state],r['phaseCoverage']['finalLinked']['root'])
            self.assertEqual(dict(state=40,animation=40,ticks=3 if label=='Amber' else 4,velocity=[0,-(6 if label=='Amber' else 5)],target=50),f['sourceNeutral']['authoredJump'])
            self.assertTrue(any(e['source']==40 and e['target']==50 and e['finalLinked'] for e in r['nativeCommon']['dispatch']['edges']))
    def test_late_gap_revokes_preparation_link(self):
        f,b,r=self.compile(jump_inputs('Amber'))
        apply_archive_gaps(f,b,r,[dict(file='actor.def',line=6,field='st',reason='unseen archive member')])
        self.assertFalse(f.get('sourceNeutral'))
        self.assertEqual([],r['phaseCoverage']['finalLinked']['root'])
        self.assertFalse(any(e['finalLinked'] for e in r['nativeCommon']['dispatch']['edges']))

    def test_reject_unproved_prep(self):
        for old,new in [('y=-6','y=var(0)'),('x=0','x=1'),('value=50','value=51'),('trigger1=AnimTime=0\nx=0','trigger1=Time=0\nx=0')]:
            f=jump_inputs('Amber');f['body.cns']=f['body.cns'].replace(old,new)
            fighter,_,r=self.compile(f)
            self.assertTrue(r['gaps']);self.assertFalse(fighter.get('sourceNeutral'))
        f=jump_inputs('Amber');f['art.air']=f['art.air'].replace('7,0,0,1,2\n','7,0,0,1,3\n')
        fighter,_,r=self.compile(f)
        self.assertTrue(r['gaps']);self.assertFalse(fighter.get('sourceNeutral'))

if __name__=='__main__':unittest.main()
