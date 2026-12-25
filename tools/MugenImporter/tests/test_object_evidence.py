"""The public character entry must retain source-owned object dependencies."""
import json
from pathlib import Path
import unittest
from mugen_importer.combat import compile_character

FIX = Path(__file__).resolve().parents[3] / 'tests/fixtures'
SRC = """
[Statedef -1]
[State -1, buffered special]
type=ChangeState
triggerall=command="tap" || helper(711),var(8)>0
trigger1=ctrl
value=71
[Statedef -2]
[State -3, label is not state ownership]
type=Helper
trigger1=alive && !NumHelper(711)
id=711
stateno=812
keyctrl=1
[Statedef 812]
type=S
[State 812, keep facing]
type=Turn
trigger1=p2dist x<0
ignorehitpause=1
[State 812, fresh]
type=VarSet
trigger1=command="tap"
var(8)=9
[State 812, age]
type=VarAdd
trigger1=var(8)>0
var(8)=-2
[Statedef 71]
type=S
[State 71, attack]
type=HitDef
trigger1=1
pausetime=1+helper(733),var(2),10
guard.pausetime=1+helper(733),var(2),10
[State 71, string is not a provider]
type=Null
trigger1=command="helper(423),var(91)"
"""

def build(src):
    policy=json.loads((FIX/'generic-import/policy.json').read_text())
    domain=json.loads((FIX/'whole-import/domain.json').read_text())
    return compile_character({'owned.cns':src},'',policy,'Proof','proof',source_domain=domain)

class ObjectEvidence(unittest.TestCase):
    def test_cmd_and_paired_hitdef_fields_trace_literal_read_without_granting_runtime(self):
        fighter, _, report=build(SRC)
        audit=report['objectDependencies']
        self.assertFalse(audit['runtimeVerified'])
        self.assertFalse(fighter['moves'])
        self.assertEqual([],report['coverage']['dependencyClosed'])
        self.assertEqual({711,733},{r['helperId'] for r in audit['reads']})
        reader,= [r for r in audit['reads'] if r['helperId']==711]
        self.assertEqual((-1,71,'triggerall',8), tuple(reader[k] for k in ('state','target','field','slot')))
        obj,= [o for o in audit['objects'] if o['id']==711]
        creator,=obj['creators']
        self.assertEqual((-2,812,'1'),(creator['state'], creator['target'],creator['fields']['keyctrl']))
        body,=obj['bodies']
        self.assertEqual(['turn'],[c['type'] for c in body['lifecycle']])
        self.assertEqual([('varset','9'),('varadd','-2')],[(w['type'],w['value']) for w in body['writes']])
        self.assertTrue(all(w['line']>0 and w['file']=='owned.cns' for w in body['writes']))
        self.assertEqual({'pausetime','guard.pausetime'},{r['field'] for r in audit['reads'] if r['helperId']==733})
        self.assertEqual(['no-literal-creator'],next(o for o in audit['objects'] if o['id']==733)['issues'])

    def test_source_field_lines_are_physical_not_legacy_parser_indices(self):
        src='; legacy decoded comment\x85continuation\n'+SRC
        _,_,r=build(src)
        read=next(i for i in r['objectDependencies']['reads'] if i['helperId']==711)
        raw=src.split('\n')
        self.assertEqual(next(i for i,t in enumerate(raw,1) if 'triggerall=' in t),read['sourceFieldLine'])
        self.assertEqual(next(i for i,t in enumerate(raw,1) if 'buffered special' in t),read['sourceControllerLine'])

    def test_additional_creator_dynamic_id_and_duplicate_body_never_certify_a_runtime_provider(self):
        src=SRC+"""
[Statedef -3]
[State -1, another producer]
type=Helper
trigger1=1
id=711
stateno=910
[State -1, unclassified producer]
type=Helper
trigger1=1
id=var(3)
stateno=var(6)
[Statedef 812]
type=S
"""
        f,_,report=build(src)
        a=report['objectDependencies']
        o=next(o for o in a['objects'] if o['id']==711)
        self.assertEqual({-2,-3},{c['state'] for c in o['creators']})
        self.assertTrue({'multiple-creator-sites','ambiguous-provider-state:812','missing-provider-state:910','dynamic-creator-id'}<=set(o['issues']))
        self.assertFalse(f['moves'] or a['runtimeVerified'])
        self.assertEqual('var(3)',a['unresolvedCreators'][0]['fields']['id'])

    def test_other_bank_slot_or_input_object_is_not_this_latch(self):
        _,_,r=build(SRC.replace('var(8)=9','var(19)=9').replace('type=Turn','type=DestroySelf'))
        a=r['objectDependencies'];body=next(o for o in a['objects'] if o['id']==711)['bodies'][0]
        self.assertEqual(['varadd'],[w['type'] for w in body['writes']])
        self.assertEqual('destroyself',body['lifecycle'][0]['type'])

