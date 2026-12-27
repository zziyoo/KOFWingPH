"""Compose the independent grounded entry set and authored jump lifecycle."""
from archive import CASES
from test_common_root_set import set_actions
from test_authored_jump import jump_inputs,jump_policy,jump_domain
import test_common_air
import unittest
from mugen_importer.combat import apply_archive_gaps

HOST='controlled-standing-authored-jump-set-v1'
def jump_set_domain():return {**jump_domain(),'commonRootHost':HOST}

def jump_set_inputs(label,count):
    f=jump_inputs(label)
    original=set_actions(label,1)
    extra=set_actions(label,count)
    f['entry.cmd']=extra['entry.cmd']
    for field in ('body.cns','art.air'):
        assert extra[field].startswith(original[field])
        f[field]+=extra[field][len(original[field]):]
    return f

class JumpSetTests(unittest.TestCase):
    def compile(self,f,label='Amber',scope=None):
        return test_common_air.CommonAirTests().compile(f,label,scope=scope or jump_set_domain(),rules=jump_policy(label))
    def test_owned_jump_and_ground_set(self):
        for label,(state,animation,*_) in CASES.items():
            for count in (2,3,4):
                with self.subTest(label=label,count=count):
                    f,b,r=self.compile(jump_set_inputs(label,count),label)
                    self.assertEqual([],r['gaps'])
                    self.assertEqual([0,40,50,52,*[state+11*i for i in range(count)]],r['phaseCoverage']['finalLinked']['root'])
                    n=f['sourceNeutral']
                    self.assertEqual([state+11*i for i in range(count)],[e['state'] for e in n['commonEntries']])
                    self.assertEqual({0,5,40,41,42,43,47,*[animation+11*i for i in range(count)]},{a['animation'] for a in n['animations']})
                    self.assertEqual(count,len(f['moves']))
                    self.assertFalse(r['releaseAccepted'] or r['nativeCommon']['dispatch']['wholeLibraryLinked'])
    def test_unproved_mixed_scope_rejects(self):
        for key,old,new in [
            ('entry.cmd','command=y','command=x'),
            ('entry.cmd','value=321','value=40'),
            ('entry.cmd','ctrl && command="wave"','command="wave"'),
            ('body.cns','value=50','value=51'),
            ('body.cns','[Statedef 40]','[Statedef 41]'),
            ('body.cns','[Statedef 321]','[Statedef 322]'),
            ('body.cns','[State 321, finish]\ntype=ChangeState','[State 321, finish]\ntype=SelfState'),
        ]:
            with self.subTest(key=key,old=old):
                x=jump_set_inputs('Amber',4);self.assertIn(old,x[key]);x[key]=x[key].replace(old,new)
                f,b,r=self.compile(x)
                self.assertTrue(r['gaps']);self.assertFalse(f.get('sourceNeutral'))
                self.assertFalse(r['nativeCommon']['dispatch']['finalLinked'])
        for count,scope in [(1,jump_set_domain()),(4,jump_domain())]:
            f,b,r=self.compile(jump_set_inputs('Amber',count),scope=scope)
            self.assertTrue(r['gaps']);self.assertFalse(f.get('sourceNeutral'))
    def test_gap_revokes_all_joint_credit(self):
        f,b,r=self.compile(jump_set_inputs('Amber',4))
        apply_archive_gaps(f,b,r,[dict(file='actor.def',line=6,field='st',reason='unseen archive member')])
        self.assertFalse(f.get('sourceNeutral'))
        self.assertEqual([],r['phaseCoverage']['finalLinked']['root'])
        self.assertFalse(any(e['finalLinked'] for e in r['nativeCommon']['dispatch']['edges']))

if __name__=='__main__':unittest.main()
