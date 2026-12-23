import json,tempfile,unittest
from pathlib import Path
from afterimage_reference_probe import BLOBS,REFERENCE,extract,run

class AfterImageEvidenceTests(unittest.TestCase):
    def test_changed_public_source_is_rejected_before_compilation(self):
        with tempfile.TemporaryDirectory() as tmp:
            p=Path(tmp);(p/'char.go').write_text('unverified alternate source')
            with self.assertRaisesRegex(ValueError,'unverified public reference blob char.go'):run(p)
    def test_extraction_keeps_nested_braces_and_exact_top_level_boundary(self):
        src='func sample() {\n\tif true {\n\t\treturn\n\t}\n}\n\nfunc other() {\n}\n'
        self.assertEqual('func sample() {\n\tif true {\n\t\treturn\n\t}\n}\n',extract(src,'func sample('))
        with self.assertRaises(ValueError):extract(src,'func missing(')
    def test_recorded_reference_receipt_preserves_actual_controls_and_scope(self):
        data=json.loads(Path(__file__).with_name('afterimage_reference_evidence.json').read_text())
        self.assertEqual(REFERENCE,data['reference']);self.assertEqual(BLOBS,data['blobs'])
        self.assertEqual('native-function-measured',data['evidenceGrade']);self.assertTrue(all(data['staticControllerAnchors'].values()))
        self.assertEqual(10,len(data['fixedDefaultCommonSourceTokens']));self.assertTrue(all(v==0 for v in data['fixedDefaultCommonSourceTokens'].values()))
        self.assertFalse(data['configuredCustomCommonHostVerified']);self.assertFalse(data['fullReferenceEngineRun']);self.assertFalse(data['pixelCapture'])
        rows=data['rows'];self.assertEqual(20,len(rows));default=[r for r in rows if r['Time']==1 and r['TimeGap']==1]
        self.assertEqual(12,len(default));self.assertEqual(12,data['defaultTimeOneZeroDrawGroups']);self.assertTrue(all(r['Draws']==[0,0] for r in default))
        continuous=[r for r in default if r['Schedule']=='continuous'];self.assertEqual(2,len(continuous));self.assertTrue(all(r['MaxRecords']==[20,20] for r in continuous))
        self.assertEqual(7,data['positiveDrawGroups']);self.assertEqual(7,sum(r['Draws'][0]>0 and r['Draws'][1]>0 for r in rows))
if __name__=='__main__':unittest.main()
