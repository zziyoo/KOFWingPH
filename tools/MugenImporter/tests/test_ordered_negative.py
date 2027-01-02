import hashlib,json,unittest
from mugen_importer.combat import SourceInputs
from mugen_importer.command_bank import ENGINE,COMPILER_PIN,INPUT_PIN,compile_steps
from mugen_importer import ordered_selection

class OrderedNegativeTest(unittest.TestCase):
    def build(self,negative,extra=None,members=None):
        cmd='[Statedef -1]\n[State -1, move]\ntype=ChangeState\ntrigger1=command="a"\nvalue=200\n'
        sources={'x.cmd':cmd,'x.cns':negative,**(extra or {})}
        info={'definitionMember':'x.def','commandMember':'x.cmd','stateCompilerMembers':members or list(sources)}
        source=SourceInputs(sources,info=info)
        steps,order=compile_steps('a',{})
        bank=dict(schema='source-command-bank-v1',engine=ENGINE,inputSource=INPUT_PIN,compilerSource=COMPILER_PIN,archive='0'*64,commandSource=hashlib.sha256(cmd.encode()).hexdigest(),legacy=True,remap={},commands=[dict(name='a',line=1,origin='character',raw='a',time=15,stepTime=15,autoGreater=True,rawBuffer=1,buffer=1,hitpause=True,pauseEnd=True,shared=True,steps=steps,order=order)],commonSource=None)
        wire=json.dumps(bank,sort_keys=True).encode()
        return ordered_selection.compile_negative(source,'',wire,bank['archive'])

    def test_negative_header_order_and_effects(self):
        out=self.build('[Statedef -2]\n[State -2,b]\ntype=VarAdd\ntrigger1=1\nv=1\nvalue=var(0)\n[Statedef -3]\n[State -3,a]\ntype=VarSet\ntrigger1=1\npersistent=0\nv=0\nvalue=3\n')
        self.assertEqual([-3,-2],[p['state'] for p in out['phases']])
        self.assertEqual(['varset','varadd'],[p['controllers'][0]['effect']['kind'] for p in out['phases']])
        self.assertEqual('x.cns',out['phases'][0]['member'])
        self.assertEqual(64,len(out['phases'][0]['source']))

    def test_missing_def_member_refuses_instead_of_fake_empty_phase(self):
        with self.assertRaisesRegex(ValueError,'member'):
            self.build('[Statedef -3]\n',members=['x.cmd','missing.cns'])

    def test_duplicate_phase_and_negative_four_refuse(self):
        for extra in ({'y.cns':'[Statedef -3]\n'}, {'y.cns':'[Statedef -4]\n'}):
            with self.subTest(extra=extra),self.assertRaises(ValueError):
                self.build('[Statedef -3]\n',extra)

    def test_authoritative_absence_and_reached_unknown_kept(self):
        out=self.build('[Statedef -2]\n[State -2,effect]\ntype=Helper\ntrigger1=0\nstateno=900\n')
        self.assertIsNone(out['phases'][0]['member'])
        self.assertEqual([],out['phases'][0]['controllers'])
        self.assertEqual('unsupported',out['phases'][1]['controllers'][0]['effect']['kind'])

    def test_exact_guard_throw_mask_scope(self):
        prefix='[Statedef -2]\n[State -2,guard]\ntype=NotHitBy\ntrigger1=stateno >= 130\n'
        for attrs,slot in [('value=,AT\ntime=1',0),('value2=, AT\ntime=2',1)]:
            effect=self.build(prefix+attrs)['phases'][1]['controllers'][0]['effect']
            self.assertEqual('guard-throw-mask',effect['kind'])
            self.assertEqual(slot,effect['slot'])
            self.assertEqual(',AT',effect['mask'])
        for attrs in ('value=SCA,AA','value=,AT\nredirectid=1','value=,AT\nvalue2=,AT'):
            self.assertEqual('unsupported',self.build(prefix+attrs)['phases'][1]['controllers'][0]['effect']['kind'])

    def test_exact_reaction_afterimage_receipt(self):
        raw='[Statedef -2]\n[State -2,hit]\ntype=AfterImage\ntrigger1=movetype=H\ntime=1\n'
        effect=self.build(raw)['phases'][1]['controllers'][0]['effect']
        self.assertEqual({'kind':'reaction-afterimage','time':1},effect)
        for tail in ('time=random','time=1\nlength=0','time=1\nredirectid=1'):
            effect=self.build(raw.replace('time=1',tail))['phases'][1]['controllers'][0]['effect']
            self.assertEqual('unsupported',effect['kind'])

    def test_negative_jump_afterimage_source_values_are_retained(self):
        raw='[Statedef -3]\n[State -3,jump]\ntype=AfterImage\ntrigger1=stateno=50\ntime=25\nlength=8\ntimegap=2\nframegap=4\ntrans=add1\npalcontrast=128,128,128\n'
        effect=self.build(raw)['phases'][0]['controllers'][0]['effect']
        self.assertEqual('afterimage-local',effect['kind'])
        self.assertEqual('25',effect['values']['time']['value'])
        self.assertEqual('ADD1',effect['values']['trans']['value'])
        self.assertEqual('unsupported',self.build(raw.replace('time=25','time=random'))['phases'][0]['controllers'][0]['effect']['kind'])

    def test_p2_random_explod_preserves_native_parameters(self):
        raw='[Statedef -2]\n[State -2,explods]\ntype=Explod\ntrigger1=1\nanim=4135\npos=0,-50\npostype=p2\nsprpriority=9\nbindtime=1\nrandom=100,100\nownpal=1\nsupermove=1\n'
        effect=self.build(raw)['phases'][1]['controllers'][0]['effect']
        self.assertEqual('explod-root',effect['kind'])
        self.assertEqual('p2',effect['postype'])
        self.assertEqual('0',effect['id']['value'])
        self.assertEqual('100',effect['randomx']['value'])
        self.assertEqual('100',effect['randomy']['value'])
        self.assertEqual(ordered_selection.expression('-1'),effect['supermovetime'])
        self.assertEqual('unsupported',self.build(raw.replace('100,100','100,100,100'))['phases'][1]['controllers'][0]['effect']['kind'])

    def test_root_poweradd_exact_local_parameters(self):
        raw='[Statedef -2]\n[State -2,energy]\ntype=PowerAdd\ntrigger1=1\nvalue=1\n'
        effect=self.build(raw)['phases'][1]['controllers'][0]['effect']
        self.assertEqual({'kind':'poweradd-root','value':ordered_selection.expression('1')},effect)
        self.assertEqual('unsupported',self.build(raw+'redirectid=1\n')['phases'][1]['controllers'][0]['effect']['kind'])

    def test_root_powerset_preserves_absolute_value_and_refuses_redirect(self):
        raw='[Statedef -2]\n[State -2,energy]\ntype=PowerSet\ntrigger1=power > 2000\nvalue=powermax-1000\n'
        effect=self.build(raw)['phases'][1]['controllers'][0]['effect']
        self.assertEqual({'kind':'powerset-root','value':ordered_selection.expression('powermax-1000')},effect)
        self.assertEqual('unsupported',self.build(raw+'redirectid=1\n')['phases'][1]['controllers'][0]['effect']['kind'])

    def test_legacy_projectile_time_comma_is_not_a_redirect(self):
        x=ordered_selection.expression('ProjHit = 1,1')
        self.assertEqual('binary',x['kind'])
        self.assertEqual('&&',x['value'])
        self.assertEqual('>=',x['args'][0]['value'])
        self.assertEqual('projhittime',x['args'][0]['args'][0]['value'])
        self.assertEqual('0',x['args'][0]['args'][0]['args'][0]['value'])
        self.assertEqual('=',x['args'][1]['value'])
        self.assertEqual('1',x['args'][1]['args'][1]['value'])
        x=ordered_selection.expression('ProjGuarded12 = 0, <= 4')
        self.assertEqual('unary',x['kind'])
        self.assertEqual('!',x['value'])
        self.assertEqual('projguardedtime',x['args'][0]['args'][0]['args'][0]['value'])
        self.assertEqual('12',x['args'][0]['args'][0]['args'][0]['args'][0]['value'])
        self.assertEqual('<=',x['args'][0]['args'][1]['value'])
        self.assertEqual('redirect',ordered_selection.expression('projhit = 2,1')['kind'])
