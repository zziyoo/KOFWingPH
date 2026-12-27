"""Guard contact parameters come from the selected attacker and receiver sources."""
import json,os,tempfile,unittest
from pathlib import Path
from archive import package,CASES
from test_common_guard_hit import hit_inputs
from mugen_importer.combat import archive_inputs
from mugen_importer.common_guard_contact import compile_contact

def product(a,b,state=310):
    root=Path(os.environ['Q8_IKEMEN'])
    with tempfile.TemporaryDirectory() as d:
        inputs=[]
        for i,f in enumerate((a,b)):
            p=Path(d)/f'{i}.zip';package(p,f)
            s,air,g,_=archive_inputs(p,ikemen_root=root);assert not g
            inputs.extend((s,air))
        return compile_contact(*inputs,state,root)
def configured(label,kind):
    f=hit_inputs(label)
    if kind=='default':
        f['body.cns']=f['body.cns'].replace('guard.pausetime=1,2\n','').replace('guard.hittime=6','ground.slidetime=4').replace('ground.velocity=0\nguard.velocity=0','ground.velocity=-3.5\nground.cornerpush.veloff=0')
    elif kind=='explicit':
        f['body.cns']=f['body.cns'].replace('guard.hittime=6','ground.slidetime=8\nguard.hittime=5\nguard.slidetime=2\nguard.ctrltime=3\nstand.friction=.5').replace('guard.velocity=0','guard.velocity=-4.25\nguard.cornerpush.veloff=0')
    elif kind=='zero':
        f['body.cns']=f['body.cns'].replace('guard.hittime=6','guard.hittime=0\nguard.slidetime=0\nguard.ctrltime=0').replace('guard.pausetime=1,2','guard.pausetime=0,0')
    elif kind=='omitted':
        f['body.cns']=f['body.cns'].replace('guard.hittime=6\n','').replace('guard.velocity=0\n','')
    return f
def pairs():
    for label in CASES:
        for kind in ('default','explicit','zero','omitted'):
            b=hit_inputs('Slate' if label=='Amber' else 'Amber')
            b['body.cns']=b['body.cns'].replace('stand.friction=.75','stand.friction=.625').replace('stand.friction=.5','stand.friction=.625').replace('crouch.friction=.75','crouch.friction=.875').replace('crouch.friction=.5','crouch.friction=.875')
            yield label,kind,configured(label,kind),b
class ContactTests(unittest.TestCase):
    def test_defaults_and_explicit_receipts(self):
        for label,kind,a,b in pairs():
            q=product(a,b,CASES[label][0]);p=q['receipt']
            self.assertFalse(q['finalLinked'] or q['dependencyClosed'])
            self.assertEqual(CASES[label][0],p['state'])
            self.assertEqual(0,p['controllerIndex'])
            self.assertEqual(0.875,p['crouchFriction'])
            expected={'default':(2,3,4,4,4,-3.5,.625),'explicit':(1,2,5,2,3,-4.25,.5),'zero':(0,0,0,0,0,0,.625),'omitted':(1,2,0,0,0,0,.625)}[kind]
            self.assertEqual(expected,tuple(p[k] for k in ('attackerPause','shakeTime','hitTime','slideTime','ctrlTime','guardVelocity','standFriction')))
            self.assertEqual('ground.slidetime' if kind in ('default','omitted') else 'guard.hittime',p['origins']['hitTime'])
            self.assertEqual('hitdef' if kind=='explicit' else 'receiver',p['origins']['standFriction'])
    def test_fail_closed(self):
        for old,new in [('guard.hittime=6','guard.hittime=var(1)'),('guard.hittime=6','guard.hittime=600'),('guard.pausetime=1,2','guard.pausetime=1,-1'),('guard.velocity=0','guard.velocity=-4'),('guard.velocity=0','guard.velocity=0,1'),('guard.hittime=6','guard.hittime=6\nguard.hittime=5'),('guardflag=MA','guardflag=MA\np2stateno=900'),('guardflag=MA','guardflag=A')]:
            a=hit_inputs('Amber');a['body.cns']=a['body.cns'].replace(old,new,1)
            with self.assertRaises(ValueError,msg=new):product(a,hit_inputs('Slate'))
        b=hit_inputs('Slate');b['body.cns']=b['body.cns'].replace('crouch.friction=.5','crouch.friction=var(1)')
        with self.assertRaises(ValueError):product(hit_inputs('Amber'),b)
        with self.assertRaises(ValueError):product(hit_inputs('Amber'),hit_inputs('Slate'),900)
if __name__=='__main__':unittest.main()
