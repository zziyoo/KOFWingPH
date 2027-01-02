"""Tests of the source program, never rendered frames or roster admission."""
from hashlib import sha256
import importlib.util
import json
import os
from pathlib import Path
import subprocess
import sys
from tempfile import TemporaryDirectory
import unittest
from zipfile import ZipFile

from mugen_importer.action_bank import (_air, _appearance, _compiler_source, _constants, _legacy_distance, compile_bank, compile_site,
    encode, expression, header, operands, summary, _common_rows)
from mugen_importer.command_bank import compile_bank as command_bank
from mugen_importer.source_ir import build_ir

ROOT = Path(__file__).resolve().parents[3]
SPEC = importlib.util.spec_from_file_location('action_examples', ROOT/'tools/SourceActionRunner/fixtures.py')
samples = importlib.util.module_from_spec(SPEC)
SPEC.loader.exec_module(samples)
CASE_SPEC = importlib.util.spec_from_file_location('action_cases', ROOT/'tools/SourceActionRunner/cases.py')
cases = importlib.util.module_from_spec(CASE_SPEC)
CASE_SPEC.loader.exec_module(cases)
ENGINE = os.getenv('SOURCE_ACTION_ENGINE') or os.getenv('Q292_ENGINE')


def site(text):
    row, = build_ir({'actor': '[Statedef 10]\n[State 10]\n' + text}, '')['states'][0]['controllers']
    return compile_site(row)


