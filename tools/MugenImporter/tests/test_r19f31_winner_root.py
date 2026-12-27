"""F31 compiles real bounded winner root AIR, CMD and source AnimElem."""
import json
import re
import unittest
from test_r19f26_winner_outro import BASE
from test_r19f23_component_closure import fixture
from mugen_importer.combat import SourceInputs,compile_character
from test_r19f23_component_closure import FIX

CASE=FIX.parent/'r19-f31'
RAW=(CASE/'winner.cns').read_text()
AIR=(FIX/'lantern.air').read_text()+'\n'+(CASE/'winner.air').read_text()


def compile_event(raw,*,air):
    cmd=re.search(r'^\[Command\]\s*\n.*?(?=^\[Statedef\s)',raw,re.M|re.S)
    split=raw[:cmd.start()]+raw[cmd.end():]
    assets=SourceInputs({'lantern.cns':BASE+'\n'+cmd[0],'winner.cns':split},
        info={'mugenversion':'1.0','localcoord':'320,240','commandMember':'lantern.cns'},
        sprite_source=('lantern.sff',fixture.sff()))
    return compile_character(assets,air,json.loads((FIX/'policy.json').read_text()),
        'LanternPilot','lantern-outro',source_domain=json.loads((FIX/'domain.json').read_text()))


