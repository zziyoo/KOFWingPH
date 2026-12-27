"""Public crouch source chain composed with the proven public jump set."""
from archive import CASES
from test_public_jump_host import public_jump_domain
from test_authored_jump import jump_policy
from test_common_crouch import crouch_inputs
import test_common_air
import unittest
from mugen_importer.combat import apply_archive_gaps
HOST='controlled-standing-common-crouch-jump-set-v1'
def public_crouch_domain():return {**public_jump_domain(),'commonRootHost':HOST}
def public_crouch_inputs(label):return crouch_inputs(label,False)
class PublicCrouchHostTests(unittest.TestCase):
    def compile(self,f,label='Amber'):
        return test_common_air.CommonAirTests().compile(f,label,scope=public_crouch_domain(),rules=jump_policy(label))
    def test_joint_source_crouch_chain(self):
        for label,(state,*_) in CASES.items():
            f,b,r=self.compile(public_crouch_inputs(label),label)
            self.assertEqual([],r['gaps'])
            self.assertEqual([0,10,11,12,40,50,52,*[state+11*i for i in range(4)]],r['phaseCoverage']['finalLinked']['root'])
            c=r['nativeCommon']['crouchProgram']
            self.assertTrue(c['finalLinked'] and c['dependencyClosed'])
            self.assertEqual(c['program'],f['sourceNeutral']['commonCrouch'])
            for src,dst in [(0,10),(10,11),(11,12),(12,0)]:
                self.assertTrue(any(e['source']==src and e['target']==dst and e['finalLinked'] for e in r['nativeCommon']['dispatch']['edges']))
            self.assertFalse(r['releaseAccepted'])
    def test_late_gap_revokes_joint_crouch(self):
        f,b,r=self.compile(public_crouch_inputs('Amber'))
        apply_archive_gaps(f,b,r,[dict(file='actor.def',line=6,field='st',reason='unseen archive member')])
        self.assertFalse(f.get('sourceNeutral'));self.assertEqual([],r['phaseCoverage']['finalLinked']['root'])
        self.assertFalse(r['nativeCommon']['crouchProgram']['finalLinked'])
        self.assertFalse(any(e['finalLinked'] for e in r['nativeCommon']['dispatch']['edges']))
    def test_shadow_and_unproved_guard_path_rejected(self):
        f=public_crouch_inputs('Amber');f['body.cns']+='\n[Statedef 11]\ntype=C\n'
        with self.assertRaisesRegex(ValueError,'shadow'):self.compile(f)
        f=crouch_inputs('Amber',True)
        fighter,_,r=self.compile(f);self.assertTrue(r['gaps']);self.assertFalse(fighter.get('sourceNeutral'))
if __name__=='__main__':unittest.main()