class ActionBankUnitTests(unittest.TestCase):
    def test_scripted_pause_time_is_distinct_from_hitpause(self):
        self.assertEqual('pausetime',expression('PauseTime')['value'])
        self.assertEqual('hitpausetime',expression('HitPauseTime')['value'])
        row=site('type=ParentVarAdd\ntrigger1=PauseTime=0\nv=1\nvalue=1')
        self.assertIsNone(row['barrier'])
        self.assertNotIn('unresolved',json.dumps(row))

    def test_bounded_positive_pause_native_order(self):
        raw='type=Pause\ntrigger1=1\ntime=var(5)'
        row=site(raw)
        self.assertIsNone(row['barrier'])
        self.assertEqual(['time','movetime','pausebg','endcmdbuftime'],list(row['values']))
        self.assertEqual(expression('var(5)'),row['values']['time'])
        self.assertEqual([expression('0'),expression('1'),expression('0')],list(row['values'].values())[1:])
        for unsupported in ('movetime=1','pausebg=0','endcmdbuftime=1','redirectid=2'):
            self.assertIsNotNone(site(raw+'\n'+unsupported)['barrier'])
        self.assertIsNotNone(site('type=Pause\ntrigger1=1')['barrier'])

    def test_projectile_native_pause_budget_operand(self):
        raw='type=Projectile\ntrigger1=1\nprojanim=8000\nvelocity=1,0\nattr=S,SP\ndamage=10,1\noffset=3,0\nownpal=1'
        old=site(raw)
        self.assertIsNone(old['barrier'])
        self.assertNotIn('pausemovetime',old['values'])
        for budget in ('0','2','-1','-2','var(1)'):
            row=site(raw+'\npausemovetime='+budget)
            self.assertIsNone(row['barrier'])
            self.assertEqual(['velocity','velocity.2','attr','damage','guarddamage','offset','offset.2','projanim','pausemovetime','ownpal'],list(row['values']))
            self.assertEqual(expression(budget),row['values']['pausemovetime'])

    def test_live_target_redirect_and_enemy_velocity(self):
        t=expression('target,alive')
        self.assertEqual(('subject','target'),(t['kind'],t['value']))
        self.assertEqual('-1',t['args'][0]['value'])
        self.assertEqual('alive',t['args'][1]['value'])
        t=expression('target(17),stateno')
        self.assertEqual(('17','stateno'),tuple(a['value'] for a in t['args']))
        e=expression('enemy,vel x')
        self.assertEqual(('enemy','vel x'),(e['value'],e['args'][1]['value']))
        a=site('type=AssertSpecial\ntrigger1=1\nflag=unguardable')
        self.assertIsNone(a['barrier'])
        self.assertEqual('UNGUARDABLE',a['values']['flag']['value'])
        blocked=site('type=TargetState\ntriggerall=NumTarget>0\ntrigger1=target,alive\nvalue=4200')
        self.assertIn('unimplemented controller targetstate',blocked['barrier'])
        self.assertNotIn('unresolved positive redirect',json.dumps(blocked['condition']))

    def test_positive_normal_helper_native_operand_order(self):
        row=site('type=Helper\ntrigger1=Time=2\nname="Proj"\nstateno=1020\nid=1000\npos=1,2\npostype=P1\nhelpertype=normal\nkeyctrl=0\nownpal=1\npersistent=0\nignorehitpause=1')
        self.assertIsNone(row['barrier'])
        self.assertEqual(['name','postype','ownpal','stateno','keyctrl','id','x','y','facing','pausemovetime','supermovetime'],list(row['values']))
        self.assertEqual('Proj',row['values']['name']['value'])
        init=site('type=Null\ntriggerall=time=0\ntrigger1=IsHelper(1000)\ntrigger1=var(1):=1')
        self.assertNotIn('unresolved',json.dumps(init))
        self.assertIsNotNone(site('type=Helper\ntrigger1=1\nstateno=1020\nid=1000\nhelpertype=player')['barrier'])

    def test_legacy_ground_impact_retains_fightfx_operands(self):
        raw='type=GameMakeAnim\ntrigger1=time=1\nvalue=60+(sysvar(1)>5)+(sysvar(1)>14)\npos=0,0\nunder=sysvar(1)<=14'
        controller,=build_ir({'actor':'[Statedef 5100]\n[State 5100, impact]\n'+raw},'')['states'][0]['controllers']
        row=compile_site(controller,ground_reaction=True)
        self.assertIsNone(row['barrier'])
        self.assertEqual(['x','y','under','value'],list(row['values']))
        self.assertIsNotNone(compile_site(controller)['barrier'])

    def test_root_label_gate_retains_string_comparison(self):
        row=site('type=SelfState\ntriggerall=(Name = "RUGAL" && AuthorName = "fxm508")\ntrigger1=1\nvalue=5210')
        self.assertIsNone(row['barrier'])
        self.assertNotIn('unresolved',json.dumps(row))
        with self.assertRaises(ValueError):
            expression('Name + "RUGAL"')

    def test_bounded_root_reversal_compiles_native_mask_and_pause(self):
        row=site('type=ReversalDef\ntrigger1=1\nreversal.attr=SCA, NA, SA, AP\nnumhits=0\npausetime=12,13\nsparkno=s4120\nhitsound=s2,1')
        self.assertIsNone(row['barrier'])
        self.assertEqual('SCA,NA,SA,AP',row['values']['reversal.attr']['value'])
        self.assertEqual('12',row['values']['hitpauseattacker']['value'])
        self.assertEqual('13',row['values']['hitpausedefender']['value'])
        self.assertIsNotNone(site('type=ReversalDef\ntrigger1=1\nreversal.attr=S,NA\nnumhits=0\np1stateno=1305')['barrier'])

    def test_native_meter_parameters_and_limits(self):
        row=site('type=HitDef\ntrigger1=1\nattr=S,NA\nguardpoints=77\ndizzypoints=35\ndamage=50,5')
        self.assertIsNone(row['barrier'])
        self.assertEqual(['attr','damage','guarddamage','dizzypoints','guardpoints'],list(row['values']))
        self.assertEqual('35',row['values']['dizzypoints']['value'])
        self.assertEqual('77',row['values']['guardpoints']['value'])
        data=_constants({'base':'[Data]\nlife=900\ndizzypoints=700\nguardpoints=600\n'},'base')['profile']
        self.assertEqual((700,600),(data['dataDizzyPoints'],data['dataGuardPoints']))
        data=_constants({'base':'[Data]\nlife=900\n'},'base')['profile']
        self.assertEqual((900,900),(data['dataDizzyPoints'],data['dataGuardPoints']))

    def test_preserve_competing_guards_and_side_effect_order(self):
        result = site('type = Helper\ntriggerall = statetype=S\ntrigger1 = time=2\n'
                      'trigger1 = command="a"\ntrigger2 = 0 && random\nstateno=400')
        self.assertIn('missing normal-helper identity', result['barrier'])
        self.assertEqual({}, result['values'])
        cond = result['condition']
        self.assertEqual(('group', '&&'), (cond['kind'], cond['value']))
        left, right = cond['args'][1]['args']
        self.assertEqual(('group', 'binary'), (left['kind'], right['kind']))
        self.assertEqual('command', left['args'][1]['kind'])
        optional = site('type=ChangeState\nvalue=0\ntrigger1=time=0\ntrigger2=gethitvar(xvel)')
        self.assertEqual('unresolved', optional['condition']['args'][1]['kind'])
        with self.assertRaises(ValueError):
            site('type=ChangeState\nvalue=0\ntrigger1=time=0 || gethitvar(xvel)')
        for condition in ('trigger1=gethitvar(xvel)', 'trigger1=0\ntrigger3=1', 'trigger1=target(1,2),stateno=0',
                          'trigger1=var(60)', 'trigger1=fvar(40)', 'trigger1=1\ntriggerbad=1'):
            with self.subTest(condition=condition), self.assertRaises(ValueError):
                site('type=ChangeState\nvalue=0\n' + condition)

    def test_airborne_compiler_native_local_fields(self):
        self.assertEqual('0',header([('velset','0,0,0')])['y']['value'])
        with self.assertRaises(ValueError):
            header([('velset','0,0,1')])
        self.assertNotIn('veladd',header([('veladd','0,0')]))
        with self.assertRaises(ValueError):
            header([('veladd','1,0')])
        result=site('type=VarSet\ntrigger1=1\nsysvar(1)=command = "holdfwd"-command = "holdback"')
        self.assertIsNone(result['barrier'])
        self.assertEqual('-',result['values']['sysvar(1)']['value'])
        self.assertEqual(['holdfwd','holdback'],[x['value'] for x in result['values']['sysvar(1)']['args']])
        self.assertEqual('sysvar(1)',expression('sysvar(1)')['value'])
        self.assertEqual('velocity.jump.y',expression('const(velocity.jump.y)')['value'])

    @unittest.skipUnless(ENGINE, 'pinned common source unavailable')
    def test_pinned_jump_fallback_is_real_and_ordered(self):
        raw=(Path(ENGINE)/'data/common1.cns.zss').read_text('utf-8-sig')
        row=next(r for r in _common_rows(raw) if r['number']==50)
        sites=[compile_site(c) for c in row['controllers']]
        self.assertEqual(['varset','changeanim','changeanim'],[c['kind'] for c in sites])
        self.assertTrue(all(c['barrier'] is None for c in sites))
        self.assertEqual(0,sites[-1]['persistent'])

    def test_ground_reaction_compilation_is_scoped(self):
        self.assertEqual('H', header([('movetype','H')], ground_reaction=True)['movetype']['value'])
        row = dict(line=1, type='hitvelset', entries=[('type','hitvelset'), ('trigger1','gethitvar(xvel) != 0'), ('x','1')])
        compiled = compile_site(row, ground_reaction=True)
        self.assertIsNone(compiled['barrier'])
        self.assertEqual('ghv.xvel',compiled['condition']['args'][0]['value'])
        with self.assertRaises(ValueError):
            compile_site(row)

    def test_fall_recover_reads_only_ground_reaction(self):
        row=dict(line=1,type='changestate',entries=[('type','changestate'),('trigger1','GetHitVar(fall.recover)=1'),('value','5201')])
        compiled=compile_site(row,ground_reaction=True)
        self.assertIsNone(compiled['barrier'])
        self.assertEqual('ghv.fall.recover',compiled['condition']['args'][0]['value'])
        with self.assertRaises(ValueError):
            compile_site(row)

    def test_borrowed_reaction_reachability(self):
        from mugen_importer.action_bank import _borrowed_reaction_candidates
        def state(n, move, extra):
            return (f'[Statedef {n}]\ntype=A\nmovetype={move}\nphysics=N\n' + extra)
        def hit(n, owner=''):
            return f'[State 200]\ntype=HitDef\ntrigger1=1\nattr=A,SA\ndamage=10\np2stateno={n}\n' + owner
        def change(n, kind='ChangeState'):
            return f'[State 6000]\ntype={kind}\ntrigger1=1\nvalue={n}\n'
        src=state(200,'A',hit(6000)+hit(7000,'p2getp1state=0\n')+hit('var(1)'))
        src+=state(6000,'H',change(6001)+change(6002,'SelfState')+change(6003))
        src+=state(6001,'H',change(6000))+state(6002,'H','')+state(6003,'I',change(6004))+state(6004,'H','')+state(7000,'H','')
        ir=build_ir({'actor':src},'')
        by={x['number']:[x] for x in ir['states']}
        self.assertEqual({6000,6001},_borrowed_reaction_candidates(by))

    def test_borrowed_terminal_recovery_requires_h_edge_and_own_exit(self):
        from mugen_importer.action_bank import _borrowed_reaction_candidates
        prefix=("[Statedef 200]\ntype=A\nmovetype=A\nphysics=N\n[State 200]\ntype=HitDef\ntrigger1=1\nattr=A,SA\ndamage=10\np2stateno=6000\n"
            "[Statedef 6000]\ntype=L\nmovetype=H\nphysics=N\n[State 6000]\ntype=ChangeState\ntrigger1=time=1\nvalue=6001\n")
        body=("[Statedef 6001]\ntype=L\nmovetype=I\nphysics=N\n[State 6001]\ntype=ChangeAnim\ntrigger1=time=0\nvalue=5120\n"
            "[State 6001]\ntype=NotHitBy\ntrigger1=1\nvalue=SCA\n[State 6001]\ntype=HitFallSet\ntrigger1=AnimTime=0\nvalue=1\n"
            "[State 6001]\ntype=SelfState\ntrigger1=AnimTime=0\nvalue=0\nctrl=1\n")
        def candidates(src):
            return _borrowed_reaction_candidates({r['number']:[r] for r in build_ir({'actor':src},'')['states']})
        self.assertEqual({6000,6001},candidates(prefix+body))
        self.assertEqual({6000},candidates(prefix+body.replace('ctrl=1','ctrl=0')))
        self.assertEqual({6000},candidates(prefix+body.replace('type=SelfState','type=ChangeState')))
        self.assertEqual({6000},candidates(prefix+body.replace('type=NotHitBy','type=PowerAdd')))
        self.assertNotIn(6001,candidates((prefix+body).replace('p2stateno=6000','p2stateno=6001')))

    def test_borrowed_anim_operands_are_scoped(self):
        row=dict(line=1,type='changeanim2',entries=[('type','changeanim2'),('trigger1','1'),('elem','2'),('elemtime','1'),('value','100')])
        compiled=compile_site(row,ground_reaction=True)
        self.assertIsNone(compiled['barrier'])
        self.assertEqual(['elem','elemtime','value'],list(compiled['values']))
        self.assertIsNotNone(compile_site(row)['barrier'])
        shake=dict(line=1,type='envshake',entries=[('type','envshake'),('trigger1','1'),('time','12'),('ampl','-6'),('freq','90'),('phase','90')])
        self.assertEqual(['time','ampl','phase','freq'],list(compile_site(shake,ground_reaction=True)['values']))
        self.assertIsNotNone(compile_site(shake)['barrier'])

    def test_legacy_root_attack_shake_without_phase(self):
        shake=dict(line=1,type='envshake',entries=[('type','envshake'),('trigger1','1'),('time','12'),('ampl','4'),('freq','85')])
        self.assertEqual(['time','ampl','freq'],list(compile_site(shake)['values']))
        self.assertIsNotNone(compile_site(shake,legacy_cns=False)['barrier'])

    def test_authored_jump_afterimage_preserves_literal_parameters(self):
        raw='type=AfterImage\ntrigger1=Time=0\ntime=20\nlength=8\npalcontrast=256,256,256\npalpostbright=-25,0,0\npalmul=1,1,1\nframegap=3\nignorehitpause=1'
        row=site(raw)
        self.assertIsNone(row['barrier'])
        self.assertTrue(row['ignoreHitPause'])
        self.assertEqual(expression('20'),row['values']['time'])
        self.assertEqual(expression('-25'),row['values']['palpostbright'])
        self.assertEqual(expression('1'),row['values']['ignorehitpause'])
        self.assertIsNotNone(site(raw.replace('time=20','time=random'))['barrier'])
        self.assertIsNotNone(site(raw.replace('framegap=3','framegap=0'))['barrier'])

    def test_legacy_afterimage_termination_only(self):
        row=dict(line=1,type='afterimagetime',entries=[('type','afterimagetime'),('trigger1','time=0'),('time','0')])
        self.assertIsNone(compile_site(row)['barrier'])
        self.assertIsNotNone(compile_site(row,legacy_cns=False)['barrier'])
        bad={**row,'entries':[('type','afterimagetime'),('trigger1','time=0'),('time','1')]}
        self.assertIsNotNone(compile_site(bad)['barrier'])
        frozen={**row,'entries':row['entries']+[('ignorehitpause','1')]}
        self.assertIsNotNone(compile_site(frozen)['barrier'])

    def test_guard_distance_compilation_is_scoped(self):
        row=dict(line=1,type='changestate',entries=[('type','changestate'),('trigger1','inguarddist'),('value','130')])
        self.assertEqual('inguarddist',compile_site(row,ground_reaction=True)['condition']['value'])
        with self.assertRaises(ValueError):
            compile_site(row)

    @unittest.skipUnless(ENGINE, 'pinned common source unavailable')
    def test_pinned_ground_guard_and_reaction_calls_keep_actual_source_order(self):
        raw=(Path(ENGINE)/'data/common1.cns.zss').read_text('utf-8-sig')
        rows={r['number']:r for r in _common_rows(raw)}
        for n in (120,130,131,140,150,151,152,153,5000,5001,5010,5011,5020,5030,5035,5040,5050,5070,5071,5100,5101,5110,5120):
            self.assertIn(n,rows)
            row=rows[n]
            sites=[compile_site(c,False,True) for c in row['controllers']]
            self.assertTrue(sites)
            self.assertTrue(all(c['barrier'] is None for c in sites), (n,sites))
            origins=[c for c in sites if 'callPath' in c]
            if n not in (130,131,5030,5035,5040,5050,5070,5071,5100,5101,5110,5120):
                self.assertTrue(origins,n)
            self.assertEqual(sorted((c['line'],c.get('callOrdinal',0)) for c in sites),
                             [(c['line'],c.get('callOrdinal',0)) for c in sites])
            for c in origins:
                self.assertTrue(raw.splitlines()[c['line']-1].strip().startswith('call '))
                self.assertIn('{',raw.splitlines()[c['originLine']-1])
                self.assertEqual(c['line'],c['callPath'][0])

    def test_positive_peer_explod_native_zero_id_and_bind(self):
        values=operands('explod',dict(anim='6045',postype='P2',
            pos='ifelse(p2stateno = 5614,ifelse(Enemy,Anim = 5618,-40,-24),0),0',sprpriority='-1',ownpal='1'))
        self.assertEqual('P2',values['postype']['value'])
        self.assertEqual('0',values['id']['value'])
        self.assertEqual('1',values['bindtime']['value'])
        self.assertEqual(expression('-2'),values['removetime'])
        self.assertIn('subject',json.dumps(values['x']))

    def test_anonymous_world_explod_uses_native_unqueryable_id_and_initial_bind(self):
        row=dict(line=1,type='explod',entries=[('type','explod'),('trigger1','time = 0'),
            ('anim','6052'),('postype','p1'),('pos','-32,0'),('facing','-1'),('sprpriority','2'),('ownpal','1')])
        site=compile_site(row)
        self.assertIsNone(site['barrier'])
        self.assertEqual('-',site['values']['id']['value'])
        self.assertEqual('1',site['values']['id']['args'][0]['value'])
        self.assertEqual('1',site['values']['bindtime']['value'])

    @unittest.skipUnless(ENGINE, 'pinned common source unavailable')
    def test_pinned_recovery_lowering_keeps_velocity_and_presentation_sites(self):
        raw=(Path(ENGINE)/'data/common1.cns.zss').read_text('utf-8-sig')
        rows={r['number']:r for r in _common_rows(raw)}
        for state in (5200,5201,5210):
            sites=[compile_site(c,False,True) for c in rows[state]['controllers']]
            self.assertTrue(all(c['barrier'] is None for c in sites),(state,sites))
            self.assertTrue(any(c['kind'] in ('veladd','velset') for c in sites))
        self.assertIn('recoveryimpactfx',[c['type'] for c in rows[5201]['controllers']])
        self.assertIn('palfx',[c['type'] for c in rows[5210]['controllers']])

    def test_source_axes_and_typed_parameter_order(self):
        h = header([('type', 'U'), ('poweradd', 'var(1)'), ('velset', '-2,0'), ('anim', '234')])
        self.assertEqual(['type', 'movetype', 'physics', 'x', 'y', 'anim', 'poweradd'], list(h))
        self.assertEqual(['U', 'I', 'N'], [h[k]['value'] for k in ('type', 'movetype', 'physics')])
        out = operands('hitdef', {'guard.pausetime': '5,6', 'damage': '20,3', 'pausetime': '2,4',
                                  'getpower': 'random,2', 'attr': 'S, NA', 'hitsound': 'S2,3'})
        self.assertEqual(['attr', 'getpower', 'getpower.2', 'damage', 'guarddamage', 'hitsound.bank',
                          'hitsound.group', 'hitsound.number', 'hitpauseattacker', 'hitpausedefender',
                          'guardpauseattacker', 'guardpausedefender'], list(out))
        self.assertEqual('S', out['hitsound.bank']['value'])
        self.assertEqual('var(2)', expression('var(02)')['value'])
        self.assertEqual('movement.yaccel', expression('const(movement.yaccel)')['value'])
        self.assertEqual(['hitcountpersist', 'movehitpersist', 'hitdefpersist', 'anim'], list(header([
            ('anim', '406'), ('hitdefpersist', 'movehit'), ('movehitpersist', 'hitcount > 0'),
            ('hitcountpersist', 'var(3)')]))[3:])
        for fields in ([('anim', '1'), ('anim', '2')], [('movetype', 'H')], [('hitdefpersist', 'gethitvar(xvel)')]):
            with self.assertRaises(ValueError):
                header(fields)
        target = site('type=HitDef\ntrigger1=1\nattr=S,NA\np2stateno=800\np2getp1state=0\nanimtype=HEARD')
        self.assertIsNone(target['barrier'])
        self.assertEqual('HARD',target['values']['animtype']['value'])
        self.assertEqual('800',target['values']['p2stateno']['value'])
        self.assertLess(list(target['values']).index('p2stateno'),list(target['values']).index('p2getp1state'))
        bad_zss = operands('hitdef',{'attr':'S,NA','animtype':'HARD'},legacy_cns=False)
        self.assertEqual('HARD',bad_zss['animtype']['value'])
        with self.assertRaises(ValueError):
            operands('hitdef',{'attr':'S,NA','animtype':'HEARD'},legacy_cns=False)

    def test_hold_loop_and_invalid_air_are_separate(self):
        text = ('[Begin Action 1]\nClsn1Default:1\nClsn1[0]=9,-2,0,-2\n200,1,4,-3,1,HV\n'
                'LoopStart\n200,1,0,0,-1\n[Begin Action 2]\n200,1,0,0,0\n'
                '[Begin Action 3]\ninterpolate offset\n200,1,0,0,1\n'
                '[Begin Action 4]\nClsn2:1\n200,1,0,0,1')
        ok, bad = _air(build_ir({}, text), text)
        self.assertEqual([1], [a['id'] for a in ok])
        self.assertEqual([2, 3, 4], [a['animation'] for a in bad])
        self.assertEqual(1, ok[0]['loop'])
        one, two = ok[0]['elements']
        self.assertEqual((-4, 3), (one['x'], one['y']))
        self.assertEqual([[0, -2, 9, -2]], two['attack'])

    def test_native_legacy_version(self):
        for version in ('1.0', '1.1', '1', '01.01'):
            self.assertFalse(_legacy_distance(version))
        for version in ('', '04,14,2002', '1.2', '1.x', '1,0'):
            self.assertTrue(_legacy_distance(version))

    def test_legacy_corner_push_default(self):
        default = _constants({'base': '[Data]\nlife=1000\n'}, 'base')['profile']
        self.assertTrue(default['legacyCornerPush'])
        modern = _constants({'base': '[Data]\nlife=1000\n[Constants]\nlegacy.cornerpushdefaults=0\n'}, 'base')['profile']
        self.assertFalse(modern['legacyCornerPush'])

    def test_native_push_profile(self):
        profile = _constants({'base': '[Data]\nlife=1000\n[Size]\nweight=75\npushfactor=.5\n'}, 'base')['profile']
        self.assertEqual({'weight': 75, 'factor': 0x3f000000}, profile['bodyPush'])
        default = _constants({'base': '[Data]\nlife=1000\n[Size]\nheight=60\n'}, 'base')['profile']
        self.assertEqual({'weight': 100, 'factor': 0x3f800000}, default['bodyPush'])

    def test_static_def_constants_and_live_reads(self):
        src = '[Data]\nlife=878\npower=4270\n[Size]\nground.front=20\nground.back=18\n'
        src += 'stand.sizebox=-10,-45,15,0\nattack.dist=85\nattack.dist.width=72,5\n'
        profile = _constants({'base': src}, 'base')['profile']
        self.assertEqual((878, 4270), (profile['life'], profile['power']))
        self.assertEqual([0x41700000, 0x41200000, 0xc2340000, 0], profile['standing'])
        self.assertEqual([0x41a00000, 0x41900000, 0xc2700000, 0], profile['crouching'])
        self.assertEqual([0x42900000, 0x40a00000], profile['attackDistance'])
        self.assertEqual(0x42340000, profile['height'])
        self.assertEqual('size.ground.front', expression('const(size.ground.front)')['value'])
        self.assertEqual('hitdefattr', expression('HitDefAttr = SCA, AA')['kind'])
        for extra in ('ground.front = 20', '[fr.Size]', '[Data]\nlife=3'):
            with self.subTest(extra=extra), self.assertRaises(ValueError):
                _constants({'base': src+extra}, 'base')
        with self.assertRaises(ValueError):
            expression('enemy,HitDefAttr = S, NA')

    def test_draw_parameters_and_malformed_elements(self):
        row = '0,0,0,0,2,'
        self.assertEqual([1, 140, 255, 0x3fa00000, 0x3f400000, 0xc1400000],
                         _appearance(row+'hv,AS140D256,1.25,.75,-12'))
        self.assertEqual([1, 120, 0], _appearance(row+',AS120')[:3])
        self.assertEqual([3, 140, 255], _appearance(row+',SAS140')[:3])
        for suffix in ('invalid', 'HH', ',A2', ',A,inf', ',A,,,nan', ',A,1,1,1,1'):
            with self.subTest(suffix=suffix), self.assertRaises(ValueError):
                _appearance(row+suffix)

    def test_zero_time_cells_keep_source_indices(self):
        raw = ('[Begin Action 1]\n0,0,0,0,1\n0,1,0,0,0\n0,2,0,0,1\n'
               '[Begin Action 2]\n0,0,0,0,0\n0,1,0,0,1\n'
               '[Begin Action 3]\n0,0,0,0,2\nLoopStart\n0,1,0,0,0\n0,2,0,0,1\n'
               '[Begin Action 4]\n0,0,0,0,1\nLoopStart\n0,1,0,0,0\n'
               '[Begin Action 5]\n0,0,0,0,0\n0,1,0,0,-1\n')
        ok, refused = _air(build_ir({}, raw), raw)
        self.assertEqual([1, 0, 1], [f['time'] for f in ok[0]['elements']])
        self.assertEqual([1, 2, 3, 5], [r['id'] for r in ok])
        self.assertEqual([4], [r['animation'] for r in refused])

    def test_compiler_sections_keep_source_lines_and_isolate_post_state(self):
        text = '[Statedef 1]\r\n[State 1]\r\n[Statedef +1]\r\n[State +1]'
        self.assertEqual(['[Statedef 1]', '[State 1]', '[Statedef -10]', '[State +1]'],
                         _compiler_source('file', text).splitlines())
        for extra in ('[Statedef missing]', '[Statedef 1', '[Other]\n[State 1]'):
            with self.subTest(extra=extra), self.assertRaises(ValueError):
                _compiler_source('file', text+'\n'+extra)

    def test_selected_case_contract(self):
        trial = dict(name='test', state=86, previous=11, variableWrites={'3': 1}, facing=-1)
        profile = dict(maxPower=3000, life=1000, front=17, back=13)
        self.assertEqual(-1, cases.trial(trial, profile)['facing'])
        physical = dict(name='input', previous=11, keys=[2, 10, 8, 136])
        self.assertEqual(11, cases.physical_trial(physical, profile)['initial']['state'])
        for extra in (dict(state=86), dict(expected=[]), dict(tape=[]), dict(keys=[]), dict(keys=[16384]),
                      dict(seat=2), dict(seat=False),
                      dict(keys=[True]), dict(variableWrites={'2': 13})):
            with self.subTest(extra=extra), self.assertRaises(ValueError):
                cases.physical_trial(physical | extra, profile)
        for extra in (dict(expected=[]), dict(positions=[]), dict(state=-1), dict(variables=[0]),
                      dict(variableWrites={'60': 1}), dict(facing=True), dict(velocity=float('nan')),
                      dict(tape=[dict(tickNo=2, state=0)]), dict(tape=[dict(tickNo=2)]*2),
                      dict(tape=[dict(tickNo=2, hit=1, guarded=1)]),
                      dict(tape=[dict(tickNo=2, counts={'hits': 1})]),
                      dict(tape=[dict(tickNo=2, counts={'hits': 0, 'uniqueHits': 0, 'guards': -1})])):
            with self.subTest(extra=extra), self.assertRaises(ValueError):
                cases.trial(trial | extra, profile)
        with TemporaryDirectory() as t:
            path = Path(t)/'selections.json'
            owner = dict(archive='c'*64, commandSource='a'*64, cases=[trial])
            path.write_text(json.dumps([owner]))
            self.assertEqual([owner], cases.selection_cases(path))
            for data in ('[]', '[{"a":0,"a":1}]', json.dumps([owner | {'commandSource': 'invalid'}]),
                         json.dumps([owner | {'snapshots': []}])):
                path.write_text(data)
                with self.assertRaises(ValueError):
                    cases.selection_cases(path)

    def test_input_survey_has_no_owner_or_winner_and_mirrors_each_sample(self):
        profile = dict(maxPower=3000, life=1000, front=17, back=13)
        rows = list(cases.ground_matrix())
        self.assertEqual(32, len({t['name'] for t in rows}))
        for a, b in zip(rows[:16], rows[16:], strict=True):
            self.assertEqual((0, 1), (a['seat'], b['seat']))
            self.assertEqual((1, -1), (a['facing'], b['facing']))
            self.assertEqual(a['previous'], b['previous'])
            self.assertEqual(a['gap'], b['gap'])
            self.assertEqual([(k & ~12) | ((k & 4) << 1) | ((k & 8) >> 1) for k in a['keys']], b['keys'])
            for row in (a, b):
                self.assertFalse({'state', 'animation', 'command', 'variableWrites', 'archive'} & row.keys())
                cases.physical_trial(row, profile)