class WinnerRootTests(unittest.TestCase):
    def test_real_cmd_root_frames_and_anim_elem_births(self):
        f,b,r=compile_event(RAW,air=AIR)
        self.assertFalse(r['gaps'],r['gaps'])
        p=r['sourceObjectPlan']
        self.assertEqual([
            {'branch': branch, 'sourceState': state,'animation':anim,'totalFrames':5,'frameStarts':[0,2]}
            for branch,state,anim in zip(('fallback','left','right'),(740,741,742),(3116,3117,3118))
        ],p['winnerRootBranches'])
        self.assertEqual((['Knockout'],1), (p['winnerSelector']['finishKinds'],p['winnerSelector']['inputOpenTick']))
        row=p['winnerSelector']['rows'][0]
        self.assertEqual(('hold pose choice','A','Hold'),(row['command'],row['button'],row['input']))
        self.assertEqual([(5,2),(5,2),(5,2)],[(s['winnerTick'],s['winnerAnimElem']) for s in p['spawnRules'] if s['phase']=='WinnerOutro'])
        self.assertEqual([410,411],r['installedInFighter'])
        self.assertFalse(r['winnerOutroLifecycle']['nativeMugenParity'])
        self.assertTrue(all(b['clips']['sourceWinnerRoot_'+str(n)]['action']==n for n in [3116,3117,3118]))
        self.assertTrue(all(c['finalLinked'] for c in r['objectComponents']['components']))

    def test_actual_source_element_not_literal_placeholder_tick(self):
        _,_,r=compile_event(RAW,air=AIR.replace('1800,4,0,0,2','1800,4,0,0,3'))
        self.assertFalse(r['gaps'],r['gaps'])
        rules=[s for s in r['sourceObjectPlan']['spawnRules'] if s['phase']=='WinnerOutro']
        self.assertEqual([('fallback',6),('left',5),('right',5)],[(s['winnerBranch'],s['winnerTick']) for s in rules])

    def test_unsupported_native_or_hidden_effect_shapes_never_emit_sidecar(self):
        changes=[
            ('unresolved command',RAW.replace('command="hold pose choice"','command="missing"'),AIR),
            ('stateful command',RAW.replace('/$x','D, F, x'),AIR),
            ('bare edge without reference proof',RAW.replace('/$x','x'),AIR),
            ('named timeout',RAW.replace('finishKinds=Knockout','finishKinds=TimeOver'),AIR),
            ('named has no closed prelude',RAW.replace('inputOpenTick=1','inputOpenTick=0'),AIR),
            ('repeating birth',RAW.replace('persistent=0','persistent=1',1),AIR),
            ('missing buffer proof',RAW.replace('buffer.time=1',''),AIR),
            ('altered CMD time',RAW.replace('time=1\nbuffer','time=2\nbuffer'),AIR),
            ('native delayed trigger',RAW.replace('AnimElem = 2','AnimElem = 2, = 1',1),AIR),
            ('no literal element',RAW.replace('AnimElem = 2','time=5',1),AIR),
            ('invalid literal element',RAW.replace('AnimElem = 2','AnimElem = 3',1),AIR),
            ('unsupported root pose effect',RAW.replace('anim=3116','anim=3116\nvelset=1,0'),AIR),
            ('root motion controller',RAW.replace('[Statedef 741]','[State 740,move]\ntype=PosAdd\ntrigger1=1\nx=1\n[Statedef 741]'),AIR),
            ('battle route into branch',RAW+'\n[Statedef -1]\n[State -1, invalid]\ntype=ChangeState\ntrigger1=ctrl\nvalue=740\n',AIR),
            ('same state reused',RAW.replace('state=741','state=740'),AIR),
            ('missing branch clip',RAW,AIR.replace('Begin Action 3116','Begin Action 3199')),
            ('missing source sprite',RAW,AIR.replace('1800,4,0,0,2','1800,97,0,0,2')),
            ('blank clip',RAW,AIR.replace('1800,4,0,0,2','-1,0,0,0,2')),
            ('root AIR loop',RAW,AIR.replace('[Begin Action 3116]','[Begin Action 3116]\nLoopStart')),
            ('root AIR past phase',RAW,AIR.replace('1800,4,1,0,3','1800,4,1,0,10')),
        ]
        for name,source,air in changes:
            with self.subTest(name=name):
                f,_,r=compile_event(source,air=air)
                self.assertTrue(r['gaps'],name)
                self.assertNotIn('sourceObjectPlan',r)
                self.assertFalse(f['moves'])


    def test_raw_original_selector_still_permits_a_time_over_pose(self):
        raw=RAW.replace('finishKinds=Knockout','finishKinds=Knockout,TimeOver').replace(
            'command="hold pose choice"','button=A\ninput=Hold')
        _,_,r=compile_event(raw,air=AIR)
        self.assertFalse(r['gaps'],r['gaps'])
        self.assertEqual(['Knockout','TimeOver'],r['sourceObjectPlan']['winnerSelector']['finishKinds'])
        self.assertNotIn('command',r['sourceObjectPlan']['winnerSelector']['rows'][0])

    def test_unified_cli_exports_actual_root_assets_and_no_plan_for_unclosed_cmd(self):
        import importlib.util
        import json
        import sys
        import tempfile
        from pathlib import Path
        from unittest.mock import patch
        from test_r19f23_component_closure import fixture

        path=FIX.parents[2]/'tools/R19F/winner_outro_acceptance.py'
        with patch.dict(sys.modules,{'component_acceptance':fixture}):
            spec=importlib.util.spec_from_file_location('winner_f31_fixture_cli',path)
            cli=importlib.util.module_from_spec(spec)
            spec.loader.exec_module(cli)
        with tempfile.TemporaryDirectory() as directory:
            dest=cli.generate(Path(directory)/'positive',root_animation=True)
            r=json.loads((dest/'import-report.json').read_text())
            self.assertEqual('LanternPilot/lantern.cns',r['winnerOutroLifecycle']['selectorRows'][0]['sourceCommand']['file'])
            self.assertTrue({3116,3117,3118,2216,2217,2218}<=set(r['resourceDelivery']['actions']))
            self.assertNotIn(740,r['phaseCoverage']['finalLinked']['root'])
            inherited=RAW.replace('buffer.time=1','[Defaults]\ncommand.buffer.time=1')
            _,implicit=cli.run_import(Path(directory)/'inherited',root_animation=True,winner_source=inherited)
            self.assertFalse(implicit['gaps'],implicit['gaps'])
            proof=implicit['winnerOutroLifecycle']['selectorRows'][0]
            self.assertEqual('LanternPilot/lantern.cns',proof['sourceBufferDefault']['file'])
            from zipfile import ZipFile
            from mugen_importer.combat import archive_inputs
            duplicate=Path(directory)/'duplicate-def.zip'
            with ZipFile(dest.parent/'winner-origin.zip') as incoming, ZipFile(duplicate,'x') as outgoing:
                for name in incoming.namelist():
                    data=incoming.read(name)
                    if name.endswith('lantern.def'):data+=b'\ncmd=lantern.cns\n'
                    outgoing.writestr(name,data)
            ambiguous,_,missing,_=archive_inputs(duplicate,'lantern.def')
            self.assertFalse(missing)
            self.assertNotIn('commandMember',ambiguous.source_info)
            dest,r=cli.run_import(Path(directory)/'negative',root_animation=True,
                winner_source=RAW.replace('buffer.time=1','buffer.time=2'))
            self.assertTrue(any('time=buffer.time=1' in g['reason'] for g in r['gaps']),r['gaps'])
            self.assertFalse((dest/'source-object-plan.json').exists())
            self.assertFalse(json.loads((dest/'fighter.json').read_text())['moves'])

    def test_named_cmd_requires_def_member_and_only_its_explicit_default(self):
        from test_r19f26_winner_outro import BASE
        from test_r19f23_component_closure import fixture
        from mugen_importer.combat import SourceInputs,compile_character
        import json

        definition='[Command]\nname="hold pose choice"\ncommand=/$x\ntime=1\n'
        candidate=RAW.replace(definition+'buffer.time=1\n','')
        default='[Defaults]\ncommand.buffer.time=1\n'
        def compile(cmd='', foreign='', *, member='lantern.cns'):
            assets=SourceInputs({'lantern.cns':BASE+'\n'+cmd,'winner.cns':candidate+'\n'+foreign},
                info={'mugenversion':'1.0','localcoord':'320,240',**({'commandMember':member} if member else {})},
                sprite_source=('lantern.sff',fixture.sff()))
            result=compile_character(assets,AIR,json.loads((FIX/'policy.json').read_text()),
                'LanternPilot','lantern-outro',source_domain=json.loads((FIX/'domain.json').read_text()))[2]
            return result

        r=compile(default+definition,definition+'buffer.time=1\n')
        self.assertFalse(r['gaps'],r['gaps'])
        receipt=r['winnerOutroLifecycle']['selectorRows'][0]
        self.assertEqual('lantern.cns',receipt['sourceCommand']['file'])
        self.assertEqual('lantern.cns',receipt['sourceBufferDefault']['file'])
        for label,selected,irrelevant,member in (
            ('foreign CMD',default,definition+'buffer.time=1\n','lantern.cns'),
            ('unknown DEF member',definition+'buffer.time=1\n','',None),
            ('other CNS owns default',definition,default,'lantern.cns'),
            ('missing effective proof',definition,'','lantern.cns'),
            ('non-one default',default.replace('time=1','time=2')+definition,'','lantern.cns'),
            ('duplicate defaults',default+default+definition,'','lantern.cns'),
            ('nonidentity remap',default+'[Remap]\nx=b\n'+definition,'','lantern.cns'),
            ('duplicate remap',default+'[Remap]\nx=x\n[Remap]\nx=x\n'+definition,'','lantern.cns'),
        ):
            with self.subTest(label=label):
                r=compile(selected,irrelevant,member=member)
                self.assertTrue(r['gaps'],label)
                self.assertNotIn('sourceObjectPlan',r)
