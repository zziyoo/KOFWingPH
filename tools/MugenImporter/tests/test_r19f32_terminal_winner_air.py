"""A literal terminal AIR -1 is not finite-loop expiry or an invented source exit."""
import unittest
from test_r19f31_winner_root import RAW, compile_event
from test_r19f23_component_closure import FIX

CASE=FIX.parent/'r19-f32'
AIR=(FIX/'lantern.air').read_text()+'\n'+(CASE/'winner.air').read_text()


class WinnerTerminalAirTests(unittest.TestCase):
    def test_hold_terminal_element_and_keep_existing_stage_exit(self):
        f,b,r=compile_event(RAW,air=AIR)
        self.assertFalse(r['gaps'],r['gaps'])
        p=r['sourceObjectPlan']
        tracks=p['winnerRootBranches']
        self.assertEqual([('fallback',3,True),('left',3,True),('right',5,None)],
                         [(t['branch'],t['totalFrames'],t.get('terminalHold')) for t in tracks])
        self.assertEqual([[0,2]]*3,[t['frameStarts'] for t in tracks])
        rules=[s for s in p['spawnRules'] if s['phase']=='WinnerOutro']
        self.assertEqual([(5,2,12)]*3,[(s['winnerTick'],s['winnerAnimElem'],s['winnerDuration']) for s in rules])
        self.assertEqual(12,r['winnerOutroLifecycle']['duration'])
        self.assertFalse(r['winnerOutroLifecycle']['nativeMugenParity'])
        self.assertEqual([410,411],r['installedInFighter'])
        self.assertFalse(b['clips']['sourceWinnerRoot_3116']['loop'])
        self.assertTrue(all('terminalHold' not in d for d in p['definitions']))

    def test_prefix_time_moves_terminal_onset_and_its_literal_helper(self):
        _,_,r=compile_event(RAW,air=AIR.replace('1800,4,0,0,2','1800,4,0,0,4'))
        self.assertFalse(r['gaps'],r['gaps'])
        p=r['sourceObjectPlan'];t=p['winnerRootBranches'][0]
        self.assertEqual((True,5,[0,4]),(t['terminalHold'],t['totalFrames'],t['frameStarts']))
        fallback,=[v for v in p['spawnRules'] if v.get('winnerBranch')=='fallback']
        self.assertEqual((7,2),(fallback['winnerTick'],fallback['winnerAnimElem']))

    def test_unsupported_durations_or_native_exits_never_guess(self):
        bad=[
            ('negative other than -1',RAW,AIR.replace('1800,4,1,0,-1','1800,4,1,0,-2')),
            ('nonterminal negative with finite tail',RAW,AIR.replace('1800,4,0,0,2','1800,4,0,0,-1').replace('1800,4,1,0,-1','1800,4,1,0,2')),
            ('two indefinite elements',RAW,AIR.replace('1800,4,0,0,2','1800,4,0,0,-1')),
            ('terminal-only source',RAW,AIR.replace('1800,4,0,0,2\n','')),
            ('zero prefix',RAW,AIR.replace('1800,4,0,0,2','1800,4,0,0,0')),
            ('explicit loop',RAW,AIR.replace('[Begin Action 3116]','[Begin Action 3116]\nLoopStart')),
            ('missing terminal sprite',RAW,AIR.replace('1800,4,1,0,-1','1800,99,1,0,-1')),
            ('visually blank terminal',RAW,AIR.replace('1800,4,1,0,-1','-1,4,1,0,-1')),
            ('exit before shown',RAW.replace('trigger1=time=12','trigger1=time=5'),AIR),
            ('no actual phase exit',RAW.replace('type=ChangeState','type=Null',1),AIR),
            ('phase waits for infinite AIR expiry',RAW.replace('trigger1=time=12','trigger1=AnimTime=0'),AIR),
            ('native win-time predicate',RAW.replace('trigger1=time=12','trigger1=WinTime>=12'),AIR),
            ('native root helper gate',RAW.replace('trigger1=time=12','trigger1=Helper(8100),var(16)>0'),AIR),
        ]
        for label,source,air in bad:
            with self.subTest(label=label):
                f,_,r=compile_event(source,air=air)
                self.assertTrue(r['gaps'],label)
                self.assertNotIn('sourceObjectPlan',r)
                self.assertFalse(f['moves'])

    def test_f31_finite_tracks_still_do_not_get_a_terminal_mode(self):
        from test_r19f31_winner_root import AIR as FINITE_AIR
        _,_,r=compile_event(RAW,air=FINITE_AIR)
        self.assertFalse(r['gaps'],r['gaps'])
        for track in r['sourceObjectPlan']['winnerRootBranches']:
            self.assertNotIn('terminalHold',track)
            self.assertEqual((5,[0,2]),(track['totalFrames'],track['frameStarts']))

    def test_unified_archive_retains_negative_air_and_rejects_a_guessed_exit(self):
        import importlib.util
        import json
        import sys
        import tempfile
        from pathlib import Path
        from unittest.mock import patch
        from test_r19f23_component_closure import fixture

        path=FIX.parents[2]/'tools/R19F/winner_outro_acceptance.py'
        with patch.dict(sys.modules,{'component_acceptance':fixture}):
            spec=importlib.util.spec_from_file_location('winner_f32_fixture_cli',path)
            cli=importlib.util.module_from_spec(spec)
            spec.loader.exec_module(cli)
        with tempfile.TemporaryDirectory() as directory:
            out=cli.generate(Path(directory)/'held',terminal_root=True)
            manifest=json.loads((out/'visual/manifest.json').read_text())
            a,=[a for a in manifest['actions'] if a['action']==3116]
            self.assertEqual([2,-1],[f['time'] for f in a['frames']])
            self.assertIsNone(a['loop_start'])
            r=json.loads((out/'import-report.json').read_text())
            self.assertEqual(12,r['winnerOutroLifecycle']['duration'])
            self.assertTrue(all(component['finalLinked'] for component in r['objectComponents']['components']))

            out,r=cli.run_import(Path(directory)/'guess',terminal_root=True,
                winner_source=RAW.replace('trigger1=time=12','trigger1=AnimTime=0'))
            self.assertTrue(any('literal time' in g['reason'] for g in r['gaps']),r['gaps'])
            self.assertFalse((out/'source-object-plan.json').exists())
            self.assertFalse(json.loads((out/'fighter.json').read_text())['moves'])
