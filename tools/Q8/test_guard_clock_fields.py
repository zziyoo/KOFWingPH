import unittest
from archive import CASES
from test_guard_contact_owner import owner_inputs,owner_domain
from test_public_guard_host import PublicGuardTests,guard_domain

# These are actual author inputs, not edits to generated fighter JSON.
# expected tuple is guard hit, slide, ctrl, attacker pause, shake, velocity.
CASES35={
    'independent': (6,2,1,1,0,-4),
    'late': (4,1,9,3,3,-6),
    'defaultZero': (0,0,0,2,3,-4),
    'defaultSlide': (12,12,12,2,3,-4),
    'zeroShake': (0,0,0,0,0,0),
    'zeroSlide': (6,0,2,1,2,-4),
}
def clock_inputs(label,kind):
    f=owner_inputs(label)
    hit,slide,ctrl,pa,shake,v=CASES35[kind]
    text=f['body.cns']
    # Normalize the source fields only in these original fixtures.
    import re
    text=re.sub(r'(?m)^guard\.pausetime=.*$',f'guard.pausetime={pa},{shake}',text)
    text=re.sub(r'(?m)^guard\.hittime=.*$',f'guard.hittime={hit}\nguard.slidetime={slide}\nguard.ctrltime={ctrl}',text)
    text=text.replace('guard.velocity=0',f'guard.velocity={v}\nground.cornerpush.veloff=0')
    if kind in ('defaultZero','defaultSlide'):
        text=re.sub(r'(?m)^guard\.(?:hittime|slidetime|ctrltime|pausetime|velocity)=.*\n','',text)
        text=re.sub(r'(?m)^pausetime=.*$',f'pausetime={pa},{shake}',text)
        text=text.replace('ground.velocity=0',f'ground.velocity={v}')
        if kind=='defaultSlide':
            text=text.replace('ground.hittime=12','ground.hittime=12\nground.slidetime=12')
    # Keep crouched recoil exactly representable throughout the long default case.
    text=re.sub(r'(?m)^crouch.friction=.*$', 'crouch.friction=.5', text)
    f['body.cns']=text
    return f

class ClockFieldsTests(unittest.TestCase):
    def test_actual_field_lowering(self):
        for kind,expected in CASES35.items():
            f,_,r=PublicGuardTests().compile(clock_inputs('Amber',kind),'Amber',owner_domain())
            self.assertFalse(r['gaps'],(kind,r['gaps']))
            p=f['sourceNeutral']['commonGuardContacts']['attackReceipts'][0]
            self.assertEqual(expected,tuple(p[x] for x in ('hitTime','slideTime','ctrlTime','attackerPause','shakeTime','guardVelocity')))
            attack=f['moves'][0]['attacks'][0]
            self.assertEqual(max(1,expected[0]),attack['blockstunFrames'])
            self.assertEqual(-expected[5],attack['blockKnockback']['numerator']/attack['blockKnockback']['denominator'])
            if kind.startswith('default'):
                self.assertEqual('ground.slidetime',p['origins']['hitTime'])
                self.assertEqual('ground.velocity',p['origins']['velocity'])
                self.assertEqual('pausetime',p['origins']['pause'])
    def test_legacy_scope_and_bad_fields(self):
        f,_,r=PublicGuardTests().compile(clock_inputs('Amber','independent'),'Amber',guard_domain())
        self.assertTrue(r['gaps'])
        self.assertFalse(f.get('sourceNeutral'))
        for old,new in [('guard.slidetime=2','guard.slidetime=var(1)'),('guard.ctrltime=1','guard.ctrltime=-1'),
                        ('guard.ctrltime=1','guard.ctrltime=601'),('guard.slidetime=2','guard.slidetime=2\nguard.slidetime=3'),
                        ('ground.hittime=12','ground.hittime=12\nground.slidetime=4')]:
            a=clock_inputs('Amber','independent');a['body.cns']=a['body.cns'].replace(old,new,1)
            f,_,r=PublicGuardTests().compile(a,'Amber',owner_domain())
            self.assertTrue(r['gaps'],new)
            self.assertFalse(f.get('sourceNeutral'))
if __name__=='__main__':unittest.main()
