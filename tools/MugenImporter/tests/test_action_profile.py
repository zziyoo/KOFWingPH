from copy import deepcopy
import json
from pathlib import Path
import os
import unittest

from mugen_importer.action_profile import compile_action_profile
from mugen_importer.combat import archive_inputs

FIXTURE=Path(__file__).resolve().parents[3]/'tests/fixtures/generic-import'


class ActionProfileTests(unittest.TestCase):
    def setUp(self):
        self.source='''[Command]
name="start"
command=s
time=1
[Statedef -1]
[State -1, entry]
type=ChangeState
triggerall=command="start"
triggerall=statetype!=A
trigger1=ctrl
value=713
[Statedef 713]
type=S
movetype=I
physics=N
anim=62
ctrl=0
velset=0,0
sprpriority=2
facep2=1
[State 713, control]
type=CtrlSet
trigger1=time>=5
value=1
[State 713, sound]
type=PlaySnd
trigger1=AnimElem=2
value=s10,9
channel=10
[State 713, finish]
type=ChangeState
trigger1=AnimTime=0
value=0
ctrl=1
'''
        self.air='[Begin Action 62]\nClsn2Default:1\nClsn2[0]=-10,-60,10,0\n0,0,0,0,4\n0,1,0,0,8\n'
        self.policy=json.loads((FIXTURE/'policy.json').read_text(encoding='utf-8'))
        self.policy['buttons']['s']='Taunt'
        self.profile={'name':'human-neutral-test','entryCommand':'start','entryContext':
            {'command':'start','ctrl':1,'statetype':'S','stateno':0},
            'stableContext':{},'terminalStates':{'0':'Standing'}}

    def compile(self,source=None):
        return compile_action_profile({'owned.cns':source or self.source},self.air,self.policy,
                                      self.profile,713,'RealAction','real-action')

    def test_all_source_controllers_map_to_formal_fields_without_manual_frames(self):
        f,b,r=self.compile()
        self.assertEqual([],r['gaps'])
        self.assertEqual('complete-in-profile-pending-runtime-validation',r['status'])
        m,=f['moves']
        self.assertEqual((0,0,12),(m['startupFrames'],m['activeFrames'],m['recoveryFrames']))
        self.assertEqual(5,m['controlReturnsAt'])
        self.assertNotIn('actionBufferFrames',m)
        self.assertEqual(2,b['clips']['source_713']['layer'])
        sound,=b['moveSounds'][m['moveId']]
        self.assertEqual((4,10,'10,9'),(sound['tick'],sound['channel'],sound['original']))
        self.assertEqual(3,r['mappedBodyControllers'])
        self.assertEqual(1,r['entryRoutesMatched'])
        self.assertEqual(2,r['dependencyCoverage']['resolved'])
        self.assertFalse(r['releaseAccepted'])

    def test_renumbering_or_character_name_does_not_choose_a_special_converter(self):
        f,_,_=compile_action_profile({'other.cns':self.source.replace('713','819')},
            self.air,self.policy,self.profile,819,'OtherFighter','other-fighter')
        self.assertEqual(5,f['moves'][0]['controlReturnsAt'])
        self.assertEqual(12,f['moves'][0]['recoveryFrames'])

    def test_unknown_variable_or_active_controller_prevents_complete_output(self):
        for source in (self.source.replace('time>=5','time>=var(99)'),
                       self.source+'\n[State 713, unknown]\ntype=Helper\ntrigger1=1\n'):
            with self.subTest(source=source):
                f,_,r=self.compile(source)
                self.assertEqual('unsupported',r['status'])
                self.assertTrue(r['gaps'])
                self.assertEqual([],f['moves'])

    def test_source_domain_and_entry_are_required_not_invented(self):
        before=deepcopy(self.policy)
        self.profile['entryContext']['command']='not-start'
        f,_,r=self.compile()
        self.assertEqual([],f['moves'])
        self.assertEqual('unsupported',r['status'])
        self.assertEqual(before,self.policy)

    def test_control_revocation_and_unresolved_transition_are_rejected(self):
        for suffix in ('\n[State 713, lock]\ntype=CtrlSet\ntrigger1=time=7\nvalue=0\n',
                       '\n[State 713, extra]\ntype=ChangeState\ntrigger1=time=7\nvalue=714\n'):
            f,_,r=self.compile(self.source+suffix)
            self.assertEqual([],f['moves'])
            self.assertTrue(r['gaps'])

    def test_unmapped_air_directives_or_blending_are_not_silently_lost(self):
        for air in (self.air+'Interpolate Offset\n',self.air.replace('0,0,0,0,4','0,0,0,0,4,,A')):
            f,_,r=compile_action_profile({'owned.cns':self.source},air,self.policy,self.profile,713,'RealAction','real-action')
            self.assertEqual([],f['moves'])
            self.assertTrue(r['gaps'])

    def test_authorized_audio_identity_map_overrides_visual_folder_and_missing_ids_fail(self):
        self.policy['soundResources']={'10,9':'res://data/audio/owned/voice.wav'}
        f,b,r=self.compile()
        self.assertEqual('res://data/audio/owned/voice.wav',b['moveSounds'][f['moves'][0]['moveId']][0]['sound'])
        self.policy['soundResources']={}
        f,_,r=self.compile()
        self.assertEqual([],f['moves'])
        self.assertTrue(r['gaps'])

    def test_source_integer_semantics_cannot_invent_control_unlock(self):
        source=self.source.replace('value=1\n[State 713, sound]','value=3/2*2-2\n[State 713, sound]')
        f,_,r=self.compile(source)
        self.assertEqual([],f['moves'])
        self.assertEqual('unsupported',r['status'])

    def test_terminal_only_unlock_is_reported_as_unsupported_by_current_runtime_contract(self):
        source=self.source.replace('trigger1=time>=5','trigger1=0')
        f,_,r=self.compile(source)
        self.assertEqual([],f['moves'])
        self.assertTrue(r['gaps'])

    def test_silent_action_has_no_empty_sound_list_rejected_by_runtime(self):
        first=self.source.index('[State 713, sound]');last=self.source.index('[State 713, finish]')
        f,b,r=self.compile(self.source[:first]+self.source[last:])
        self.assertEqual([],r['gaps'])
        self.assertNotIn(f['moves'][0]['moveId'],b['moveSounds'])

    def test_cmd_remap_default_latch_and_sequential_buttons_fail_closed(self):
        for prefix in ('[Remap]\ns=x\n','[Defaults]\ncommand.buffer.time=4\n'):
            f,_,r=self.compile(prefix+self.source)
            self.assertEqual([],f['moves'])
            self.assertTrue(r['gaps'])
        self.policy['buttons']['x']='LightPunch'
        f,_,r=self.compile(self.source.replace('command=s\n','command=s,x\n'))
        self.assertEqual([],f['moves'])
        self.assertTrue(r['gaps'])

    def test_cmd_default_time_is_preserved_when_selected_definition_omits_it(self):
        f,_,r=self.compile('[Defaults]\ncommand.time=7\n'+self.source.replace('time=1\n',''))
        self.assertEqual([],r['gaps'])
        self.assertEqual(7,f['commands'][0]['maxSequenceFrames'])

    def test_automatic_or_unrelated_entry_cannot_be_replaced_by_a_start_button(self):
        for condition in ('1','command!="other"'):
            f,_,r=self.compile(self.source.replace('command="start"',condition))
            self.assertEqual([],f['moves'])
            self.assertTrue(r['gaps'])


