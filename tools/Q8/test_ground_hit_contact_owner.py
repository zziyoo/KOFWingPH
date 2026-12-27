import unittest
from archive import CASES
from test_public_guard_host import PublicGuardTests
from test_guard_contact_owner import owner_domain
from test_common_ground_hit import ground_inputs
HOST='controlled-motion-common-ground-combat-v1'
def combat_domain():return {**owner_domain(),'commonRootHost':HOST}
def combat_inputs(label):
    f=ground_inputs(label)
    f['body.cns']=f['body.cns'].replace('ground.hittime=12','ground.hittime=12\n'+('ground.type=Low\nanimtype=Medium\nground.slidetime=4' if label=='Amber' else 'animtype=Hard'))
    if label=='Slate':f['body.cns']=f['body.cns'].replace('pausetime=2,3','pausetime=0,0')
    return f
class GroundContactTests(unittest.TestCase):
    def test_generated_actual_normal_owners(self):
        for label in CASES:
            f,_,r=PublicGuardTests().compile(combat_inputs(label),label,combat_domain())
            self.assertEqual([],r['gaps'])
            o=f['sourceNeutral']['commonGroundHitContacts']
            self.assertFalse(o['dependencyClosed'] or o['finalLinked'])
            for m,c in zip(sorted(f['moves'],key=lambda m:m['sourceProgram']['state']),o['attackReceipts']):
                self.assertEqual(m['sourceProgram']['state'],c['state'])
                self.assertEqual(m['attacks'][0]['damage'],c['damage'])
                self.assertEqual(13,c['hitTime'])
                self.assertEqual(4 if label=='Amber' else 0,c['slideTime'])
                self.assertEqual(2 if label=='Amber' else 1,c['groundType'])
                self.assertEqual(1 if label=='Amber' else 2,c['animType'])
    def test_reject(self):
        for old,new in [('ground.velocity=0','ground.velocity=0,1'),('ground.velocity=0','ground.velocity=-4\nground.cornerpush.veloff=0'),('ground.hittime=12','ground.hittime=600'),('animtype=Medium','animtype=Back'),('ground.type=Low','ground.type=Low\nfall=1')]:
            a=combat_inputs('Amber');a['body.cns']=a['body.cns'].replace(old,new,1)
            f,_,r=PublicGuardTests().compile(a,'Amber',combat_domain());self.assertTrue(r['gaps']);self.assertFalse(f.get('sourceNeutral'))

    def test_payment_base(self):
        a=combat_inputs('Amber');a['body.cns']='[Data]\nattack=120\n'+a['body.cns']
        f,_,r=PublicGuardTests().compile(a,'Amber',combat_domain());self.assertTrue(r['gaps']);self.assertFalse(f.get('sourceNeutral'))
