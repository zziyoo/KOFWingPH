"""The public 40 product executes inside the source-owned root host."""
from archive import CASES
from test_common_jump_start import common_jump_inputs
from test_common_root_set import set_actions
from test_authored_jump import jump_policy,jump_domain
import test_common_air
import unittest
from mugen_importer.combat import apply_archive_gaps

HOST='controlled-standing-common-jump-set-v1'
def public_jump_domain():return {**jump_domain(),'commonRootHost':HOST}
def public_jump_inputs(label):
    f=common_jump_inputs(label);extra=set_actions(label,4);original=set_actions(label,1)
    f['entry.cmd']=extra['entry.cmd']
    for field in ('body.cns','art.air'):
        assert extra[field].startswith(original[field]);f[field]+=extra[field][len(original[field]):]
    return f
class PublicJumpHostTests(unittest.TestCase):
    def compile(self,files,label='Amber'):
        return test_common_air.CommonAirTests().compile(files,label,scope=public_jump_domain(),rules=jump_policy(label))
    def test_public_state40_links_with_exact_source_and_owner(self):
        for label,(state,*_) in CASES.items():
            f,b,r=self.compile(public_jump_inputs(label),label)
            self.assertEqual([],r['gaps'])
            self.assertEqual([0,40,50,52,*[state+11*i for i in range(4)]],r['phaseCoverage']['finalLinked']['root'])
            self.assertNotIn('authoredJump',f['sourceNeutral'])
            p=f['sourceNeutral']['commonJumpStart'];self.assertEqual(40,p['state']);self.assertEqual(92,p['line'])
            prod=next(x for x in r['nativeCommon']['products'] if x['program']['state']==40)
            self.assertTrue(prod['finalLinked'] and prod['dependencyClosed'])
            self.assertEqual(p,prod['program'])
            self.assertTrue(any(e['source']==40 and e['target']==50 and e['finalLinked'] for e in r['nativeCommon']['dispatch']['edges']))
            self.assertFalse(r['releaseAccepted'])
    def test_late_gap_revokes_public_jump(self):
        f,b,r=self.compile(public_jump_inputs('Amber'))
        apply_archive_gaps(f,b,r,[dict(file='actor.def',line=6,field='st',reason='unseen archive member')])
        self.assertFalse(f.get('sourceNeutral'));self.assertEqual([],r['phaseCoverage']['finalLinked']['root'])
        self.assertFalse(any(e['finalLinked'] for e in r['nativeCommon']['dispatch']['edges']))
    def test_local_shadow_or_unproved_clock_rejected(self):
        f=public_jump_inputs('Amber');f['body.cns']+='\n[Statedef 40]\ntype=S\n'
        with self.assertRaisesRegex(ValueError,'shadow'):self.compile(f)
        f=public_jump_inputs('Amber');f['art.air']=f['art.air'].replace('7,0,0,1,2\n','7,0,0,1,3\n')
        fighter,_,r=self.compile(f);self.assertTrue(r['gaps']);self.assertFalse(fighter.get('sourceNeutral'))
        f=public_jump_inputs('Amber');f['body.cns']=f['body.cns'].replace('jump.fwd=3','jump.fwd=0.1')
        fighter,_,r=self.compile(f)
        self.assertTrue(r['gaps']);self.assertFalse(fighter.get('sourceNeutral'))
        self.assertFalse(any(p['finalLinked'] for p in r['nativeCommon']['products']))
if __name__=='__main__':unittest.main()