@unittest.skipUnless(ENGINE, 'select a pinned private engine with SOURCE_ACTION_ENGINE')
class ActionArchiveTests(unittest.TestCase):
    def setUp(self):
        folder = TemporaryDirectory()
        self.addCleanup(folder.cleanup)
        self.root = Path(folder.name)
        self.engine = Path(ENGINE)

    def test_multiple_archives_shared_command_source_and_no_false_link(self):
        files = samples.owned(self.root)
        first, second, third = banks = [compile_bank(a, self.engine) for a in files]
        self.assertEqual(3, len({b['archive'] for b in banks}))
        for archive, bank in zip(files, banks):
            commands = command_bank(archive, self.engine, True)
            self.assertEqual((commands['archive'], commands['commandSource']), (bank['archive'], bank['commandSource']))
            self.assertEqual(encode(bank), encode(compile_bank(archive, self.engine)))
            self.assertFalse(bank['globalEffectsLinked'] or bank['battleAdmitted'])
            self.assertIn(-1, [s['state'] for s in bank['negativeStates']])
            self.assertFalse(any(k in bank for k in ('ticks', 'snapshots', 'trajectory')))
        self.assertEqual(34, summary(first)['compiled'])
        self.assertTrue({5020,5030,5035,5040,5050,5100,5101,5110,5120}.issubset({s['state'] for s in first['states']}))
        self.assertFalse(second['truncateDistance'])
        self.assertTrue(third['truncateDistance'])
        self.assertEqual([92,151,153,5201,5210], [r['state'] for r in second['rejected']])
        self.assertTrue(all('missing or unsupported entry AIR' in r['reason'] for r in second['rejected'] if r['state'] in (151,153,5201,5210)))
        self.assertIn(-2, [s['state'] for s in second['negativeStates']])
        self.assertEqual([91], [s['state'] for s in second['states'] if any(c['barrier'] for c in s['controllers'])])
        self.assertEqual(2, summary(second)['guarded'])
        self.assertEqual({'helper': 1, 'changestate': 1}, summary(second)['guardedControllers'])
        self.assertEqual({'changestate': 1,'statedef':4}, summary(second)['rejectedSites'])
        self.assertEqual({'-2': {'varadd': 1}}, summary(second)['externalControllers'])
        self.assertEqual(8, summary(second)['selectionControllers'])
        self.assertEqual([901, 401, 401], [int(next(s for s in b['states'] if s['state'] == 73)
                                                      ['header']['anim']['value']) for b in banks])

    def test_shared_def_and_command_bytes_do_not_identify_the_owner(self):
        path = samples.paired_definitions(self.root/'two.zip')
        with self.assertRaisesRegex(ValueError, 'unambiguous DEF'):
            compile_bank(path, self.engine)
        banks = [compile_bank(path, self.engine, s+'/actor.def') for s in ('left', 'right')]
        self.assertTrue(all(b['multipleDefinitions'] for b in banks))
        self.assertEqual(1, len({(b['archive'], b['definitionSource'], b['commandSource']) for b in banks}))
        self.assertNotEqual(banks[0]['definition'], banks[1]['definition'])
        self.assertEqual([401, 404], [int(next(s for s in b['states'] if s['state'] == 73)
                                               ['header']['anim']['value']) for b in banks])
        for b in banks:
            cmd = command_bank(path, self.engine, True, b['definition'])
            self.assertEqual(cmd['commandSource'], b['commandSource'])
            self.assertEqual(73, b['precedence']['suppressedDefinitions'][0]['state'])
            self.assertEqual(0, b['equivalentAir']['actions'][0]['action'])

    def test_native_first_definition_and_duplicate_boundaries(self):
        second = '[Statedef 73]\ntype=S\nanim=402\n'
        b = compile_bank(samples.archive(self.root/'cross.zip', additional=second), self.engine)
        self.assertEqual(['actor.cns', 'extra.cns', 'actor.cmd'], b['order'])
        self.assertEqual(73, b['precedence']['suppressedDefinitions'][0]['state'])
        self.assertEqual('actor.cns', next(s['file'] for s in b['states'] if s['state'] == 73))
        dup = compile_bank(samples.archive(self.root/'same.zip', code=samples.EXTRA+second), self.engine)
        self.assertNotIn(73, [s['state'] for s in dup['states']])
        self.assertIn(73, [s['state'] for s in dup['rejected']])
        b = compile_bank(samples.archive(self.root/'bad-air.zip', air=samples.EXTRA_AIR +
                         '[Begin Action 401]\n200,0,0,0,9\n'), self.engine)
        self.assertIn(401, [a['animation'] for a in b['rejectedAnimations']])
        self.assertIn(73, [s['state'] for s in b['rejected']])

    def test_command_crlf_identity_and_global_only_alias(self):
        cmd = samples.COMMANDS.replace('\n', '\r\n')
        extra = '[Statedef +1]\n[State +1]\ntype=Null\ntrigger1=1\n'
        archive = samples.archive(self.root/'external.zip', cmd=cmd, code=samples.EXTRA + extra)
        b = compile_bank(archive, self.engine)
        self.assertEqual(command_bank(archive, self.engine, True)['commandSource'], b['commandSource'])
        self.assertIn(-10, [s['state'] for s in b['negativeStates']])
        self.assertNotIn(1, [s['state'] for s in b['states']])

    def test_engine_and_common_ownership_are_mandatory(self):
        a = samples.archive(self.root/'a.zip')
        with self.assertRaises(ValueError):
            compile_bank(a, self.root)
        with ZipFile(a, 'a') as z:
            z.writestr('shadow/common1.cns.zss', 'unexpected')
        with self.assertRaisesRegex(ValueError, 'shadowed'):
            compile_bank(a, self.engine)

    def test_standalone_and_whole_import_emit_identical_product(self):
        archive = samples.archive(self.root/'a.zip')
        private = self.root/'private'
        cwd = ROOT/'tools/MugenImporter'
        args = [sys.executable, '-m', 'mugen_importer', str(archive), str(private), '--engine', str(self.engine), '--action-bank']
        subprocess.run(args, cwd=cwd, check=True, capture_output=True)
        self.assertNotEqual(0, subprocess.run(args, cwd=cwd, capture_output=True).returncode)
        ordinary = self.root/'ordinary'
        args = [sys.executable, '-m', 'mugen_importer.combat', '--archive', str(archive),
                '--source-domain', str(ROOT/'tests/fixtures/whole-import/domain.json'),
                '--policy', str(ROOT/'tests/fixtures/generic-import/policy.json'),
                '--fighter-id', 'Check', '--visual-id', 'check', '--output', str(ordinary),
                '--command-bank-engine', str(self.engine), '--action-bank-engine', str(self.engine)]
        subprocess.run(args, cwd=cwd, check=True, capture_output=True)
        self.assertEqual(private.read_bytes(), (ordinary/'source-action-bank.json').read_bytes())
        report = json.loads((ordinary/'import-report.json').read_bytes())
        self.assertTrue(report['gaps'])
        record = report['sourceActionBank']
        self.assertEqual(sha256(private.read_bytes()).hexdigest(), record['sha256'])
        self.assertEqual(json.loads(private.read_bytes())['definitionSource'], record['definitionSource'])
        self.assertFalse(record['multipleDefinitions'])
        self.assertFalse(record['battleAdmitted'] or record['globalEffectsLinked'] or record['selectionLinked'])


