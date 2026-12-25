import json,sys,tempfile,unittest
from pathlib import Path
ROOT=Path(__file__).resolve().parents[3]
sys.path.insert(0,str(ROOT/'tools/R19F'))
from root_neutral_acceptance import generate

class RootNeutralUnifiedTests(unittest.TestCase):
    def test_existing_root_is_linked_without_making_it_a_selectable_move(self):
        with tempfile.TemporaryDirectory() as d:
            out=generate(Path(d)/'case')
            r=json.loads((out/'import-report.json').read_text())
            self.assertEqual([],r['gaps'])
            config=json.loads((out/'fighter.json').read_text())
            self.assertEqual(17,config['sourceNeutral']['state'])
            self.assertEqual(9000,config['sourceNeutral']['initialAnimation'])
            self.assertTrue(config['sourceNeutral']['inheritAnimation'])
            self.assertEqual({410,411},set(r['installedInFighter']))
            self.assertEqual([17],r['rootNeutralCoverage']['finalLinked'])
            self.assertTrue({9900,9901,9902}<=set(r['resourceDelivery']['actions']))
    def test_unproved_controls_or_missing_resources_fail_closed(self):
        for fault,anchor in [('effect','afterimage'),('unguarded','destroyself'),('motion','velset'),
                             ('missing-air','9912'),('not-opted','shadow'),('no-velocity','velset'),('residual','velocity')]:
            with self.subTest(fault=fault),tempfile.TemporaryDirectory() as d:
                out=generate(Path(d)/'case',fault)
                r=json.loads((out/'import-report.json').read_text());config=json.loads((out/'fighter.json').read_text())
                self.assertTrue(r['gaps'])
                self.assertIn(anchor,json.dumps(r['gaps']).lower())
                self.assertFalse(config['moves'])
                self.assertNotIn('sourceNeutral',config)

    def test_automatic_entry_route_stays_closed_with_precise_diagnostic(self):
        with tempfile.TemporaryDirectory() as d:
            out=generate(Path(d)/'case','automatic-route')
            report=json.loads((out/'import-report.json').read_text())
            self.assertTrue(any(item['field']=='entry' and 'ordered proof' in item['reason']
                                for item in report['gaps']),report['gaps'])
            cfg=json.loads((out/'fighter.json').read_text())
            self.assertFalse(cfg['moves'])
            self.assertNotIn('sourceNeutral',cfg)
