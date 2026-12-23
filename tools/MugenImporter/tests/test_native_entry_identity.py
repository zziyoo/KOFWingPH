import json,sys,tempfile,unittest
from pathlib import Path
ROOT=Path(__file__).resolve().parents[3]
sys.path.insert(0,str(ROOT/'tools/R19F'))
from root_entry_identity_acceptance import generate
def read(p,n):return json.loads((p/n).read_text())
def walk(n):
    yield n
    for x in n.get('args',[]):yield from walk(x)
class NativeEntryIdentityImportTests(unittest.TestCase):
    def test_real_archive_keeps_native_entry_order_and_external_pair_gate(self):
        with tempfile.TemporaryDirectory() as t:
            out=generate(Path(t)/'amber');r=read(out,'import-report.json')
            self.assertEqual([],r['gaps']);p=read(out,'source-object-plan.json')
            self.assertEqual('required-at-roster-load',r['rootIdentityPairing'])
            self.assertEqual('isolated-generated-requires-pair',r['status'])
            self.assertTrue(r['resourceDelivery']['decodedPages'])
            self.assertFalse(r['releaseAccepted'])
            self.assertEqual([],r['rootNeutralCoverage']['finalLinked'])
            self.assertEqual([],r['rootNeutralCoverage']['dependencyClosed'])
            self.assertTrue(r['nativePositiveEntryCoverage']['wholeLocalProgram'])
            self.assertFalse(r['nativePositiveEntryCoverage']['finalLinked'])
            self.assertFalse(r['nativePositiveEntryCoverage']['dependencyClosed'])
            self.assertEqual({'root':[],'object':[]},r['phaseCoverage']['finalLinked'])
            rows=p['nativeRoundEntry']['writes']
            self.assertEqual([30,31],[x['first'] for x in rows if 'identityCondition' in x])
            g=rows[-2]['identityCondition']
            self.assertEqual({'p2.name','enemy.authorname'},{x['value'] for x in walk(g) if x['kind']=='identityeq'})
            self.assertTrue(any(x['kind']=='group' and x['value']=='||' for x in walk(g)))
            self.assertEqual({'entrylife','entrytime','roundsexisted'},{x['value'] for x in walk(g) if x['kind']=='symbol'})
            self.assertEqual({'name':'Amber Entry','authorName':'Blue Studio'},p['rootIdentity'])
    def test_native_peer_provider_and_self_only_condition(self):
        with tempfile.TemporaryDirectory() as t:
            for case,paired in [('cobalt',False),('self-only',True)]:
                out=generate(Path(t)/case,case);r=read(out,'import-report.json');self.assertEqual([],r['gaps'])
                self.assertIn('rootIdentity',read(out,'source-object-plan.json'))
                self.assertEqual(paired,r.get('rootIdentityPairing')=='required-at-roster-load')
    def test_unproved_early_identity_and_nonliteral_writes_stay_blocked(self):
        for case in ('disabled','near','dynamic','float','unowned','duplicate','redirect','no-predicate','bad-literal','global','missing','resource-gap'):
            with self.subTest(case=case),tempfile.TemporaryDirectory() as t:
                out=generate(Path(t)/case,case);r=read(out,'import-report.json')
                self.assertTrue(r['gaps'])
                self.assertFalse((out/'source-object-plan.json').exists())
                self.assertFalse(read(out,'fighter.json')['moves'])
                self.assertFalse(r['nativePositiveEntryCoverage']['finalLinked'])
                if case=='resource-gap':
                    self.assertFalse(r['nativePositiveEntryCoverage'].get('intraArchiveDependencyClosed',False))
                    self.assertEqual([],r['rootNeutralCoverage'].get('intraArchiveDependencyClosed',[]))
                    self.assertEqual([],r['coverage'].get('intraArchiveRootClosed',[]))
                    self.assertTrue(all(not c.get('intraArchiveDependencyClosed',False)
                                        for c in r.get('objectComponents',{}).get('components',())))
if __name__=='__main__':unittest.main()
