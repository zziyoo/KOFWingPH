import hashlib,json,unittest,os,sys,subprocess
from pathlib import Path
from tempfile import TemporaryDirectory
from mugen_importer.command_bank import compile_steps,ENGINE,INPUT_PIN,COMPILER_PIN
from mugen_importer.combat import SourceInputs
from mugen_importer.ordered_selection import compile_selection

class OrderedSelectionTest(unittest.TestCase):
    def make(self,body,extra=None):
        source='[Statedef -1]\n'+body
        steps,order=compile_steps('a',{})
        bank=dict(schema='source-command-bank-v1',engine=ENGINE,inputSource=INPUT_PIN,compilerSource=COMPILER_PIN,
                  archive='0'*64,commandSource=hashlib.sha256(source.encode()).hexdigest(),legacy=True,remap={},
                  commands=[dict(name='a',line=1,origin='character',raw='a',time=15,stepTime=15,autoGreater=True,
                                 rawBuffer=1,buffer=1,hitpause=True,pauseEnd=True,shared=True,steps=steps,order=order)],commonSource=None)
        wire=json.dumps(bank,sort_keys=True).encode()
        src=SourceInputs({'x.cmd':source,**(extra or {})},info={'commandMember':'x.cmd'})
        return compile_selection(src,'',wire,bank['archive'])
    def test_script_pause_request_defaults_and_refusal(self):
        row=self.make('[State -1,P]\ntype=Pause\ntrigger1=1\ntime=2')['controllers'][0]['effect']
        self.assertEqual('pause-root',row['kind'])
        self.assertEqual('2',row['time']['value'])
        for extra in ('movetime=1','pausebg=0','endcmdbuftime=3','redirectid=7'):
            row=self.make('[State -1,P]\ntype=Pause\ntrigger1=1\ntime=2\n'+extra)['controllers'][0]['effect']
            self.assertEqual('unsupported',row['kind'])

    def test_ordered_velocity_operands(self):
        for kind in ('VelSet','VelAdd','VelMul'):
            row=self.make('[State -1,A]\ntype='+kind+'\ntrigger1=1\ny=vel x\nx=2')['controllers'][0]['effect']
            self.assertEqual(['kind','x','y'], list(row))
            self.assertEqual(kind.lower()+'-root',row['kind'])
        row=self.make('[State -1,B]\ntype=VelSet\ntrigger1=1\nx=2\nredirectid=7')['controllers'][0]['effect']
        self.assertEqual('unsupported',row['kind'])

    def test_ordered_position_operands(self):
        for kind in ("PosAdd","PosSet"):
            row=self.make("[State -1,A]\ntype="+kind+"\ntrigger1=1\ny=pos x\nx=2")["controllers"][0]["effect"]
            self.assertEqual(["kind","x","y"],list(row))
            self.assertEqual(kind.lower()+"-root",row["kind"])
        for extra in ("z=0","redirectid=7"):
            row=self.make("[State -1,B]\ntype=PosAdd\ntrigger1=1\nx=2\n"+extra)["controllers"][0]["effect"]
            self.assertEqual("unsupported",row["kind"])

    def test_width_parameter_order_and_implicit_second_axis(self):
        row=self.make('[State -1,A]\ntype=Width\ntrigger1=1\nedge=10\nplayer=4,5\nvalue=99')['controllers'][0]['effect']
        self.assertEqual(['kind','edge','player'], list(row))
        self.assertEqual(['10'], [v['value'] for v in row['edge']])
        self.assertEqual(['4','5'], [v['value'] for v in row['player']])
        row=self.make('[State -1,B]\ntype=Width\ntrigger1=1\nvalue=3,4')['controllers'][0]['effect']
        self.assertEqual('width-root',row['kind'])
        self.assertEqual(['3','4'],[v['value'] for v in row['value']])

    def test_guard_throw_mask_not_admitted_in_selection(self):
        row=self.make('[State -1,A]\ntype=NotHitBy\ntrigger1=1\nvalue=,AT\ntime=1')['controllers'][0]
        self.assertEqual('unsupported',row['effect']['kind'])
    def test_order_kept_and_unparsed_expression_is_in_place(self):
        d=self.make('[State -1, A]\ntype=ChangeState\ntriggerall=0\ntrigger1=@\nvalue=205\n[State -1,B]\ntype=ChangeState\ntrigger1=command="a"\ntrigger1=ctrl\nvalue=200\n')
        a,b=d['controllers']
        self.assertEqual(a['all'][0]['value'],'0')
        self.assertEqual(a['groups'][0][0]['kind'],'unsupported')
        self.assertEqual([x['kind'] for x in b['groups'][0]],['binary','symbol'])
        self.assertEqual(b['effect']['destination']['value'],'200')
    def test_identical_legacy_ignorehitpause_duplicate_retains_native_first_occurrence(self):
        row=self.make('[State -1,A]\ntype=Null\ntrigger1=1\nignorehitpause=1\nignorehitpause=1')['controllers'][0]
        self.assertEqual('',row['gap'])
        self.assertTrue(row['ignoreHitPause'])
        row=self.make('[State -1,A]\ntype=Null\ntrigger1=1\nignorehitpause=1\nignorehitpause=0')['controllers'][0]
        self.assertTrue(row['gap'])
    def test_root_effects_compile_explicit_ownership(self):
        row=self.make('[State -1,A]\ntype=RemoveExplod\ntrigger1=1\nid=ifelse(teamside=1,4501,4511)')['controllers'][0]
        self.assertEqual('removeexplod-root',row['effect']['kind'])
        self.assertEqual('ifelse',row['effect']['id']['value'])
        row=self.make('[State -1,A]\ntype=Explod\ntrigger1=1\nanim=401\nid=73\npostype=left\nposition=0,0')['controllers'][0]
        self.assertEqual('unsupported',row['effect']['kind'])
        row=self.make('[State -1,A]\ntype=Explod\ntrigger1=1\nanim=401\nid=73\npostype=left\npos=10,gameheight-20\nbindtime=-1\nownpal=1\nontop=1')['controllers'][0]
        self.assertEqual('explod-root',row['effect']['kind'])
        self.assertEqual('left',row['effect']['postype'])
        row=self.make('[State -1,A]\ntype=RemoveExplod\ntrigger1=1\nid=73\nredirectid=64')['controllers'][0]
        self.assertEqual('unsupported',row['effect']['kind'])
    def test_duplicate_global_owner_refused(self):
        with self.assertRaises(ValueError):
            self.make('[State -1,A]\ntype=Null\ntrigger1=1\n',{'x.cns':'[Statedef -1]\n[State -1,B]\ntype=Null\ntrigger1=1\n'})
    def test_numbered_gap_not_silently_removed(self):
        d=self.make('[State -1,A]\ntype=ChangeState\ntrigger1=0\ntrigger3=1\nvalue=200')
        self.assertTrue(d['controllers'][0]['gap'])

    def test_unsupported_duplicate_effect_kept_separate_from_gate(self):
        d=self.make('[State -1,A]\ntype=Helper\ntrigger1=0\npausemovetime=0\npausemovetime=9')
        row=d['controllers'][0]
        self.assertEqual('',row['gap'])
        self.assertEqual('unsupported',row['effect']['kind'])

    @unittest.skipUnless(os.getenv('Q292_ARCHIVES') and os.getenv('Q292_ENGINE'),'private archives not selected')
    def test_actual_ordinary_import_entrypoint_binds_same_selection(self):
        root=Path(__file__).resolve().parents[3]
        archive=next(Path(os.environ['Q292_ARCHIVES']).glob('Kyo*.zip'))
        engine=Path(os.environ['Q292_ENGINE'])
        from mugen_importer.combat import archive_inputs
        from mugen_importer.command_bank import compile_bank
        with TemporaryDirectory() as d:
            out=Path(d)/'ordinary'
            args=[sys.executable,'-m','mugen_importer.combat','--archive',str(archive),'--policy',str(root/'tests/fixtures/generic-import/policy.json'),
                  '--source-domain',str(root/'tests/fixtures/whole-import/domain.json'),'--fighter-id','Proof','--visual-id','proof','--output',str(out),
                  '--command-bank-engine',str(engine),'--command-bank-common','--ordered-selection']
            ret=subprocess.run(args,cwd=root/'tools/MugenImporter',capture_output=True,text=True)
            self.assertEqual(0,ret.returncode,ret.stderr)
            bank=(out/'source-command-bank.json').read_bytes()
            sel=(out/'source-ordered-selection.json').read_bytes()
            src,air,_,prov=archive_inputs(archive)
            self.assertEqual(compile_selection(src,air,bank,prov['zipSha256']),json.loads(sel))
            report=json.loads((out/'import-report.json').read_text())['sourceOrderedSelection']
            self.assertEqual(hashlib.sha256(sel).hexdigest(),report['sha256'])
            self.assertFalse(report['battleAdmitted'])
            self.assertFalse(report['stateExecutionLinked'])

    def test_legacy_varset_ignores_only_known_motion_fields(self):
        row=self.make('[State -1,A]\ntype=VarSet\ntrigger1=1\nvar(2)=3\nsupermovetime=9999\npausemovetime=9')['controllers'][0]
        self.assertEqual('varset',row['effect']['kind'])
        self.assertEqual({'supermovetime':'9999','pausemovetime':'9'},row['effect']['ignoredLegacyFields'])
        unsupported=self.make('[State -1,A]\ntype=VarSet\ntrigger1=1\nvar(2)=3\nredirectid=99')['controllers'][0]
        self.assertEqual('unsupported',unsupported['effect']['kind'])
