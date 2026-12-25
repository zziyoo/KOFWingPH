import json,sys,tempfile,unittest
from pathlib import Path

ROOT=Path(__file__).resolve().parents[3]
sys.path.insert(0,str(ROOT/'tools/R19F'))
from root_identity_acceptance import generate

def read(target,name):return json.loads((target/name).read_text())
def walk(e):
    yield e
    for x in e.get('args',[]):yield from walk(x)

class RootIdentityImportTests(unittest.TestCase):
    def test_real_source_metadata_and_predicates_form_a_pending_peer_dependency(self):
        with tempfile.TemporaryDirectory() as t:
            root=Path(t)
            for case,meta in [('amber',{'name':'Amber Actor','authorName':'Blue Lab'}),
                              ('cobalt',{'name':'Cobalt Actor','authorName':'Red Lab'})]:
                out=generate(root/case,case);r=read(out,'import-report.json');p=read(out,'source-object-plan.json')
                self.assertEqual([],r['gaps'])
                self.assertEqual(meta,p['rootIdentity'])
                self.assertEqual('required-at-roster-load',r['rootIdentityPairing'])
                self.assertEqual('isolated-generated-requires-pair',r['status'])
                self.assertFalse(r['releaseAccepted'])
                self.assertTrue(r['installedInFighter']) # local generated config, not genuinely paired
                self.assertEqual([],r['coverage']['dependencyClosed'])
                self.assertEqual({'root':[],'object':[]},r['phaseCoverage']['finalLinked'])
                self.assertTrue(r['resourceDelivery']['decodedPages'])
                self.assertTrue(all(c['intraArchiveDependencyClosed'] and not c['finalLinked']
                                    for c in r['objectComponents']['components']))
                nodes=[n for c in p['globalControllers'] for n in walk(c['condition']) if n['kind']=='identityeq']
                self.assertEqual({'self.name','self.authorname','enemy.name','enemy.authorname'},{n['value'] for n in nodes})
                self.assertTrue(all(n['args'][0]['kind']=='identityliteral' for n in nodes))
                raw=read(out,'source-ir.json')
                self.assertNotIn('rootIdentity',raw.get('sourceInfo',{}))
                self.assertNotIn('authorName',raw.get('sourceInfo',{}))

    def test_self_only_and_identity_only_provider_do_not_claim_missing_peer(self):
        with tempfile.TemporaryDirectory() as t:
            for case in ('self-only','provider'):
                out=generate(Path(t)/case,case);r=read(out,'import-report.json');p=read(out,'source-object-plan.json')
                self.assertEqual([],r['gaps']);self.assertIn('rootIdentity',p)
                self.assertNotIn('rootIdentityPairing',r)
                self.assertTrue(r['coverage']['linked'])

    def test_unproved_identity_scope_and_distinct_native_selectors_stay_blocked(self):
        for case in ('disabled','missing','duplicate','unquoted','nonascii','p2','enemy1','near','literal','resource-gap'):
            with self.subTest(case=case),tempfile.TemporaryDirectory() as t:
                out=generate(Path(t)/'case',case);r=read(out,'import-report.json')
                self.assertTrue(r['gaps']);self.assertFalse((out/'source-object-plan.json').exists())
                self.assertFalse(read(out,'fighter.json')['moves'])
                if case=='resource-gap':
                    self.assertFalse(r['rootIdentityCoverage']['finalLinked'])
                    self.assertEqual({'root':[],'object':[]},r['phaseCoverage']['finalLinked'])

if __name__=='__main__':unittest.main()
