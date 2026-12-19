"""An authored wait reads one actual preexisting same-owner helper, not a delay."""
import unittest
from test_r19f23_component_closure import FIX
from test_r19f31_winner_root import compile_event

CASE=FIX.parent/'r19-f33'
RAW=(CASE/'winner.cns').read_text()
AIR=(FIX/'lantern.air').read_text()+'\n'+(CASE/'winner.air').read_text()

class SourceWinnerWaitTests(unittest.TestCase):
    def test_real_global_creator_winko_state_and_terminal_gate(self):
        f,b,r=compile_event(RAW,air=AIR)
        self.assertFalse(r['gaps'],r['gaps'])
        plan=r['sourceObjectPlan']
        self.assertEqual({'sourceId':93},plan['winnerWaitFor'])
        d,=[d for d in plan['definitions'] if d['sourceId']==93]
        self.assertEqual(('Persistent',750,751),(d['lifetime'],d['program']['state'],d['states'][0]['program']['state']))
        self.assertFalse(d.get('presentation'))
        self.assertNotIn('combat',d)
        self.assertNotIn('input',d)
        self.assertEqual({'var(4)':0},d['program']['initialVariables'])
        self.assertEqual({'var(4)':0},d['states'][0]['program']['initialVariables'])
        transition=d['program']['controllers'][-1]
        self.assertEqual({'kind':'symbol','value':'winko','args':[]},transition['condition'])
        terminal,=d['states'][0]['program']['controllers']
        self.assertEqual('terminal',terminal['kind'])
        self.assertEqual(('time','24'),tuple(n['value'] for n in terminal['condition']['args'][0]['args']))
        creator,=[v for v in plan['spawnRules'] if v['targetDefinitionId']==d['id']]
        self.assertEqual('GlobalTick',creator['phase'])
        self.assertTrue(all(v['targetDefinitionId']!=d['id'] for v in plan['spawnRules'] if v['phase']=='WinnerOutro'))
        self.assertEqual(12,r['winnerOutroLifecycle']['duration'])
        self.assertTrue(any(c['states']==[750,751] and c['finalLinked'] for c in r['objectComponents']['components']))
        self.assertEqual([410,411],r['installedInFighter'])
        self.assertNotIn('sourceObject_2220',b['clips'])

    def test_cannot_synthesize_early_zero_duplicate_or_late_provider(self):
        cases=[
            ('not declared',RAW.replace('waitForHelper=93',''),AIR),
            ('arbitrary missing source',RAW.replace('waitForHelper=93','waitForHelper=99'),AIR),
            ('dynamic source id',RAW.replace('waitForHelper=93','waitForHelper=var(4)'),AIR),
            ('unparsed guard',RAW.replace('NumHelper(93)=0','NumHelper(93)='),AIR),
            ('unknown zero selection',RAW.replace('waitForHelper=93','waitForHelper=0').replace('id=93','id=0').replace('NumHelper(93)','NumHelper(0)'),AIR),
            ('no guard',RAW.replace('NumHelper(93)=0','1'),AIR),
            ('checks another id',RAW.replace('NumHelper(93)=0','NumHelper(0)=0'),AIR),
            ('wrong predicate',RAW.replace('NumHelper(93)=0','NumHelper(93)>=0'),AIR),
            ('late winner creator',RAW.replace('[Statedef -2]','[Statedef -3]'),AIR),
            ('second creator',RAW.replace('[Statedef 750]',RAW[RAW.index('[State -2,'):RAW.index('[Statedef 750]')]+'[Statedef 750]'),AIR),
            ('nested world behavior',RAW.replace('anim=2220','anim=2220\nvelset=1,0'),AIR),
            ('explicit pause',RAW.replace('stateno=750\npausemovetime=0','stateno=750\npausemovetime=1'),AIR),
            ('input helper',RAW.replace('stateno=750','stateno=750\nkeyctrl=1'),AIR),
            ('unproven KO trigger',RAW.replace('trigger1=WinKO','trigger1=WinTime'),AIR),
            ('unreachable terminal',RAW.replace('&& var(4)=3','&& var(4)=4'),AIR),
            ('parent write',RAW.replace('type=VarSet\ntrigger1=time=0\nvar(4)=3','type=ParentVarSet\ntrigger1=time=0\nv=4\nvalue=3'),AIR),
            ('native Standing alias',RAW.replace('value=751','value=0').replace('[Statedef 751]','[Statedef 0]'),AIR),
            ('borrowed battle state',RAW.replace('value=751','value=410'),AIR),
            ('actual visible sprite',RAW,AIR.replace('[Begin Action 2221]\n-1,0','[Begin Action 2221]\n1800,0')),
            ('finite automatic expiry',RAW,AIR.replace('[Begin Action 2220]\n-1,0,0,0,-1','[Begin Action 2220]\n-1,0,0,0,1')),
            ('time-over filter',RAW.replace('finishKinds=Knockout','finishKinds=Knockout,TimeOver').replace(
                'command="hold pose choice"','button=A\ninput=Hold'),AIR),
        ]
        for name,source,air in cases:
            with self.subTest(name=name):
                f,_,r=compile_event(source,air=air)
                self.assertTrue(r['gaps'],name)
                self.assertNotIn('sourceObjectPlan',r)
                self.assertFalse(f['moves'])


    def test_real_cli_preserves_actual_helper_release_and_refuses_late_reconstruction(self):
        import importlib.util
        import json
        import sys
        import tempfile
        from pathlib import Path
        from unittest.mock import patch
        from test_r19f23_component_closure import fixture

        path=FIX.parents[2]/'tools/R19F/winner_outro_acceptance.py'
        with patch.dict(sys.modules,{'component_acceptance':fixture}):
            spec=importlib.util.spec_from_file_location('winner_f33_fixture_cli',path)
            cli=importlib.util.module_from_spec(spec)
            spec.loader.exec_module(cli)
        with tempfile.TemporaryDirectory() as directory:
            out=cli.generate(Path(directory)/'owned',wait_helper=True)
            report=json.loads((out/'import-report.json').read_text())
            proof=report['winnerOutroLifecycle']['waitForHelper']
            self.assertEqual((93,[750,751]),(proof['sourceId'],proof['sourceStates']))
            self.assertEqual('LanternPilot/winner.cns',proof['release']['file'])
            self.assertTrue(all(graph['finalLinked'] for graph in report['objectComponents']['components']))
            self.assertNotIn(750,report['phaseCoverage']['finalLinked']['root'])
            out,r=cli.run_import(Path(directory)/'unsupported',wait_helper=True,
                winner_source=RAW.replace('trigger1=WinKO','trigger1=WinTime'))
            self.assertTrue(any('exact source WinKO' in g['reason'] for g in r['gaps']),r['gaps'])
            self.assertFalse((out/'source-object-plan.json').exists())
            self.assertFalse(json.loads((out/'fighter.json').read_text())['moves'])
