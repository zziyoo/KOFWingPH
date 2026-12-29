"""Original repeat creator with independently authored signed clock balances."""
import json
from pathlib import Path
import sys
import unittest
import test_r19e5_root_only as e5
import test_r19e8_repeat_creator as e8

MARKER={**e8.MARKER,'repeatOwnedRootCreatorClock':True}
def clocks(source,mode='finite'):
    pause,super_,ignore={'finite':('2','1','0'),'signed':('-2','2147483647','0'),
                         'ignore':('2','1','1'),'zero':('0','0','1')}[mode]
    return source.replace('pausemovetime=0\nsupermovetime=0',
        f'pausemovetime={pause}\nsupermovetime={super_}\nignorehitpause={ignore}')

class RepeatClockTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):e5.RootOnlyTests.setUpClass()
    @classmethod
    def tearDownClass(cls):e5.RootOnlyTests.tearDownClass()
    def compile(self,name,mode='finite',mutate=lambda s:s,marker=MARKER):
        return e8.RepeatCreatorTests().compile(name,lambda s:mutate(clocks(s,mode)),marker)
    def test_exact_signed_balances_and_controller_policy(self):
        for mode,expected in [('finite',(2,1,False)),('signed',(-2,2147483647,False)),
                              ('ignore',(2,1,True)),('zero',(0,0,True))]:
            with self.subTest(mode=mode):
                f,_,r=self.compile(mode,mode)
                self.assertEqual([],r['gaps'])
                p=r['sourceObjectPlan'];self.assertIs(True,p['repeatOwnedRootCreatorClock'])
                rule=p['spawnRules'][0]
                self.assertEqual({'pauseMoveTime':expected[0],'superMoveTime':expected[1]},rule['pauseClock'])
                self.assertIs(expected[2],rule['ignoreHitPause'])
                self.assertTrue(f['moves'])
    def test_unsupported_source_clocks_fail_closed(self):
        for name,mutate in [
            ('overflow',lambda s:s.replace('pausemovetime=2','pausemovetime=2147483648')),
            ('underflow',lambda s:s.replace('pausemovetime=2','pausemovetime=-2147483649')),
            ('dynamic',lambda s:s.replace('pausemovetime=2','pausemovetime=var(30)')),
            ('missing',lambda s:s.replace('pausemovetime=2\n','')),
            ('bad-ignore',lambda s:s.replace('ignorehitpause=0','ignorehitpause=2')),
            ('body-ignore',lambda s:s.replace('type=DestroySelf\n','type=DestroySelf\nignorehitpause=1\n')),
            ('unowned',lambda s:s.replace('NumHelper(81)=0','NumHelper(82)=0'))]:
            with self.subTest(name=name):
                f,_,r=self.compile(name,mutate=mutate)
                self.assertTrue(r['gaps']);self.assertNotIn('sourceObjectPlan',r);self.assertFalse(f['moves'])
        for mode in ('finite','ignore'):
            f,_,r=self.compile('legacy-'+mode,mode,marker=e8.MARKER)
            self.assertTrue(r['gaps']);self.assertNotIn('sourceObjectPlan',r)
    def test_marker_dependencies(self):
        for i,marker in enumerate(({**MARKER,'repeatOwnedRootCreatorClock':False},
                {**MARKER,'repeatOwnedRootCreatorClock':1},
                {k:v for k,v in MARKER.items() if k!='repeatOwnedRootCreator'},
                {k:v for k,v in MARKER.items() if k!='ownMinusThreeWithRootCreators'})):
            with self.subTest(marker=marker),self.assertRaises(ValueError):
                self.compile('bad-marker-'+str(i),marker=marker)

if __name__=='__main__':
    if len(sys.argv)==4 and sys.argv[1]=='--emit':
        out=Path(sys.argv[3]);out.mkdir(parents=True,exist_ok=False)
        RepeatClockTests.setUpClass()
        try:
            t=RepeatClockTests();f,_,r=t.compile('runtime',sys.argv[2])
            t.assertEqual([],r['gaps'])
            (out/'fighter.json').write_text(json.dumps(f))
            (out/'source-object-plan.json').write_text(json.dumps(r['sourceObjectPlan']))
        finally:RepeatClockTests.tearDownClass()
    else:unittest.main()
