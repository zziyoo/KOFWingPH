"""F7: source-authored per-tick creation, never RoundStart substitution."""
import json
from pathlib import Path
import unittest
from mugen_importer.combat import compile_character

ROOT=Path(__file__).resolve().parents[3]
FIX=ROOT/'tests/fixtures/r19-f9'
SOURCE=(FIX/'global.cns').read_text()
AIR=(FIX/'global.air').read_text()
POLICY=json.loads((ROOT/'tests/fixtures/generic-import/policy.json').read_text())
DOMAIN=json.loads((FIX/'domain.json').read_text())

def compile_owned(source=SOURCE,air=AIR,domain=DOMAIN,*,native_version=None):
    from mugen_importer.combat import SourceInputs
    inputs={'global.cns':source}
    if native_version is not None:inputs=SourceInputs(inputs,info={'mugenversion':native_version,'localcoord':'320'})
    return compile_character(inputs,air,POLICY,'GlobalOwned','global-owned',source_domain=domain)

class GlobalSourceTests(unittest.TestCase):
    def test_global_is_continuous_and_held_air_is_not_a_lifetime(self):
        f,_,r=compile_owned()
        self.assertEqual([],r['gaps'])
        p=r['sourceObjectPlan']
        self.assertEqual(2,p['schemaVersion'])
        self.assertEqual([181,188],r['coverage']['linked'])
        rule,= [x for x in p['spawnRules'] if x['phase']=='GlobalTick']
        self.assertEqual('object-61-801',rule['targetDefinitionId'])
        self.assertEqual(False,rule['ignoreHitPause'])
        self.assertNotIn('RoundStart',[x['phase'] for x in p['spawnRules']])
        self.assertIn('"numhelper"',json.dumps(rule['condition']))
        self.assertIn('"alive"',json.dumps(rule['condition']))
        self.assertEqual('Persistent',next(x for x in p['definitions'] if x['sourceId']==61)['lifetime'])
        self.assertNotEqual('Persistent',next(x for x in p['definitions'] if x['sourceId']==62).get('lifetime'))
        self.assertTrue(any(e['kind']=='counts-owned-objects' and e['phase']=='global-eligibility' for e in r['objectGraph']['edges']))

    def test_once_only_cannot_be_honored_as_a_recurring_creator(self):
        f,_,r=compile_owned(SOURCE.replace('trigger1=numhelper(61)=0','trigger1=numhelper(61)=0\npersistent=0'))
        self.assertFalse(f['moves'])
        self.assertTrue(any('persistent' in g['reason'].lower() for g in r['gaps']))
        self.assertNotIn('sourceObjectPlan',r)

    def test_unknown_global_predicate_denies_full_link(self):
        f,_,r=compile_owned(SOURCE.replace('trigger1=numhelper(61)=0','trigger1=numhelper(61)=0 && random>8'))
        self.assertFalse(f['moves'])
        self.assertTrue(any('random' in g['reason'].lower() for g in r['gaps']))

    def test_later_helpers_see_source_order_not_integer_ids(self):
        second='''[State -2, create observer]
type=Helper
triggerall=alive && !ishelper
trigger1=numhelper(61)>0 && numhelper(17)=0
id=17
stateno=814
'''
        body='''\n[Statedef 814]
type=S
movetype=I
physics=N
anim=1803
[State 814, observe timer]
type=VarSet
trigger1=time=0
var(1)=0
'''
        _,_,r=compile_owned(SOURCE.replace('[Statedef 181]',second+'\n[Statedef 181]')+body)
        self.assertEqual([],r['gaps'])
        self.assertEqual(['object-61-801','object-17-814'],[x['targetDefinitionId'] for x in r['sourceObjectPlan']['spawnRules'] if x['phase']=='GlobalTick'])

if __name__=='__main__':unittest.main()
