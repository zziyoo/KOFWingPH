"""Run the source ZIP CLI; the additional value program is not a playable character."""
import itertools,json,os,subprocess,sys,tempfile,unittest,zipfile
from pathlib import Path
from test_r19f59_native_winner_fragments import ROOT,generate
from mugen_importer.native_winner_prefix import apply_proved_prefix

def build(base,out,variant):
    pairs=[('amber','y',2),('pearl','x',0),('cobalt','a',1)]
    if variant=='four':pairs=[('river','b',3),('orchid','a',1),('ocean','x',0),('lantern','y',2)]
    count=len(pairs)
    def st(n):return f'[Statedef {n}]\ntype=S\nmovetype=I\nphysics=N\n'
    def ct(kind,body):return '[State -2, not the owner]\ntype='+kind+'\n'+body+'\n'
    prefix=st(1268);neg=' && '.join(f'command!="{name} level"' for name,_,_ in pairs)
    for i,(name,key,value) in enumerate(pairs):
        primary=f'command="{name} level"';g='trigger2='+neg;random=f'trigger2=Random%{count}={i}'
        if variant=='missing-negative' and i==1:g='trigger2=command!="amber level" && command!="cobalt level"'
        if variant=='pre-draw' and i==2:g,random=random,g
        if variant=='duplicate-command' and i==2:primary='command="pearl level"'
        extra='\nignorehitpause=1' if i==1 and variant=='ignorehitpause' else ''
        prefix+=ct('VarSet',f'trigger1={primary}\n{g}\n{random}\nv=8\nvalue={value}'+extra)
    if variant=='later-write':prefix+=ct('VarSet','trigger1=Time=0\nv=8\nvalue=17')
    prefix+=ct('ChangeState','trigger1=WinTime\ntrigger1=Time=0\nvalue=1370+Var(8)')
    for n in range(count):
        prefix+=st(1370+n)+ct('VarSet','trigger1=WinTime\ntrigger1=Time=[3,6]\nv=16\nvalue=1')
    commands='[Defaults]\ncommand.time=15\ncommand.buffer.time='+('2' if variant=='long-buffer' else '1')+'\n[Remap]\nx=x\ny=y\na=a\nb=b\n'
    if variant=='default-switch-explicit-size':commands=commands.replace('[Remap]', 'command.buffer.shared=1\n[Remap]')
    for name,key,value in pairs:
        cmd='/$'+('x' if variant=='alias-button' and key=='y' else key)
        if variant=='default-switch-explicit-size':cmd+='\nbuffer.time=1'
        commands+=f'[Command]\nname="{name} level"\ncommand={cmd}\ntime=1\n'
    if variant.startswith('literal:'):
        _,form,name=variant.split(':')
        commands=commands.replace('"amber level"',f'"{name}"')
        prefix=prefix.replace('"amber level"',f'"{name}"')
        if form=='positive-bare':
            prefix=prefix.replace(f'trigger1=command="{name}"',f'trigger1=command={name}',1)
        elif form=='negative-bare':
            prefix=prefix.replace(f'command!="{name}"',f'command!={name}',1)
        elif form=='not-bare':
            prefix=prefix.replace(f'command!="{name}"',f'!((command={name}))',1)
        elif form=='positive-split-keyword':
            prefix=prefix.replace(f'trigger1=command="{name}"',f'trigger1=(command)="{name}"',1)
        elif form=='negative-split-keyword':
            prefix=prefix.replace(f'command!="{name}"',f'(command)!="{name}"',1)
        elif form=='quoted-group':
            prefix=prefix.replace(f'trigger1=command="{name}"',f'trigger1=((command="{name}"))',1)
            prefix=prefix.replace(f'command!="{name}"',f'!((command="{name}"))',1)
        else:raise AssertionError(form)
    out.mkdir();src=out/'authored.zip'
    with zipfile.ZipFile(base/'owned.zip') as z,zipfile.ZipFile(src,'w') as w:
        for n in z.namelist():
            data=z.read(n)
            if n.endswith('lantern.cns'):data+=('\n'+commands+'\n'+prefix).encode()
            w.writestr(n,data)
    target=out/'generated'
    proc=subprocess.run([sys.executable,'-m','mugen_importer.combat','--archive',str(src),'--def-file','lantern.def',
        '--source-domain',str(base/'domain.json'),'--policy',str(base/'bank/clock/base/policy.json'),'--act-selection','1',
        '--fighter-id','LanternSource','--visual-id','visual','--output',str(target),'--load-resources'],cwd=ROOT,
        env=dict(os.environ,PYTHONPATH=str(ROOT/'tools/MugenImporter')),capture_output=True,text=True)
    if not (target/'import-report.json').is_file():raise RuntimeError(proc.stdout+proc.stderr)
    report=json.loads((target/'import-report.json').read_text())
    assert report['gaps'] and not (target/'source-object-plan.json').exists()
    return next(r for r in report['nativeWinnerFragments']['predecessors'] if r['owner']['state']==1268)


