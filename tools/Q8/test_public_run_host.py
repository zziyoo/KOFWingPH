"""Owned source FF route, selected external 100, and same-owner stop."""
import unittest
from archive import CASES
from test_motion_entries import motion_inputs,motion_domain
from test_authored_jump import jump_policy
import test_common_air
HOST='controlled-motion-common-run-v1'
def run_domain():return {**motion_domain(),'commonRootHost':HOST}
def run_inputs(label):
    f=motion_inputs(label)
    f['entry.cmd']=f['entry.cmd'].replace('[Statedef -1]','[Command]\nname="FF"\ncommand=F,F\ntime=12\n[Statedef -1]')+'\n[State -1, run]\ntype=ChangeState\ntriggerall=statetype=S\ntrigger1=ctrl && command="FF"\nvalue=100\n'
    f['body.cns']=f['body.cns'].replace('[Velocity]','[Velocity]\nrun.fwd='+('6' if label=='Amber' else '4.5'))
    f['art.air']+=f'\n[Begin Action 100]\nClsn2Default:1\nClsn2[0]=-12,-60,12,0\n7,0,0,0,1\nLoopStart\n7,0,0,1,{2 if label=="Amber" else 3}\n7,0,0,2,2\n'
    return f
class RunHostTests(unittest.TestCase):
    def compile(self,f,label='Amber',scope=None):
        return test_common_air.CommonAirTests().compile(f,label,scope=scope or run_domain(),rules=jump_policy(label))
    def test_run_route_and_source(self):
        for label in CASES:
            f,_,r=self.compile(run_inputs(label),label)
            self.assertEqual([],r['gaps'])
            root=f['sourceNeutral'];self.assertEqual(8,len(root['commonEntries']));self.assertEqual(8,len(f['commands']))
            self.assertEqual(12,root['commonRunEntry']['time'])
            self.assertEqual(100,root['commonRun']['program']['state'])
            self.assertIn(100,r['phaseCoverage']['finalLinked']['root'])
    def test_reject_unknown_command_shadow_and_route(self):
        for file,old,new in [('entry.cmd','command=F,F','command=F,B'),('entry.cmd','time=12\n[Statedef -1]','time=0\n[Statedef -1]'),('entry.cmd','ctrl && command="FF"','command="FF"'),('entry.cmd','value=100','value=105'),('body.cns','run.fwd=6','run.fwd=6.1'),('entry.cmd','value=100','value=100\nctrl=0'),('entry.cmd','time=12\n[Statedef -1]','time=13\n[Statedef -1]'),('entry.cmd','name="FF"','name="wave"')]:
            f=run_inputs('Amber');self.assertIn(old,f[file]);f[file]=f[file].replace(old,new,1)
            a,_,r=self.compile(f);self.assertTrue(r['gaps']);self.assertFalse(a.get('sourceNeutral'))
        a,_,r=self.compile(run_inputs('Amber'),scope=motion_domain());self.assertTrue(r['gaps']);self.assertFalse(a.get('sourceNeutral'))
if __name__=='__main__':unittest.main()
