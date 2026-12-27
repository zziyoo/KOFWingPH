"""E0.5: boxes are per AIR element; HitDef ownership is stateful, not a box trigger."""
import json
from pathlib import Path
import unittest
from mugen_importer.action_profile import compile_action_profile
from mugen_importer.air import parse_air
from mugen_importer.state200 import collision_boxes

FIXTURE = Path(__file__).resolve().parents[3] / "tests/fixtures"
POLICY = json.loads((FIXTURE / "generic-import/policy.json").read_text())
AIR = """[Begin Action 903]
Clsn2Default:1
Clsn2[0]=-18,-90,18,0
200,0,0,0,2
Clsn1Default:1
Clsn1[0]=4,-88,59,-73
200,1,0,0,1
Clsn1:0
200,0,0,0,2
Clsn1:1
Clsn1[0]=30,-88,90,-73
200,2,0,0,1
200,1,0,0,1
"""
# Controller 1 fires at tick 1 without a box, then controller 3 replaces it
# at tick 4 without a box. The final two collision ticks have different AIR
# geometry, but both belong to the second HitDef.
def source():
    data = (FIXTURE / "combat-import/owned-c.cns").read_text()
    return data.replace("AnimElemTime(2)>=0 && AnimElemTime(3)<0", "time=1").replace(
        "AnimElemTime(3)>=0 && AnimElemTime(4)<0", "time=3").replace(
        "AnimElemTime(4)>=0 && AnimElemTime(5)<0", "time=4").replace(
        "trigger1=AnimElem=5", "trigger1=time=7")

def convert(data, air=AIR):
    profile = dict(name="lifetime", entryCommand="double", stableContext={},
                   entryContext=dict(command="double", ctrl=1, statetype="S", stateno=0),
                   initialVariables={"var(0)":0}, terminalStates={"0":"Standing"})
    return compile_action_profile({"owned.cns":data}, air, POLICY, profile, 88, "Lifetime", "owned")

class HitDefLifetimeTests(unittest.TestCase):
    def move(self, data, air=AIR):
        f, _, r = convert(data, air)
        self.assertEqual([], r["gaps"])
        return f["moves"][0]

    def timeline(self, m):
        return [(m['startupFrames'] + a['firstActiveFrame'], a['damage'])
                for a in m['attacks']]

    def test_default_persists_plain_and_zero_override_exactly_one_element(self):
        acts, errors = parse_air(AIR)
        self.assertEqual([], errors)
        default, override = [[4,-88,59,-73]], [[30,-88,90,-73]]
        self.assertEqual([[], default, [], override, default], collision_boxes(acts[0], 1))
        # With only a plain declaration at element 2, element 5 has no box.
        plain, _ = parse_air(AIR.replace('Clsn1Default:', 'Clsn1:'))
        self.assertEqual([[], default, [], override, []], collision_boxes(plain[0], 1))

    def test_plain_before_default_on_same_element_obeys_declaration_order(self):
        # Ikemen-GO anim.go: every declaration changes the current Clsn;
        # only Default changes the fallback for the next element.
        air=AIR.replace('Clsn1Default:1', 'Clsn1:0\nClsn1Default:1')
        action=parse_air(air)[0][0]
        self.assertEqual([[4,-88,59,-73]], collision_boxes(action,1)[1])
        reverse=AIR.replace('200,1,0,0,1', 'Clsn1:0\n200,1,0,0,1',1)
        self.assertEqual([], collision_boxes(parse_air(reverse)[0][0],1)[1])

    def test_native_regression_fixture_is_the_actual_generated_fighter(self):
        path=FIXTURE/'combat-import/generated/owned-lifetime/fighter.json'
        self.assertEqual(json.loads(path.read_text()), convert(source())[0])

    def test_delayed_double_activation_and_last_animation_tick(self):
        m = self.move(source())
        self.assertEqual((2,5,0), tuple(m[x] for x in ('startupFrames','activeFrames','recoveryFrames')))
        self.assertEqual([(2,11),(5,13),(6,13)], self.timeline(m))
        self.assertEqual([1,3,3], m['sourceProgram']['attackOwners'])

    def test_single_payload_never_has_early_boxes_and_explicit_disable_ends_latch(self):
        # Constant AIR from tick 2 onward. HitDef enables on 4 and disables on 6.
        data = source().replace('trigger1=time=1','trigger1=time=4')
        start, end = data.index('[State 88, second hit]'), data.index('[State 88, inactive]')
        disable = '[State 88, disable]\ntype=HitDef\ntrigger1=time=6\nattr=\n'
        air = AIR.replace('Clsn1:0\n','')
        self.assertEqual([(4,11),(5,11)], self.timeline(self.move(data[:start]+disable+data[end:], air)))

    def test_same_tick_disable_and_rearm_respect_source_order(self):
        data = source()
        disabled = '[State 88, disable]\ntype=HitDef\ntrigger1=time=4\nattr=\n'
        before = data.replace('[State 88, second hit]',disabled+'[State 88, second hit]')
        self.assertEqual([(2,11),(5,13),(6,13)], self.timeline(self.move(before)))
        after = data.replace('[State 88, inactive]',disabled+'[State 88, inactive]')
        f,_,r = convert(after)
        self.assertEqual([], f['moves'])
        self.assertIn('no reachable contact',r['gaps'][0]['reason'])

    def test_hitdef_ignoring_hitpause_remains_an_explicit_unimplemented_gap(self):
        data=source().replace('type=HitDef', 'type=HitDef\nignorehitpause=1',1)
        fighter,_,report=convert(data)
        self.assertFalse(fighter['moves'])
        self.assertIn('paused HitDef', report['gaps'][0]['reason'])
        self.assertEqual('owned.cns', report['gaps'][0]['file'])

    def test_conditional_replacement_keeps_both_possible_owners_for_runtime(self):
        data = source().replace('trigger1=time=4','trigger1=time=4 && random>500')
        self.assertEqual([(2,11),(5,11),(6,11),(5,13),(6,13)], self.timeline(self.move(data)))

    def test_last_active_tick_can_be_first_contact_even_if_trigger_has_passed(self):
        # Keep a genuine recovery element, not a synthetic extra tick.
        air=AIR+'Clsn1:0\n200,0,0,0,1\n'
        m=self.move(source().replace('trigger1=time=4','trigger1=time=6'),air)
        self.assertEqual([(2,11),(5,11),(6,13)], self.timeline(m))
        self.assertEqual(1, m['recoveryFrames'])

if __name__=='__main__':
    unittest.main()
