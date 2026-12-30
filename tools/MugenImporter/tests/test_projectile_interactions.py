"""Reviewed source binding. Positive examples are synthetic, not character evidence."""
from copy import deepcopy
import hashlib
import json
from pathlib import Path
import subprocess
import sys
import tempfile
import unittest
import zipfile

from mugen_importer.combat import compile_character

ROOT = Path(__file__).resolve().parents[3]
FIXTURE = ROOT / 'tests/fixtures/generic-import/interactions'
KEY = 'projectileInteractions'


def digest(*texts):
    rows = [s.replace('\r\n', '\n').replace('\r', '\n') for s in texts]
    return hashlib.sha256(json.dumps(rows, ensure_ascii=False, separators=(',', ':')).encode()).hexdigest()


class InteractionTests(unittest.TestCase):
    def setUp(self):
        self.source = (FIXTURE / 'sample.cns').read_text(encoding='utf-8')
        self.air = (FIXTURE / 'sample.air').read_text(encoding='utf-8')
        self.policy = json.loads((FIXTURE / 'policy.json').read_text(encoding='utf-8'))
        self.review = self.policy[KEY]
        self.shot = self.review['projectiles'][0]
        self.response = self.review['responses'][0]

    def compile(self, source=None, air=None, *, update=False, domain=None):
        source = self.source if source is None else source
        air = self.air if air is None else air
        policy = deepcopy(self.policy)
        if update:
            policy[KEY]['reviewedSourceSha256'] = digest(source, air)
        return compile_character({'sample.cns': source}, air, policy, 'Probe', 'probe', source_domain=domain)

    def rejected(self, *args, **kwargs):
        fighter, binding, report = self.compile(*args, **kwargs)
        self.assertEqual('incomplete', report['status'])
        self.assertTrue(report['gaps'])
        self.assertFalse(report['releaseAccepted'])
        self.assertFalse(report[KEY]['linked'])
        self.assertFalse(fighter.get('moves'))
        self.assertFalse(binding.get('clips'))
        return report['gaps']

    def test_binds_reviewed_source_and_preserves_two_clocks(self):
        before = deepcopy(self.policy)
        f, b, report = self.compile()
        self.assertEqual([], report['gaps'])
        self.assertFalse(report['releaseAccepted'])
        self.assertEqual(before, self.policy)
        self.assertEqual((2, 2), (f['schemaVersion'], b['schemaVersion']))
        self.assertEqual(digest(self.source, self.air), report[KEY]['sourceSha256'])
        self.assertEqual([200, 210], [entry['state'] for entry in report[KEY]['linked']])
        wave, response = f['moves']
        phases = ('startupFrames', 'activeFrames', 'recoveryFrames')
        self.assertEqual((5, 1, 11), tuple(wave[k] for k in phases))
        shot, = wave['projectiles']
        spans = shot['timeline']['hitSpans']
        self.assertEqual([(1, 9), (10, 89)], [(s['firstFrame'], s['lastFrame']) for s in spans])
        self.assertEqual([16, 36], [s['clashHitbox']['maxX']['numerator'] for s in spans])
        self.assertEqual(spans[0]['clashHitbox'], shot['interaction']['clashHitbox'])
        self.assertEqual([14, 14], [s['localHitbox']['maxX']['numerator'] for s in spans])
        self.assertEqual([40, 40], [s['hit']['damage'] for s in spans])
        self.assertEqual([3, 3], [s['guardDamage'] for s in spans])
        self.assertEqual(2, shot['interaction']['maxReflections'])
        self.assertEqual(300, b['clips']['projectile_ProbeProjectile9']['action'])
        self.assertEqual((1, 8, 10), tuple(response[k] for k in phases))
        self.assertFalse(response['attacks'])
        window, = response['reversals']
        self.assertEqual((1, 8, 'Reflect', 1.5), tuple(window[k] for k in
                         ('firstFrame', 'lastFrame', 'projectileResponse', 'reflectionDamageMultiplier')))
        self.assertEqual(100, window['boxes'][0]['maxY']['numerator'])
        self.assertEqual([], self.compile(self.source.replace('\n', '\r\n'))[2]['gaps'])

    def test_attack_fallback_and_default_bonus(self):
        self.shot['clashBoxSource'] = 'attack'
        del self.response['reflectionDamageMultiplier']
        f, _, r = self.compile()
        self.assertEqual([], r['gaps'])
        shot = f['moves'][0]['projectiles'][0]
        self.assertNotIn('clashHitbox', shot['interaction'])
        self.assertTrue(all('clashHitbox' not in s for s in shot['timeline']['hitSpans']))
        self.assertNotIn('reflectionDamageMultiplier', f['moves'][1]['reversals'][0])

    def test_clsn2_only_changes_for_its_declared_element(self):
        air = self.air.replace('0, 1, 0, 0, 80', '0, 1, 0, 0, 4\n0, 2, 0, 0, 76')
        air = air.replace('-8, -8, 36, 8', '36, 7, -8, -11')
        f, _, r = self.compile(air=air, update=True)
        self.assertEqual([], r['gaps'])
        spans = f['moves'][0]['projectiles'][0]['timeline']['hitSpans']
        self.assertEqual([(1, 9, 16), (10, 13, 36), (14, 89, 16)],
                         [(s['firstFrame'], s['lastFrame'], s['clashHitbox']['maxX']['numerator']) for s in spans])
        self.assertEqual(11, spans[1]['clashHitbox']['maxY']['numerator'])

    def test_no_policy_does_not_guess_reversal_or_clash(self):
        del self.policy[KEY]
        f, _, r = self.compile()
        self.assertNotIn(KEY, r)
        self.assertTrue(any('reversaldef' in g['reason'].lower() for g in r['gaps']))
        self.assertNotIn('interaction', f['moves'][0]['projectiles'][0])
        self.assertTrue(all('reversals' not in m for m in f['moves']))

    def test_destroy_is_explicit_and_does_not_inherit_damage(self):
        self.response['projectileResponse'] = 'Destroy'
        self.rejected()
        del self.response['reflectionDamageMultiplier']
        f, _, r = self.compile(self.source.replace('pausetime = 0,0', 'pausetime = 3,4'), update=True)
        self.assertEqual([], r['gaps'])
        window, = f['moves'][1]['reversals']
        self.assertEqual(('Destroy', 3, 4), tuple(window[k] for k in ('projectileResponse', 'sourceHitstop', 'targetHitstop')))

    def test_unmatched_duplicate_and_stale_reviews(self):
        for text, air in [(self.source + '; new source', self.air), (self.source, self.air + '; new AIR')]:
            self.assertIn('SHA', str(self.rejected(text, air)))
        self.rejected(domain={})
        self.review['projectiles'].append(deepcopy(self.shot))
        self.rejected()
        self.review['projectiles'].pop()
        self.shot['projId'] = 555
        self.rejected()
        self.shot['projId'] = 9
        self.response['state'] = 999
        self.rejected()

    def test_unsafe_policy_is_never_coerced(self):
        for dest, key, values in [
            (self.review, 'schemaVersion', [True, 2]),
            (self.shot, 'projAnim', [True, -1, 200]),
            (self.shot, 'clashBoxSource', ['Clsn1', None]),
            (self.shot['interaction'], 'reflectable', [0, 'true', False]),
            (self.shot['interaction'], 'priority', [True, -1, 65, 1.5]),
            (self.shot['interaction'], 'clashHits', [0, 65]),
            (self.shot['interaction'], 'maxReflections', [True, 0, 1201]),
            (self.response, 'action', [False, 300]),
            (self.response, 'projectileResponse', ['LegacyReversal', 'reflect']),
            (self.response, 'reflectionDamageMultiplier', [0, 10.01, 1.0000001, '1.5', True, None, float('nan')]),
        ]:
            old = dest[key]
            for value in values:
                with self.subTest(key=key, value=value):
                    dest[key] = value
                    self.rejected()
            dest[key] = old
        self.shot['interaction']['clashHitbox'] = {}
        self.rejected()

    def test_unsupported_source_controllers_and_timing_keep_diagnostics(self):
        for old, new in [
            ('projhits = 1', 'projhits = 2'), ('projid = 9', 'projid = 9\nprojpriority = 7'),
            ('edgebound = 40', 'edgebound = 161'), ('pausetime = 0,3', 'pausetime = 0,61'),
            ('type = Projectile', 'type = Helper'), ('type = ReversalDef', 'type = HitOverride'),
            ('SCA, AP', 'SCA, NA, AP'), ('SCA, AP', 'SCA, NP'), ('SCA, AP', 'SCA, AP\np2stateno = 1510'),
            ('numhits = 0', 'numhits = 1'), ('pausetime = 0,0', 'pausetime = 0,61'),
            ('trigger1 = animelem = 2', 'trigger1 = time = 0'),
            ('trigger1 = animelem = 2', 'trigger1 = time = 3\ntrigger2 = time = 4'),
        ]:
            with self.subTest(new=new):
                gaps = self.rejected(self.source.replace(old, new), update=True)
                self.assertTrue(any(g['file'] == 'sample.cns' and g['line'] > 0 for g in gaps), gaps)

    def test_unrepresentable_air_is_not_replaced_by_hitbox_or_union(self):
        for old, new in [
            ('Clsn2: 1\nClsn2[0] = -8, -8, 36, 8', 'Clsn2: 0'),
            ('Clsn2: 1\nClsn2[0] = -8, -8, 36, 8', 'Clsn2: 2\nClsn2[0] = -8,-8,36,8\nClsn2[1] = 2,2,4,4'),
            ('-8, -8, 36, 8', '-8, -8, 8193, 8'),
            ('0, 0, 0, 0, 10', '0, 0, 0, 0, 1\nClsn2: 1\nClsn2[0] = 0,0,1,1\n0, 0, 0, 0, 9'),
            ('0, 1, 0, 0, 80', 'Clsn1: 0\n0, 1, 0, 0, 80'),
            ('0, 1, 0, 0, 80', 'LoopStart\n0, 1, 0, 0, 80'),
            ('0, 1, 0, 0, 80', '0, 1, 0, 0, 80,H'),
            ('0, 1, 0, 0, 8\n', '0, 1, 0, 0, 8,V\n'),
        ]:
            with self.subTest(new=new):
                self.rejected(air=self.air.replace(old, new), update=True)

    def test_repository_controller_excerpts_are_not_claimed_as_generic_returns(self):
        # Feed the audited fields into a synthetic host. No corresponding source AIR is available.
        tested = 0
        for name in ('krizalid', 'clone-zero-2000', 'rugal-2002', 'kyo-orochi'):
            audit = json.loads((ROOT / 'docs/r17/contracts' / (name + '.json')).read_text(encoding='utf-8'))
            for item in audit['mechanismControllers']:
                fields = item['fields']
                kind = next((f['value'].lower() for f in fields if f['key'].lower() == 'type'), '')
                if kind not in ('reversaldef', 'hitoverride'):
                    continue
                with self.subTest(audit=name, line=item['line']):
                    original = '\n'.join(f["key"] + ' = ' + f["value"] for f in fields)
                    start = self.source.index('type = ReversalDef')
                    end = self.source.index('[State 210, finish]')
                    self.rejected(self.source[:start] + original + '\n' + self.source[end:], update=True)
                    tested += 1
        self.assertEqual(20, tested)

    def test_real_cli_archive_missing_dependency_or_review_mismatch_emits_report_only(self):
        with tempfile.TemporaryDirectory() as work:
            for variant in ('ok', 'missing', 'changed', 'constants-only'):
                with self.subTest(variant=variant):
                    archive = Path(work) / 'fixture.zip'
                    with zipfile.ZipFile(archive, 'w') as z:
                        role = 'cns' if variant == 'constants-only' else 'cmd'
                        z.writestr('demo.def', f'[Files]\n{role}=sample.cns\nanim=sample.air\n' +
                                   ('st1=missing.cns\n' if variant == 'missing' else ''))
                        z.writestr('sample.cns', self.source)
                        z.writestr('sample.air', self.air + ('; changed' if variant == 'changed' else ''))
                    out = Path(work) / variant
                    result = subprocess.run([sys.executable, '-B', '-m', 'mugen_importer.combat', '--archive',
                        archive, '--policy', FIXTURE/'policy.json', '--fighter-id', 'Probe', '--visual-id', 'probe',
                        '--output', out], cwd=ROOT/'tools/MugenImporter', capture_output=True, text=True)
                    self.assertEqual(0 if variant == 'ok' else 1, result.returncode, result.stderr)
                    r = json.loads((out/'import-report.json').read_text(encoding='utf-8'))
                    self.assertEqual(variant == 'ok', bool(r[KEY]['linked']))
                    self.assertEqual(variant == 'ok', (out/'fighter.json').exists())
                    self.assertEqual(variant == 'ok', (out/'binding.json').exists())
                    self.assertEqual(variant != 'ok', bool(r['gaps']))

    def test_rejects_unproved_entry_end_and_competing_rules(self):
        for old, new in [
            ('movetype = A', 'movetype = I'),
            ('[State 210, finish]', '[State 210, hit]\ntype = HitDef\ntrigger1 = time = 1\n[State 210, finish]'),
            ('trigger1 = animtime = 0\nvalue = 0', 'trigger1 = time = 4\nvalue = 0'),
            ('[State 210, finish]\ntype = ChangeState\ntrigger1 = animtime = 0\nvalue = 0', ''),
            ('[State 200, finish]', '[State 200, hidden]\ntype = Helper\ntrigger1 = time = 1\nstateno = 9000\n[State 200, finish]'),
        ]:
            with self.subTest(old=old, new=new):
                self.rejected(self.source.replace(old, new), update=True)

    def test_cli_preserves_authored_number_precision_and_rejects_duplicate_keys(self):
        original = (FIXTURE/'policy.json').read_text(encoding='utf-8')
        field = '"reflectionDamageMultiplier": 1.5'
        for replacement in ['"reflectionDamageMultiplier": 1.50000000000000001',
                            '"reflectionDamageMultiplier": 2, ' + field]:
            with self.subTest(value=replacement), tempfile.TemporaryDirectory() as temp:
                file = Path(temp)/'policy.json'
                file.write_text(original.replace(field, replacement), encoding='utf-8')
                out = Path(temp)/'out'
                p = subprocess.run([sys.executable, '-B', '-m', 'mugen_importer.combat',
                    '--source', FIXTURE/'sample.cns', '--air', FIXTURE/'sample.air', '--policy', file,
                    '--fighter-id', 'Probe', '--visual-id', 'probe', '--output', out],
                    cwd=ROOT/'tools/MugenImporter', capture_output=True, text=True)
                self.assertEqual(1, p.returncode, p.stderr)
                self.assertFalse((out/'fighter.json').exists())
                r = json.loads((out/'import-report.json').read_text(encoding='utf-8'))
                self.assertIn('reflectionDamageMultiplier', str(r['gaps']))

    def test_projectile_only_review_leaves_unselected_generic_shots_alone(self):
        source = self.source[:self.source.index('[Statedef 210]')]
        source = source[:source.index('[State -1, respond]')] + source[source.index('[Statedef 200]'):]
        source = source.replace('[State 200, finish]', source[source.index('[State 200, wave]'):
                               source.index('[State 200, finish]')].replace('projid = 9', 'projid = 10') +
                                '[State 200, finish]')
        self.review['responses'] = []
        f, _, report = self.compile(source, update=True)
        self.assertEqual([], report['gaps'])
        a, b = f['moves'][0]['projectiles']
        self.assertIn('interaction', a)
        self.assertNotIn('interaction', b)
        self.assertEqual(89, len(b['timeline']['hitSpans']))
        self.rejected(source.replace('projid = 10', 'projid = 9'), update=True)

    def test_finite_air_gaps_and_changed_response_boxes_are_preserved(self):
        air = self.air.replace('Clsn2: 1\nClsn2[0] = -8, -8, 36, 8\n0, 1, 0, 0, 80',
                               'Clsn1: 0\nClsn2: 0\n0, 2, 0, 0, 1\n0, 1, 0, 0, 79')
        air = air.replace('0, 1, 0, 0, 8\n', '0, 1, 0, 0, 3\nClsn1: 1\nClsn1[0] = 0,-70,40,0\n0, 1, 0, 0, 5\n')
        f, _, r = self.compile(air=air, update=True)
        self.assertEqual([], r['gaps'])
        wave, response = f['moves']
        spans = wave['projectiles'][0]['timeline']['hitSpans']
        self.assertEqual([(1, 9), (11, 89)], [(s['firstFrame'], s['lastFrame']) for s in spans])
        self.assertEqual([(1, 3), (4, 8)], [(w['firstFrame'], w['lastFrame']) for w in response['reversals']])

    def test_different_source_animations_cannot_overwrite_the_same_projectile_clip(self):
        route = self.source[self.source.index('[State -1, wave]'):self.source.index('[State -1, respond]')]
        state = self.source[self.source.index('[Statedef 200]'):self.source.index('[Statedef 210]')]
        source = self.source.replace('[State -1, wave]', route.replace('value = 200', 'value = 201') + '[State -1, wave]')
        source += state.replace('200', '201').replace('projanim = 300', 'projanim = 301')
        air = self.air + self.air.replace('Action 200', 'Action 201').replace('Action 210', 'Action 211').replace('Action 300', 'Action 301')
        other = dict(self.shot, state=201, projAnim=301)
        self.review['projectiles'].append(other)
        gaps = self.rejected(source, air, update=True)
        self.assertIn('clip', str(gaps))

    def test_paired_fixed_bounds_are_author_selected_and_do_not_overwrite_edgebound(self):
        pair = 'projedgebound = 40\nprojstagebound = 40'
        source = self.source.replace('edgebound = 40', pair)
        self.rejected(source, update=True)
        self.shot['edgeBoundSource'] = 'matchedFixedBounds'
        for margin in [0, 40, 160]:
            fighter, _, report = self.compile(source.replace(pair, pair.replace('40', str(margin))), update=True)
            self.assertEqual([], report['gaps'])
            self.assertEqual({'numerator': margin, 'denominator': 1}, fighter['moves'][0]['projectiles'][0]['edgeBound'])
            self.assertEqual('matchedFixedBounds', report[KEY]['linked'][0]['edgeBoundSource'])
        for fields in ['edgebound = 40', pair + '\nedgebound = 40', 'projedgebound = 40',
                       'projstagebound = 40', pair + '\nprojedgebound = 40', pair.replace('40', '41', 1),
                       pair.replace('40', '-1'), pair.replace('40', '161'), pair.replace('40', 'var(1)'),
                       pair.replace('40', '0.5'), pair + '\nprojpriority = 2']:
            with self.subTest(fields=fields):
                self.rejected(source.replace(pair, fields), update=True)
        self.shot['edgeBoundSource'] = 'auto'
        self.rejected(source, update=True)

    def test_bounds_approval_does_not_extend_to_another_projectile(self):
        self.shot['edgeBoundSource'] = 'matchedFixedBounds'
        first = self.source.index('[State 200, wave]')
        end = self.source.index('[State 200, finish]')
        both = self.source[:end] + self.source[first:end].replace('projid = 9', 'projid = 10') + self.source[end:]
        pair = 'projedgebound = 40\nprojstagebound = 40'
        f, _, r = self.compile(both.replace('edgebound = 40', pair, 1), update=True)
        self.assertFalse(r['gaps'])
        self.assertEqual(2, len(f['moves'][0]['projectiles']))
        self.rejected(both.replace('edgebound = 40', pair), update=True)