if __name__ == '__main__':
    unittest.main()

class ProjectileClashAuthoringTests(unittest.TestCase):
    def test_optional_projectile_clash_geometry_is_strict_and_independent(self):
        from mugen_importer.action_bank import apply_projectile_clash_boxes
        source={'archive':'a'*64,'definitionSource':'b'*64,'animations':[{'id':9,'elements':[
            {'attack':[[1,2,3,4]],'hurt':[[5,6,7,8]]},{'attack':[],'hurt':[[1,1,4,4]]},{'attack':[],'hurt':[]}]}]}
        import copy
        old=copy.deepcopy(source)
        overlay={'schema':'source-projectile-clash-v1','archive':source['archive'],'definitionSource':source['definitionSource'],
                 'frames':[{'animation':9,'element':1,'boxes':[]},{'animation':9,'element':2,'boxes':[[-2,-4,5,8]]}]}
        patched=apply_projectile_clash_boxes(source,overlay)
        self.assertEqual(source,old)
        self.assertEqual(patched['animations'][0]['elements'][0]['projectileClash'],[])
        self.assertEqual(patched['animations'][0]['elements'][1]['projectileClash'],[[-2,-4,5,8]])
        self.assertNotIn('projectileClash',patched['animations'][0]['elements'][2])
        for actual,prior in zip(patched['animations'][0]['elements'],old['animations'][0]['elements']):
            self.assertEqual(actual['attack'],prior['attack'])
            self.assertEqual(actual['hurt'],prior['hurt'])
        self.assertNotEqual(encode(patched),encode(source))
        for bad in [
            {'animation':9,'element':0,'boxes':[]},
            {'animation':10,'element':1,'boxes':[]},
            {'animation':9,'element':1,'boxes':None},
            {'animation':9,'element':1,'boxes':[[1,2,0,3]]},
            {'animation':9,'element':1,'boxes':[[True,2,3,4]]},
            {'animation':9,'element':1,'boxes':[[0,0,2**31,4]]},
            {'animation':9,'element':1,'boxes':[[0,0,1,1]]*129},
            {'animation':9,'element':1,'boxes':[],'attack':[]},
        ]:
            with self.assertRaises(ValueError):
                apply_projectile_clash_boxes(source,{**overlay,'frames':[bad]})
        with self.assertRaises(ValueError):
            apply_projectile_clash_boxes(source,{**overlay,'archive':'c'*64})
        with self.assertRaises(ValueError):
            apply_projectile_clash_boxes(source,{**overlay,'frames':[overlay['frames'][0]]*2})
        self.assertEqual(source,old)

