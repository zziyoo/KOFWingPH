import json
import unittest
from test_r19f7_global_source import FIX,compile_owned

SOURCE=(FIX/'chain.cns').read_text()
class GlobalBankSourceTests(unittest.TestCase):
    def test_ordered_writes_guard_and_activation_from_real_source(self):
        f,_,r=compile_owned(SOURCE)
        self.assertEqual([],r['gaps'])
        p=r['sourceObjectPlan']; self.assertEqual(['var(7)','var(8)'],p['rootVariableSlots'])
        a,b=p['globalControllers'][:2]; self.assertEqual(['VarSet','VarAdd'],[a['kind'],b['kind']])
        self.assertEqual('**',a['value']['value']); self.assertEqual('rootvar',b['condition']['args'][0]['kind'])
        gate,=p['commandGuards']; self.assertEqual('rootvar',gate['condition']['args'][0]['kind'])
        spawn,=[x for x in p['spawnRules'] if x['phase']=='GlobalTick']
        self.assertLess(a['order'],b['order']);self.assertLess(b['order'],spawn['order'])
        payload=[x for x in f['moves'] if x['moveId'].endswith('State188')][0]
        self.assertIn('"rootvar"',json.dumps(payload));self.assertIn('"objectvar"',json.dumps(payload))
        self.assertTrue(any(x['kind']=='reads-root-variable' for x in r['objectGraph']['edges']))

    def test_global_reads_commit_of_existing_object_and_distinguishes_missing(self):
        extra="""[State -2, observe completed provider phase]
type=VarSet
triggerall=numhelper(62)=1
trigger1=(helper(62),var(0))=6
v=8
value=6
"""
        _,_,r=compile_owned(SOURCE.replace('[Statedef 181]',extra+'\n[Statedef 181]'))
        self.assertEqual([],r['gaps']);pred=r['sourceObjectPlan']['globalControllers'][-1]['condition']
        self.assertIn('"objectvar"',json.dumps(pred));self.assertIn('"numhelper"',json.dumps(pred))
        self.assertTrue(any(e['kind']=='reads-object-variable' and e['phase']=='pre-CMD/previous-object-commit' for e in r['objectGraph']['edges']))
        _,_,r=compile_owned(SOURCE.replace('[Statedef 181]',extra.replace('var(0)','var(12)')+'\n[Statedef 181]'))
        self.assertNotIn('sourceObjectPlan',r);self.assertTrue(any('global object variable' in g['reason'] for g in r['gaps']))

    def test_unknown_or_unbounded_root_slot_cannot_be_linked(self):
        for variant in [SOURCE.replace('trigger1=var(8)<7','trigger1=alive'),
                 SOURCE.replace('value=2 ** 2','value=2 ** random'),SOURCE.replace('triggerall=var(8)=5','triggerall=var(9)=5')]:
            with self.subTest(fragment=variant[500:550]):
                f,_,r=compile_owned(variant)
                self.assertEqual([],f['moves']);self.assertTrue(r['gaps']);self.assertNotIn('sourceObjectPlan',r)

    def test_action_writer_cannot_masquerade_as_independent_local_bank(self):
        s=SOURCE.replace('[State 188, dynamic attack]','[State 188, shadows root]\ntype=VarSet\ntrigger1=time=0\nvar(8)=99\n[State 188, dynamic attack]')
        f,_,r=compile_owned(s)
        self.assertEqual([],f['moves']);self.assertTrue(any('root' in g['reason'].lower() for g in r['gaps']))
