"""Actual archive compilation, ordered command competition + authored neutral."""
import json
import sys
import tempfile
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[3]
sys.path.insert(0, str(ROOT / 'tools/R19F'))
from root_neutral_acceptance import generate


class Q161OrderedNeutralTests(unittest.TestCase):
    def compile(self, fault):
        with tempfile.TemporaryDirectory() as d:
            target = generate(Path(d) / 'case', fault)
            return tuple(json.loads((target / name).read_text())
                         for name in ('fighter.json', 'import-report.json'))

    def test_narrow_and_fallback_link_in_source_order_with_owned_neutral(self):
        f, r = self.compile('q161-valid')
        self.assertFalse(r['gaps'], r['gaps'])
        self.assertEqual([410, 411], r['installedInFighter'])
        self.assertEqual([17], r['rootNeutralCoverage']['finalLinked'])
        moves = f['moves']
        self.assertEqual([410, 411], [m['sourceProgram']['state'] for m in moves])
        self.assertEqual(moves[0]['commandId'], moves[1]['commandId'])
        self.assertEqual({'numerator': 2097151, 'denominator': 65536},
                         moves[0]['maximumStartBodyDistance'])
        self.assertFalse(moves[1].get('maximumStartBodyDistance'))

    def test_missing_body_cannot_steal_the_same_command(self):
        f, r = self.compile('q161-missing')
        self.assertIn(410, r['coverage']['generated'])
        self.assertNotIn(411, r['coverage']['generated'])
        self.assertFalse(r['coverage']['dependencyClosed'])
        self.assertFalse(f['moves'])
        self.assertNotIn('sourceNeutral', f)
        self.assertTrue(any(g.get('state') == 411 and 'AIR' in g['reason']
                            for g in r['gaps']), r['gaps'])

    def test_competing_unconditional_routes_are_not_reordered(self):
        f, r = self.compile('q161-conflict')
        self.assertFalse(r['coverage']['dependencyClosed'])
        self.assertFalse(f['moves'])
        self.assertTrue({410, 411} <= {g['state'] for g in r['gaps']
                        if 'source order' in g['reason']}, r['gaps'])

    def test_unknown_target_never_becomes_an_installed_fallback(self):
        f, r = self.compile('q161-unknown-target')
        self.assertFalse(r['coverage']['dependencyClosed'])
        self.assertFalse(f['moves'])
        self.assertNotIn(99912, r['coverage']['parsed'])
        self.assertTrue(any('missing source state 99912' in g['reason']
                            for g in r['gaps']), r['gaps'])
