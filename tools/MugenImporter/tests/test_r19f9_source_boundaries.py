"""A generated 'linked' sidecar must be consumable by the same runtime."""
import json
import unittest
from test_r19f7_global_source import compile_owned,ROOT
from test_r19f8_bank import SOURCE

def child(parent,write):
    return f"""[State {parent}, constructor]
type=Helper
trigger1=time=3
persistent=0
id=79
stateno=804
""",f"""
[Statedef 804]
type=S
movetype=I
physics=N
anim=1803
[State 804, write]
type={write}
trigger1=time=0
var(0)={13 if write=='ParentVarSet' else 0}
"""

class Boundaries(unittest.TestCase):
    def test_multiple_banked_clauses_become_a_binary_tree(self):
        _,_,r=compile_owned(SOURCE.replace('triggerall=var(8)=5','triggerall=var(8)=5\ntriggerall=var(7)>=0\ntriggerall=var(8)>1'))
        self.assertEqual([],r['gaps'])
        node,=r['sourceObjectPlan']['commandGuards']
        def depth(e):
            if e['kind']!='group':return 0
            self.assertEqual(2,len(e['args']));return 1+max(map(depth,e['args']))
        self.assertEqual(2,depth(node['condition']))

    def test_global_cannot_certify_object_slot_after_its_child_invalidates_bounds(self):
        spawn,body=child(802,'ParentVarSet')
        _,_,r=compile_owned(SOURCE.replace('[State 802, retire]',spawn+'[State 802, retire]')+body)
        self.assertTrue(any(g.get('stage')=='global-controller' and 'object variable read' in g['reason'] for g in r['gaps']),r['gaps'])
        self.assertNotIn('sourceObjectPlan',r)

    def test_persistent_parent_can_create_later_than_its_first_held_pose(self):
        spawn,body=child(801,'VarSet')
        _,_,r=compile_owned(SOURCE.replace('[State 801, independent facing]',spawn+'[State 801, independent facing]')+body)
        self.assertEqual([],r['gaps'])
        self.assertIn(4,[rule.get('completedParentTicks') for rule in r['sourceObjectPlan']['spawnRules']])

    def test_no_v2_sidecar_without_a_continuous_creator(self):
        p=ROOT/'tests/fixtures/r19-f6'
        domain=json.loads((p/'domain.json').read_text());domain['sourceObjects']['schemaVersion']=2
        _,_,r=compile_owned((p/'objects.cns').read_text(),(p/'objects.air').read_text(),domain)
        self.assertNotIn('sourceObjectPlan',r);self.assertTrue(any('GlobalTick' in g['reason'] for g in r['gaps']))
