"""Original independent state clock and native default finite AIR loop."""
import json
from pathlib import Path
import sys
import unittest
import test_r19e13_header_defaults as e13
import test_r19e5_root_only as e5

KEY='repeatOwnedLocalIndependentAir'
MARKER={**e13.MARKER,KEY:True}
OLD_AIR=b'[Begin Action 2201]\n1800,2,0,0,2\nLoopStart\n1800,3,0,0,2\n'
NEW_AIR=b'[Begin Action 2201]\n1800,2,0,0,1\n1800,3,0,0,2\n'

def independent(s):
    s=e13.header(s)
    a=s.index('[Statedef 781]')
    return s[:a]+s[a:].replace('Time=2','Time=4').replace('Time=3','Time=5')

class IndependentAirTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):e13.HeaderDefaultsTests.setUpClass()
    @classmethod
    def tearDownClass(cls):e13.HeaderDefaultsTests.tearDownClass()
    def compile(self,name,mutate=independent,marker=MARKER,air=NEW_AIR):
        old=e5.RootOnlyTests.members['Neutral/lantern.air']
        self.assertEqual(1,old.count(OLD_AIR))
        e5.RootOnlyTests.members['Neutral/lantern.air']=old.replace(OLD_AIR,air)
        try:return e13.HeaderDefaultsTests().compile(name,mutate,marker)
        finally:e5.RootOnlyTests.members['Neutral/lantern.air']=old
    def test_default_loop_has_true_air_length_and_separate_retirement(self):
        f,b,r=self.compile('independent');self.assertEqual([],r['gaps'])
        p=r['sourceObjectPlan'];self.assertIs(True,p[KEY]);d=p['definitions'][0]
        self.assertEqual(3,d['totalFrames']);self.assertEqual([0,1],d['program']['frameStarts'])
        self.assertEqual(0,d['program']['objectLoopTick']);self.assertEqual('Persistent',d['lifetime'])
        self.assertTrue(b['clips']['sourceObject_2201']['loop'])
        self.assertEqual('terminal',d['program']['controllers'][-1]['kind'])
        self.assertEqual('5',d['program']['controllers'][-1]['condition']['args'][1]['value'])
        self.assertTrue(f['moves'])
    def test_old_marker_rejects_more_than_first_air_pass(self):
        _,_,r=self.compile('old',marker=e13.MARKER);self.assertTrue(r['gaps']);self.assertNotIn('sourceObjectPlan',r)
    def test_explicit_marker_requires_exact_dependency(self):
        for i,d in enumerate(({**MARKER,KEY:False},{**MARKER,KEY:1},{k:v for k,v in MARKER.items() if k!=e13.KEY})):
            with self.subTest(i=i),self.assertRaises(ValueError):self.compile('bad-marker-'+str(i),marker=d)
    def test_unproved_lifecycle_and_clock_fail_closed(self):
        for i,mut in enumerate((
            lambda s:s.replace('Time=5','Time>=5'),
            lambda s:s.replace('Time=5','Time=3601'),
            lambda s:s.replace('Time=5','Time=2'),
            lambda s:s.replace('Time=5','Time=5 && var(36)=2'),
            lambda s:s.replace('Time=5','Time=5\npersistent=2'),
            lambda s:s.replace('[State 781, retire]\ntype=DestroySelf\ntrigger1=Time=5',''),
            lambda s:s.replace('[State 781, retire]','[State 781, earlier]\ntype=DestroySelf\ntrigger1=Time=4\n[State 781, retire]'),
            lambda s:s.replace('Time=4','Time=6'),
            lambda s:s.replace('Time=4','Time+1=5'),
            lambda s:s+'\n[State 781, after]\ntype=Null\ntrigger1=1\n')):
            with self.subTest(i=i):
                _,_,r=self.compile('bad-'+str(i),lambda s:mut(independent(s)))
                self.assertTrue(r['gaps']);self.assertNotIn('sourceObjectPlan',r)
        for i,a in enumerate((NEW_AIR.replace(b',0,0,2',b',0,0,-1'),NEW_AIR.replace(b',0,0,2',b',0,0,0'),OLD_AIR)):
            with self.subTest(i=i):
                _,_,r=self.compile('bad-air-'+str(i),air=a)
                self.assertTrue(r['gaps']);self.assertNotIn('sourceObjectPlan',r)

if __name__=='__main__':
    if len(sys.argv)==3 and sys.argv[1]=='--emit':
        out=Path(sys.argv[2]);out.mkdir(parents=True,exist_ok=False)
        IndependentAirTests.setUpClass()
        try:
            t=IndependentAirTests();f,b,r=t.compile('runtime');t.assertEqual([],r['gaps'])
            for name,obj in (('fighter',f),('binding',b),('source-object-plan',r['sourceObjectPlan'])):
                (out/(name+'.json')).write_text(json.dumps(obj))
        finally:IndependentAirTests.tearDownClass()
    else:unittest.main()
