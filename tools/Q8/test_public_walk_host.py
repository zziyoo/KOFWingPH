"""Actual host admission for walk and source0 residual stopping."""
from archive import CASES
from test_common_walk import walk_inputs
from test_authored_jump import jump_policy
from test_posture_entries import posture_domain
import test_common_air
import unittest
from mugen_importer.combat import apply_archive_gaps
HOST='controlled-posture-common-walk-crouch-jump-set-v1'
def public_walk_domain():return {**posture_domain(),'commonRootHost':HOST}
def public_walk_inputs(label):
    f=walk_inputs(label)
    f['body.cns']=f['body.cns'].replace('stand.friction=.82','stand.friction=.75').replace('stand.friction=.91','stand.friction=.5')
    return f
class PublicWalkHostTests(unittest.TestCase):
    def compile(self,f,label='Amber'):
        return test_common_air.CommonAirTests().compile(f,label,scope=public_walk_domain(),rules=jump_policy(label))
    def test_actual_public_walk_product_and_link_edges(self):
        for label,(state,*_) in CASES.items():
            f,b,r=self.compile(public_walk_inputs(label),label)
            self.assertEqual([],r['gaps'])
            self.assertEqual([0,10,11,12,20,40,50,52,*[state+11*i for i in range(4)],*[state+100+11*i for i in range(4)]],r['phaseCoverage']['finalLinked']['root'])
            p=next(x for x in r['nativeCommon']['products'] if x['program']['state']==20)
            self.assertTrue(p['finalLinked'] and p['dependencyClosed'])
            self.assertEqual(p['program'],f['sourceNeutral']['commonWalk'])
            for a,b in [(0,20),(20,0)]:
                self.assertTrue(any(e['source']==a and e['target']==b and e['finalLinked'] for e in r['nativeCommon']['dispatch']['edges']))
    def test_reject_lossy_source_momentum(self):
        fighter,_,r=self.compile(walk_inputs('Amber'))
        self.assertTrue(r['gaps']);self.assertFalse(fighter.get('sourceNeutral'))
        self.assertFalse(any(p['finalLinked'] for p in r['nativeCommon']['products']))
    def test_late_gap_revokes_walk(self):
        f,b,r=self.compile(public_walk_inputs('Amber'))
        apply_archive_gaps(f,b,r,[dict(file='actor.def',line=6,field='st',reason='unseen archive member')])
        self.assertEqual([],r['phaseCoverage']['finalLinked']['root'])
        self.assertFalse(f.get('sourceNeutral'))
        self.assertFalse(any(e['finalLinked'] for e in r['nativeCommon']['dispatch']['edges']))
if __name__=='__main__':unittest.main()
