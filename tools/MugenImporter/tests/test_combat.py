from copy import deepcopy
import json
from pathlib import Path
import unittest
import tempfile
import zipfile

from mugen_importer.combat import archive_inputs, command, compile_character, integer, number

FIXTURE = Path(__file__).resolve().parents[3] / 'tests/fixtures/generic-import'


class GenericCombatTests(unittest.TestCase):
    def setUp(self):
        self.source = (FIXTURE/'sample.cns').read_text(encoding='utf-8')
        self.air = (FIXTURE/'sample.air').read_text(encoding='utf-8')
        self.policy = json.loads((FIXTURE/'policy.json').read_text(encoding='utf-8'))

    def compile(self, source=None, air=None):
        return compile_character({'sample.cns':self.source if source is None else source},
            self.air if air is None else air,self.policy,'ImportedFixture','imported-fixture')

    def test_parses_arithmetic_without_running_source(self):
        self.assertEqual(58, integer('42 + 8 * 2'))
        self.assertEqual('3/2', str(number('-(3/-2)')))
        for source in ['var(1)', '__import__("os")', '2**1024', '[x for x in ()]', 'True', '1/0']:
            with self.subTest(source=source), self.assertRaises((ValueError,ZeroDivisionError)):
                number(source)

    def test_uses_real_cmd_air_damage_displacement_and_meter(self):
        fighter,binding,report=self.compile()
        self.assertEqual([],report['gaps'])
        self.assertEqual('converted-pending-runtime-validation',report['status'])
        move,=fighter['moves']
        self.assertEqual((3,2,4),(move['startupFrames'],move['activeFrames'],move['recoveryFrames']))
        self.assertEqual(5,move['actionBufferFrames'])
        self.assertEqual([58,58],[a['damage'] for a in move['attacks']])
        self.assertEqual([1,1],[a['contactGroup'] for a in move['attacks']])
        self.assertEqual([0,1],[a['firstActiveFrame'] for a in move['attacks']])
        self.assertEqual({'numerator':37,'denominator':2},move['attacks'][0]['halfWidth'])
        self.assertEqual(9,len(move['positionSteps']))
        self.assertEqual({'numerator':3,'denominator':2},move['positionSteps'][0]['x'])
        self.assertEqual(20,move['powerGainOnStart'])
        self.assertEqual(30,move['attacks'][0]['getPowerHit'])
        self.assertEqual(['Down','DownForward','Forward'],fighter['commands'][0]['directions'])
        self.assertEqual(200,binding['clips']['state_200']['action'])

    def test_has_no_character_or_state_number_dispatch(self):
        first=self.compile()[0]['moves'][0]
        second=self.compile(self.source.replace('200','731'),self.air.replace('200','731'))[0]['moves'][0]
        for key in ('startupFrames','activeFrames','recoveryFrames','attacks','positionSteps'):
            self.assertEqual(first[key],second[key])

    def test_normal_is_explicit_eleven_and_unclassified_nonattack_has_no_queue(self):
        f,_,_=self.compile(self.source.replace('S, SA','S, NA'))
        self.assertEqual(11,f['moves'][0]['actionBufferFrames'])
        start=self.source.index('[State 200, hit]')
        end=self.source.index('[State 200, finish]')
        f,_,_=self.compile(self.source[:start]+self.source[end:])
        self.assertNotIn('actionBufferFrames',f['moves'][0])

    def test_dynamic_damage_is_an_explicit_located_gap_and_never_accepted(self):
        _,_,report=self.compile(self.source.replace('42+8*2','var(21)*fvar(7)'))
        self.assertEqual('incomplete',report['status'])
        self.assertFalse(report['releaseAccepted'])
        self.assertTrue(any(g['file']=='sample.cns' and g['line']>0 and 'var(21)' in g['reason'] for g in report['gaps']))

    def test_unknown_controller_is_preserved_with_original_parameters(self):
        source=self.source+'\n[State 200, helper]\ntype=Helper\ntrigger1=time=3\nid=987\nstateno=900\n'
        _,_,report=self.compile(source)
        gap=next(g for g in report['gaps'] if 'helper' in g['reason'])
        self.assertIn('987',gap['expression'])
        self.assertIn('900',gap['expression'])

    def test_infinite_air_is_not_invented_as_one_tick(self):
        fighter,_,report=self.compile(air=self.air.replace('0, 2, 0, 0, 4','0, 2, 0, 0, -1'))
        self.assertEqual([],fighter['moves'])
        self.assertTrue(any('finite positive' in g['reason'] for g in report['gaps']))

    def test_alternative_boolean_routes_are_reported(self):
        _,_,report=self.compile(self.source.replace('trigger1 = ctrl','trigger2 = ctrl'))
        self.assertTrue(any('alternative trigger groups' in g['reason'] for g in report['gaps']))

    def test_optional_source_operators_are_never_silently_stripped(self):
        for text in ('D, DF, F, ~x','D, DF, F, $x','D, DF, F, z','/x'):
            with self.subTest(text=text), self.assertRaises(ValueError):command(text,self.policy['buttons'])
        charge=command('~30D, U, x',self.policy['buttons'])
        self.assertEqual(30,charge['chargeHoldFrames'])

    def test_compilation_does_not_mutate_authoring_policy(self):
        before=deepcopy(self.policy)
        self.compile()
        self.assertEqual(before,self.policy)

    def test_power_requirement_never_invents_a_deduction(self):
        _,_,report=self.compile(self.source.replace('trigger1 = ctrl','trigger1 = ctrl\ntriggerall = power >= 1000'))
        self.assertTrue(any('no inferred cost' in g['reason'] for g in report['gaps']))
        fighter,_,report=self.compile(self.source.replace('poweradd = 20','poweradd = -1000').replace('trigger1 = ctrl','trigger1 = ctrl\ntriggerall = power >= 1000'))
        self.assertEqual([],report['gaps'])
        self.assertEqual(1000,fighter['moves'][0]['powerCost'])

    def test_per_tick_actions_are_not_replaced_by_a_single_event(self):
        source=self.source+'\n[State 200, accel]\ntype=VelAdd\ntrigger1=1\nx=2\n'
        _,_,report=self.compile(source)
        self.assertTrue(any('per-tick' in g['reason'] for g in report['gaps']))

    def test_def_resolves_files_without_extracting_archive_paths(self):
        with tempfile.TemporaryDirectory() as directory:
            path=Path(directory)/'owned.zip'
            with zipfile.ZipFile(path,'w') as z:
                z.writestr('fighter/main.def','[Files]\ncmd=Moves.cmd\ncns=Core.cns\nanim=Main.air\nstcommon=common1.cns\n')
                z.writestr('fighter/Moves.cmd',self.source)
                z.writestr('fighter/Core.cns','[Velocity]\nwalk.fwd=2.5\n')
                z.writestr('fighter/Main.air',self.air)
            sources,air,gaps,meta=archive_inputs(path)
            self.assertEqual(self.air,air)
            self.assertEqual(2,len(sources))
            self.assertEqual('stcommon',gaps[0]['field'])
            self.assertIn('fighter/Moves.cmd',meta['memberSha256'])

    def test_known_movement_constants_convert_without_per_move_editing(self):
        fighter,_,report=self.compile(self.source+'\n[Velocity]\nwalk.fwd=2.5\nwalk.back=-1.75\njump.neu=0,-7\njump.fwd=3,-7\n[Movement]\nyaccel=.5\n')
        self.assertEqual([],report['gaps'])
        self.assertEqual({'numerator':5,'denominator':2},fighter['movement']['walkForwardSpeed'])
        self.assertEqual({'numerator':7,'denominator':1},fighter['movement']['highJumpInitialVelocity'])

    def test_timed_internal_transition_is_a_real_followup_without_a_new_input(self):
        second=self.source[self.source.index('[Statedef 200]'):].replace('200','201')
        source=self.source.replace('trigger1 = animtime = 0\nvalue = 0','trigger1 = time = 7\nvalue = 201')+'\n'+second
        fighter,_,report=self.compile(source,self.air+'\n'+self.air.replace('200','201'))
        self.assertEqual([],report['gaps'])
        self.assertEqual(2,len(fighter['moves']))
        self.assertEqual(7,fighter['moves'][0]['contactTransition']['whiffTick'])
        self.assertTrue(fighter['moves'][1]['isFollowUp'])
        self.assertEqual(0,fighter['moves'][1]['actionBufferFrames'])

    def test_input_cancel_uses_source_state_clock_and_real_confirmation(self):
        second=self.source[self.source.index('[Statedef 200]'):].replace('200','201')
        route='''\n[Statedef -1]
[State -1, follow]
type=ChangeState
triggerall=command="wave"
trigger1=stateno=200
trigger1=movehit
trigger1=time>=4
trigger1=time<=8
value=201
'''
        fighter,_,report=self.compile(self.source+route+second,self.air+'\n'+self.air.replace('200','201'))
        self.assertEqual([],report['gaps'])
        cancel,=fighter['moves'][0]['cancels']
        self.assertEqual((4,8),(cancel['windowFirstFrame'],cancel['windowLastFrame']))
        self.assertTrue(cancel['requiresHitConfirm'])
        self.assertFalse(cancel['allowWhiff'])
        self.assertEqual(fighter['moves'][0]['commandId'],fighter['moves'][1]['commandId'])

    def test_direct_projectile_generates_entity_timeline_and_sprite_reference(self):
        source=self.source.replace('type = HitDef','type = Projectile').replace('attr = S, SA','attr = S, SP')
        source=source.replace('pausetime = 2, 3','pausetime = 0, 3').replace('guard.pausetime = 1, 2','guard.pausetime = 0, 2')
        source=source.replace('damage = 42+8*2, 3','damage = 42+8*2, 3\nprojid=9\nprojanim=300\nprojremovetime=4\nvelocity=3,0\noffset=10,-20\nedgebound=40')
        air=self.air+'''\n[Begin Action 300]
Clsn1Default: 1
Clsn1[0] = -8,-8,8,8
0,0,0,0,2
0,1,0,0,2
'''
        self.policy['projectileMaxAlive']=8
        fighter,binding,report=self.compile(source,air)
        self.assertEqual([],report['gaps'])
        projectile,=fighter['moves'][0]['projectiles']
        self.assertEqual(3,len(projectile['timeline']['hitSpans']))
        self.assertTrue(projectile['timeline']['contactOnSpawnFrame'])
        self.assertEqual(1,projectile['timeline']['hitSpans'][0]['firstFrame'])
        self.assertEqual({'numerator':10,'denominator':1},projectile['hit']['offsetForward'])
        self.assertEqual({'numerator':20,'denominator':1},projectile['hit']['offsetUp'])
        self.assertEqual(300,binding['clips']['projectile_ImportedFixtureProjectile9']['action'])

    def test_config_dependent_power_defaults_are_not_invented_as_zero(self):
        source=self.source.replace('getpower = 30, 10\n','').replace('givepower = 12, 8\n','')
        _,_,report=self.compile(source)
        self.assertTrue(any('source game configuration' in g['reason'] for g in report['gaps']))
        self.policy['lifeToPowerMultipliers']={'attack':3,'getHit':2}
        fighter,_,report=self.compile(source)
        self.assertEqual([],report['gaps'])
        hit=fighter['moves'][0]['attacks'][0]
        self.assertEqual((174,87,116,58),(hit['getPowerHit'],hit['getPowerGuard'],hit['givePowerHit'],hit['givePowerGuard']))

    def test_missing_guard_speed_uses_source_zero_and_pull_is_reported(self):
        fighter,_,report=self.compile(self.source.replace('guard.velocity = -2\n',''))
        self.assertEqual([],report['gaps'])
        self.assertEqual({'numerator':0,'denominator':1},fighter['moves'][0]['attacks'][0]['blockKnockback'])
        _,_,report=self.compile(self.source.replace('ground.velocity = -3','ground.velocity = 3'))
        self.assertTrue(any('pull-motion' in g['reason'] for g in report['gaps']))

    def test_explicit_empty_hurtboxes_are_preserved_as_supported_data(self):
        fighter,_,report=self.compile(air=self.air.replace('Clsn2Default: 1\nClsn2[0] = -10, -60, 10, 0','Clsn2Default: 0'))
        self.assertEqual([],report['gaps'])
        self.assertEqual([[],[],[]],[span['boxes'] for span in fighter['moves'][0]['hurtboxTimeline']])

    def test_explicit_one_shot_persistence_maps_the_first_eligible_tick(self):
        source=self.source.replace('trigger1 = animelem = 2','trigger1 = time >= 3\npersistent = 0')
        fighter,_,report=self.compile(source)
        self.assertEqual([],report['gaps'])
        self.assertEqual(3,fighter['moves'][0]['startupFrames'])

    def test_checked_in_runtime_fixture_matches_current_compiler(self):
        fighter,binding,_=self.compile()
        for name,expected in [('fighter.json',fighter),('binding.json',binding)]:
            self.assertEqual(expected,json.loads((FIXTURE/'generated'/name).read_text(encoding='utf-8')))

    def test_advanced_runtime_documents_are_generated_by_the_same_compiler(self):
        from combat_fixtures import cases
        for case,source,air,policy in cases():
            fighter,binding,report=compile_character({'synthetic.cns':source},air,policy,'ImportedFixture','imported-fixture')
            self.assertEqual([],report['gaps'])
            for name,expected in [('fighter.json',fighter),('binding.json',binding)]:
                self.assertEqual(expected,json.loads((FIXTURE/'advanced'/case/name).read_text(encoding='utf-8')))

    def test_unsupported_projectile_pause_is_reported_instead_of_discarded(self):
        from combat_fixtures import cases
        _,source,air,policy=next(row for row in cases() if row[0]=='projectile')
        source=source.replace('pausetime = 0, 3','pausetime = 1, 3')
        _,_,report=compile_character({'synthetic.cns':source},air,policy,'ImportedFixture','imported-fixture')
        self.assertTrue(any('zero attacker pause' in g['reason'] for g in report['gaps']))

    def test_distinct_spawn_box_is_reported_without_shifting_the_entity_clock(self):
        from combat_fixtures import cases
        _,source,air,policy=next(row for row in cases() if row[0]=='projectile')
        air=air.replace('0,0,0,0,2\n0,1,0,0,2','0,0,0,0,1\nClsn1: 1\nClsn1[0]=-9,-9,9,9\n0,1,0,0,3')
        _,_,report=compile_character({'synthetic.cns':source},air,policy,'ImportedFixture','imported-fixture')
        self.assertTrue(any('spawn/age-one' in g['reason'] for g in report['gaps']))


if __name__=='__main__':unittest.main()
