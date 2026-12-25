"""Owned CNS global copy: proof, ordered executable operand and fail-closed boundaries."""
import json
from pathlib import Path
import sys
import tempfile
import unittest
import zipfile

ROOT = Path(__file__).resolve().parents[3]
sys.path.insert(0, str(ROOT / 'tools/MugenImporter'))
sys.path.insert(0, str(ROOT / 'tools/R19F'))
from mugen_importer.combat import archive_inputs, compile_character
from root_integer_acceptance import generate

BEFORE = """[State -2, read before the same-pass write]
type=VarSet
trigger1=1
var(32)=var(30)
ignorehitpause=1
"""
AFTER = """[State -2, read after the same-pass write]
type=VarSet
trigger1=1
v=33
value=var(30)
"""

class RootCopyTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.temp = tempfile.TemporaryDirectory()
        cls.root = Path(cls.temp.name)
        output = generate(cls.root / 'source', 'persistent')
        archive = output.parent / 'original.zip'
        with zipfile.ZipFile(archive) as z:
            cls.members = {n:z.read(n) for n in z.namelist()}
        cls.policy = json.loads((output.parent/'clock'/'base'/'policy.json').read_text())
        cls.domain = json.loads((output.parent/'domain.json').read_text())

    @classmethod
    def tearDownClass(cls):
        cls.temp.cleanup()

    def compile(self, name, before=BEFORE, after=AFTER, slots=(30,31,32,33), mutate=lambda text:text):
        archive = self.root / (name+'.zip')
        source = self.members['Neutral/lantern.cns'].decode()
        mark = '[State -2, real resettable slot writer]'
        assert source.count(mark)==1
        source = source.replace('trigger1=GameTime>=4\nvar(30)=9','trigger1=GameTime>=4\nvar(30)=9\nignorehitpause=1')
        source = source.replace('triggerall=var(20)=1','triggerall=var(20)=1\ntriggerall=var(33)=9')
        source = mutate(source.replace(mark,before+mark).replace('[Statedef -1]',after+'[Statedef -1]'))
        with zipfile.ZipFile(archive,'x') as z:
            for path,data in self.members.items():
                z.writestr(path,source.encode() if path=='Neutral/lantern.cns' else data)
        inputs,air,missing,_=archive_inputs(archive,'lantern.def')
        self.assertEqual([],missing)
        domain={**self.domain,'rootIntegerSlots':list(slots)}
        return compile_character(inputs,air,self.policy,'ReturnPilot','owned-global-copy',source_domain=domain)

    def test_native_global_copy_preserves_source_order_and_bound_not_constant(self):
        f,_,r=self.compile('ordered')
        self.assertEqual([],r['gaps'])
        plan=r['sourceObjectPlan']
        writes=plan['globalControllers']
        b=next(x for x in writes if x['slot']=='var(32)')
        mid=next(x for x in writes if x['slot']=='var(30)')
        a=next(x for x in writes if x['slot']=='var(33)')
        self.assertLess(b['order'],mid['order'])
        self.assertLess(mid['order'],a['order'])
        self.assertEqual([True,False],[b['ignoreHitPause'],a['ignoreHitPause']])
        for row in [a,b]:
            self.assertEqual('rootvar',row['value']['kind'])
            self.assertEqual('var',row['value']['value'])
            self.assertEqual(['30','0','9'],[part['value'] for part in row['value']['args']])
        self.assertTrue(f['moves'])
        self.assertTrue(any('var' in json.dumps(x['condition']) and '33' in json.dumps(x['condition']) for x in plan['commandGuards']))

    def test_unproved_or_cyclic_copy_does_not_publish_plan(self):
        variants=[
            ('unowned-destination',BEFORE,AFTER,(30,31,33)),
            ('unowned-source',BEFORE.replace('var(30)','var(29)'),AFTER,(30,31,32,33)),
            ('self',BEFORE.replace('var(30)','var(32)'),AFTER,(30,31,32,33)),
            ('chain',BEFORE,AFTER.replace('var(30)','var(32)'),(30,31,32,33)),
            ('cycle',BEFORE.replace('var(30)','var(33)'),AFTER.replace('var(30)','var(32)'),(30,31,32,33)),
            ('float',BEFORE.replace('var(30)','fvar(30)'),AFTER,(30,31,32,33)),
            ('arithmetic',BEFORE.replace('var(30)','var(30)+1'),AFTER,(30,31,32,33)),
        ]
        for name,before,after,slots in variants:
            with self.subTest(name=name):
                f,_,r=self.compile(name,before,after,slots)
                self.assertNotIn('sourceObjectPlan',r)
                self.assertEqual([],f['moves'])
                self.assertTrue(r['gaps'])

    def test_bounded_provider_add_and_alternate_independent_copy(self):
        add = "[State -2, own bounded increment]\ntype=VarAdd\ntrigger1=var(30)<12\nvar(30)=2\n"
        alternate = "[State -2, alternate source]\ntype=VarSet\ntrigger1=GameTime>=6\nvar(33)=var(31)\n"
        f,_,r=self.compile('bounded-alternate',BEFORE,add+AFTER+alternate)
        self.assertEqual([],r['gaps'])
        plan=r['sourceObjectPlan']
        rows=[w for w in plan['globalControllers'] if w['slot']=='var(33)']
        self.assertEqual(2,len(rows))
        self.assertLess(rows[0]['order'],rows[1]['order'])
        self.assertEqual(['30','0','13'],[p['value'] for p in rows[0]['value']['args']])
        self.assertEqual(['31','0','1'],[p['value'] for p in rows[1]['value']['args']])
        self.assertTrue(f['moves'])
        f,_,r=self.compile('unbounded-provider',BEFORE,add.replace('var(30)<12','alive')+AFTER)
        self.assertNotIn('sourceObjectPlan',r)
        self.assertEqual([],f['moves'])
        self.assertTrue(r['gaps'])

    def test_copy_target_or_provider_must_not_have_another_writer(self):
        extra = "[State -2, unexpected destination add]\ntype=VarAdd\ntrigger1=var(32)<10\nvar(32)=1\n"
        variants = [
            ('destination-add', BEFORE, AFTER+extra, lambda text:text),
            ('other-state-write', BEFORE, AFTER, lambda text:text.replace('[State 410, source offset bank]', '[State 410, conflicting slot]\ntype=VarSet\ntrigger1=Time=0\nvar(30)=3\n[State 410, source offset bank]')),
            ('inline-write', BEFORE, AFTER, lambda text:text.replace('trigger1=GameTime>=4', 'trigger1=(var(30):=3)')),
        ]
        for name,before,after,mutate in variants:
            with self.subTest(name=name):
                f,_,r=self.compile(name,before,after,mutate=mutate)
                self.assertNotIn('sourceObjectPlan',r)
                self.assertEqual([],f['moves'])
                self.assertTrue(r['gaps'])

if __name__=='__main__':
    if len(sys.argv)==3 and sys.argv[1]=='--emit':
        out=Path(sys.argv[2])
        out.mkdir(parents=True,exist_ok=False)
        RootCopyTests.setUpClass()
        try:
            test=RootCopyTests()
            f,_,r=test.compile('runtime')
            test.assertEqual([],r['gaps'])
            (out/'fighter.json').write_text(json.dumps(f))
            (out/'source-object-plan.json').write_text(json.dumps(r['sourceObjectPlan']))
        finally:
            RootCopyTests.tearDownClass()
    else:
        unittest.main()
