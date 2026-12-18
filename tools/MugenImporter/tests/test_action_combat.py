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
        return compile_action_profile({'owned.cns':source or (FIXTURE/f'owned-{name}.cns').read_text()},
            (FIXTURE/f'owned-{name}.air').read_text(),self.policy,profile('jab' if name=='a' else 'strike'),
            73 if name=='a' else 819,'OwnedAttack','owned-attack')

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

    def test_rearmed_hitdef_is_not_reported_complete_with_a_single_native_contact_group(self):
        original=(FIXTURE/'owned-a.cns').read_text()
        source=original.replace('trigger1=AnimElem=2','trigger1=time>=2').replace('var(0)=1\npersistent=0\nignorehitpause=1','var(1)=1\npersistent=0\nignorehitpause=1')
        f,_,r=self.compile(source=source)
        self.assertTrue(r['gaps']);self.assertEqual([],f['moves'])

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