@unittest.skipUnless(os.environ.get('NEWKOF_TERRY_AUDIT'),'requires authorized real archive')
class RealSourceActionTests(unittest.TestCase):
    def test_real_source_taunt_is_complete_only_in_explicit_human_neutral_profile(self):
        src,air,missing,_=archive_inputs(Path(os.environ['NEWKOF_TERRY_AUDIT'])/'local-mugen/terry.zip','Terry-KOF98.def')
        policy=json.loads((FIXTURE/'policy.json').read_text(encoding='utf-8'))
        policy['buttons']['s']='Taunt'
        profile={'name':'human-active-round-neutral','entryCommand':'start',
            'entryContext':{'command':'start','ctrl':1,'statetype':'S','stateno':0,'var(2)':0},
            'stableContext':{'var(59)':0,'ishelper':0,'roundstate':2,'winko':0},
            'terminalStates':{'0':'Standing'}}
        f,b,r=compile_action_profile(src,air,policy,profile,160,'RealTaunt','real-taunt')
        self.assertEqual([],missing)
        self.assertEqual([],r['gaps'])
        move,=f['moves']
        self.assertEqual(53,move['recoveryFrames'])
        self.assertEqual(33,move['controlReturnsAt'])
        self.assertEqual([],move['attacks'])
        self.assertEqual(3,r['mappedBodyControllers'])
        self.assertEqual(3,r['excludedEntryRoutes'])
        self.assertEqual('partial',r['wholeCharacterStatus'])


if __name__=='__main__':unittest.main()
