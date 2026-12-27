"""Original single directed neutral transition with a genuinely omitted destination anim."""
import json
from pathlib import Path
import sys
import unittest
import test_r19e19_single_transition as e19
import test_r19e5_root_only as e5
KEY='repeatOwnedLocalInheritedAnimation'
MARKER={**e19.MARKER,KEY:True}

class InheritedAnimationTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):e19.SingleTransitionTests.setUpClass()
    @classmethod
    def tearDownClass(cls):e19.SingleTransitionTests.tearDownClass()
    def compile(self,name,mutate=lambda s:s,marker=MARKER):
        return e19.SingleTransitionTests().compile(name,lambda s:mutate(s.replace('anim=2201\nsprpriority=-7\n','anim=2201\n',1).replace('anim=2202\n[State 782','[State 782',1)),marker)
    def test_same_exact_air_and_one_binding(self):
        _,b,r=self.compile('inherited')
        self.assertEqual([],r['gaps'])
        plan=r['sourceObjectPlan'];self.assertIs(True,plan[KEY])
        d=plan['definitions'][0];a,z=d['program'],d['states'][0]['program']
        self.assertEqual((781,782),(a['state'],z['state']))
        for field in ('animation','frameStarts','objectLoopTick'):
            self.assertEqual(a[field],z[field],field)
        self.assertEqual(2201,a['animation'])
        self.assertEqual([0,1],a['frameStarts'])
        self.assertEqual(3,d['totalFrames']);self.assertEqual(d['totalFrames'],d['states'][0]['totalFrames'])
        self.assertEqual(['sourceObject_2201'],[k for k in b['clips'] if k.startswith('sourceObject_')])
    def test_reject_explicit_or_unproved_destination(self):
        for i,mut in enumerate((
            lambda s:s.replace('[State 782, entry]','anim=2201\n[State 782, entry]'),
            lambda s:s.replace('[State 782, entry]','anim=2202\n[State 782, entry]'),
            lambda s:s.replace('[State 782, entry]','anim=-1\n[State 782, entry]'),
            lambda s:s.replace('[State 782, entry]','sprpriority=2\n[State 782, entry]'),
            lambda s:s.replace('anim=2201','anim=2201\nsprpriority=2',1),
        )):
            with self.subTest(i=i):
                _,_,r=self.compile('invalid-'+str(i),mut)
                self.assertTrue(r['gaps']);self.assertNotIn('sourceObjectPlan',r)
        _,_,r=self.compile('old-marker',marker=e19.MARKER)
        self.assertTrue(r['gaps']);self.assertNotIn('sourceObjectPlan',r)
    def test_negative_source_anim_cannot_supply_inherited_air_even_with_matching_action(self):
        key='Neutral/lantern.air'
        original=e5.RootOnlyTests.members[key]
        try:
            for number in (-1,-2):
                with self.subTest(number=number):
                    e5.RootOnlyTests.members[key]=original+f'\n[Begin Action {number}]\n1800,3,0,0,1\n1800,2,0,0,2\n'.encode()
                    _,_,r=self.compile(f'negative{number}',lambda s:s.replace('anim=2201',f'anim={number}',1))
                    self.assertTrue(r['gaps'])
                    self.assertNotIn('sourceObjectPlan',r)
        finally:
            e5.RootOnlyTests.members[key]=original

    def test_marker_dependency(self):
        for i,marker in enumerate(({**MARKER,KEY:False},{**MARKER,KEY:1},{k:v for k,v in MARKER.items() if k!=e19.KEY})):
            with self.assertRaises(ValueError):self.compile('bad-marker-'+str(i),marker=marker)

if __name__=='__main__':
    if len(sys.argv)==3 and sys.argv[1] in ('--emit','--emit-outro'):
        out=Path(sys.argv[2]);out.mkdir(parents=True,exist_ok=False)
        InheritedAnimationTests.setUpClass()
        try:
            t=InheritedAnimationTests()
            mutate=(lambda s:s[:s.index('[Statedef 781]')]+s[s.index('[Statedef 781]'):s.index('[Statedef 782]')].replace('Time=4','Time=8')+s[s.index('[Statedef 782]'):]) if sys.argv[1]=='--emit-outro' else lambda s:s
            f,b,r=t.compile('runtime',mutate);t.assertEqual([],r['gaps'])
            for name,obj in (('fighter',f),('binding',b),('source-object-plan',r['sourceObjectPlan'])):
                (out/(name+'.json')).write_text(json.dumps(obj))
        finally:InheritedAnimationTests.tearDownClass()
    else:unittest.main()
