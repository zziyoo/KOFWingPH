"""Owned BB source route alongside FF, real selected 105/106."""
import unittest
from archive import CASES
from test_common_backdash import backdash_inputs
from test_descending_flight import descent_domain
from test_authored_jump import jump_policy
import test_common_air
HOST='controlled-motion-common-run-backdash-v1'
def backdash_domain():return {**descent_domain(),'commonRootHost':HOST}
def backdash_policy(label):
    p=jump_policy(label);p["fighter"]["movement"]["jumpGravity"]={"numerator":3,"denominator":4 if label=="Amber" else 8};return p
def host_inputs(label):
    f=backdash_inputs(label,True)
    f['entry.cmd']=f['entry.cmd'].replace('[Statedef -1]','[Command]\nname="BB"\ncommand=B,B\ntime=12\n[Statedef -1]')+'\n[State -1, backdash]\ntype=ChangeState\ntriggerall=statetype=S\ntrigger1=ctrl && command="BB"\nvalue=105\n'
    return f
class BackdashHostTests(unittest.TestCase):
    def compile(self,f,label='Amber',scope=None):
        return test_common_air.CommonAirTests().compile(f,label,scope=scope or backdash_domain(),rules=backdash_policy(label))
    def test_bb_source_owner_and_link(self):
        for label in CASES:
            f,_,r=self.compile(host_inputs(label),label)
            self.assertEqual([],r['gaps'])
            root=f['sourceNeutral'];self.assertEqual(8,len(f['commands']))
            self.assertEqual(['Back','Neutral','Back'],root['commonBackdashEntry']['directions'])
            self.assertEqual([105,106],[s['state'] for s in root['commonBackdash']['program']['states']])
            self.assertTrue({105,106}<=set(r['phaseCoverage']['finalLinked']['root']))
    def test_wrong_route_or_scope(self):
        for old,new in [('command=B,B','command=B,F'),('value=105','value=106'),('ctrl && command="BB"','command="BB"'),('value=105','value=105\nctrl=0'),('name="BB"','name="FF"')]:
            f=host_inputs('Amber');f['entry.cmd']=f['entry.cmd'].replace(old,new,1)
            a,_,r=self.compile(f);self.assertTrue(r['gaps']);self.assertFalse(a.get('sourceNeutral'))
        a,_,r=self.compile(host_inputs('Amber'),scope=descent_domain());self.assertTrue(r['gaps']);self.assertFalse(a.get('sourceNeutral'))
if __name__=='__main__':unittest.main()
