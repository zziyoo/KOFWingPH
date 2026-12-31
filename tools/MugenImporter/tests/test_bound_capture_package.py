import json,os,subprocess,sys,tempfile,unittest
from pathlib import Path
from mugen_importer.admitted_route import archive_digest
ROOT=Path(__file__).resolve().parents[3]
KYO='f86f6b65b8d63a41f2939f02d92244c64c83dd8d991a5b8c1115a5a685adbbeb'
RUGAL='1b5ba6c1281bb735c9a939be18cc5f79e7964c0a4ac9ba4981a3c34b3a19a390'
BODY='82a9757a0c9413402898f9f7de08ce9757ac344e00f44f59b1485e35f5098d93'
CAPTURE='6b5a9f0dd1e4aceb2def515c9569b4d88a97b4de7850ae616418cb6aae02e6cc'

@unittest.skipUnless(os.environ.get('Q288_ARCHIVES') and os.environ.get('Q288_ENGINE'),'private fixtures unavailable')
class CapturePackageTests(unittest.TestCase):
    def test_ordinary_importer_exposes_verified_partial_not_battle_admission(self):
        paths={archive_digest(p):p for p in Path(os.environ['Q288_ARCHIVES']).glob('*.zip')}
        engine=os.environ['Q288_ENGINE']
        with tempfile.TemporaryDirectory() as d:
            p=Path(d);out=p/'capture'
            def run(issuer,receiver,dest):
                return subprocess.run([sys.executable,'-m','mugen_importer',str(issuer),str(dest),'--bound-capture','1410','1415','1420','--receiver-archive',str(receiver),'--engine',engine],cwd=ROOT/'tools/MugenImporter',capture_output=True,text=True)
            r=run(paths[KYO],paths[RUGAL],out);self.assertEqual(0,r.returncode,r.stderr)
            manifest=json.loads((out/'manifest.json').read_bytes());self.assertEqual({'issuer':KYO,'receiver':RUGAL},manifest['archives'])
            self.assertTrue(manifest['verifiedCapture']);self.assertFalse(manifest['battleAdmitted']);self.assertFalse(manifest['wholeRole'])
            self.assertEqual(BODY,archive_digest(out/'body.json'));self.assertEqual(CAPTURE,archive_digest(out/'capture.json'))
            self.assertNotEqual(0,run(paths[RUGAL],paths[KYO],p/'reversed').returncode);self.assertFalse((p/'reversed').exists())
            fix=ROOT/'tests/fixtures'
            result=subprocess.run([sys.executable,'-m','mugen_importer.combat','--archive',str(paths[KYO]),'--receiver-archive',str(paths[RUGAL]),'--policy',str(fix/'generic-import/policy.json'),'--source-domain',str(fix/'whole-import/domain.json'),'--fighter-id','Kyo','--visual-id','kyo','--output',str(p/'audit'),'--admitted-routes','diagnose'],cwd=ROOT/'tools/MugenImporter',capture_output=True,text=True)
            self.assertEqual(0,result.returncode,result.stderr)
            audit=json.loads((p/'audit'/'import-report.json').read_bytes())['sourceRouteAudit']['runtime']
            self.assertEqual(0,audit['matchedProfileCount']);self.assertEqual('no-certified-route',audit['packageStatus'])
            self.assertEqual('kyo-rugal-bound-capture',audit['partialCaptureProfiles'][0]['profile']);self.assertFalse(audit['wholeRoleCertified'])

if __name__=='__main__':unittest.main()
