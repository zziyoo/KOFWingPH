"""Public CNS only. Separate audit flags, reviewed import and entity count."""
import json
from pathlib import Path
import subprocess
import sys
import tempfile
import unittest
import zipfile

from mugen_importer.combat import compile_character
from mugen_importer.projectile_audit import audit
from mugen_importer.projectile_interactions import KEY
from test_projectile_p1 import AIR as P1_AIR, HIT, POST, SHOT, compile_shot, policy_for
from test_projectile_timing import AIR, ROOT, WHEN, reviewed, shot, source

sys.path.insert(0, str(ROOT / 'tests/ProjectileInteractions'))
from independent_fixture import independent_fixture
from owner_count_fixture import policy as active_policy, source as active_source


HITS = 'projhits = 1'
REMOVE = 'projremove = 1'


class MultiContactBoundary(unittest.TestCase):
    def test_inventory_and_cli_keep_separate_proofs(self):
        # Always re-pin the edited source. A stale digest would mask a dropped field.
        for old, edit, multi, reason in [
            (HITS, HITS, False, None),
            (HITS, '', False, None),
            (HITS, 'projhits=2', True, 'multi-contact projectile'),
            (HITS, 'projhits=var(1)', True, 'multi-contact projectile'),
            (HITS, HITS+'\nProjHits=2', True, 'duplicate field: projhits'),
            (REMOVE, 'projremove=0', True, 'multi-contact projectile'),
            (HITS, 'projhits=3\nprojmisstime=2', True, 'unmapped controller fields: projmisstime'),
            (HITS, HITS+'\nprojmisstime=0', False, 'unmapped controller fields: projmisstime'),
            (HITS, HITS+'\nhitonce=1', False, 'unmapped controller fields: hitonce'),
            (HITS, HITS+'\nnumhits=3', False, 'unmapped controller fields: numhits'),
            (HITS, HITS+'\nhitflag=MA', False, 'hitflag eligibility requires mapping'),
            (HITS, HITS+'\nfall=1', False, 'air launch/fall requires launchReaction translation'),
        ]:
            with self.subTest(edit=edit), tempfile.TemporaryDirectory() as tmp:
                root = Path(tmp)
                archive, config, out = root / 'shot.zip', root / 'policy.json', root / 'out'
                text = SHOT.replace(old, edit)
                with zipfile.ZipFile(archive, 'w') as z:
                    z.writestr('shot.def', '[Info]\nlocalcoord=320,240\n[Files]\ncmd=shot.cmd\nanim=shot.air\n')
                    z.writestr('shot.cmd', text)
                    z.writestr('shot.air', P1_AIR)
                config.write_text(json.dumps(policy_for(text)), encoding='utf8')
                result = audit(archive, policy=config)
                self.assertEqual('parsed', result['status'])
                site = result['projectile']
                self.assertEqual((1, int(multi), int(not multi)),
                                 (site['sites'], site['multiContact'], site['priorityPairNeedsReview']))
                ok = reason is None
                self.assertEqual('compiled' if ok else 'rejected', result['review']['status'])
                self.assertEqual(int(ok), result['review']['linked'])
                cmd = subprocess.run([sys.executable, '-B', '-m', 'mugen_importer.combat', '--archive',
                                      archive, '--policy', config, '--fighter-id', 'Probe', '--visual-id', 'probe',
                                      '--output', out], cwd=ROOT / 'tools/MugenImporter', capture_output=True, timeout=30)
                self.assertEqual(0 if ok else 1, cmd.returncode, cmd.stderr)
                report = json.loads((out / 'import-report.json').read_text(encoding='utf8'))
                self.assertFalse(report['releaseAccepted'])
                self.assertEqual(int(ok), len(report[KEY]['linked']))
                for filename in ('fighter.json', 'binding.json'):
                    self.assertEqual(ok, (out / filename).exists())
                if ok:
                    self.assertFalse(report['gaps'])
                    fighter = json.loads((out / 'fighter.json').read_text(encoding='utf8'))
                    self.assertTrue(fighter['moves'][0]['projectiles'][0]['timeline']['removeAfterFirstContact'])
                else:
                    self.assertTrue(any(reason in gap['reason'] for gap in report['gaps']), report['gaps'])

    def test_legacy_partial_import_has_no_substitute_attack(self):
        # Without interaction review the importer can retain a partial move.
        script = SHOT.replace(POST, 'edgebound=40').replace(HIT, '').replace('projpriority = 2', '')
        policy = policy_for()
        del policy[KEY]
        fighter, _, report = compile_shot(script, policy)
        self.assertFalse(report['gaps'])
        self.assertEqual(1, len(fighter['moves'][0]['projectiles']))
        for edit in ('projhits=2', HITS+'\nprojmisstime=2', HITS+'\nhitonce=1', HITS+'\nnumhits=2'):
            with self.subTest(edit=edit):
                fighter, _, report = compile_shot(script.replace(HITS, edit), policy)
                self.assertEqual('incomplete', report['status'])
                self.assertTrue(report['gaps'])
                self.assertFalse(report['releaseAccepted'])
                self.assertFalse(any(m['projectiles'] or m['attacks'] for m in fighter['moves']))

    def reject(self, text, air, policy, reason):
        fighter, binding, report = compile_character({'source.cmd': text}, air, policy, 'Probe', 'probe')
        self.assertTrue(any(reason in gap['reason'] for gap in report['gaps']), report['gaps'])
        self.assertFalse(fighter['moves'] or binding or report[KEY]['linked'] or report['releaseAccepted'])

    def test_same_tick_controllers_are_distinct_single_contact_entities(self):
        first, second = shot(WHEN), shot(WHEN, pid=10)
        script = source(first, second)
        fighter, _, report = compile_character({'source.cmd': script}, AIR, reviewed(script, ids=(9, 10)),
                                                'Probe', 'probe')
        self.assertFalse(report['gaps'])
        shots = fighter['moves'][0]['projectiles']
        self.assertEqual(['ProbeProjectile9', 'ProbeProjectile10'], [s['projectileTypeId'] for s in shots])
        for item in shots:
            self.assertEqual(0, item['spawnAtActiveFrame'])
            self.assertTrue(item['timeline']['removeAfterFirstContact'])
            self.assertEqual([0, 0], [span['hit']['contactGroup'] for span in item['timeline']['hitSpans']])
        # The example's ReversalDef uses numhits=0. Do not grant it to Projectile.
        for edit, reason in [('projhits=2', 'multi-contact projectile'),
                             (HITS+'\nnumhits=0', 'unmapped controller fields: numhits'),
                             (HITS+'\nprojmisstime=1', 'unmapped controller fields: projmisstime')]:
            with self.subTest(edit=edit):
                text = source(first, second.replace(HITS, edit))
                self.reject(text, AIR, reviewed(text, ids=(9, 10)), reason)

    def test_cli_preserves_separate_simultaneous_and_staggered_launches(self):
        # Distinct IDs, lifetimes and payloads on one move and the same AIR action.
        # The existing reviewed priority mode retains the numeric projectile IDs.
        for ticks in ((5, 5), (5, 7, 10)):
            with self.subTest(ticks=ticks), tempfile.TemporaryDirectory() as tmp:
                root = Path(tmp)
                cmd, air, config, rows = independent_fixture(root, ticks)
                out = root / "out"
                run = subprocess.run([sys.executable, '-B', '-m', 'mugen_importer.combat', '--source', cmd,
                                      '--air', air, '--policy', config, '--fighter-id', 'Probe',
                                      '--visual-id', 'probe', '--output', out],
                                     cwd=ROOT / 'tools/MugenImporter', capture_output=True, timeout=30)
                self.assertEqual(0, run.returncode, run.stderr)
                report = json.loads((out / 'import-report.json').read_text(encoding='utf8'))
                self.assertFalse(report['gaps'] or report['releaseAccepted'])
                self.assertEqual(rows, [(r['projId'], r['spawnTick'], r['lifetimeFrames'])
                                        for r in report[KEY]['linked'] if r['controller'] == 'Projectile'])
                move = json.loads((out / 'fighter.json').read_text(encoding='utf8'))['moves'][0]
                self.assertFalse(move['attacks'])
                self.assertEqual(ticks[0], move['startupFrames'])
                for item, (pid, tick, ttl) in zip(move['projectiles'], rows, strict=True):
                    self.assertEqual((pid, f'ProbeProjectile{pid}', tick - ticks[0], ttl),
                                     (item['sourceProjectileId'], item['projectileTypeId'],
                                      item['spawnAtActiveFrame'], item['lifetimeFrames']))
                    timeline = item['timeline']
                    self.assertTrue(timeline['contactOnSpawnFrame'] and timeline['removeAfterFirstContact'])
                    self.assertEqual((ttl, ttl-1), (timeline['movementFrames'], timeline['hitSpans'][-1]['lastFrame']))
                    for hit in [item['hit'], *(s['hit'] for s in timeline['hitSpans'])]:
                        self.assertEqual((0, pid*5, pid-7), (hit['contactGroup'], hit['damage'], hit['guardDamage']))

    def test_counted_relaunch_cannot_rearm_an_existing_entity(self):
        for gate in ('id', 'all'):
            script, air = active_source('hit', gate)
            for edit, reason in [('', 'requires explicit single contact'),
                                 ('projhits=2\nprojmisstime=2', 'requires explicit single contact'),
                                 (HITS+'\nprojmisstime=1', 'unmapped controller fields: projmisstime'),
                                 (HITS+'\nhitonce=0', 'unmapped controller fields: hitonce'),
                                 (HITS+'\np2stateno=5000', 'unmapped controller fields: p2stateno'),
                                 (HITS+'\nhitflag=MAF-', 'hitflag eligibility requires mapping')]:
                with self.subTest(gate=gate, edit=edit):
                    text = script.replace(HITS, edit)
                    self.reject(text, air, active_policy(text, air), reason)