class LatchProjection(unittest.TestCase):
    def setUp(self):
        self.src=SRC.replace('[Statedef -1]', '''
[Command]
name="tap"
command=x
time=1
[Command]
name="away"
command=/$B
[Command]
name="down"
command=/$D
[Statedef -1]''').replace('command="tap" ||','command="tap" && command="away" && command!="down" ||').replace(
                'trigger1=command="tap"\nvar(8)','trigger1=command="tap" && command="away" && command!="down"\nvar(8)')

    def programs(self, src):
        return build(src)[2]['objectDependencies']['latchProjections']

    def test_input_predicate_and_numeric_parameters_are_source_derived(self):
        p,=self.programs(self.src)
        self.assertEqual((711,8,9,2,'x','B','D'),tuple(p[k] for k in
            ('helperId','slot','setValue','decay','button','requiredHeld','forbiddenHeld')))
        self.assertEqual(71,p['target'])
        self.assertFalse(p['runtimeVerified'])
        self.assertNotIn(71,build(self.src)[2]['coverage']['dependencyClosed'])

    def test_projection_requires_matching_gate_physical_direction_order_and_unambiguous_writes(self):
        for src in [self.src.replace('command=/$B','command=~B'),
                    self.src.replace('command="away" && command!="down" ||','command="away" ||'),
                    self.src.replace('trigger1=var(8)>0','trigger1=var(8)>1'),
                    self.src.replace('var(8)=-2','var(8)=fvar(4)'),
                    self.src.replace('var(8)=-2','var(8)=-2\n[State 812, hidden write]\ntype=VarSet\nv=var(3)\nvalue=0'),
                    self.src.replace('var(8)=9','var(8)=9\nignorehitpause=1'),
                    self.src.replace('name="away"','name="down"')]:
            with self.subTest(src=src):self.assertEqual([],self.programs(src))

    def test_tick_reads_previous_owner_value_then_updates_with_independent_object_facing(self):
        from mugen_importer.object_latch import observe
        p,=self.programs(self.src)
        # Source requires back, not down: for a right-facing object up+left qualifies.
        # First reader has no physical root command (root faces the opposite way).
        rows=observe(p,[
          dict(active=True,advances=True,edge='x',worldX=-1,worldY=-1,rootFacing=-1,helperFacing=1),
          dict(active=True,advances=True,edge=None,worldX=1,worldY=1,rootFacing=1,helperFacing=-1),
          dict(active=True,advances=False,edge=None,worldX=0,worldY=0,rootFacing=1,helperFacing=1),
          dict(active=False,advances=False,edge=None,worldX=0,worldY=0,rootFacing=1,helperFacing=1)])
        self.assertEqual([(False,0,7),(True,7,5),(True,5,5),(False,0,0)],
                         [(r['readerInput'],r['before'],r['after']) for r in rows])
        self.assertEqual(0,observe(p,[dict(active=True,advances=True,edge='x',worldX=-1,worldY=1,
                                           rootFacing=1,helperFacing=1)])[0]['after'])

    def test_projection_discloses_unconstrained_dynamic_creator_and_never_closes_a_state(self):
        src=self.src+'\n[Statedef -3]\n[State -3, dynamic]\ntype=Helper\ntrigger1=1\nid=var(6)\nstateno=812\n'
        p,=self.programs(src)
        self.assertIn('dynamic-creator-id',p['eligibilityUnproven'])
        self.assertFalse(p['runtimeVerified'])
        self.assertFalse(build(src)[2]['coverage']['dependencyClosed'])