class ProjectileReflectionAuthoringTests(unittest.TestCase):
    def test_explicit_reflection_flags_are_bound_and_independent(self):
        from mugen_importer.action_bank import apply_projectile_reflection
        from copy import deepcopy
        bank={'archive':'a'*64,'definitionSource':'b'*64,'animations':[{'id':5,'elements':[{'attack':[[1,2,3,4]],'hurt':[],'projectileClash':[]},{'attack':[],'hurt':[]}]}]}
        old=deepcopy(bank)
        overlay={'schema':'source-projectile-reflection-v1','archive':bank['archive'],'definitionSource':bank['definitionSource'],
                 'frames':[{'animation':5,'element':1,'reflect':True},{'animation':5,'element':2,'reflectable':True}]}
        result=apply_projectile_reflection(bank,overlay)
        self.assertEqual(bank,old)
        first,second=result['animations'][0]['elements']
        self.assertTrue(first['projectileReflect'])
        self.assertEqual(first['projectileClash'],[])
        self.assertTrue(second['projectileReflectable'])
        self.assertNotIn('projectileReflectable',first)
        self.assertNotIn('projectileReflect',second)
        for row in [{'animation':5,'element':1,'reflect':1},{'animation':5,'element':0,'reflect':True},{'animation':6,'element':1,'reflectable':False},{'animation':5,'element':1},{'animation':5,'element':1,'reflect':True,'attack':[]}]:
            with self.assertRaises(ValueError):
                apply_projectile_reflection(bank,{**overlay,'frames':[row]})
        with self.assertRaises(ValueError):apply_projectile_reflection(bank,{**overlay,'archive':'c'*64})
        with self.assertRaises(ValueError):apply_projectile_reflection(bank,{**overlay,'frames':[overlay['frames'][0]]*2})

