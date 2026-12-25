"""An original source fighter with no Helpers and a real root-only bank."""
import json
from pathlib import Path
import re
import sys
import tempfile
import unittest
import zipfile

ROOT=Path(__file__).resolve().parents[3]
sys.path.insert(0,str(ROOT/'tools/MugenImporter'))
sys.path.insert(0,str(ROOT/'tools/R19F'))
from mugen_importer.combat import archive_inputs, compile_character
from root_integer_acceptance import generate
from test_r19e4_root_copy import BEFORE, AFTER


class RootOnlyTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.temp=tempfile.TemporaryDirectory()
        cls.root=Path(cls.temp.name)
        output=generate(cls.root/'source','persistent')
        with zipfile.ZipFile(output.parent/'original.zip') as z:
            cls.members={n:z.read(n) for n in z.namelist()}
        cls.policy=json.loads((output.parent/'clock'/'base'/'policy.json').read_text())
        cls.domain=json.loads((output.parent/'domain.json').read_text())
        cls.source=cls.members['Neutral/lantern.cns'].decode()
        # Build another original authored fighter; not an empty version of a
        # runtime object plan. Omit the entire unused creator/body corpus.
        cls.source=re.sub(r'(?ms)^\[Statedef 701\].*?(?=^\[Statedef 17\])','',cls.source)
        cls.source=re.sub(r'(?ms)^\[State (?:410, first release|410, second release shares the source ID|411, reverse source entry|410, source offset bank)\].*?(?=^\[)','',cls.source)
        cls.source=re.sub(r'(?ms)^\[State 17, unreachable for actual root\].*\Z','',cls.source)
        mark='[State -2, real resettable slot writer]'
        cls.source=(cls.source.replace('trigger1=GameTime>=4\nvar(30)=9','trigger1=GameTime>=4\nvar(30)=9\nignorehitpause=1')
                    .replace('triggerall=var(20)=1','triggerall=var(20)=1\ntriggerall=var(33)=9')
                    .replace(mark,BEFORE+mark).replace('[Statedef -1]',AFTER+'[Statedef -1]')
                    .replace('damage=11,1','damage=var(33),1'))
        assert 'type=Helper' not in cls.source and 'Statedef 701' not in cls.source

    @classmethod
    def tearDownClass(cls):
        cls.temp.cleanup()

    def compile(self,name,mutate=lambda s:s,domain_mutate=lambda d:d):
        path=self.root/(name+'.zip')
        with zipfile.ZipFile(path,'x') as z:
            for member,original in self.members.items():
                z.writestr(member,mutate(self.source).encode() if member=='Neutral/lantern.cns' else original)
        sources,air,missing,_=archive_inputs(path,'lantern.def')
        self.assertEqual([],missing)
        domain={**self.domain,'rootIntegerSlots':[20,30,31,32,33],
                'sourceObjects':{'schemaVersion':2,'rootOnly':True}}
        return compile_character(sources,air,self.policy,'RootPilot','owned-root-only',source_domain=domain_mutate(domain))

    def test_compiles_genuine_root_owned_source_without_object_program(self):
        f,_,r=self.compile('root-only')
        self.assertEqual([],r['gaps'])
        plan=r['sourceObjectPlan']
        self.assertIs(True,plan['rootOnly'])
        for key in ('definitions','spawnRules','commandRoutes'):
            self.assertEqual([],plan[key])
        self.assertEqual(['var(20)','var(30)','var(31)','var(32)','var(33)'],plan['rootVariableSlots'])
        self.assertEqual([20,30,31,32,33],plan['rootNativeIntegers']['slots'])
        self.assertEqual(17,f['sourceNeutral']['state'])
        self.assertEqual({410,411},{int(m['moveId'].removeprefix('RootPilotState')) for m in f['moves']})
        self.assertTrue(plan['commandGuards'])
        self.assertTrue(any(w['value']['kind']=='rootvar' for w in plan['globalControllers']))
        strike=next(m for m in f['moves'] if m['moveId'].endswith('410'))
        self.assertIn('"rootvar"',json.dumps(strike['sourceProgram']))

    def test_unsupported_corpus_never_publishes_empty_plan(self):
        variants=[
            ('helper',lambda s:s.replace('[Statedef -1]','[State -2, unknown object]\ntype=Helper\ntrigger1=1\nid=1\nstateno=410\n[Statedef -1]')),
            ('read-helper',lambda s:s.replace('trigger1=GameTime>=4','trigger1=NumHelper(0)=0')),
            ('effect',lambda s:s.replace('[State 410, actual root strike]','[State 410, unowned effect]\ntype=Explod\ntrigger1=Time=0\nanim=9000\n[State 410, actual root strike]')),
            ('action-palette',lambda s:s.replace('[State 410, actual root strike]','[State 410, color]\ntype=PalFX\ntrigger1=Time=0\ntime=2\nadd=0,0,0\nmul=256,256,256\n[State 410, actual root strike]')),
            ('extra-slot',lambda s:s.replace('[Statedef -1]','[State -2, unowned cell]\ntype=VarSet\ntrigger1=1\nvar(34)=1\n[Statedef -1]')),
            ('missing-mode',lambda s:s.replace('Var(31)=1','1').replace('ifelse(var(31)=1,9901,9900)','9901')),
            ('unsupported-foreign',lambda s:s.replace('trigger1=GameTime>=4','trigger1=EnemyNear,AnimTime>=4')),
        ]
        for name,mutate in variants:
            with self.subTest(name=name):
                f,_,r=self.compile(name,mutate)
                self.assertNotIn('sourceObjectPlan',r)
                self.assertTrue(r['gaps'])
                self.assertEqual([],f['moves'])

    def test_explicit_disjoint_domain_required(self):
        # The legacy gate still rejects an otherwise valid no-Helper corpus.
        f,_,r=self.compile('legacy',domain_mutate=lambda d:{**d,'sourceObjects':{'schemaVersion':2}})
        self.assertNotIn('sourceObjectPlan',r)
        self.assertFalse(f['moves'])
        for name,patch in [
            ('false',{'sourceObjects':{'schemaVersion':2,'rootOnly':False}}),
            ('native-entry',{'nativeRoundEntry':True}),
            ('float',{'rootFloatSlots':[1]}),
            ('object-markers',{'sourceObjects':{'schemaVersion':2,'rootOnly':True,'attackStateObjects':[410]}}),
        ]:
            with self.subTest(name=name),self.assertRaises(ValueError):
                self.compile(name,domain_mutate=lambda d:{**d,**patch})

if __name__=='__main__':
    if len(sys.argv)==3 and sys.argv[1]=='--emit':
        out=Path(sys.argv[2]);out.mkdir(parents=True,exist_ok=False)
        RootOnlyTests.setUpClass()
        try:
            test=RootOnlyTests()
            f,_,r=test.compile('runtime')
            test.assertEqual([],r['gaps'])
            (out/'fighter.json').write_text(json.dumps(f))
            (out/'source-object-plan.json').write_text(json.dumps(r['sourceObjectPlan']))
        finally:
            RootOnlyTests.tearDownClass()
    else:
        unittest.main()
