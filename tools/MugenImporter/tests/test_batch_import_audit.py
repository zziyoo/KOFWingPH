"""Real registered importer batch acceptance on repository-owned archives."""
import hashlib
import json
from pathlib import Path
import subprocess
import sys
import tempfile
import unittest
import zipfile

ROOT = Path(__file__).resolve().parents[3]
SCRIPT = ROOT / 'tools/R19E/batch_import_audit.py'
FIX = ROOT / 'tests/fixtures/whole-import'
POLICY = ROOT / 'tests/fixtures/generic-import/policy.json'


class BatchImportAuditTests(unittest.TestCase):
    def setUp(self):
        self.temp = tempfile.TemporaryDirectory()
        self.addCleanup(self.temp.cleanup)
        self.root = Path(self.temp.name)
        self.manifest = self.root / 'manifest.json'
        self.report = self.root / 'report.json'

    def package(self, name, *, missing=False, bad_source=False):
        path = self.root / name
        definition = '[Info]\nname=Owned\n[Files]\ncmd=private-demo.cns\nanim=owned.air\n'
        if missing:
            definition += 'st=private-missing.cns\n'
        source = (FIX / 'owned.cns').read_text(encoding='utf-8')
        if bad_source:
            source += '\n[Statedef -2]\n[State -2, unsupported]\ntype=PrivateController\ntrigger1=1\n'
        with zipfile.ZipFile(path, 'w') as package:
            package.writestr('private-demo.def', definition)
            package.writestr('private-demo.cns', source)
            package.write(FIX / 'owned.air', 'owned.air')
        return path

    def case(self, label, path, sha=None):
        return {'caseId': label, 'archive': str(path), 'defFile': 'private-demo.def',
                'archiveSha256': sha or hashlib.sha256(path.read_bytes()).hexdigest(),
                'policy': str(POLICY), 'sourceDomain': str(FIX/'domain.json')}

    def run_batch(self, cases, *, ok=True):
        self.manifest.write_text(json.dumps({'schemaVersion': 1, 'cases': cases}), encoding='utf-8')
        result = subprocess.run([sys.executable, '-B', str(SCRIPT), '--manifest', str(self.manifest),
                                 '--output', str(self.report)], capture_output=True, text=True)
        if ok:
            self.assertEqual(result.returncode, 0, result.stderr)
            return json.loads(self.report.read_text(encoding='utf-8'))
        self.assertNotEqual(result.returncode, 0)
        return result

    def test_real_batch_counts_valid_and_archive_gap_separately(self):
        a=self.package('private-good.zip')
        b=self.package('private-gap.zip',missing=True)
        c=self.package('private-unsupported.zip',bad_source=True)
        result=self.run_batch([self.case('OwnedA',a),self.case('OwnedB',b),self.case('OwnedC',c)])
        good,gap,unsupported=result['cases']
        self.assertEqual(good['status'],'compiled')
        self.assertEqual(good['phaseCounts']['locallyGenerated']['root'],4)
        self.assertEqual(good['phaseCounts']['dependencyClosed']['root'],4)
        self.assertEqual(good['phaseCounts']['finalLinked']['root'],4)
        self.assertEqual(good['phaseCounts']['coreVerified']['root'],0)
        self.assertEqual(good['phaseCounts']['windowsVerified']['root'],0)
        self.assertFalse(good['releaseAccepted'])
        self.assertEqual(gap['phaseCounts']['locallyGenerated']['root'],4)
        self.assertEqual(gap['phaseCounts']['finalLinked']['root'],0)
        self.assertEqual(gap['compileStatus'],'incomplete')
        self.assertGreater(gap['gapCount'],0)
        self.assertEqual(unsupported['phaseCounts']['finalLinked']['root'],0)
        self.assertGreater(unsupported['gapCount'],0)
        self.assertEqual(result['totals']['compiledCases'],3)
        self.assertRegex(result['compilerSha256'],r'^[0-9a-f]{64}$')
        self.assertTrue(result['commonGapLayers'])
        self.assertTrue(all('OwnedA' not in entry['caseIds'] for entry in result['commonGapLayers'].values()))
        self.assertEqual(result['totals']['fullyLinkedCases'],1)
        self.assertEqual(result['totals']['runtimeVerifiedCases'],0)
        self.assertEqual(result['totals']['releaseAcceptedCases'],0)
        for row in result['cases']:
            self.assertEqual(sum(row['gapsByLayer'].values()),row['gapCount'])
        self.assertNotIn('private-demo',self.report.read_text(encoding='utf-8'))
        self.assertNotIn('private-good',self.report.read_text(encoding='utf-8'))
        self.assertNotIn('PrivateController',self.report.read_text(encoding='utf-8'))
        self.assertNotIn(str(self.root),self.report.read_text(encoding='utf-8'))

    def test_unavailable_bad_fingerprint_and_invalid_archive_are_not_zero_coverage(self):
        a=self.package('original.zip')
        missing=self.root/'missing.zip'
        broken=self.root/'invalid.zip'; broken.write_bytes(b'not a zip')
        result=self.run_batch([self.case('Missing',missing,'0'*64),self.case('Mismatch',a,'f'*64),
                               self.case('Broken',broken),self.case('Good',a)])
        cases=result['cases']
        self.assertEqual([r['status'] for r in cases],['unavailable','fingerprint-mismatch','compile-error','compiled'])
        self.assertTrue(all(r['phaseCounts'] is None and r['gapCount'] is None for r in cases[:3]))
        self.assertEqual(result['totals']['compiledCases'],1)
        self.assertEqual(result['totals']['unmeasuredCases'],3)
        self.assertEqual(cases[0]['missingInputs'],['archive'])
        self.assertEqual(cases[2]['failureStage'],'archive')

    def test_duplicate_ids_and_existing_output_are_rejected(self):
        a=self.package('owned.zip');row=self.case('Owned',a)
        self.run_batch([row,{**row,'caseId':'owned'}],ok=False)
        self.assertFalse(self.report.exists())
        self.report.write_text('keep me',encoding='utf-8')
        self.run_batch([row],ok=False)
        self.assertEqual(self.report.read_text(encoding='utf-8'),'keep me')

    def test_real_object_archive_counts_graphs_without_runtime_credit(self):
        sys.path.insert(0, str(ROOT/'tools/R19F'))
        from component_acceptance import sff
        fixture = ROOT/'tests/fixtures/r19-f23'
        archive = self.root/'private-lantern.zip'
        with zipfile.ZipFile(archive, 'w') as package:
            for path in sorted(fixture.glob('*')):
                if path.suffix in ('.def','.cns','.air'):
                    package.write(path,path.name)
            package.writestr('lantern.sff',sff())
        row = self.case('OwnedObjects',archive)
        row.update(defFile='lantern.def',policy=str(fixture/'policy.json'),sourceDomain=str(fixture/'domain.json'))
        report = self.run_batch([row])['cases'][0]
        self.assertEqual(report['status'],'compiled')
        self.assertEqual(report['phaseCounts']['dependencyClosed'],{'root':2,'object':3})
        self.assertEqual(report['phaseCounts']['finalLinked'],{'root':2,'object':3})
        self.assertEqual(report['objectGraphs'],1)
        self.assertEqual(report['closedObjectGraphs'],1)
        self.assertEqual(report['finalLinkedObjectGraphs'],1)
        self.assertEqual(report['phaseCounts']['coreVerified'],{'root':0,'object':0})
        self.assertFalse(report['releaseAccepted'])

    def test_partial_final_link_is_not_whole_source_link(self):
        sys.path.insert(0, str(ROOT/'tools/R19E'))
        from batch_import_audit import measure, PHASES
        phases={name:{'root':[73,88],'object':[]} for name in PHASES}
        phases['finalLinked']['root']=[73]
        phases['coreVerified']['root']=[]
        phases['windowsVerified']['root']=[]
        receipt={'status':'isolated-generated-pending-runtime-validation', 'phaseCoverage':phases,'gaps':[]}
        self.assertFalse(measure(receipt)['wholeSourceLinked'])

    def test_wrong_schema_and_pathlike_label_rejected_before_output(self):
        a=self.package('owned.zip');row=self.case('../PrivateName',a)
        self.run_batch([row],ok=False)
        self.assertFalse(self.report.exists())
        self.manifest.write_text('{"schemaVersion":true,"cases":[]}',encoding='utf-8')
        result=subprocess.run([sys.executable,'-B',str(SCRIPT),'--manifest',str(self.manifest),
                               '--output',str(self.report)],capture_output=True,text=True)
        self.assertNotEqual(result.returncode,0)
        self.assertFalse(self.report.exists())

if __name__ == '__main__':
    unittest.main()
