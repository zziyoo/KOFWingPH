"""Finite exact edge motion commands; no native CMD buffer equivalence claimed."""
import re,unittest
from archive import CASES
from test_crouch_return import return_inputs,return_domain
import test_crouch_return
HOST='controlled-motion-common-crouch-return-v1'
def motion_domain():return {**return_domain(),'commonRootHost':HOST}
def motion_inputs(label):
    f=return_inputs(label)
    for name,seq in [('wave','D,DF,F'),('wave2','D,DB,B')]:
        f['entry.cmd'],n=re.subn(r'(name="'+name+r'"\ncommand=)([a-z])\ntime=1',rf'\g<1>{seq},\g<2>\ntime=12',f['entry.cmd'])
        assert n==1
    return f
class MotionTests(unittest.TestCase):
    def compile(self,f,label='Amber',scope=None):
        return test_crouch_return.CrouchReturnTests().compile(f,label,scope or motion_domain())
    def test_exact_motions(self):
        for label,(n,*_) in CASES.items():
            f,_,r=self.compile(motion_inputs(label),label)
            self.assertEqual([],r['gaps'])
            e=f['sourceNeutral']['commonEntries']
            self.assertEqual([([],1),(['Down','DownForward','Forward'],12),(['Down','DownBack','Back'],12)],[(x['directions'],x['time']) for x in e[:3]])
            cmd={c['commandId']:c for c in f['commands']}
            for x in e:
                c=cmd[label+'State'+str(x['state'])]
                self.assertEqual(x['directions'],c['directions'])
                self.assertEqual(x['time'],c['maxSequenceFrames'])
    def test_unsupported_or_competing_motion(self):
        for old,new in [('D,DF,F,y','~D,DF,F,y'),('D,DF,F,y','D,F,y'),('D,DF,F,y','D,DF,F,y+x'),('time=12','time=0'),('time=12','time=121'),('time=12','time=12\nbuffer.time=2')]:
            f=motion_inputs('Amber');self.assertIn(old,f['entry.cmd']);f['entry.cmd']=f['entry.cmd'].replace(old,new,1)
            a,_,r=self.compile(f);self.assertTrue(r['gaps']);self.assertFalse(a.get('sourceNeutral'))
        a,_,r=self.compile(motion_inputs('Amber'),scope=return_domain());self.assertTrue(r['gaps']);self.assertFalse(a.get('sourceNeutral'))
if __name__=='__main__':unittest.main()
