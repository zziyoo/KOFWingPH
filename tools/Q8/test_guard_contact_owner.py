import unittest
from archive import CASES
from test_common_guard_hit import hit_inputs
from test_public_guard_host import PublicGuardTests,guard_domain
HOST='controlled-motion-common-ground-guard-contact-v1'
def owner_domain():return {**guard_domain(),'commonRootHost':HOST}
def owner_inputs(label):
    f=hit_inputs(label)
    if label=='Slate':
        f['body.cns']=f['body.cns'].replace('guard.pausetime=1,2','guard.pausetime=3,1').replace('guard.hittime=6','guard.hittime=4')
    return f
class OwnerTests(unittest.TestCase):
    def test_generated_owners(self):
        for label in CASES:
            f,_,r=PublicGuardTests().compile(owner_inputs(label),label,owner_domain())
            self.assertEqual([],r['gaps'])
            o=f['sourceNeutral']['commonGuardContacts']
            self.assertFalse(o['dependencyClosed'] or o['finalLinked'])
            self.assertEqual(len(f['moves']),len(o['attackReceipts']))
            for m,c in zip(sorted(f['moves'],key=lambda m:m['sourceProgram']['state']),o['attackReceipts']):
                self.assertEqual(m['sourceProgram']['state'],c['state'])
                self.assertEqual(0,c['controllerIndex'])
                self.assertEqual(m['attacks'][0]['guardDamage'],c['guardDamage'])
                self.assertEqual(m['attacks'][0]['hitstopByOutcome']['block']['attackerFrames'],c['attackerPause'])
            self.assertNotIn(150,r['phaseCoverage']['finalLinked']['root'])
    def test_native_payment_base(self):
        for data,expected in (('',True),('[Data]\nattack=100\ndefence=100\npower=3000\n',True),
                              ('[Data]\nattack=120\n',False),('[Data]\ndefence=80\n',False),
                              ('[Data]\npower=1000\n',False)):
            a=owner_inputs('Amber');a['body.cns']=data+a['body.cns']
            f,_,r=PublicGuardTests().compile(a,'Amber',owner_domain())
            self.assertEqual([],r['gaps'])
            self.assertEqual(expected,'neutralPaymentBase' in f['sourceNeutral']['commonGuardContacts'])
    def test_owner_rejection(self):
        for old,new in [('guard.velocity=0','guard.velocity=-1'),('guard.hittime=6','guard.hittime=0'),('guard.hittime=6','guard.hittime=var(1)'),('guard.pausetime=1,2','guard.pausetime=1,2\nguard.pausetime=2,1')]:
            a=owner_inputs('Amber');a['body.cns']=a['body.cns'].replace(old,new,1)
            f,_,r=PublicGuardTests().compile(a,'Amber',owner_domain());self.assertTrue(r['gaps']);self.assertFalse(f.get('sourceNeutral'))
if __name__=='__main__':unittest.main()
