import json,os,unittest
from pathlib import Path
from mugen_importer.action_profile import compile_action_profile
from mugen_importer.combat import archive_inputs

ROOT=Path(__file__).resolve().parents[3]
FIXTURE=ROOT/'tests/fixtures/combat-import'

def profile(command):
    return {'name':'owned-combat','entryCommand':command,'entryContext':
        {'command':command,'ctrl':1,'statetype':'S','stateno':0},'stableContext':{},
        'initialVariables':{'var(0)':0,'var(1)':0},'terminalStates':{'0':'Standing'}}

class CombatActionTests(unittest.TestCase):
    def setUp(self):
        self.policy=json.loads((ROOT/'tests/fixtures/generic-import/policy.json').read_text())

    def compile(self,name='a',source=None):
        entry={'a':'jab','b':'strike','c':'double','d':'run'}[name]
        declared=profile(entry)
        if name=='d':declared['maximumFrames']=60
        return compile_action_profile({'owned.cns':source or (FIXTURE/f'owned-{name}.cns').read_text()},
            (FIXTURE/f'owned-{name}.air').read_text(),self.policy,declared,
            {'a':73,'b':819,'c':88,'d':77}[name],'OwnedAttack','owned-attack')

    def test_two_original_source_structures_generate_native_attacks_and_runtime_conditions(self):
        for name,want in [('a',(2,3,4,29,12)),('b',(2,3,3,37,15))]:
            with self.subTest(name=name):
                f,b,r=self.compile(name)
                self.assertEqual([],r['gaps'])
                m,=f['moves']
                self.assertEqual(want[:3],(m['startupFrames'],m['activeFrames'],m['recoveryFrames']))
                self.assertEqual(want[3:],(m['attacks'][0]['damage'],m['attacks'][0]['hitstunFrames']))
                self.assertEqual(11,m['actionBufferFrames'])
                self.assertEqual('attacking',r['actionType'])
                self.assertIn('movehit' if name=='a' else 'moveguarded',json.dumps(m['sourceProgram']))
                self.assertEqual(5,r['mappedBodyControllers'])

    def test_unsupported_controller_dynamic_float_or_missing_exit_cannot_become_complete(self):
        original=(FIXTURE/'owned-a.cns').read_text()
        for source in (original.replace('type=VarAdd','type=Helper'),
                       original.replace('var(0)=1\npersistent=0\nignorehitpause=1','var(0)=movehit+0.5\npersistent=0\nignorehitpause=1'),
                       original.replace('var(0)=1\npersistent=0\nignorehitpause=1','var(0)=movehit**2\npersistent=0\nignorehitpause=1'),
                       original.replace('[State 73, end]','[State 73, repeated paused sound]\ntype=PlaySnd\ntrigger1=movehit=1\nvalue=s0,0\nignorehitpause=1\n[State 73, end]'),
                       original.replace('trigger1=AnimTime=0','trigger1=movehit')):
            f,_,r=self.compile(source=source)
            self.assertTrue(r['gaps']);self.assertEqual([],f['moves'])

    def test_character_and_state_renumbering_do_not_select_a_special_converter(self):
        src=(FIXTURE/'owned-a.cns').read_text().replace('73','947')
        f,_,r=compile_action_profile({'other.cns':src},(FIXTURE/'owned-a.air').read_text(),
            self.policy,profile('jab'),947,'Renumbered','renumbered')
        self.assertEqual([],r['gaps']);self.assertEqual(29,f['moves'][0]['attacks'][0]['damage'])

    def test_entry_posture_is_not_inferred_from_the_destination_statedef(self):
        source=(FIXTURE/'owned-a.cns').read_text().replace('type=S\nmovetype=A','type=C\nmovetype=A').replace('attr=S, NA','attr=C, NA')
        f,_,r=self.compile(source=source)
        self.assertEqual([],r['gaps'])
        self.assertEqual('Standing',f['moves'][0]['allowedFrom'])
        self.assertEqual('C',f['moves'][0]['sourceProgram']['initialStateType'])

    def test_reviewed_invalid_arity_types_and_hitdef_fields_never_claim_complete(self):
        original=(FIXTURE/'owned-a.cns').read_text()
        changes=[('time=0','1/time'),('time=0','movetype+1'),('time=0','time+2147483647=0'),('time=0','movereversed=2'),
            ('time=0','floor(time,var(1):=3)=0'),('time=0','animelemtime(2,var(1):=3)=0'),
            ('time=0','"A"'),
            ('attr=S, NA','attr=INVALID, NA'),('damage=20+9,3','damage=20+9,3\nyaccel=bogus\nair.hittime=77')]
        for old,new in changes:
            with self.subTest(expression=new):
                f,_,r=self.compile(source=original.replace(old,new,1))
                self.assertTrue(r['gaps']);self.assertEqual([],f['moves'])

    def test_terminal_sound_cannot_be_lost_when_native_action_is_cleared(self):
        source=(FIXTURE/'owned-a.cns').read_text().replace('[State 73, end]',
            '[State 73, final sound]\ntype=PlaySnd\ntrigger1=AnimTime=0\nvalue=s0,0\n[State 73, end]')
        f,_,r=self.compile(source=source)
        self.assertTrue(r['gaps']);self.assertEqual([],f['moves'])

    def test_air_geometry_changes_generate_changed_attacks_without_move_parameter_copying(self):
        air=(FIXTURE/'owned-a.air').read_text().replace('4,-88,59,-73','9,-84,67,-66')
        f,_,r=compile_action_profile({'owned.cns':(FIXTURE/'owned-a.cns').read_text()},air,self.policy,profile('jab'),73,'ChangedBoxes','changed-boxes')
        self.assertFalse(r['gaps']);a=f['moves'][0]['attacks'][0]
        self.assertEqual({'numerator':38,'denominator':1},a['offsetForward'])
        self.assertEqual({'numerator':75,'denominator':1},a['offsetUp'])
        self.assertEqual({'numerator':29,'denominator':1},a['halfWidth'])
        self.assertEqual({'numerator':9,'denominator':1},a['halfHeight'])

    def test_rearmed_hitdef_keeps_one_contact_group_instead_of_being_rejected(self):
        # R19-E4: 可重新发动的 HitDef 不再被整体拒绝——同一接触组在同一攻击实例内
        # 只结算一次，重新发动由接触纪元区分，不再靠「拒绝转换」来避免重复伤害。
        original=(FIXTURE/'owned-a.cns').read_text()
        source=original.replace('trigger1=AnimElem=2','trigger1=time>=2').replace('var(0)=1\npersistent=0\nignorehitpause=1','var(1)=1\npersistent=0\nignorehitpause=1')
        f,_,r=self.compile(source=source)
        self.assertEqual([],r['gaps'])
        m,=f['moves']
        self.assertEqual({1},{a['contactGroup'] for a in m['attacks']})

    def test_multiple_hitdef_payloads_use_distinct_contact_groups_and_windows(self):
        # R19-E4: 两个 HitDef 载荷 → 两个独立接触组，各自按自己的触发窗口生效。
        f,_,r=self.compile(name='c')
        self.assertEqual([],r['gaps'])
        m,=f['moves']
        groups=sorted({a['contactGroup'] for a in m['attacks']})
        self.assertEqual([1,2],groups)
        # 第一段只在 elem2 生效，第二段只在 elem4 生效：接触组不得共用同一段。
        first=[a['firstActiveFrame'] for a in m['attacks'] if a['contactGroup']==1]
        second_frames=[a['firstActiveFrame'] for a in m['attacks'] if a['contactGroup']==2]
        self.assertTrue(first);self.assertTrue(second_frames)
        self.assertEqual(set(),set(first)&set(second_frames))
        self.assertEqual([11,11,11],[a['damage'] for a in m['attacks'] if a['contactGroup']==1])
        self.assertEqual([13,13,13],[a['damage'] for a in m['attacks'] if a['contactGroup']==2])

    def test_a_payload_without_a_reachable_contact_window_is_reported_not_hidden(self):
        original=(FIXTURE/'owned-a.cns').read_text()
        second=('[State 73, second payload]\ntype=HitDef\ntriggerall=var(0)=1\ntrigger1=AnimElem=3\n'
            'attr=S, NA\ndamage=20+9,3\nguardflag=MA\nhitflag=MAF\npausetime=2,3\nguard.pausetime=1,2\n'
            'ground.hittime=12\nguard.hittime=8\nground.velocity=-3\nguard.velocity=-2\ngetpower=30,10\ngivepower=12,8\n')
        source=original.replace('[State 73, confirmed]',second+'[State 73, confirmed]')
        f,_,r=self.compile(source=source)
        self.assertTrue(r['gaps'])
        self.assertEqual([],f['moves'])

    def test_looping_movement_action_compiles_with_source_velocity_and_input_exit(self):
        # R19-E1: 循环移动动作——循环片段、源速度、指令终止，三者必须同时可见。
        f,b,r=self.compile(name='d')
        self.assertEqual([],r['gaps'])
        self.assertEqual('movement',r['actionType'])
        m,=f['moves']
        # 循环动画：片段显式 loop，预算独立声明，不改写成固定帧数的非循环动作。
        self.assertTrue(b['clips']['source_77']['loop'])
        self.assertEqual(60,m['startupFrames']+m['activeFrames']+m['recoveryFrames'])
        program=m['sourceProgram']
        self.assertEqual('S',program['initialPhysics'])
        self.assertEqual({'x':0,'y':0},program['initialVelocity'])
        velset=[c for c in program['controllers'] if c['kind']=='velset'][0]
        # 源速度是精确定点原始值：3 世界单位 = 3 * 65536。
        self.assertEqual('196608',velset['values']['x']['value'])
        terminal=[c for c in program['controllers'] if c['kind']=='terminal'][0]
        self.assertIn('holdfwd',json.dumps(terminal['condition']))

    def test_a_finite_movement_animation_is_never_turned_into_a_loop(self):
        air=(FIXTURE/'owned-d.air').read_text().replace('LoopStart\n','')
        f,_,r=compile_action_profile({'owned.cns':(FIXTURE/'owned-d.cns').read_text()},air,self.policy,
            profile('double'),77,'OwnedD','owned-d')
        self.assertTrue(r['gaps']);self.assertEqual([],f['moves'])

    def test_move_hit_reset_becomes_a_contact_epoch_controller(self):
        original=(FIXTURE/'owned-a.cns').read_text()
        source=original.replace('[State 73, confirmed]',
            '[State 73, reset]\ntype=MoveHitReset\ntrigger1=AnimElem=3\n[State 73, confirmed]')
        f,_,r=self.compile(source=source)
        self.assertEqual([],r['gaps'])
        program=f['moves'][0]['sourceProgram']
        kinds=[c['kind'] for c in program['controllers']]
        self.assertIn('movehitreset',kinds)

    @unittest.skipUnless(os.environ.get('NEWKOF_TERRY_AUDIT'),'authorized archive required')
    def test_real_ordinary_attack_is_generated_from_source_not_existing_move(self):
        sources,air,missing,_=archive_inputs(Path(os.environ['NEWKOF_TERRY_AUDIT'])/'local-mugen/terry.zip','Terry-KOF98.def')
        self.assertFalse(missing)
        p=profile('x');p['stableContext']={'var(59)':0,'ishelper':0,'roundstate':2,'var(2)':0,
            'var(12)':0,'var(6)':0,'var(21)':0,'fvar(7)':1,'fvar(8)':1,'var(40)':0,
            'fvar(15)':0,'fvar(12)':1,'fvar(16)':1}
        p['initialVariables']={'var(28)':0,'fvar(10)':0,'fvar(13)':0}
        p['externalConstants']={'helper(40000),var(0)':0,'helper(99999),var(0)':0}
        p['entryContext'].update({f'animelemtime({i})':-(i-1)*6 for i in range(1,9)})
        # Explicit public NewKOF feedback and launch rules, no hand-authored move parameters.
        self.policy['publicFeedbackAdapter']='NewKOF';self.policy['publicAirHitAdapter']={'knockdownFrames':1,'wakeupFrames':0}
        f,b,r=compile_action_profile(sources,air,self.policy,p,200,'RealAttack','terry98-mvp-d-mode2')
        self.assertEqual([],r['gaps'])
        m,=f['moves']
        self.assertEqual((3,4,5),(m['startupFrames'],m['activeFrames'],m['recoveryFrames']))
        self.assertEqual(7,m['attacks'][0]['damage']);self.assertEqual(9,m['attacks'][0]['hitstunFrames'])
        self.assertEqual(8,r['mappedBodyControllers'])
        self.assertEqual(11,m['actionBufferFrames'])

if __name__=='__main__':unittest.main()
