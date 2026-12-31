import os,json,hashlib,subprocess,sys
from pathlib import Path
from tempfile import TemporaryDirectory
import unittest
from mugen_importer.command_bank import compile_steps,compile_bank,COMMON_PIN

class CommandBankTests(unittest.TestCase):
    def test_double_tap_release_and_order(self):
        steps,order=compile_steps('F,F',{})
        self.assertEqual([(k['key'],k['release'],s['greater']) for s in steps for k in s['keys']],
                         [('F',False,False),('F',True,True),('F',False,True)])
        self.assertEqual([2,1,0],order)

    def test_charge_lenient_and_direction_to_button(self):
        steps,order=compile_steps('~30$B,F,x',{'x':'a'})
        self.assertEqual({'key':'B','held':False,'release':True,'lenient':True,'charge':30},steps[0]['keys'][0])
        self.assertEqual([0,1,2],order)
        self.assertEqual('a',steps[-1]['keys'][0]['key'])

    def test_legacy_hold_and_empty_common(self):
        steps,_=compile_steps('/$x+y',{})
        self.assertTrue(all(k['held'] for k in steps[0]['keys']))
        self.assertFalse(steps[0]['keys'][0]['lenient'])
        self.assertEqual(([],[]),compile_steps('',{}))
        for bad in ('F+','F,,a','~~B','*D','D|F','n','/6000B'):
            with self.assertRaises(ValueError,msg=bad):compile_steps(bad,{})

    @unittest.skipUnless(os.getenv('Q292_ARCHIVES') and os.getenv('Q292_ENGINE'),'private archives not selected')
    def test_five_real_banks_and_configured_common(self):
        paths=sorted(Path(os.environ['Q292_ARCHIVES']).glob('*.zip'))
        self.assertEqual(5,len(paths));engine=Path(os.environ['Q292_ENGINE'])
        own=[];with_common=[]
        for a in paths:
            bank=compile_bank(a,engine);common=compile_bank(a,engine,True)
            self.assertEqual(bank['commands'],common['commands'][:len(bank['commands'])])
            self.assertEqual(COMMON_PIN,common['commonSource'])
            self.assertEqual(18,len(common['commands'])-len(bank['commands']))
            own.append(len(bank['commands']));with_common.append(len(common['commands']))
            with TemporaryDirectory() as d:
                with self.assertRaises(ValueError):compile_bank(a,Path(d))
        self.assertEqual([84,98,105,98,88],own)
        self.assertEqual(563,sum(with_common))
        root=Path(__file__).resolve().parents[3]
        with TemporaryDirectory() as d:
            out=Path(d)/'ordinary'
            args=[sys.executable,'-m','mugen_importer.combat','--archive',str(paths[0]),'--policy',str(root/'tests/fixtures/generic-import/policy.json'),
                '--source-domain',str(root/'tests/fixtures/whole-import/domain.json'),'--fighter-id','Proof','--visual-id','proof','--output',str(out),
                '--command-bank-engine',str(engine),'--command-bank-common']
            ret=subprocess.run(args,cwd=root/'tools/MugenImporter',capture_output=True,text=True)
            self.assertEqual(0,ret.returncode,ret.stderr)
            raw=(out/'source-command-bank.json').read_bytes()
            self.assertEqual(compile_bank(paths[0],engine,True),json.loads(raw))
            report=json.loads((out/'import-report.json').read_text())['sourceCommandBank']
            self.assertEqual(hashlib.sha256(raw).hexdigest(),report['sha256'])
            self.assertFalse(report['stateRoutesLinked']);self.assertFalse(report['battleAdmitted'])
            self.assertEqual(102,report['rows'])
if __name__=='__main__':unittest.main()
