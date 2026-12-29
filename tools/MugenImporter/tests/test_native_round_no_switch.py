"""Explicit native anim=-1 equals omission at the proved round host entries."""
import json,os,re,subprocess,sys,tempfile,unittest,zipfile
from pathlib import Path
ROOT=Path(__file__).resolve().parents[3]
sys.path.insert(0,str(ROOT/'tools/R19F'))
from root_entry_acceptance import generate

class NativeRoundNoSwitchTests(unittest.TestCase):
    def variant(self,base,root,case,changes):
        archive=root/(case+'.zip')
        with zipfile.ZipFile(base.parent/'original.zip') as old,zipfile.ZipFile(archive,'w') as new:
            for name in old.namelist():
                data=old.read(name)
                if name=='Neutral/lantern.cns':
                    src=data.decode()
                    for state,value in changes.items():
                        pattern=rf'(\[Statedef {state}\]\n)'
                        src,n=re.subn(pattern,lambda m:m[0]+'anim='+value+'\n',src,flags=re.I)
                        self.assertEqual(1,n)
                    data=src.encode()
                new.writestr(name,data)
        out=root/case
        cp=subprocess.run([sys.executable,'-B','-m','mugen_importer.combat','--archive',str(archive),
            '--def-file','lantern.def','--source-domain',str(base.parent/'domain.json'),
            '--policy',str(base.parent/'policy.json'),'--fighter-id','KiteOwner',
            '--visual-id','owned-entry','--load-resources','--output',str(out)],
            cwd=ROOT,env={**os.environ,'PYTHONPATH':str(ROOT/'tools/MugenImporter')},capture_output=True,text=True)
        self.assertEqual(0,cp.returncode,cp.stderr+cp.stdout)
        return out,json.loads((out/'import-report.json').read_text())

    def test_explicit_no_switch_birth_and_neutral_return_are_identical_to_omission(self):
        with tempfile.TemporaryDirectory() as t:
            root=Path(t);base=generate(root/'baseline')
            for case,updates in [('entry',{5900:'-1'}),('neutral',{17:'-1'}),('both',{5900:'-1',17:'-1'})]:
                with self.subTest(case=case):
                    out,r=self.variant(base,root,case,updates)
                    self.assertEqual([],r['gaps'])
                    for name in ('fighter.json','binding.json','source-object-plan.json'):
                        self.assertEqual(json.loads((base/name).read_text()),json.loads((out/name).read_text()))
                    self.assertTrue(r['nativePositiveEntryCoverage']['finalLinked'])

    def test_unsupported_negative_or_different_native_host_animation_is_not_admitted(self):
        with tempfile.TemporaryDirectory() as t:
            root=Path(t);base=generate(root/'baseline')
            for case,updates in [('bad-host',{5900:'-2'}),('bad-neutral',{17:'-2'}),('explicit-host',{5900:'9900'})]:
                with self.subTest(case=case):
                    out,r=self.variant(base,root,case,updates)
                    self.assertTrue(r['gaps'])
                    self.assertFalse((out/'source-object-plan.json').exists())

if __name__=='__main__':unittest.main()
