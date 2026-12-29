"""Original isolated-helper header omission and sprite layer regression."""
import json
from pathlib import Path
import sys
import unittest
import test_r19e12_local_store as e12

KEY='repeatOwnedLocalHeaderDefaults'
MARKER={**e12.MARKER,KEY:True}
HEADER='[Statedef 781]\ntype=S\nmovetype=I\nphysics=N\nanim=2201\n'

def header(s,axes='type=S\nphysics=N\n',layer='sprpriority=-7\n',anim='anim=2201\n'):
    assert s.count(HEADER)==1
    return s.replace(HEADER,'[Statedef 781]\n'+axes+anim+layer)

class HeaderDefaultsTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):e12.LocalStoreTests.setUpClass()
    @classmethod
    def tearDownClass(cls):e12.LocalStoreTests.tearDownClass()
    def compile(self,name,mutate=header,marker=MARKER):
        return e12.LocalStoreTests().compile(name,mutate,marker)
    def test_omission_and_literal_layer(self):
        for i,(axes,expected) in enumerate((
            ('type=S\nphysics=N\n',{'type':'S','moveType':None,'physics':'N'}),
            ('movetype=I\n',{'type':None,'moveType':'I','physics':None}),
            ('',{'type':None,'moveType':None,'physics':None}),
            ('type=S\nmovetype=I\nphysics=N\n',{'type':'S','moveType':'I','physics':'N'}))):
            for layer in (-8,-7,0,8):
                with self.subTest(axes=axes,layer=layer):
                    f,b,r=self.compile(f'default-{i}-{layer}',lambda s:header(s,axes,f'sprpriority={layer}\n'))
                    self.assertEqual([],r['gaps']);p=r['sourceObjectPlan'];self.assertIs(True,p[KEY])
                    d=p['definitions'][0];self.assertEqual(expected,d['headerAxes'])
                    self.assertTrue(d['presentation'])
                    self.assertEqual(layer,b['clips']['sourceObject_2201'].get('layer',0))
                    self.assertEqual(2201,b['clips']['sourceObject_2201']['action'])
                    self.assertTrue(f['moves'])
    def test_omitted_layer_is_zero(self):
        _,b,r=self.compile('no-layer',lambda s:header(s,layer=''))
        self.assertEqual([],r['gaps']);self.assertEqual(0,b['clips']['sourceObject_2201'].get('layer',0))
    def test_legacy_and_dependency(self):
        _,_,r=self.compile('old',marker=e12.MARKER)
        self.assertTrue(r['gaps']);self.assertNotIn('sourceObjectPlan',r)
        for i,marker in enumerate(({**MARKER,KEY:False},{**MARKER,KEY:1},{k:v for k,v in MARKER.items() if k!='repeatOwnedLocalPredicateStore'})):
            with self.subTest(i=i),self.assertRaises(ValueError):self.compile('marker-'+str(i),marker=marker)
    def test_invalid_raw_headers_fail_closed(self):
        for i,axes in enumerate(('type=U\n','movetype=U\n','physics=U\n','type=C\n','type=A\n','movetype=A\n','physics=S\n','physics=A\n','type=S\ntype=S\n','ctrl=0\n','velset=0,0\n','unknown=1\n','anim=2201\n','sprpriority=-7\n')):
            with self.subTest(axes=axes):
                _,_,r=self.compile('bad-'+str(i),lambda s:header(s,axes))
                self.assertTrue(r['gaps']);self.assertNotIn('sourceObjectPlan',r)
        for i,layer in enumerate(('sprpriority=var(30)\n','sprpriority=-9\n','sprpriority=9\n','sprpriority=1.5\n')):
            _,_,r=self.compile('bad-layer-'+str(i),lambda s:header(s,layer=layer))
            self.assertTrue(r['gaps']);self.assertNotIn('sourceObjectPlan',r)
        _,_,r=self.compile('missing-anim',lambda s:header(s,anim=''))
        self.assertTrue(r['gaps']);self.assertNotIn('sourceObjectPlan',r)

if __name__=='__main__':
    if len(sys.argv)==3 and sys.argv[1]=='--emit':
        out=Path(sys.argv[2]);out.mkdir(parents=True,exist_ok=False)
        HeaderDefaultsTests.setUpClass()
        try:
            t=HeaderDefaultsTests();f,b,r=t.compile('runtime');t.assertEqual([],r['gaps'])
            for name,obj in (('fighter',f),('binding',b),('source-object-plan',r['sourceObjectPlan'])):
                (out/(name+'.json')).write_text(json.dumps(obj))
        finally:HeaderDefaultsTests.tearDownClass()
    else:unittest.main()
