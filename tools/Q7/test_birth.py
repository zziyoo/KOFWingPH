"""Real-archive regressions. Never write an altered ZIP or install an incomplete fighter."""
from dataclasses import replace
from hashlib import sha256
import json
import os
from pathlib import Path
import subprocess
import sys
import tempfile
import unittest

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / 'tools/R19E'))
import batch_blocker_matrix as matrix
from mugen_importer.combat import archive_inputs, compile_character, apply_archive_gaps

ARCHIVE = '299203338248952735fd33b4951aba84b39580123290abd8ac70387580ff4698'
DEFAULT = 'b32ec9c9803c0ec7236b027540bf53e2214d7af6ec74be24fa6219244cce4c3d'


class BirthTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.archive, = [p for p in Path(os.environ['Q7_ARCHIVES']).glob('*.zip')
                        if sha256(p.read_bytes()).hexdigest() == ARCHIVE]
        cls.policy = matrix.policy_for('Terry98', current=True)

    def read(self, request='def-default', occupied=()):
        sources, air, missing, _ = archive_inputs(self.archive, act_request=request, act_occupied=occupied)
        self.assertEqual([], missing)
        return sources, air

    def compile(self, sources, air):
        # Independent of fighter identity, file names in the compiler or a custom source domain.
        fighter, binding, report = compile_character(sources, air, self.policy, 'probe', 'projection',
                                                     source_domain=matrix.domain_for('standard'))
        self.assertEqual('incomplete', report['status'])
        self.assertFalse(fighter['moves'] or fighter['commands'] or binding['moves'])
        self.assertFalse(report.get('sourceObjectPlan') or report['releaseAccepted'])
        for phase in ('dependencyClosed', 'finalLinked'):
            self.assertEqual(dict(root=[], object=[]), report['phaseCoverage'][phase])
        group, = [g for g in report['objectComponents']['components'] if 187 in g['states']]
        self.assertFalse(group['dependencyClosed'] or group['finalLinked'])
        return report, group

    def test_default_generates_both_distinct_entries_and_real_bodies_without_installation(self):
        report, group = self.compile(*self.read())
        self.assertEqual([185, 186, 187], report['phaseCoverage']['locallyGenerated']['object'])
        self.assertEqual([], group['unloweredCreationSites'])
        self.assertEqual([], group['incompletePrograms'])
        self.assertEqual([181, 183], group['blockedCreatorOwners'])
        products = report['objectBirthProducts']
        self.assertEqual([(181, 185, 5, 32), (183, 186, 8, 50)],
                         [(p['ownerState'], p['entryState'], p['element'], p['tick']) for p in products])
        for p in products:
            self.assertTrue(p['birthDependencyClosed'])
            self.assertFalse(p['finalLinked'])
            self.assertEqual((4, DEFAULT), (p['palette']['slot'], p['palette']['actSha256']))
            self.assertEqual(9, len(p['palette']['sprites']))
            self.assertEqual({0}, {s['bank'] for s in p['palette']['sprites']})
            self.assertEqual({'54db3914c1b444497b57f243b6a324b1f59b166e59ab07534bad0e5419acf3d2'},
                             {s['paletteRgbaSha256'] for s in p['palette']['sprites']})
            self.assertEqual('independent', p['palette']['ownership'])
            body = p['definition']
            self.assertEqual(180, body['sourceId'])
            self.assertEqual(p['entryState'], body['program']['state'])
            self.assertEqual(['veladd', 'changestate'], [c['kind'] for c in body['program']['controllers']])
            tail, = body['states']
            self.assertEqual(187, tail['program']['state'])
            self.assertEqual(['posset'], [c['kind'] for c in tail['program']['controllers']])
        self.assertFalse(any(g.get('field') == 'ownpal' and g['line'] in (170, 443) for g in report['gaps']))

    def test_selected_site_carries_real_typed_rules_and_visuals(self):
        report, _ = self.compile(*self.read())
        for p in report['objectBirthProducts']:
            rule = p['rule']
            self.assertEqual(('RootController', 2, 'probeState' + str(p['ownerState']), p['definition']['id']),
                             (rule['phase'], rule['controllerSite'], rule['rootMoveId'], rule['targetDefinitionId']))
            self.assertEqual('independent', rule['paletteOwnership'])
            clock = rule['birthClock']
            self.assertTrue(clock['ignoreHitPause'])
            self.assertEqual((p['ownerState'], p['animation'], p['element'], p['tick'], *p['offset']),
                             (clock['state'], clock['animation'], len(clock['durations']),
                              sum(clock['durations'][:-1]), clock['x'], clock['y']))
            self.assertEqual({k: p['palette'][k] for k in ('slot', 'actSha256', 'sffSha256')}, rule['birthPalette'])
            self.assertEqual([2, *p['offset'], 1], [int(p['operands'][k]['value']) for k in ('site', 'x', 'y', 'facing')])
            self.assertEqual({'sourceObject_185', 'sourceObject_186'}, set(p['clips']))
        apply_archive_gaps({}, {}, report, [dict(file='missing', field='st', line=None, reason='unseen state')])
        self.assertTrue(all(not p['birthDependencyClosed'] and not p['finalLinked']
                            for p in report['objectBirthProducts']))

    def test_unsupported_dynamic_or_shared_mapping_does_not_use_independent_proof(self):
        import re
        for pattern, replacement in ((r'^type *= *palfx *$', 'type = RemapPal'),
                                     (r'^type *= *palfx *$', 'type = AllPalFX'),
                                     (r'^type *= *palfx *$', 'type = PalFX\nredirectid = id'),
                                     (r'^ownpal *= *1 *$', 'ownpal = 0'),
                                     (r'^ownpal *= *1 *$', 'ownpal = var(3)')):
            src, air = self.read()
            changed = 0
            for name in src:
                src[name], count = re.subn(pattern, replacement, src[name].replace('\r\n','\n'), flags=re.M|re.I)
                changed += count
            self.assertGreater(changed, 0)
            with self.subTest(replacement=replacement):
                report, group = self.compile(src, air)
                self.assertFalse(report.get('objectBirthProducts'))
                self.assertEqual([0, 1], group['unloweredCreationSites'])

    def test_selection_has_identity_even_for_duplicate_colors(self):
        table = {}
        for slot in ('1', '2', '12'):
            report, _ = self.compile(*self.read(slot))
            programs = report.get('objectBirthProducts', [])
            self.assertEqual(2, len(programs))
            self.assertEqual({int(slot)}, {p['palette']['slot'] for p in programs})
            table[slot] = programs[0]['palette']
        self.assertEqual(DEFAULT, table['1']['actSha256'])
        self.assertEqual(3, len({p['sprites'][0]['rgbaSha256'] for p in table.values()}))

    def test_unselected_remains_unresolved(self):
        report, group = self.compile(*self.read(None))
        self.assertEqual([187], report['phaseCoverage']['locallyGenerated']['object'])
        self.assertEqual([0, 1], group['unloweredCreationSites'])
        self.assertFalse(report.get('objectBirthProducts'))

    def test_reject_bad_slots_and_no_unproved_or_random_fallback(self):
        for request, occupied in [('0', ()), ('13', ()), (' 1', ()), ('01', ()), ('1.0', ()), ('０', ()),
                                  (True, ()), (False, ()), (3, ()), ('', ()), ('2', (1,)), (None, (1,)),
                                  ('def-default', (4,)), ('def-default', (0,)), ('def-default', (1, 1)),
                                  ('def-default', (True,)), ('def-default', (13,)), ('def-default', ('4',))]:
            with self.subTest(request=request, occupied=occupied), self.assertRaises(ValueError):
                self.read(request, occupied)

    def test_cli_rejects_noncanonical_requests_before_writing_a_bundle(self):
        with tempfile.TemporaryDirectory() as tmp:
            base = Path(tmp)
            (base / 'policy.json').write_text(json.dumps(self.policy), encoding='utf8')
            (base / 'domain.json').write_text(json.dumps(matrix.domain_for('standard')), encoding='utf8')
            cmd = [sys.executable, '-B', '-m', 'mugen_importer.combat', '--archive', self.archive,
                   '--policy', base / 'policy.json', '--source-domain', base / 'domain.json',
                   '--load-resources', '--fighter-id', 'probe', '--visual-id', 'projection',
                   '--output', base / 'rejected', '--act-selection']
            for args in [('0',), ('13',), ('01',), ('1', '--act-selection', '2'),
                         ('def-default', '--act-occupied', '4'), ('def-default', '--act-occupied', '04'),
                         ('def-default', '--act-occupied', '1', '--act-occupied', '1'),
                         ('1', '--act-occupied', '1')]:
                with self.subTest(args=args):
                    run = subprocess.run([*cmd, *args], cwd=ROOT, capture_output=True,
                                         env=dict(os.environ, PYTHONPATH=str(ROOT / 'tools/MugenImporter')))
                    self.assertEqual(2, run.returncode)
                    self.assertIn(b'error:', run.stderr)
                    self.assertFalse((base / 'rejected').exists())

    def test_unmodified_zip_instructions_and_animation_are_required(self):
        for field in ('air', 'states', 'info', 'sprite'):
            src, air = self.read()
            if field == 'air':
                air += '\n'
            if field == 'states':
                src[next(iter(src))] += '\n'
            if field == 'info':
                src.source_info['stateCompilerOrder'].reverse()
            if field == 'sprite':
                src.sprite_source = (src.sprite_source[0], memoryview(src.sprite_source[1]).tobytes())
            with self.subTest(field=field):
                report, group = self.compile(src, air)
                self.assertFalse(report.get('objectBirthProducts'))
                self.assertEqual([0, 1], group['unloweredCreationSites'])

    def test_selected_act_must_match_the_archive_slot(self):
        for substitution in (dict(slot=2), dict(member='other.act'), dict(contents=self.read('2')[0].act_selection.contents)):
            sources, air = self.read()
            sources.act_selection = replace(sources.act_selection, **substitution)
            with self.subTest(substitution=list(substitution)):
                report, group = self.compile(sources, air)
                self.assertFalse(report.get('objectBirthProducts'))
                self.assertEqual([0, 1], group['unloweredCreationSites'])


if __name__ == '__main__':
    unittest.main()
