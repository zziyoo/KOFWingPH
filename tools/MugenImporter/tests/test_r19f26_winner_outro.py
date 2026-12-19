"""Only a source-authored, noninteractive NewKOF post-KO event can supply this phase."""
import json
import unittest
from test_r19f23_component_closure import FIX, fixture
from mugen_importer.combat import SourceInputs, compile_character

CASE=FIX.parent/'r19-f26'
RAW=(CASE/'winner.cns').read_text()
BASE=(FIX/'lantern.cns').read_text()
AIR=(FIX/'lantern.air').read_text()+(CASE/'winner.air').read_text()


def compile_event(source=RAW, base=BASE, air=AIR):
    return compile_character(SourceInputs({'lantern.cns':base,'winner.cns':source},
        info={'mugenversion':'1.0','localcoord':'320,240'},sprite_source=('lantern.sff',fixture.sff())),
        air,json.loads((FIX/'policy.json').read_text()),'LanternPilot','lantern-outro',
        source_domain=json.loads((FIX/'domain.json').read_text()))


class WinnerOutroTests(unittest.TestCase):
    def test_source_event_clock_space_assets_and_exit_not_a_move_or_cmd(self):
        f,b,r=compile_event()
        self.assertEqual([],r['gaps'])
        rules=r['sourceObjectPlan']['spawnRules']
        winner,=[s for s in rules if s['phase']=='WinnerOutro']
        self.assertEqual({'targetDefinitionId':'object-83-732','phase':'WinnerOutro','winnerTick':2,
            'winnerDuration':10,'space':{'basis':'Parent','x':11,'y':-9},
            'pauseClock':{'pauseMoveTime':0,'superMoveTime':0}},winner)
        self.assertEqual([410,411],r['installedInFighter'])
        self.assertEqual(2,len(f['moves']))
        self.assertIn('sourceObject_2216',b['clips'])
        row,=[row for row in r['objectComponents']['components'] if 732 in row['states']]
        self.assertTrue(row['finalLinked'],row)
        receipt=r['winnerOutroLifecycle']
        self.assertEqual((731,10,False),(receipt['sourceState'],receipt['duration'],receipt['nativeMugenParity']))
        self.assertEqual(('winner.cns','winner.cns'),(receipt['declaration']['file'],receipt['exit']['file']))
        self.assertNotIn(731,r['phaseCoverage']['finalLinked']['root'])

    def test_arbitrary_ids_and_shifted_source_timing(self):
        _,_,r=compile_event(RAW.replace('731','4100').replace('732','4101').replace('time=2','time=0').replace('time=10','time=8'))
        self.assertFalse(r['gaps'],r['gaps'])
        rule,=[s for s in r['sourceObjectPlan']['spawnRules'] if s['phase']=='WinnerOutro']
        self.assertEqual((0,8,'object-83-4101'),(rule['winnerTick'],rule['winnerDuration'],rule['targetDefinitionId']))

    def test_unproved_event_or_side_effects_never_emit_sidecar(self):
        bad=[
            ('no event', RAW.replace('[NewKOF.WinnerOutro.v1]\nentry = 731','')),
            ('other version',RAW.replace('Outro.v1','Outro.v2')),
            ('duplicate declaration',RAW.replace('[Statedef 731]', '[NewKOF.WinnerOutro.v1]\nentry=731\n[Statedef 731]')),
            ('dynamic entry',RAW.replace('entry = 731','entry = var(1)')),
            ('no neutral-owner animation adapter',RAW.replace('physics=N','physics=N\nanim=9000',1)),
            ('dynamic birth',RAW.replace('time=2','numhelper(83)=0')),
            ('dynamic placement',RAW.replace('11,-9','var(4),-9')),
            ('out-of-window',RAW.replace('time=2','time=10')),
            ('unbounded time',RAW.replace('time=10','time=121')),
            ('non-zero clock',RAW.replace('pausemovetime=0','pausemovetime=1')),
            ('exit side-effect',RAW.replace('ctrl=1','ctrl=0')),
            ('body mutates root',RAW.replace('type=DestroySelf','type=ParentVarSet\nv=1\nvalue=2\n[State 732, later]\ntype=DestroySelf')),
            ('body never finishes before cleanup',RAW.replace('time=2','time=9')),
            ('winner entry exposed to CMD',RAW+ '\n[Statedef -1]\n[State -1, illegal]\ntype=ChangeState\ntrigger1=ctrl && command="release lantern"\nvalue=731\n'),
            ('mixed source IDs',RAW.replace('id=83','id=76')),
        ]
        for reason,source in bad:
            with self.subTest(reason=reason):
                f,_,r=compile_event(source)
                self.assertTrue(r['gaps'],reason)
                self.assertNotIn('sourceObjectPlan',r)
                self.assertFalse(f['moves'])

    def test_do_not_link_battle_helper_reads_to_future_winner_only_instance(self):
        for operand in ('numhelper(83)','numhelper((83))','(helper(83),stateno)'):
            with self.subTest(operand=operand):
                _,_,r=compile_event(base=BASE.replace('pausetime=2,3','pausetime='+operand+',3',1))
                self.assertTrue(any('winner' in g['reason'] and 'read' in g['reason'] for g in r['gaps']),r['gaps'])
                self.assertNotIn('sourceObjectPlan',r)

    def test_missing_assets_do_not_leave_a_certified_winner_or_sidecar(self):
        _,_,r=compile_event(air=AIR.replace('[Begin Action 2216]\n1800,2','[Begin Action 2216]\n1800,999'))
        self.assertTrue(any('winner' in g['reason'] and 'sprite' in g['reason'] for g in r['gaps']),r['gaps'])
        self.assertNotIn('sourceObjectPlan',r)
        self.assertFalse(r['winnerOutroLifecycle']['finalLinked'])

    def test_unified_cli_roundtrips_real_archive_and_refuses_negative(self):
        import importlib.util,sys,tempfile
        from pathlib import Path
        from unittest.mock import patch
        tools=FIX.parents[2]/'tools/R19F'
        with patch.dict(sys.modules,{'component_acceptance':fixture}):
            spec=importlib.util.spec_from_file_location('winner_fixture_cli',tools/'winner_outro_acceptance.py')
            cli=importlib.util.module_from_spec(spec);spec.loader.exec_module(cli)
        with tempfile.TemporaryDirectory() as directory:
            self.assertTrue((cli.generate(Path(directory)/'positive')/'source-object-plan.json').is_file())
            dest,r=cli.run_import(Path(directory)/'negative',winner_source=RAW.replace('time=2','time=10'))
            self.assertTrue(any('winner' in g['reason'] for g in r['gaps']))
            self.assertFalse((dest/'source-object-plan.json').exists())
            self.assertFalse(json.loads((dest/'fighter.json').read_text())['moves'])

    def test_missing_def_member_revokes_previously_proved_event(self):
        from mugen_importer.combat import apply_archive_gaps
        f,b,r=compile_event()
        apply_archive_gaps(f,b,r,[{'field':'st','reason':'missing real DEF dependency'}])
        self.assertNotIn('sourceObjectPlan',r)
        self.assertFalse(r['winnerOutroLifecycle']['finalLinked'])
