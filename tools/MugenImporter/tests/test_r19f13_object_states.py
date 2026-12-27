import unittest
from mugen_importer.source_ir import build_ir
from test_r19f7_global_source import compile_owned
from test_r19f8_bank import SOURCE

class ObjectStateSources(unittest.TestCase):
    def test_each_axis_records_origin_and_unknown_is_not_a_default(self):
        entries=build_ir({'a':'[Statedef 1]\ntype=U\nphysics=Q\n[Statedef 2]\ntype=A\nmovetype=\n'},'')['states']
        self.assertEqual({'type':'inherit','movetype':'default','physics':'unknown'},
                         {k:v['origin'] for k,v in entries[0]['headerAxes'].items()})
        self.assertEqual('I',entries[0]['headerAxes']['movetype']['value'])
        self.assertEqual('explicit',entries[1]['headerAxes']['type']['origin'])
        self.assertEqual('unknown',entries[1]['headerAxes']['movetype']['origin'])

    def test_omitted_and_provably_dead_helper_only_exit_do_not_discard_authored_root_zero(self):
        src=SOURCE.replace('[Statedef 801]\ntype=S\nmovetype=I\nphysics=N','[Statedef 801]').replace(
            '[State 801, independent facing]', '[State 801, root-only escape]\ntype=SelfState\ntrigger1=!ishelper\nvalue=0\n[State 801, independent facing]')
        _,_,r=compile_owned(src)
        self.assertEqual([],r['gaps'])
        d=next(d for d in r['sourceObjectPlan']['definitions'] if d['sourceId']==61)
        self.assertEqual('S',d['program']['initialStateType'])
        self.assertEqual('default',r['objectGraph']['headerAxes']['801']['type']['origin'])
        self.assertTrue(any(x['kind']=='unreachable-in-helper-context' for x in r['objectGraph']['edges']))

    def test_link_two_owned_states_with_independent_clocks_and_literal_transitions(self):
        def variant(n):
            return f'\n[Statedef {n}]\ntype=U\nmovetype=I\nphysics=U\nanim=1803\n'
        extra='\n[State -2, author observer]\ntype=Helper\ntrigger1=numhelper(71)=0\nid=71\nstateno=901\n'
        src=SOURCE.replace('[Statedef 181]',extra+'\n[Statedef 181]')+variant(901)+(
            '[State 901, change corpus-local]\ntype=ChangeState\ntrigger1=time=3\nvalue=907\n')+variant(907)+(
            '[State 907, return own corpus]\ntype=SelfState\ntrigger1=time=2\nvalue=901\n')
        _,_,r=compile_owned(src)
        self.assertFalse(r['gaps'])
        d=next(d for d in r['sourceObjectPlan']['definitions'] if d['sourceId']==71)
        self.assertEqual({'type':'U','moveType':'I','physics':'U'},d['headerAxes'])
        self.assertEqual(907,d['states'][0]['program']['state'])
        self.assertEqual('selfstate',d['states'][0]['program']['controllers'][0]['kind'])
        _,_,r=compile_owned(src.replace('value=907','value=1888'))
        self.assertNotIn('sourceObjectPlan',r)
        self.assertTrue(any('target 1888' in g['reason'] for g in r['gaps']))
