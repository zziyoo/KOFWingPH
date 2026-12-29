"""A reviewed shot and melee HitDefs in one state must retain independent identities."""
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


class ContactProjectileIntegrationTests(unittest.TestCase):
    def import_mixed(self, count, expected_exit):
        # The shot and the first HitDef both start on tick 5. One new HitDef per tick.
        base = (FIXTURE / 'sample.cns').read_text(encoding='utf8')
        hit = base[base.index('[State 200, hit]'):base.index('[State 200, finish]')]
        script = source(shot(COUNT + WHEN), *(hit.replace(WHEN, f'trigger1=Time={5+i}') for i in range(count)))
        air = AIR.replace('0, 1, 0, 0, 1\n', f'Clsn1:1\nClsn1[0]=2,-40,28,-20\n0, 1, 0, 0, {count}\n', 1)
        policy = reviewed(script, air)
        policy[KEY]['projectiles'][0]['countSource'] = 'ownerAtFrameStart'

        tmp = tempfile.TemporaryDirectory()
        self.addCleanup(tmp.cleanup)
        folder = Path(tmp.name)
        cns, anim, config, out = (folder / name for name in ('sample.cns', 'sample.air', 'policy.json', 'out'))
        cns.write_text(script, encoding='utf8')
        anim.write_text(air, encoding='utf8')
        config.write_text(json.dumps(policy), encoding='utf8')
        result = subprocess.run([sys.executable, '-B', '-m', 'mugen_importer.combat', '--source', cns,
            '--air', anim, '--policy', config, '--fighter-id', 'Probe', '--visual-id', 'probe', '--output', out],
            cwd=ROOT / 'tools/MugenImporter', capture_output=True, timeout=30)
        self.assertEqual(expected_exit, result.returncode, result.stderr)
        report = json.loads((out / 'import-report.json').read_bytes())
        self.assertFalse(report['releaseAccepted'])
        return out, report, script

    def test_31_melee_groups_leave_the_counted_shot_intact(self):
        out, report, _ = self.import_mixed(31, 0)
        self.assertFalse(report['gaps'], report['gaps'])
        move = json.loads((out / 'fighter.json').read_bytes())['moves'][0]
        self.assertEqual([(i, i + 1) for i in range(31)],
                         [(a['firstActiveFrame'], a['contactGroup']) for a in move['attacks']])
        projectile, = move['projectiles']
        self.assertEqual((9, 'SameId'), (projectile['sourceProjectileId'], projectile['spawnWhenEmpty']))
        link, = [p for p in report[KEY]['linked'] if p['controller'] == 'Projectile']
        self.assertEqual((5, 'ownerAtFrameStart', 'SameId'),
                         (link['spawnTick'], link['countSource'], link['spawnWhenEmpty']))

    def test_group_32_rejects_the_whole_import_including_the_shot(self):
        out, report, script = self.import_mixed(32, 1)
        line = script.rsplit('[State 200, hit]', 1)[0].count('\n') + 1
        self.assertTrue(any(g['field'] == 'hitdef' and g['line'] == line and '1..31' in g['reason']
                            for g in report['gaps']), report['gaps'])
        self.assertEqual([], report[KEY]['linked'])
        self.assertEqual(['import-report.json'], [p.name for p in out.iterdir()])
