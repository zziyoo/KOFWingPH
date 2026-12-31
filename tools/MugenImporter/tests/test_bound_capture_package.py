import json,os,subprocess,sys,tempfile,unittest
from pathlib import Path
from mugen_importer.admitted_route import archive_digest
ROOT=Path(__file__).resolve().parents[3]
KYO='f86f6b65b8d63a41f2939f02d92244c64c83dd8d991a5b8c1115a5a685adbbeb'
RUGAL='1b5ba6c1281bb735c9a939be18cc5f79e7964c0a4ac9ba4981a3c34b3a19a390'
BODY='82a9757a0c9413402898f9f7de08ce9757ac344e00f44f59b1485e35f5098d93'
CAPTURE='6b5a9f0dd1e4aceb2def515c9569b4d88a97b4de7850ae616418cb6aae02e6cc'
FALL='b8e556e647582743370a7ba3d7c24e80dac753337a6362b76dd0628b2b142644'
ENTRY='39c39f9bf3e387e512a90ec93398afb92297731491d291f9c49115a027f82001'
GUARD='cf3ed68c890b6a4c0e13b234044cddb21c498295909cd55ef25b0c23292a046b'

@unittest.skipUnless(os.environ.get('Q288_ARCHIVES') and os.environ.get('Q288_ENGINE'),'private fixtures unavailable')
class CapturePackageTests(unittest.TestCase):
    def test_ordinary_importer_exposes_verified_partial_not_battle_admission(self):
        paths={archive_digest(p):p for p in Path(os.environ['Q288_ARCHIVES']).glob('*.zip')}
        engine=os.environ['Q288_ENGINE']
        with tempfile.TemporaryDirectory() as d:
            p=Path(d);out=p/'capture'
            def run(issuer,receiver,dest,*flags):
                return subprocess.run([sys.executable,'-m','mugen_importer',str(issuer),str(dest),'--bound-capture','1410','1415','1420','--receiver-archive',str(receiver),'--engine',engine,*flags],cwd=ROOT/'tools/MugenImporter',capture_output=True,text=True)
            r=run(paths[KYO],paths[RUGAL],out);self.assertEqual(0,r.returncode,r.stderr)
            manifest=json.loads((out/'manifest.json').read_bytes());self.assertEqual({'issuer':KYO,'receiver':RUGAL},manifest['archives'])
            self.assertTrue(manifest['verifiedCapture']);self.assertFalse(manifest['battleAdmitted']);self.assertFalse(manifest['wholeRole'])
            self.assertEqual(BODY,archive_digest(out/'body.json'));self.assertEqual(CAPTURE,archive_digest(out/'capture.json'))
            self.assertNotEqual(0,run(paths[RUGAL],paths[KYO],p/'reversed').returncode);self.assertFalse((p/'reversed').exists())
            extended=p/'fall'
            r=run(paths[KYO],paths[RUGAL],extended,'--include-fall');self.assertEqual(0,r.returncode,r.stderr)
            v2=json.loads((extended/'manifest.json').read_bytes())
            self.assertEqual('source-partial-capture-v2',v2['schema'])
            self.assertTrue(v2['verifiedOwnedFall']);self.assertFalse(v2['battleAdmitted']);self.assertFalse(v2['wholeRole'])
            self.assertEqual(FALL,archive_digest(extended/'fall.json'))
            for n in ('body.json','capture.json'):self.assertEqual((out/n).read_bytes(),(extended/n).read_bytes())
            self.assertNotEqual(0,run(paths[RUGAL],paths[KYO],p/'reversed-fall','--include-fall').returncode)
            self.assertFalse((p/'reversed-fall').exists())
            full=p/'physical'
            r=run(paths[KYO],paths[RUGAL],full,'--include-entry');self.assertEqual(0,r.returncode,r.stderr)
            v3=json.loads((full/'manifest.json').read_bytes())
            self.assertEqual('source-partial-capture-v3',v3['schema'])
            self.assertEqual('61143b01bd361c906b0d7ba9bfc30d41da4e15d4b010a460db7bbcf2caea7f4a',archive_digest(full/'manifest.json'))
            self.assertTrue(v3['verifiedPhysicalEntry']);self.assertTrue(v3['verifiedOwnedFall'])
            self.assertFalse(v3['battleAdmitted']);self.assertFalse(v3['wholeRole'])
            self.assertEqual(ENTRY,archive_digest(full/'entry.json'))
            for n in ('body.json','capture.json','fall.json'):self.assertEqual((extended/n).read_bytes(),(full/n).read_bytes())
            self.assertNotEqual(0,run(paths[RUGAL],paths[KYO],p/'reversed-entry','--include-entry').returncode)
            self.assertFalse((p/'reversed-entry').exists())
            guarded=p/'guarded'
            r=run(paths[KYO],paths[RUGAL],guarded,'--include-guard');self.assertEqual(0,r.returncode,r.stderr)
            v4=json.loads((guarded/'manifest.json').read_bytes())
            self.assertEqual('source-partial-capture-v4',v4['schema'])
            self.assertEqual('4dfafb690a21f6239fdf777e1cf0572c4f74345b980e56140bc9eb594d06fd78',archive_digest(guarded/'manifest.json'))
            self.assertTrue(v4['verifiedStandingGuard']);self.assertFalse(v4['battleAdmitted'])
            self.assertFalse(v4['wholeRole']);self.assertEqual(GUARD,archive_digest(guarded/'guard.json'))
            for n in ('body.json','capture.json','fall.json','entry.json'):self.assertEqual((full/n).read_bytes(),(guarded/n).read_bytes())
            self.assertNotEqual(0,run(paths[RUGAL],paths[KYO],p/'reversed-guard','--include-guard').returncode)
            self.assertFalse((p/'reversed-guard').exists())
            fix=ROOT/'tests/fixtures'
            result=subprocess.run([sys.executable,'-m','mugen_importer.combat','--archive',str(paths[KYO]),'--receiver-archive',str(paths[RUGAL]),'--policy',str(fix/'generic-import/policy.json'),'--source-domain',str(fix/'whole-import/domain.json'),'--fighter-id','Kyo','--visual-id','kyo','--output',str(p/'audit'),'--admitted-routes','diagnose'],cwd=ROOT/'tools/MugenImporter',capture_output=True,text=True)
            self.assertEqual(0,result.returncode,result.stderr)
            audit=json.loads((p/'audit'/'import-report.json').read_bytes())['sourceRouteAudit']['runtime']
            self.assertEqual(0,audit['matchedProfileCount']);self.assertEqual('no-certified-route',audit['packageStatus'])
            self.assertEqual('kyo-rugal-bound-capture',audit['partialCaptureProfiles'][0]['profile']);self.assertFalse(audit['wholeRoleCertified'])
            self.assertEqual('bound-physical-session-v4',audit['partialCaptureProfiles'][0]['runtimeHost'])
            self.assertEqual('Q291',audit['partialCaptureProfiles'][0]['verifiedGuardEntryStage'])

if __name__=='__main__':unittest.main()