class NativeWinnerPrefix(unittest.TestCase):
    def test_four_controller_source_zip_preserves_each_independent_draw_and_incoming_value(self):
        with tempfile.TemporaryDirectory() as tmp:
            t=Path(tmp);base=t/'base';generate(base,'input-preintro-config-global-bars-retained-count-screen-wide')
            route=build(base,t/'four','four');proof=route['orderedCommandRandomProgram']
            self.assertEqual('proved-local-only',proof['status'])
            self.assertEqual((15,4),(proof['closedEffectiveHeldMasks'],proof['emptyCommandSetDraws']))
            self.assertEqual([3,1,0,2],[r['write'] for r in proof['rows']])
            self.assertEqual(['D','B','A','C'],[r['button'] for r in proof['rows']])
            self.assertEqual([0,1,2,3],[r['ordinal'] for r in proof['rows']])
            self.assertEqual(4,len({r['commandSite']['line'] for r in proof['rows']}))
            names=[r['command'] for r in proof['rows']]
            for bits in itertools.product((False,True),repeat=4):
                if not any(bits):continue
                def unexpected_draw():raise AssertionError('effective holds must short circuit RNG')
                rows=[i for i,b in enumerate(bits) if b]
                self.assertEqual((proof['rows'][rows[-1]]['write'],0,rows),
                    apply_proved_prefix(proof,dict(zip(names,bits)),-2147483648,unexpected_draw))
            unchanged=multiple=0
            for seq in itertools.product(range(4),repeat=4):
                for incoming in (-2147483648,-19,2147483647):
                    stream=iter(seq);rows=[i for i,v in enumerate(seq) if i==v]
                    expected=proof['rows'][rows[-1]]['write'] if rows else incoming
                    self.assertEqual((expected,4,rows),apply_proved_prefix(proof,dict.fromkeys(names,False),incoming,lambda:next(stream)))
                    with self.assertRaises(StopIteration):next(stream)
                unchanged+=not rows;multiple+=len(rows)>1
            self.assertGreater(unchanged,0);self.assertGreater(multiple,0)
            self.assertFalse(route['exhaustive'])
            self.assertIn('live-command-results-and-current-shared-rng',route['unresolved'])

    def test_true_source_cli_separates_eligible_input_from_raw_buttons(self):
        with tempfile.TemporaryDirectory() as tmp:
            t=Path(tmp);base=t/'base';generate(base,'input-preintro-config-global-bars-retained-count-screen-wide')
            for variant in ('active','later-write','missing-negative','pre-draw','long-buffer','default-switch-explicit-size','alias-button','duplicate-command','ignorehitpause'):
                with self.subTest(variant=variant):
                    route=build(base,t/variant,variant);proof=route['orderedCommandRandomProgram']
                    self.assertFalse(route['exhaustive'])
                    if variant not in ('active','later-write'):
                        self.assertEqual('refused',proof['status']);self.assertIn('short-circuit-input-and-random-order',route['unresolved']);continue
                    self.assertIn('live-command-results-and-current-shared-rng',route['unresolved'])
                    self.assertEqual(variant=='later-write',bool(proof['directLaterWriteSites']))
                    self.assertEqual('proved-local-only',proof['status']);self.assertEqual(7,proof['closedEffectiveHeldMasks'])
                    self.assertEqual([2,0,1],[r['write'] for r in proof['rows']])
                    self.assertEqual(['C','A','B'],[r['button'] for r in proof['rows']])
                    self.assertEqual(3,len({r['commandSite']['line'] for r in proof['rows']}));self.assertEqual(1,len({r['inheritedBufferSite']['line'] for r in proof['rows']}))
                    names=[r['command'] for r in proof['rows']]
                    for bits in itertools.product((False,True),repeat=3):
                        if not any(bits):continue
                        def dont_draw():raise AssertionError('held levels must not use RNG')
                        v,d,w=apply_proved_prefix(proof,dict(zip(names,bits)),12345,dont_draw)
                        used=[i for i,b in enumerate(bits) if b];self.assertEqual((proof['rows'][used[-1]]['write'],0,used),(v,d,w))
                    for seq in itertools.product(range(3),repeat=3):
                        stream=iter(seq);eligible=dict.fromkeys(names,False)
                        v,d,w=apply_proved_prefix(proof,eligible,-13,lambda:next(stream))
                        used=[i for i,b in enumerate(seq) if i==b]
                        self.assertEqual(((2,0,1)[used[-1]] if used else -13,3,used),(v,d,w))
                    with self.assertRaises(ValueError):apply_proved_prefix(proof,dict.fromkeys(names[:-1],False),0,lambda:0)
                    with self.assertRaises(ValueError):apply_proved_prefix(proof,dict.fromkeys(names,False),0,lambda:1000)
                    with self.assertRaises(ValueError):apply_proved_prefix(proof,dict.fromkeys(names,False),None,lambda:0)

    def test_actual_quoted_command_operands_required_by_native_compiler(self):
        with tempfile.TemporaryDirectory() as tmp:
            t=Path(tmp);base=t/'base';generate(base,'input-preintro-config-global-bars-retained-count-screen-wide')
            for name in ('A','S','C','H','I','L','N'):
                for form in ('positive-bare','negative-bare','not-bare','positive-split-keyword','negative-split-keyword','quoted-group'):
                    with self.subTest(name=name,form=form):
                        route=build(base,t/(form+name),'literal:'+form+':'+name)
                        proof=route['orderedCommandRandomProgram']
                        self.assertEqual('proved-local-only' if form=='quoted-group' else 'refused',proof['status'])
                        if form=='quoted-group':self.assertEqual(name,proof['rows'][0]['command'])
                        else:self.assertIn('short-circuit-input-and-random-order',route['unresolved'])
