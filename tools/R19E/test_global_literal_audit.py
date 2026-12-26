"""Owned controller fixtures. Never depend on the five private ZIPs."""
import copy
import csv
from collections import Counter
from pathlib import Path
import sys
import unittest

sys.path.insert(0, str(Path(__file__).resolve().parent))
import batch_blocker_matrix as d
import global_literal_audit as audit


def owned(body):
    fix = d.ROOT / 'tests/fixtures/whole-import'
    sources = {'owned.cns': (fix / 'owned.cns').read_text(encoding='utf-8') + '\n[Statedef -2]\n' + body}
    air = (fix / 'owned.air').read_text(encoding='utf-8')
    fighter, _, report = d.batch.compile_character(
        sources, air, d.read('tests/fixtures/generic-import/policy.json'), 'Owned', 'owned',
        source_domain=d.read('tests/fixtures/whole-import/domain.json'))
    return d.build_ir(sources, air), report, fighter


def change(value, extra=''):
    return ('[State -2, jump]\ntype=ChangeState\ntriggerall=1\ntrigger1=1\n'
            f'trigger1=1\ntrigger2=0\nvalue={value}\n{extra}\n')


class GlobalLiteralTests(unittest.TestCase):
    def test_real_nonclosed_and_missing_edges_without_install(self):
        ir, report, fighter = owned(change('73') + change('9876', 'ignorehitpause=1') + change('73'))
        before = copy.deepcopy((ir, report, fighter))
        self.assertIn(73, report['phaseCoverage']['parsed']['root'])
        self.assertNotIn(73, report['phaseCoverage']['dependencyClosed']['root'])
        self.assertFalse(fighter['moves'])
        sites = audit.register(ir, report)
        self.assertEqual([(1, 73, 'defined-unclosed'), (2, 9876, 'missing'), (3, 73, 'defined-unclosed')],
                         [(s['order'], s['target'], s['resolution']) for s in sites])
        self.assertEqual(['default-0', '1', 'default-0'], [s['ignoreHitPause'] for s in sites])
        self.assertTrue(all(s['allCount'] == 1 and s['groupSizes'] == '2|1' for s in sites))
        self.assertTrue(all(s['dispatch'] == 'blocked' for s in sites))
        self.assertEqual(before, (ir, report, fighter))

    def test_dynamic_negative_overflow_and_duplicate_values_stay_blocked(self):
        for value in ('var(1)', '73+0', '-1', '2147483648', '73\nvalue=88', '0.0'):
            with self.subTest(value=value):
                ir, report, _ = owned(change(value))
                self.assertEqual([], audit.register(ir, report))
                self.assertTrue(any(g['reason'] == audit.GAP for g in report['gaps']))

    def test_unproved_groups_flags_or_ownership_reject(self):
        for body in (change('73').replace('trigger2', 'trigger3'), change('73', 'ignorehitpause=var(0)'),
                     change('73', 'ignorehitpause=0\nignorehitpause=1'), change('73', 'type=ChangeState'),
                     change('73') + '[Statedef -2]\n' + change('88')):
            with self.subTest(body=body):
                ir, report, _ = owned(body)
                with self.assertRaises(ValueError):
                    audit.register(ir, report)

    def test_no_join_to_other_controller_or_object_namespace(self):
        ir, report, _ = owned(change('73'))
        self.assertEqual('defined-unclosed', audit.register(ir, report)[0]['resolution'])
        phases = report['phaseCoverage']
        phases['parsed']['root'].remove(73)
        phases['parsed']['object'].append(73)
        self.assertEqual('object-only', audit.register(ir, report)[0]['resolution'])
        report['gaps'] = [g for g in report['gaps'] if g['field'] != 'global']
        with self.assertRaises(ValueError):
            audit.register(ir, report)

    def test_closed_target_alone_never_authorizes_global_execution(self):
        ir, report, _ = owned(change('73'))
        report['phaseCoverage']['dependencyClosed']['root'] = [73]
        site, = audit.register(ir, report)
        self.assertEqual('target-closed', site['resolution'])
        self.assertEqual('blocked', site['dispatch'])

    def test_duplicate_source_target_and_native_terminal_are_not_proofs(self):
        # The owned fixture already defines 73 and has 0 as a native terminal.
        body = change('73') + change('0') + '[Statedef 73]\ntype=S\nmovetype=I\nphysics=N\n'
        ir, report, _ = owned(body)
        first, second = audit.register(ir, report)
        self.assertEqual(('ambiguous', 2), (first['resolution'], first['effectiveDefinitions']))
        self.assertEqual(('missing', 0), (second['resolution'], second['target']))

    def test_non_jump_controllers_keep_their_order(self):
        middle = '[State -2, wait]\ntype=SuperPause\ntrigger1=1\ntime=2\n'
        ir, report, _ = owned(change('73') + middle + change('73', 'ignorehitpause=0'))
        first, second = audit.register(ir, report)
        self.assertEqual((1, 3, '2-superpause'), (first['order'], second['order'], second['pauseControllers']))
        self.assertEqual('0', second['ignoreHitPause'])
        self.assertEqual(first['conditionSha256'], second['conditionSha256'])

    def test_published_evidence_matches_all_d_counts(self):
        def read(path):
            with path.open(encoding='ascii', newline='') as stream:
                return list(csv.DictReader(stream))

        sites = read(audit.RECORDS / 'sites.csv')
        self.assertEqual(13, len({(r['caseId'], r['order']) for r in sites}))
        self.assertEqual(Counter({'defined-unclosed': 7, 'ambiguous': 2, 'missing': 4}),
                         Counter(r['resolution'] for r in sites))
        self.assertTrue(all(r['dispatch'] == 'blocked' and r['targetClosed'] == '0' for r in sites))
        for old, new in zip(read(d.RECORD), read(audit.RECORDS / 'coverage.csv'), strict=True):
            self.assertEqual(old['minus2LiteralSites'], new['registered'])
            self.assertEqual('unchanged', new['vsD'])
            for key in new.keys() & old.keys():
                self.assertEqual(old[key], new[key])


if __name__ == '__main__':
    unittest.main()
