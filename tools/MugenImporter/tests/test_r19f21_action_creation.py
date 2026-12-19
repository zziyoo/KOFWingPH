import unittest
from test_r19f7_global_source import compile_owned
from test_r19f8_bank import SOURCE


SPAWN='''[State 188, create at the actual element]
type=Helper
trigger1=animelem=2
persistent=0
id=73
stateno=803
pos=var(9),-9
[State 188, create from another controller with the same source ID]
type=Helper
trigger1=animelemtime(2)=1
persistent=0
id=73
stateno=803
pos=-4,-8
'''
BODY='''
[Statedef 803]
type=S
movetype=I
physics=N
anim=1801
[State 803, end lifetime]
type=DestroySelf
trigger1=time=3
'''


def source():
    return SOURCE.replace('[State 188, dynamic attack]', '''[State 188, initialize source offset]
type=VarSet
trigger1=time=0
var(9)=6
[State 188, displace before source creation]
type=PosAdd
trigger1=time=2
x=8
'''+SPAWN+'''[State 188, displace after source creation]
type=PosAdd
trigger1=time=2
x=9
[State 188, dynamic attack]''')+BODY


class ActionCreationTests(unittest.TestCase):
    def test_actual_predicates_multiple_sites_and_order(self):
        f,_,r=compile_owned(source(),native_version='1.0')
        self.assertFalse(r['gaps'],r['gaps'])
        rules=[x for x in r['sourceObjectPlan']['spawnRules'] if x['phase']=='RootController']
        self.assertEqual(2,len(rules))
        self.assertEqual(1,len({x['targetDefinitionId'] for x in rules}))
        p=next(m for m in f['moves'] if m.get('sourceProgram',{}).get('state')==188)['sourceProgram']
        self.assertEqual(['varset','posadd','helper','helper','posadd'],[c['kind'] for c in p['controllers'][:5]])
        self.assertIn('animelemtime(2)',str(p))
        self.assertIn('bounded',str(p['controllers'][2]['values']))
        self.assertNotIn('_sourceSite',str(r['sourceObjectPlan']))

    def test_runtime_dependency_is_required(self):
        for code in (source().replace('stateno=803','stateno=809'),source().replace('pos=var(9),-9','pos=fvar(9),-9')):
            f,_,r=compile_owned(code,native_version='1.0')
            self.assertFalse(f['moves'])
            self.assertNotIn('sourceObjectPlan',r)
            self.assertTrue(r['gaps'])

    def test_repeat_and_hitpause_attributes_remain_authored(self):
        f,_,r=compile_owned(source().replace('persistent=0\nid=73','persistent=3\nignorehitpause=1\nid=73'),native_version='1.0')
        self.assertFalse(r['gaps'],r['gaps'])
        calls=[c for m in f['moves'] for c in m.get('sourceProgram',{}).get('controllers',[]) if c['kind']=='helper']
        self.assertTrue(all(c['persistent']==3 and c['ignoreHitPause'] for c in calls))

