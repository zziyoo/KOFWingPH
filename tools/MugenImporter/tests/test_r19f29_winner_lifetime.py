"""Winner children either expire by F26 source proof or use explicit F29 round ownership."""
import unittest
from test_r19f26_winner_outro import AIR as SHORT_AIR, CASE as SHORT, RAW as SHORT_SOURCE, compile_event
from test_r19f23_component_closure import FIX

CASE=FIX.parent/'r19-f29'
RAW=(CASE/'winner.cns').read_text()
BASE_AIR=(FIX/'lantern.air').read_text()
LONG_AIR=BASE_AIR+'\n'+(CASE/'winner.air').read_text()

class WinnerRoundLifetimeTests(unittest.TestCase):
    def test_round_end_does_not_turn_three_frame_air_into_destroy(self):
        f,b,r=compile_event(RAW,air=LONG_AIR)
        self.assertEqual([],r['gaps'])
        p=r['sourceObjectPlan']
        d,=[d for d in p['definitions'] if d['sourceId']==83]
        rule,=[s for s in p['spawnRules'] if s['phase']=='WinnerOutro']
        self.assertEqual((3,'WinnerUntilRoundEnd',[],True),
                         (d['totalFrames'],d['lifetime'],d['program']['controllers'],d['presentation']))
        self.assertEqual([0,2],d['program']['frameStarts'])
        self.assertNotIn('objectLoopTick',d['program'])
        self.assertEqual((2,10),(rule['winnerTick'],rule['winnerDuration']))
        self.assertEqual('WinnerUntilRoundEnd',r['winnerOutroLifecycle']['objectLifetime'])
        self.assertEqual([410,411],r['installedInFighter'])
        self.assertEqual(2,len(f['moves']))
        self.assertFalse(b['clips']['sourceObject_2216']['loop'])

    def test_f26_short_lived_contract_stays_default_and_source_driven(self):
        _,_,r=compile_event(SHORT_SOURCE,air=SHORT_AIR)
        self.assertEqual([],r['gaps'])
        d,=[d for d in r['sourceObjectPlan']['definitions'] if d['sourceId']==83]
        self.assertNotEqual('WinnerUntilRoundEnd',d.get('lifetime'))
        self.assertEqual(['terminal'],[c['kind'] for c in d['program']['controllers']])
        _,_,r=compile_event(RAW.replace('lifetime=RoundEnd',''),air=LONG_AIR)
        self.assertTrue(any('DestroySelf' in g['reason'] for g in r['gaps']))
        self.assertNotIn('sourceObjectPlan',r)

    def test_dynamic_ambiguous_or_interactive_inputs_stay_closed(self):
        bad={
            'unknown extension':(RAW.replace('RoundEnd','Persistent'),LONG_AIR),
            'duplicate lifetime':(RAW.replace('lifetime=RoundEnd','lifetime=RoundEnd\nlifetime=RoundEnd'),LONG_AIR),
            'explicit destroy':(RAW+'\n[State 732,destroy]\ntype=DestroySelf\ntrigger1=time=1\n',LONG_AIR),
            'child entry transition':(RAW+'\n[State 732,switch]\ntype=ChangeState\ntrigger1=time=1\nvalue=732\n',LONG_AIR),
            'owner write':(RAW+'\n[State 732,parent]\ntype=ParentVarSet\ntrigger1=time=1\nv=1\nvalue=1\n',LONG_AIR),
            'combat access':(RAW.replace('id=83','id=76'),LONG_AIR),
            'inputs':(RAW.replace('id=83','keyctrl=1\nid=83'),LONG_AIR),
            'metadata effect':(RAW.replace('id=83','ownpal=1\nid=83'),LONG_AIR),
            'looping air':(RAW,LONG_AIR.replace('[Begin Action 2216]','[Begin Action 2216]\nLoopStart')),
            'indefinite air':(RAW,LONG_AIR.replace('1800,3,0,0,1','1800,3,0,0,-1')),
            'unresolved sprite':(RAW,LONG_AIR.replace('[Begin Action 2216]\n1800,2','[Begin Action 2216]\n1800,99')),
            'invisible body':(RAW,BASE_AIR+'\n[Begin Action 2216]\n-1,0,0,0,3\n'),
        }
        for name,(source,air) in bad.items():
            with self.subTest(name=name):
                f,_,r=compile_event(source,air=air)
                self.assertTrue(r['gaps'],name)
                self.assertNotIn('sourceObjectPlan',r)
                self.assertFalse(f['moves'])

    def test_real_cli_emits_only_proved_round_cleanup_configuration(self):
        import importlib.util
        import json
        import sys
        import tempfile
        from pathlib import Path
        from unittest.mock import patch
        from test_r19f23_component_closure import fixture

        path=FIX.parents[2]/'tools/R19F/winner_outro_acceptance.py'
        with patch.dict(sys.modules,{'component_acceptance':fixture}):
            spec=importlib.util.spec_from_file_location('winner_f29_fixture_cli',path)
            cli=importlib.util.module_from_spec(spec)
            spec.loader.exec_module(cli)
        with tempfile.TemporaryDirectory() as directory:
            dest=cli.generate(Path(directory)/'positive',round_end=True)
            plan=json.loads((dest/'source-object-plan.json').read_text())
            child,=[d for d in plan['definitions'] if d['sourceId']==83]
            self.assertEqual(('WinnerUntilRoundEnd',[],3),
                             (child['lifetime'],child['program']['controllers'],child['totalFrames']))
            resources=json.loads((dest/'visual/resource-receipt.json').read_text())
            self.assertIn(2216,resources['actions'])
            dest,r=cli.run_import(Path(directory)/'negative',round_end=True,
                winner_source=RAW+'\n[State 732,destroy]\ntype=DestroySelf\ntrigger1=time=1\n')
            self.assertTrue(any('no controllers' in g['reason'] for g in r['gaps']),r['gaps'])
            self.assertFalse((dest/'source-object-plan.json').exists())
            self.assertFalse(json.loads((dest/'fighter.json').read_text())['moves'])
