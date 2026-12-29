"""Source-declared winner input selects only fully linked post-KO/time-over births."""
import unittest
from test_r19f26_winner_outro import compile_event
from test_r19f29_winner_lifetime import RAW as PREVIOUS, LONG_AIR as PREVIOUS_AIR
from test_r19f23_component_closure import FIX

CASE=FIX.parent/'r19-f30'
RAW=(CASE/'winner.cns').read_text()
AIR=(FIX/'lantern.air').read_text()+'\n'+(CASE/'winner.air').read_text()

class WinnerSelectorTests(unittest.TestCase):
    def test_read_both_finish_reasons_order_and_live_branched_births_from_source(self):
        f,b,r=compile_event(RAW,air=AIR)
        self.assertEqual([],r['gaps'],r['gaps'])
        plan=r['sourceObjectPlan']
        want={'finishKinds':['Knockout','TimeOver'],'inputOpenTick':0,'decisionTick':2,'initialBranch':'fallback',
              'rows':[{'branch':'left','button':'A','input':'Hold','randomModulo':4,'randomEquals':0},
                      {'branch':'right','button':'B','input':'Edge'}]}
        self.assertEqual(want,plan['winnerSelector'])
        births=[rule for rule in plan['spawnRules'] if rule['phase']=='WinnerOutro']
        self.assertEqual([('fallback',3,10,'object-83-732',11),('left',3,10,'object-84-733',-13),('right',3,10,'object-85-734',17)],
                         [(v['winnerBranch'],v['winnerTick'],v['winnerDuration'],v['targetDefinitionId'],v['space']['x']) for v in births])
        self.assertEqual([410,411],r['installedInFighter'])
        self.assertEqual(2,len(f['moves']))
        self.assertFalse(r['winnerOutroLifecycle']['nativeMugenParity'])
        self.assertEqual(want,r['winnerOutroLifecycle']['selector'])
        self.assertEqual(3,len(r['winnerOutroLifecycle']['branchBirthSites']))
        self.assertTrue(all('sourceObject_'+str(n) in b['clips'] for n in [2216,2217,2218]))

    def test_repeat_rows_and_original_source_order_survive_not_deduplicated(self):
        begin='[NewKOF.WinnerSelector.Row.v1]'
        a=RAW.index(begin);b=RAW.index(begin,a+1);c=RAW.index('[Statedef 731]',b)
        _,_,r=compile_event(RAW[:a]+RAW[b:c]+RAW[a:b]+RAW[b:c]+RAW[c:],air=AIR)
        self.assertFalse(r['gaps'],r['gaps'])
        rows=r['sourceObjectPlan']['winnerSelector']['rows']
        self.assertEqual(['right','left','right'],[row['branch'] for row in rows])
        self.assertEqual([None,4,None],[row.get('randomModulo') for row in rows])

    def test_prior_lifetimes_are_raw_not_given_implicit_selection(self):
        _,_,r=compile_event(PREVIOUS,air=PREVIOUS_AIR)
        self.assertFalse(r['gaps'],r['gaps'])
        self.assertNotIn('winnerSelector',r['sourceObjectPlan'])
        self.assertTrue(all('winnerBranch' not in rule for rule in r['sourceObjectPlan']['spawnRules']))

    def test_no_fabricated_native_bridge_or_invalid_data_bundle(self):
        mutations={
            'orphan selector': RAW.replace('[NewKOF.WinnerOutro.v1]\nentry=731\nlifetime=RoundEnd',''),
            'orphan rows':RAW.replace(RAW[RAW.index('[NewKOF.WinnerSelector.v1]'):RAW.index('[NewKOF.WinnerSelector.Row.v1]')],''),
            'unknown source declaration': RAW.replace('[NewKOF.WinnerSelector.Row.v1]','[NewKOF.WinnerSelector.Row.v2]',1),
            'unsupported finish':RAW.replace('TimeOver','Draw'),
            'duplicate finish':RAW.replace('TimeOver','Knockout'),
            'before input gate':RAW.replace('inputOpenTick=0','inputOpenTick=3'),
            'tick outside bound':RAW.replace('decisionTick=2','decisionTick=119'),
            'decision before duration but not before birth':RAW.replace('decisionTick=2','decisionTick=3'),
            'nonliteral decision':RAW.replace('decisionTick=2','decisionTick=1+1'),
            'unresolved initial branch':RAW.replace('initialBranch=fallback','initialBranch=idle'),
            'source selector injection':RAW.replace('initialBranch=fallback','initialBranch=var(1)'),
            'unknown birth branch':RAW.replace('winnerBranch=left','winnerBranch=prologue'),
            'missing birth branch':RAW.replace('winnerBranch=right',''),
            'unknown input gate':RAW.replace('input=Edge','input=Command'),
            'unknown input button':RAW.replace('button=B','button=LP'),
            'missing random half':RAW.replace('randomEquals=0',''),
            'out-of-bound random modulo':RAW.replace('randomModulo=4','randomModulo=1'),
            'out-of-bound random equals':RAW.replace('randomEquals=0','randomEquals=4'),
            'dynamic random expression':RAW.replace('randomEquals=0','randomEquals=random'),
            'source runs native preceding state':RAW+'\n[Statedef 180]\n[State 180, native jump]\ntype=ChangeState\ntrigger1=1\nvalue=731\n',
        }
        for name,source in mutations.items():
            with self.subTest(name=name):
                f,_,r=compile_event(source,air=AIR)
                self.assertTrue(r['gaps'],name)
                self.assertNotIn('sourceObjectPlan',r)
                self.assertFalse(f['moves'])

    def test_authored_boundaries_are_inclusive_for_decision_and_exclusive_for_birth(self):
        extended=RAW.replace('inputOpenTick=0','inputOpenTick=118').replace('decisionTick=2','decisionTick=118')
        extended=extended.replace('time=3','time=119').replace('time=10','time=120')
        _,_,r=compile_event(extended,air=AIR)
        self.assertFalse(r['gaps'],r['gaps'])
        plan=r['sourceObjectPlan']
        self.assertEqual((118,118),(plan['winnerSelector']['inputOpenTick'],plan['winnerSelector']['decisionTick']))
        self.assertTrue(all((rule['winnerTick'],rule['winnerDuration'])==(119,120)
                            for rule in plan['spawnRules'] if rule['phase']=='WinnerOutro'))
        row='\n[NewKOF.WinnerSelector.Row.v1]\nbranch=right\nbutton=B\ninput=Edge\n'
        _,_,r=compile_event(RAW.replace('[Statedef 731]',row*15+'[Statedef 731]'),air=AIR)
        self.assertTrue(any('1..16' in g['reason'] for g in r['gaps']),r['gaps'])
        self.assertNotIn('sourceObjectPlan',r)

    def test_archive_cli_rejects_a_selector_with_no_valid_branch_provider(self):
        import importlib.util
        import json
        import sys
        import tempfile
        from pathlib import Path
        from unittest.mock import patch
        from test_r19f23_component_closure import fixture

        path=FIX.parents[2]/'tools/R19F/winner_outro_acceptance.py'
        with patch.dict(sys.modules,{'component_acceptance':fixture}):
            spec=importlib.util.spec_from_file_location('winner_f30_fixture_cli',path)
            cli=importlib.util.module_from_spec(spec)
            spec.loader.exec_module(cli)
        with tempfile.TemporaryDirectory() as directory:
            dest=cli.generate(Path(directory)/'positive',branch_selector=True)
            report=json.loads((dest/'import-report.json').read_text())
            self.assertEqual(['Knockout','TimeOver'],report['sourceObjectPlan']['winnerSelector']['finishKinds'])
            self.assertTrue(all(c['finalLinked'] for c in report['objectComponents']['components']))
            self.assertTrue({2216,2217,2218}<=set(report['resourceDelivery']['actions']))
            self.assertEqual('LanternPilot/winner.cns',report['winnerOutroLifecycle']['selectorDeclaration']['file'])
            dest,r=cli.run_import(Path(directory)/'negative',branch_selector=True,
                winner_source=RAW.replace('winnerBranch=left','winnerBranch=disconnected'))
            self.assertTrue(any('match exactly' in g['reason'] for g in r['gaps']),r['gaps'])
            self.assertFalse((dest/'source-object-plan.json').exists())
            self.assertFalse(json.loads((dest/'fighter.json').read_text())['moves'])
