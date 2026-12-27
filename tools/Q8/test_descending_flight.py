"""Real optional public50 descent AIRs in a scoped source host."""
import unittest
from archive import CASES
from test_public_run_host import run_inputs,run_domain
from test_authored_jump import jump_policy
import test_common_air
HOST='controlled-motion-common-run-descent-v1'
def descent_domain():return {**run_domain(),'commonRootHost':HOST}
def descent_inputs(label):
    f=run_inputs(label)
    for n in ((44,45,46) if label=='Amber' else (44,46)):
        f['art.air']+=f'\n[Begin Action {n}]\nClsn2Default:1\nClsn2[0]=-12,-48,12,0\n7,0,0,2,{2 if n==44 else 3}\n7,0,0,3,-1\n'
    return f
class DescendingFlightTests(unittest.TestCase):
    def compile(self,f,label='Amber',scope=None):
        return test_common_air.CommonAirTests().compile(f,label,scope=scope or descent_domain(),rules=jump_policy(label))
    def test_optional_owned_descending_inventory(self):
        for label in CASES:
            f,_,r=self.compile(descent_inputs(label),label)
            self.assertEqual([],r['gaps'])
            root=f['sourceNeutral']
            wanted={41,42,43,44,45,46} if label=='Amber' else {41,42,43,44,46}
            self.assertEqual(wanted,{x['action'] for x in root['commonFlight']['animations']})
            self.assertEqual(wanted|{11},{x['animation'] for x in root['animations'] if x['held']})
            self.assertIn(50,r['phaseCoverage']['finalLinked']['root'])
    def test_bad_descending_sources_and_old_scope(self):
        with self.assertRaises(ValueError):self.compile(descent_inputs('Amber'),scope=run_domain())
        with self.assertRaises(ValueError):self.compile(run_inputs('Amber'))
        for old,new in [('7,0,0,3,-1','7,0,0,3,3'),('[Begin Action 45]','[Begin Action 44]'),('7,0,0,2,2','LoopStart\n7,0,0,2,2')]:
            f=descent_inputs('Amber');head,tail=f['art.air'].split('[Begin Action 44]');f['art.air']=head+'[Begin Action 44]'+tail.replace(old,new,1)
            with self.assertRaises(ValueError):self.compile(f)
if __name__=='__main__':unittest.main()
