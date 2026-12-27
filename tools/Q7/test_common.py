"""Real ZIP + pinned engine state-source tests. No fallback by basename alone."""
from hashlib import sha256
import os
from pathlib import Path
import sys
import tempfile
import unittest

ROOT = Path(__file__).resolve().parents[2]
sys.path[:0] = [str(ROOT / 'tools/R19E'), str(ROOT / 'tools/Q7/Native')]
import batch_blocker_matrix as matrix
from verify_common import COMMON, KYO, KRIZ
from mugen_importer.combat import archive_inputs, compile_character


class CommonTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.zip = {sha256(p.read_bytes()).hexdigest(): p for p in Path(os.environ['Q7_ARCHIVES']).glob('*.zip')}
        cls.engine = Path(os.environ['Q7_IKEMEN'])

    def test_real_external_state_binds_but_does_not_create_an_installable_root(self):
        for label, source, n, origin, line, repeats, count in (
            ('KyoOrochiType', KYO, 0, 52, 712, 0, 40), ('Krizalid', KRIZ, 50, 40, 917, 59, 42)):
            with self.subTest(actor=label):
                src, air, missing, _ = archive_inputs(self.zip[source], ikemen_root=self.engine)
                self.assertEqual([], missing)
                f, b, r = compile_character(src, air, matrix.policy_for(label, current=True), 'anonymous', 'anonymous',
                                             source_domain=matrix.domain_for('standard'))
                self.assertEqual('incomplete', r['status'])
                self.assertFalse(f['moves'] or f['commands'] or b['moves'] or r.get('sourceObjectPlan'))
                c = r['nativeCommon']
                self.assertEqual(COMMON, c['sha256'])
                self.assertEqual(count, len(c['selected']))
                self.assertNotIn(121, c['selected'])
                self.assertEqual(repeats, c['repeatedPositiveDefinitions'])
                self.assertEqual([n], r['phaseCoverage']['locallyGenerated']['root'])
                self.assertIn(n, r['phaseCoverage']['parsed']['root'])
                self.assertIn(n, r['coverage']['parsedAllSourceStates'])
                self.assertIn(n, r['phaseCoverage']['blockedUpstream']['root'])
                self.assertNotIn(n, r['phaseCoverage']['dependencyClosed']['root'])
                self.assertNotIn(n, r['phaseCoverage']['finalLinked']['root'])
                product, = c['products']
                self.assertEqual(n, product['program']['state'])
                self.assertEqual(4 if n == 0 else 2, len(product['program']['blocks']))
                self.assertFalse(product['finalLinked'] or product['dependencyClosed'])
                self.assertNotIn(50 - n, c['selected'])
                row, = [s for s in r['states'] if s['state'] == origin]
                edge, = [e for e in row['dependencies'] if e.get('line') == line]
                self.assertEqual((n, None, 'ikemen-common-zss', 23 if n == 0 else 145),
                                 (edge['target'], edge['adapter'], edge['provider'], edge['definitionLine']))
                self.assertFalse(any(g.get('state') == origin and g.get('line') == line and
                                     'missing source state' in g['reason'] for g in r['gaps']))

    def test_archive_alone_does_not_invent_a_state(self):
        for source in (KYO, KRIZ):
            s, _, missing, _ = archive_inputs(self.zip[source])
            self.assertEqual(['stcommon'], [g['field'] for g in missing])
            self.assertFalse(getattr(s, 'native_common', None))

    def test_require_real_engine_dialect_and_unshadowed_fallback(self):
        with tempfile.TemporaryDirectory() as tmp:
            base = Path(tmp)
            for rel in ('data/common1.cns.zss', 'src/compiler.go', 'src/char.go'):
                target = base / rel
                target.parent.mkdir(exist_ok=True)
                target.write_bytes((self.engine / rel).read_bytes())
            for rel in ('common1.cns', 'data/common1.cns', 'common1.cns.zss'):
                with self.subTest(shadow=rel):
                    shadow = base / rel
                    shadow.write_bytes((self.engine / 'data/common1.cns.zss').read_bytes())
                    with self.assertRaises(ValueError):
                        archive_inputs(self.zip[KYO], ikemen_root=base)
                    shadow.unlink()
            for rel in ('data/common1.cns.zss', 'src/compiler.go', 'src/char.go'):
                target = base / rel
                raw = target.read_bytes()
                target.write_bytes(raw + b'\n')
                with self.subTest(changed=rel), self.assertRaises(ValueError):
                    archive_inputs(self.zip[KRIZ], ikemen_root=base)
                target.write_bytes(raw)
        with self.assertRaises(ValueError):
            archive_inputs(self.zip[next(k for k, v in self.zip.items() if v.name == 'terry.zip')],
                           ikemen_root=self.engine)

    def test_changed_source_cannot_keep_the_previous_archive_scope(self):
        s, air, _, _ = archive_inputs(self.zip[KYO], ikemen_root=self.engine)
        with self.assertRaises(ValueError):
            compile_character(s, air, matrix.policy_for('KyoOrochiType', current=True), 'anonymous', 'anonymous')
        s[s.source_info['characterCnsMember']] += '\n'
        with self.assertRaises(ValueError):
            compile_character(s, air, matrix.policy_for('KyoOrochiType', current=True), 'anonymous', 'anonymous',
                              source_domain=matrix.domain_for('standard'))


if __name__ == '__main__':
    unittest.main()
