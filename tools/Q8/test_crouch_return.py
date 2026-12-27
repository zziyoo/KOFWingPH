"""Authored fixed 0/11 source attack returns, with exact owned C entry."""
from archive import CASES
from test_public_walk_host import public_walk_inputs,public_walk_domain
from test_authored_jump import jump_policy
import test_common_air
import unittest
from mugen_importer.combat import apply_archive_gaps
HOST='controlled-posture-common-crouch-return-v1'
def return_domain():return {**public_walk_domain(),'commonRootHost':HOST,'nativeTerminals':{'0':'Standing','11':'Crouching'}}
def return_inputs(label):
    f=public_walk_inputs(label)
    state=CASES[label][0]
    for n in (state+100,state+111,state+122):
        old=f'[State {n}, finish]\ntype=ChangeState\ntrigger1=animtime=0\nvalue=0\nctrl=1'
        assert old in f['body.cns']
        f['body.cns']=f['body.cns'].replace(old,old.replace('value=0','value=11'))
    return f
class CrouchReturnTests(unittest.TestCase):
    def compile(self,f,label='Amber',scope=None):
        return test_common_air.CommonAirTests().compile(f,label,scope=scope or return_domain(),rules=jump_policy(label))
    def test_literal_mixed_return_targets(self):
        for label,(state,*_) in CASES.items():
            f,b,r=self.compile(return_inputs(label),label)
            self.assertEqual([],r['gaps'])
            entries=f['sourceNeutral']['commonEntries']
            self.assertEqual([0,0,0,0,11,11,11,0],[e['returnState'] for e in entries])
            self.assertEqual({e['state']:e['returnState'] for e in entries},
                             {m['sourceProgram']['state']:m['sourceProgram']['rootNeutralReturn'] for m in f['moves']})
            for n in (state+100,state+111,state+122):
                self.assertTrue(any(e['source']==n and e['target']==11 and e['finalLinked'] for e in r['nativeCommon']['dispatch']['edges']))
    def test_wrong_posture_dynamic_return_and_old_scope_rejected(self):
        for old,new in [('[State 310, finish]\ntype=ChangeState\ntrigger1=animtime=0\nvalue=0','[State 310, finish]\ntype=ChangeState\ntrigger1=animtime=0\nvalue=11'),
                        ('[State 410, finish]\ntype=ChangeState\ntrigger1=animtime=0\nvalue=11','[State 410, finish]\ntype=ChangeState\ntrigger1=animtime=0\nvalue=var(0)'),
                        ('[State 410, finish]\ntype=ChangeState\ntrigger1=animtime=0','[State 410, finish]\ntype=ChangeState\ntrigger1=Time=0')]:
            f=return_inputs('Amber');self.assertIn(old,f['body.cns']);f['body.cns']=f['body.cns'].replace(old,new)
            fighter,_,r=self.compile(f);self.assertTrue(r['gaps']);self.assertFalse(fighter.get('sourceNeutral'))
        fighter,_,r=self.compile(return_inputs('Amber'),scope=public_walk_domain())
        self.assertTrue(r['gaps']);self.assertFalse(fighter.get('sourceNeutral'))
    def test_late_gap_revokes(self):
        f,b,r=self.compile(return_inputs('Amber'))
        apply_archive_gaps(f,b,r,[dict(file='actor.def',line=6,field='st',reason='unseen archive member')])
        self.assertEqual([],r['phaseCoverage']['finalLinked']['root']);self.assertFalse(f.get('sourceNeutral'))
if __name__=='__main__':unittest.main()
