import json,sys,tempfile,unittest
from pathlib import Path
ROOT=Path(__file__).resolve().parents[3]
sys.path.insert(0,str(ROOT/'tools/R19F'))
from root_neutral_acceptance import generate

class AutomaticRootDispatchTests(unittest.TestCase):
    def test_global_automatic_is_not_a_command_and_has_real_providers(self):
        with tempfile.TemporaryDirectory() as d:
            out=generate(Path(d)/'case','f51-live');r=json.loads((out/'import-report.json').read_text())
            self.assertEqual([],r['gaps'])
            f=json.loads((out/'fighter.json').read_text())
            self.assertEqual({410,411},set(r['installedInFighter']))
            self.assertEqual(1,len(f['sourceNeutral']['automaticEntries']))
            self.assertEqual(410,f['sourceNeutral']['automaticEntries'][0]['fromState'])
            self.assertIn('var(24)',json.dumps(r['automaticRootCoverage']))
    def test_ordered_prefix_copies_are_not_global_or_command_sites(self):
        with tempfile.TemporaryDirectory() as d:
            out=generate(Path(d)/'case','f51-prefix');r=json.loads((out/'import-report.json').read_text())
            self.assertEqual([],r['gaps'])
            f=json.loads((out/'fighter.json').read_text());rows=f['sourceNeutral']['minusOnePrefix']
            self.assertEqual([('var(25)','var(24)'),('var(26)','var(25)')],[(v['slot'],v['source']) for v in rows])
            self.assertEqual(2,len(r['automaticRootCoverage']['prefixWriters']))
    def test_unproved_providers_never_link(self):
        for fault,key in [('walk','21'),('unknown','var(59)'),('holdctrl','ctrl'),('index','enemynear'),('late-copy','var(26)'),('clock-range','time'),('noe3','e3'),('current','successor')]:
            with self.subTest(fault=fault),tempfile.TemporaryDirectory() as d:
                out=generate(Path(d)/'case','f51-'+fault)
                r=json.loads((out/'import-report.json').read_text());f=json.loads((out/'fighter.json').read_text())
                self.assertFalse(f['moves']);self.assertNotIn('sourceNeutral',f)
                self.assertIn(key,str(r['automaticRootCoverage']['blocked']).lower())

    def test_different_source_cancels_must_not_alias_one_native_winner(self):
        with tempfile.TemporaryDirectory() as d:
            out=generate(Path(d)/'case','f51-competing-cancels')
            r=json.loads((out/'import-report.json').read_text());f=json.loads((out/'fighter.json').read_text())
            self.assertFalse(f['moves']);self.assertNotIn('sourceNeutral',f)
            self.assertIn('multiple cmd cancel rows',str(r['automaticRootCoverage']['blocked']).lower())
