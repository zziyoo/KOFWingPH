import json
import os
from pathlib import Path
import subprocess
import sys
from tempfile import TemporaryDirectory
import unittest
import zipfile

ROOT=Path(__file__).resolve().parents[3]
FIX=ROOT/'tests/fixtures/whole-import'
POLICY=ROOT/'tests/fixtures/generic-import/policy.json'

def whole(archive,output,*args):
    return subprocess.run([sys.executable,'-m','mugen_importer.combat','--archive',str(archive),
        '--policy',str(POLICY),'--source-domain',str(FIX/'domain.json'),
        '--fighter-id','OwnedMulti','--visual-id','owned-multi','--output',str(output),*args],
        cwd=ROOT/'tools/MugenImporter',capture_output=True,text=True)

def read(out):
    return json.loads((out/'import-report.json').read_text())

class IntegratedRouteAuditTests(unittest.TestCase):
    def fixture(self,root,altered=False):
        p=root/('modified.zip' if altered else 'synthetic.zip')
        with zipfile.ZipFile(p,'w') as z:
            z.writestr('synthetic.def','[Info]\nname=OwnedSynthetic\nmugenversion=1.0\nlocalcoord=320,240\n[Files]\ncmd=owned.cns\ncns=owned.cns\nanim=owned.air\n')
            for n in ('owned.cns','owned.air'):
                v=(FIX/n).read_text()
                if altered and n=='owned.cns':v=v.replace('164','1550')
                z.writestr(n,v)
        return p

    def test_closed_synthetic_archive_does_not_claim_runtime(self):
        with TemporaryDirectory() as d:
            root=Path(d);archive=self.fixture(root)
            baseline,probe=root/'base',root/'probe'
            self.assertEqual(0,whole(archive,baseline).returncode)
            result=whole(archive,probe,'--admitted-routes','diagnose')
            self.assertEqual(0,result.returncode,result.stderr)
            report=read(probe);audit=report['sourceRouteAudit']
            self.assertEqual(4,audit['staticCoverage']['dependencyClosed'])
            self.assertEqual(0,audit['runtime']['matchedProfileCount'])
            self.assertFalse(audit['runtime']['wholeRoleCertified'])
            self.assertEqual([],audit['runtime']['profiles'])
            self.assertEqual([],report['coverage']['coreVerified'])
            self.assertFalse(report['releaseAccepted'])
            for n in ('fighter.json','binding.json'):
                self.assertEqual((baseline/n).read_bytes(),(probe/n).read_bytes())
            self.assertNotIn('sourceRouteAudit',read(baseline))

    def test_unknown_archive_and_same_state_id_refuse_package_not_static_report(self):
        with TemporaryDirectory() as d:
            root=Path(d);archive=self.fixture(root,True);out=root/'probe'
            result=whole(archive,out,'--admitted-routes','compile','--route-engine',str(root))
            self.assertNotEqual(0,result.returncode)
            audit=read(out)['sourceRouteAudit']
            self.assertEqual('no-certified-route',audit['runtime']['packageStatus'])
            self.assertEqual(0,audit['runtime']['matchedProfileCount'])
            self.assertFalse((out/'admitted-routes').exists())
            self.assertFalse(read(out)['releaseAccepted'])

    def test_explicit_unknown_receiver_keeps_static_coverage_and_has_no_route(self):
        with TemporaryDirectory() as d:
            root=Path(d);archive=self.fixture(root);receiver=self.fixture(root,True);out=root/'probe'
            result=whole(archive,out,'--admitted-routes','diagnose','--receiver-archive',str(receiver))
            self.assertEqual(0,result.returncode,result.stderr)
            audit=read(out)['sourceRouteAudit']
            from mugen_importer.admitted_route import archive_digest
            self.assertEqual(archive_digest(archive),audit['sourceIdentity']['archiveSha256'])
            self.assertEqual(archive_digest(receiver),audit['sourceIdentity']['receiverArchiveSha256'])
            self.assertEqual(4,audit['staticCoverage']['dependencyClosed'])
            self.assertEqual(0,audit['runtime']['matchedProfileCount'])
            self.assertFalse(audit['runtime']['wholeRoleCertified'])

    def test_source_files_have_no_archive_runtime_identity(self):
        with TemporaryDirectory() as d:
            out=Path(d)/'probe'
            result=subprocess.run([sys.executable,'-m','mugen_importer.combat',
                '--source',str(FIX/'owned.cns'),'--air',str(FIX/'owned.air'),
                '--policy',str(POLICY),'--source-domain',str(FIX/'domain.json'),
                '--fighter-id','OwnedMulti','--visual-id','owned-multi','--output',str(out),
                '--admitted-routes','diagnose'],cwd=ROOT/'tools/MugenImporter',capture_output=True,text=True)
            self.assertEqual(0,result.returncode,result.stderr)
            audit=read(out)['sourceRouteAudit']
            self.assertEqual({'kind':'source-files','archiveSha256':None},audit['sourceIdentity'])
            self.assertEqual(4,audit['staticCoverage']['dependencyClosed'])
            self.assertEqual(0,audit['runtime']['matchedProfileCount'])

    @unittest.skipUnless(os.environ.get('Q285_ARCHIVE') and os.environ.get('Q285_ENGINE'),'private source fixture not selected')
    def test_real_archive_package_and_static_gap_stay_separate(self):
        archive=Path(os.environ['Q285_ARCHIVE']);engine=Path(os.environ['Q285_ENGINE'])
        with TemporaryDirectory() as d:
            root=Path(d);out=root/'probe';baseline=root/'baseline'
            self.assertEqual(0,whole(archive,baseline).returncode)
            result=whole(archive,out,'--admitted-routes','compile','--route-engine',str(engine))
            self.assertEqual(0,result.returncode,result.stderr)
            r=read(out);audit=r['sourceRouteAudit'];runtime=audit['runtime']
            self.assertEqual(read(baseline)['coverage'],r['coverage'])
            self.assertEqual(read(baseline)['gaps'],r['gaps'])
            self.assertEqual(1,runtime['matchedProfileCount'])
            self.assertEqual('compiled',runtime['packageStatus'])
            self.assertFalse(runtime['wholeRoleCertified'])
            self.assertFalse(r['releaseAccepted'])
            profile=runtime['profiles'][0]
            self.assertEqual('power-charge-chain',profile['profile'])
            self.assertEqual('admitted-routes/power-charge-chain',profile['package']['relativeDirectory'])
            self.assertTrue((out/profile['package']['relativeDirectory']/'manifest.json').is_file())
            auto=root/'auto'
            auto_result=subprocess.run([sys.executable,'-m','mugen_importer',str(archive),str(auto),
                '--admitted-route','auto','--engine',str(engine)],cwd=ROOT/'tools/MugenImporter',capture_output=True,text=True)
            self.assertEqual(0,auto_result.returncode,auto_result.stderr)
            self.assertIn('power-charge-chain',auto_result.stdout)
            emitted=out/profile['package']['relativeDirectory']
            self.assertEqual(sorted(p.name for p in emitted.iterdir()),sorted(p.name for p in auto.iterdir()))
            for p in emitted.iterdir():
                self.assertEqual(p.read_bytes(),(auto/p.name).read_bytes())
            for n in ('fighter.json','binding.json'):
                self.assertEqual((baseline/n).read_bytes(),(out/n).read_bytes())
            refused=root/'bad-engine'
            result=whole(archive,refused,'--admitted-routes','compile','--route-engine',str(root))
            self.assertNotEqual(0,result.returncode)
            self.assertEqual('failed',read(refused)['sourceRouteAudit']['runtime']['packageStatus'])
            self.assertFalse((refused/'admitted-routes').exists())

if __name__=='__main__':
    unittest.main()