class CollisionLayerAuthoringTests(unittest.TestCase):
    def test_frame_allows_independent_typed_layers_without_replacing_native_geometry(self):
        from mugen_importer.action_bank import apply_collision_layers
        from copy import deepcopy
        bank={'archive':'a'*64,'definitionSource':'b'*64,'animations':[{'id':5,'elements':[{'attack':[[1,2,3,4]],'hurt':[[5,6,7,8]],'projectileClash':[]}]}]}
        old=deepcopy(bank)
        row={'animation':5,'element':1,'throwAttack':[[0,0,2,3]],'throwHurt':[],'guard':[[5,5,8,8]],'guardPoint':[[1,1,8,9]],'reversal':[]}
        overlay={'schema':'source-collision-layers-v1','archive':bank['archive'],'definitionSource':bank['definitionSource'],'frames':[row]}
        result=apply_collision_layers(bank,overlay)
        self.assertEqual(bank,old)
        frame=result['animations'][0]['elements'][0]
        for k in ('throwAttack','throwHurt','guard','guardPoint','reversal'): self.assertEqual(frame[k],row[k])
        for k in ('attack','hurt','projectileClash'): self.assertEqual(frame[k],old['animations'][0]['elements'][0][k])
        for bad in [{'animation':5,'element':1,'guard':None},{'animation':5,'element':1,'guardPoint':[[2,0,1,3]]},
                    {'animation':5,'element':1,'throwAttack':[[1,False,2,3]]},{'animation':5,'element':1,'attack':[]},
                    {'animation':5,'element':2,'guard':[]}, {'animation':5,'element':1}]:
            with self.assertRaises(ValueError): apply_collision_layers(bank,{**overlay,'frames':[bad]})
        with self.assertRaises(ValueError): apply_collision_layers(bank,{**overlay,'archive':'x'*64})
        with self.assertRaises(ValueError): apply_collision_layers(bank,{**overlay,'frames':[row,row]})
        rule={'mode':'forceGuard','postures':'SCA','classes':'NA,SA,HA,SP'}
        with_rule={**row,'guardPointRule':rule}
        self.assertEqual(apply_collision_layers(bank,{**overlay,'frames':[with_rule]})['animations'][0]['elements'][0]['guardPointRule'],rule)
        for invalid in [{**rule,'mode':'keepState'},{**rule,'postures':'SS'},{**rule,'classes':'NT'},{**rule,'classes':'NA,NA'}]:
            with self.assertRaises(ValueError):apply_collision_layers(bank,{**overlay,'frames':[{**row,'guardPointRule':invalid}]})
        with self.assertRaises(ValueError):apply_collision_layers(bank,{**overlay,'frames':[{**row,'guardPoint':[],'guardPointRule':rule}]})
        retain={**rule,'mode':'retainGuard','chip':'guardDamage','receiverPause':'none'}
        self.assertEqual(apply_collision_layers(bank,{**overlay,'frames':[{**row,'guardPointRule':retain}]})['animations'][0]['elements'][0]['guardPointRule'],retain)
        for invalid in [{**retain,'chip':'unknown'},{**retain,'receiverPause':'unknown'},{k:v for k,v in retain.items() if k!='chip'},{**retain,'mode':'forceGuard'}]:
            with self.assertRaises(ValueError):apply_collision_layers(bank,{**overlay,'frames':[{**row,'guardPointRule':invalid}]})
        projectile={**row,'projectileCancel':[[-10,-5,100,0]],'projectileCancelHurt':[]}
        data=apply_collision_layers(bank,{**overlay,'frames':[projectile]})['animations'][0]['elements'][0]
        self.assertEqual(data['projectileCancel'],projectile['projectileCancel'])
        self.assertEqual(data['projectileCancelHurt'],[])
        self.assertEqual(data['attack'],old['animations'][0]['elements'][0]['attack'])
        self.assertEqual(data['projectileClash'],[])
        with self.assertRaises(ValueError):apply_collision_layers(bank,{**overlay,'frames':[{**row,'projectileCancelHurt':[[2,0,1,0]]}]})
