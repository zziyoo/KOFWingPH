"""Isolated source parent team-side selector over earlier immutable local literals."""
import json
from pathlib import Path
import sys
import unittest
import test_r19e14_independent_air as e14

KEY='repeatOwnedLocalParentSelect'
MARKER={**e14.MARKER,KEY:True}
BODY="""[State 781, literal left]
type=VarSet
trigger1=Time=0
var(10)=-7
[State 781, literal right]
type=VarSet
trigger1=Time=0
var(11)=13
[State 781, select entry]
type=VarSet
trigger1=Time=0
var(12)=ifelse(parent,TeamSide=1,var(10),var(11))
[State 781, select after AIR wrap]
type=VarSet
trigger1=Time=4
var(13)=ifelse(parent,TeamSide=2,var(10),var(11))
"""
TERMINAL='[State 781, retire]\ntype=DestroySelf\ntrigger1=Time=5'
def fixture(s):
    s=e14.independent(s)
    assert s.count(TERMINAL)==1
    return s.replace(TERMINAL,BODY+TERMINAL)

class ParentSelectTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):e14.IndependentAirTests.setUpClass()
    @classmethod
    def tearDownClass(cls):e14.IndependentAirTests.tearDownClass()
    def compile(self,name,mutate=lambda s:s,marker=MARKER):
        return e14.IndependentAirTests().compile(name,lambda s:mutate(fixture(s)),marker)
    def test_proved_selection_retains_source_operands_and_controller_order(self):
        f,b,r=self.compile('select')
        self.assertEqual([],r['gaps'])
        p=r['sourceObjectPlan'];self.assertIs(True,p[KEY])
        rows=p['definitions'][0]['program']['controllers']
        for slot,side in ((12,'1'),(13,'2')):
            value=next(c['values'][f'var({slot})'] for c in rows if f'var({slot})' in c['values'])
            self.assertEqual({'kind':'ownedparentselect','value':'','args':[
                {'kind':'number','value':side,'args':[]},
                {'kind':'symbol','value':'var(10)','args':[]},
                {'kind':'symbol','value':'var(11)','args':[]}]},value)
        self.assertTrue(f['moves'])
    def test_legacy_and_nontrue_marker_fail_closed(self):
        _,_,r=self.compile('old',marker=e14.MARKER);self.assertTrue(r['gaps'])
        for i,marker in enumerate(({**MARKER,KEY:False},{**MARKER,KEY:1},{k:v for k,v in MARKER.items() if k!=e14.KEY})):
            with self.subTest(i=i),self.assertRaises(ValueError):self.compile('bad-marker-'+str(i),marker=marker)
    def test_reject_unproved_source_or_writer(self):
        for i,mut in enumerate((
            lambda s:s.replace('parent,TeamSide=1','root,TeamSide=1'),
            lambda s:s.replace('parent,TeamSide=1','parent,TeamSide=3'),
            lambda s:s.replace('parent,TeamSide=1','parent,TeamSide!=1'),
            lambda s:s.replace('var(10),var(11)','var(010),var(11)'),
            lambda s:s.replace('var(10),var(11)','var(10),var(59)'),
            lambda s:s.replace('var(10),var(11)','var(12),var(11)'),
            lambda s:s.replace('var(10),var(11)','var(10)+1,var(11)'),
            lambda s:s.replace('trigger1=Time=0\nvar(10)=-7','trigger1=Time=1\nvar(10)=-7'),
            lambda s:s.replace('trigger1=Time=0\nvar(10)=-7','trigger1=Time=0 && var(36)=0\nvar(10)=-7'),
            lambda s:s.replace('trigger1=Time=0\nvar(12)','trigger1=1\nvar(12)'),
            lambda s:s.replace(TERMINAL,'[State 781, extra]\ntype=VarSet\ntrigger1=Time=2\nvar(10)=17\n'+TERMINAL),
            lambda s:s.replace(TERMINAL,'[State 781, extra]\ntype=VarSet\ntrigger1=Time=2\nvar(12)=17\n'+TERMINAL),
            lambda s:s.replace('[State 781, literal left]\ntype=VarSet\ntrigger1=Time=0\nvar(10)=-7\n','').replace(TERMINAL,'[State 781, literal late]\ntype=VarSet\ntrigger1=Time=0\nvar(10)=-7\n'+TERMINAL),
            lambda s:s.replace('trigger1=Time=4\nvar(13)','trigger1=Time=4\npersistent=2\nvar(13)'),
            )):
            with self.subTest(i=i):
                _,_,r=self.compile('bad-'+str(i),mut);self.assertTrue(r['gaps']);self.assertNotIn('sourceObjectPlan',r)

if __name__=='__main__':
    if len(sys.argv)==3 and sys.argv[1]=='--emit':
        out=Path(sys.argv[2]);out.mkdir(parents=True,exist_ok=False)
        ParentSelectTests.setUpClass()
        try:
            t=ParentSelectTests();f,b,r=t.compile('runtime');t.assertEqual([],r['gaps'])
            for name,obj in (('fighter',f),('binding',b),('source-object-plan',r['sourceObjectPlan'])):
                (out/(name+'.json')).write_text(json.dumps(obj))
        finally:ParentSelectTests.tearDownClass()
    else:unittest.main()
