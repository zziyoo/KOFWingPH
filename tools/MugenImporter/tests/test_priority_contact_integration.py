"""CLI contract for counted priority shots and ordinary HitDefs sharing a source state."""
import json
from pathlib import Path
import subprocess
import sys
import tempfile
import unittest

from mugen_importer.projectile_interactions import KEY
from test_combat import FIXTURE
from test_projectile_counts import COUNT
from test_projectile_timing import AIR, ROOT, WHEN, reviewed, shot, source


def wave(pid=9, points=2, trigger=COUNT + WHEN):
    body = shot(trigger, lifetime=12, pid=pid)
    if points is not None:
        body = body.replace('projhits = 1', f'projhits = 1\nprojpriority = {points}')
    return body


def mixed(*rows, groups=2, ids=(9,), priority=True):
    # The first melee HitDef and the projectiles all start on tick 5.
    base = (FIXTURE / 'sample.cns').read_text(encoding='utf8')
    hit = base[base.index('[State 200, hit]'):base.index('[State 200, finish]')]
    script = source(*rows, *(hit.replace(WHEN, f'trigger1=Time={5 + i}') for i in range(groups)))
    air = AIR.replace('0, 1, 0, 0, 1\n', f'Clsn1:1\nClsn1[0]=2,-40,28,-20\n0, 1, 0, 0, {groups}\n', 1)
    policy = reviewed(script, air, ids=ids)
    for entry in policy[KEY]['projectiles']:
        entry['countSource'] = 'ownerAtFrameStart'
        if priority:
            entry['prioritySource'] = 'ikemenSingleHit'
            entry['interaction'] = {k: v for k, v in entry['interaction'].items() if k != 'priority'}
    return script, air, policy


class PriorityContactIntegrationTests(unittest.TestCase):
    def run_cli(self, data, *, rejection=None):
        script, air, policy = data
        with tempfile.TemporaryDirectory() as tmp:
            root = Path(tmp)
            cns, anim, config, out = (root / name for name in ('source.cmd', 'sample.air', 'policy.json', 'out'))
            cns.write_text(script, encoding='utf8')
            anim.write_text(air, encoding='utf8')
            config.write_text(json.dumps(policy), encoding='utf8')
            result = subprocess.run([sys.executable, '-B', '-m', 'mugen_importer.combat', '--source', cns,
                '--air', anim, '--policy', config, '--fighter-id', 'Probe', '--visual-id', 'probe', '--output', out],
                cwd=ROOT / 'tools/MugenImporter', capture_output=True, timeout=30)
            self.assertEqual(int(rejection is not None), result.returncode, result.stderr)
            report = json.loads((out / 'import-report.json').read_bytes())
            self.assertFalse(report['releaseAccepted'])
            links = report[KEY]['linked']
            if rejection is not None:
                self.assertTrue(any(rejection in g['reason'] for g in report['gaps']), report['gaps'])
                self.assertEqual([], report['convertedStates'])
                self.assertEqual([], links)
                self.assertEqual(['import-report.json'], [p.name for p in out.iterdir()])
                return report['gaps']
            self.assertEqual([], report['gaps'])
            fighter = json.loads((out / 'fighter.json').read_bytes())
            self.assertEqual(2, fighter['schemaVersion'])
            self.assertTrue((out / 'binding.json').is_file())
            return fighter['moves'][0], [p for p in links if p['controller'] == 'Projectile']

    def test_same_tick_preserves_controller_order_and_all_31_melee_groups(self):
        owner = wave(10, 3, 'trigger1=Time=5 && !NumProj')
        for rows, expected in (
                ((owner, wave()), [(10, 3, 'Owner'), (9, 2, 'SameId')]),
                ((wave(), owner), [(9, 2, 'SameId'), (10, 3, 'Owner')])):
            # The second Owner gate must see an earlier emission, so sorting by ID changes play.
            with self.subTest(first=expected[0][0]):
                move, links = self.run_cli(mixed(*rows, groups=31, ids=(9, 10)))
                self.assertNotIn('contactLock', move)
                self.assertEqual([(i, i + 1) for i in range(31)],
                                 [(a['firstActiveFrame'], a['contactGroup']) for a in move['attacks']])
                for key, items in [('sourceProjectileId', move['projectiles']), ('projId', links)]:
                    self.assertEqual(expected, [(p[key], p['sourcePriorityPoints'], p['spawnWhenEmpty']) for p in items])
                for link, p in zip(links, move['projectiles']):
                    self.assertEqual((5, 'ownerAtFrameStart', 'ikemenSingleHit'),
                                     (link['spawnTick'], link['countSource'], link['prioritySource']))
                    self.assertEqual((0, 12), (p['spawnAtActiveFrame'], p['lifetimeFrames']))
                    self.assertEqual(1, p['interaction']['clashHits'])
                    self.assertEqual(0, p['hit']['contactGroup'])
                    self.assertNotIn('priority', p['interaction'])
                    self.assertTrue(p['timeline']['removeAfterFirstContact'])
                    spans = p['timeline']['hitSpans']
                    self.assertEqual([(1, 9, 0), (10, 11, 0)],
                                     [(s['firstFrame'], s['lastFrame'], s['hit']['contactGroup']) for s in spans])

    def test_group_overflow_rolls_back_both_counted_shots_and_the_response(self):
        data = mixed(wave(), wave(10, 3, 'trigger1=Time=5 && !NumProj'), groups=32, ids=(9, 10))
        gaps = self.run_cli(data, rejection='1..31')
        line = data[0].rsplit('[State 200, hit]', 1)[0].count('\n') + 1
        self.assertEqual([line], [g['line'] for g in gaps if g['field'] == 'hitdef'])

    def test_count_review_does_not_opt_in_to_priority(self):
        move, links = self.run_cli(mixed(wave(points=None), priority=False))
        p, = move['projectiles']
        link, = links
        self.assertEqual((9, 'SameId', 1), (p['sourceProjectileId'], p['spawnWhenEmpty'], p['interaction']['priority']))
        self.assertNotIn('prioritySource', link)
        for record in (p, link):
            self.assertNotIn('sourcePriorityPoints', record)
        self.run_cli(mixed(wave(), priority=False), rejection='unmapped controller fields: projpriority')

    def test_failed_review_cannot_leave_a_partial_melee_or_projectile_move(self):
        for candidate, reason in (
                (wave(points=None), 'priorityMissing'),
                (wave(points='var(2)'), 'priorityExpression'),
                (wave().replace('projhits = 1', 'projhits = 2'), 'multi-contact'),
                (wave().replace('projremove = 1', 'projremove = 0'), 'multi-contact'),
                (wave().replace('damage = 40', 'damage = var(1)'), 'dynamic expression'),
                (wave().replace('NumProjID(9)', 'NumProjID(var(1))'), 'unsigned integer literals')):
            with self.subTest(reason=reason):
                self.run_cli(mixed(candidate), rejection=reason)
        self.run_cli(mixed(wave(), shot(WHEN, pid=10)), rejection='single birth phase')
