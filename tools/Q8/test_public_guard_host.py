"""Ground guard scope owns true source attack.dist and selected guard bodies."""
import unittest
from archive import CASES
from test_common_guard import guard_inputs
from test_public_backdash_host import backdash_domain,backdash_policy
import test_common_air
HOST='controlled-motion-common-ground-guard-v1'
def guard_domain():return {**backdash_domain(),'commonRootHost':HOST}
def guard_host_inputs(label):
    f=guard_inputs(label)
    n,anim,*_=CASES[label]
    begin=f['art.air'].index(f'[Begin Action {anim}]');end=f['art.air'].find('[Begin Action ',begin+1)
    part=f['art.air'][begin:end];f['art.air']=f['art.air'][:begin]+part.replace('7,0,0,0,'+str(CASES[label][4])+'\n','7,0,0,0,16\n',1)+f['art.air'][end:]
    f['body.cns']='[Size]\nattack.dist='+('160' if label=='Amber' else '140')+'\n'+f['body.cns']
    return f
def guard_policy(label):
    from test_public_backdash_host import backdash_policy
    return backdash_policy(label)
class PublicGuardTests(unittest.TestCase):
    def compile(self,f,label='Amber',scope=None):
        return test_common_air.CommonAirTests().compile(f,label,scope=scope or guard_domain(),rules=guard_policy(label))
    def test_owned_guard_range_and_source(self):
        for label in CASES:
            f,_,r=self.compile(guard_host_inputs(label),label)
            self.assertEqual([],r['gaps'])
            root=f['sourceNeutral']
            self.assertEqual(160 if label=='Amber' else 140,root['commonGuardDistance']['front'])
            self.assertEqual({'numerator':root['commonGuardDistance']['front'],'denominator':1},f['forwardGuardDistance'])
            self.assertTrue(all(m['guardThreatFrames']==m['startupFrames']+m['activeFrames']+m['recoveryFrames'] for m in f['moves']))
            self.assertIn('commonGuard',root)
    def test_bad_size_and_dynamic_distance(self):
        for old,new in [('attack.dist=160','attack.dist=0'),('attack.dist=160','attack.dist=160\nattack.dist.width=10,4'),('attack.dist=160','attack.dist=160\nattack.dist.height=1,2'),('attack.dist=160','attack.dist=160\nattack.dist=170')]:
            f=guard_host_inputs('Amber');f['body.cns']=f['body.cns'].replace(old,new)
            a,_,r=self.compile(f);self.assertTrue(r['gaps']);self.assertFalse(a.get('sourceNeutral'))
        f=guard_host_inputs('Amber');f['body.cns']=f['body.cns'].replace('guardflag=MA','guardflag=MA\nguard.dist=1',1)
        a,_,r=self.compile(f);self.assertTrue(r['gaps']);self.assertFalse(a.get('sourceNeutral'))
if __name__=='__main__':unittest.main()
