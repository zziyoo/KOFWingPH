"""Explicit occupancy checks against synthetic controller bodies."""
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
from test_projectile_timing import AIR, ROOT, WHEN, reviewed, shot, source

COUNT = 'triggerall=NumProjID(9)=0\n'
REPEAT = COUNT + 'trigger1=AnimElem=3,>=1'


def compile_gate(trigger, gate='ownerAtFrameStart', second=''):
    script = source(shot(trigger, 3), second)
    policy = reviewed(script)
    policy[KEY]['projectiles'][0]['countSource'] = gate
    return compile_character({'source.cmd': script}, AIR, policy, 'Probe', 'probe')


class ProjectileCounts(unittest.TestCase):
    def test_approved_count_gate_and_nonselected_id(self):
        for trigger, at, rule in (
                (COUNT + WHEN, 5, 'SameId'), ('trigger1=Time=5 && !NumProjID(9)', 5, 'SameId'),
                ('trigger1=Time=7 && NumProj=0', 7, 'Owner'),
                ('triggerall=!NumProj\ntrigger1=AnimElemTime(3)=1', 7, 'Owner'),
                (REPEAT, 7, 'SameIdUntilExit'), (REPEAT.replace('>=1', '>=0'), 6, 'SameIdUntilExit')):
            with self.subTest(trigger=trigger):
                fighter, _, report = compile_gate(trigger, second=shot('trigger1=Time=10', pid=10))
                self.assertFalse(report['gaps'], report['gaps'])
                self.assertFalse(report['releaseAccepted'])
                first, other = fighter['moves'][0]['projectiles']
                self.assertEqual((9, rule), (first['sourceProjectileId'], first['spawnWhenEmpty']))
                self.assertEqual(10, other['sourceProjectileId'])
                self.assertNotIn('spawnWhenEmpty', other)
                link, = [p for p in report[KEY]['linked'] if p['controller'] == 'Projectile']
                self.assertEqual((at, rule), (link['spawnTick'], link['spawnWhenEmpty']))

    def test_no_count_review_retains_legacy_contract(self):
        script = source(shot(WHEN))
        fighter, _, report = compile_character({'source.cmd': script}, AIR, reviewed(script), 'Probe', 'probe')
        self.assertFalse(report['gaps'])
        p, = fighter['moves'][0]['projectiles']
        self.assertNotIn('sourceProjectileId', p)
        self.assertNotIn('spawnWhenEmpty', p)
        script = source(shot(REPEAT))
        self.assertTrue(compile_character({'source.cmd': script}, AIR, reviewed(script), 'Probe', 'probe')[2]['gaps'])

    def test_nonlocal_dynamic_and_reordered_conditions_are_not_approximated(self):
        for trigger in (
            WHEN, 'trigger1=!NumProj', COUNT + 'trigger1=Time=0', 'trigger1=Time=5 || !NumProj',
            'trigger1=Time=5 && !NumProj\ntrigger2=Time=5', COUNT + WHEN + '\ntriggerall=!NumProj',
            'trigger1=NumProjID(10)=0 && Time=5', 'trigger1=NumProjID(0)=0 && Time=5',
            'trigger1=NumProjID(var(1))=0 && Time=5', 'trigger1=NumProjID(9)=1 && Time=5',
            'trigger1=NumProj<1 && Time=5', 'trigger1=Root,NumProjID(9)=0 && Time=5',
            'trigger1=Time=7 && !NumProj && !var(1)', 'trigger1=GetHitVar(damage)>0 && !NumProj',
            REPEAT + '\npersistent=0', REPEAT + '\nignorehitpause=1', REPEAT.replace('3,', '2,'),
            REPEAT.replace('>=1', '>=11'), REPEAT.replace('NumProjID(9)', 'NumProj'),
            COUNT + 'trigger1=Time>=5', REPEAT + '\ntrigger1=Time=7'):
            with self.subTest(trigger=trigger):
                fighter, binding, report = compile_gate(trigger)
                self.assertTrue(report['gaps'])
                self.assertFalse(fighter['moves'] or binding or report[KEY]['linked'])
        self.assertTrue(compile_gate(REPEAT, gate='afterContact')[2]['gaps'])
        self.assertTrue(compile_gate(REPEAT, second=shot(WHEN, pid=0))[2]['gaps'])

    def test_count_candidate_is_still_a_dynamic_trigger_in_inventory(self):
        script = source(shot(REPEAT, 3))
        with tempfile.TemporaryDirectory() as tmp:
            path = Path(tmp) / 'fixture.zip'
            with zipfile.ZipFile(path, 'w') as archive:
                archive.writestr('one.def', '[Files]\ncmd=source.cmd\nanim=sample.air\n')
                archive.writestr('source.cmd', script)
                archive.writestr('sample.air', AIR)
            flags = audit(path)['projectile']
            self.assertEqual(1, flags['triggerProjectileCount'])
            self.assertEqual(1, flags['unsupportedTrigger'])
            self.assertEqual(1, flags['countGateNeedsReview'])
            self.assertNotIn('exactOwnerTick', flags)

    def test_zip_cli_does_not_install_partially_reviewed_count_gates(self):
        for trigger in (REPEAT, REPEAT + '\ntriggerall=!var(2)', REPEAT + '\ntriggerall=GetHitVar(damage)=0',
                        'trigger1=Time=7 || NumProjID(9)=0', 'trigger1=Root,NumProjID(9)=0\ntrigger1=Time=7'):
            with self.subTest(trigger=trigger), tempfile.TemporaryDirectory() as tmp:
                folder = Path(tmp)
                script = source(shot(trigger, 3))
                policy = reviewed(script)
                policy[KEY]['projectiles'][0]['countSource'] = 'ownerAtFrameStart'
                config, archive, out = folder / 'policy.json', folder / 'source.zip', folder / 'result'
                config.write_text(json.dumps(policy), encoding='utf8')
                with zipfile.ZipFile(archive, 'w') as z:
                    z.writestr('one.def', '[Files]\ncmd=source.cmd\nanim=sample.air\n')
                    z.writestr('source.cmd', script)
                    z.writestr('sample.air', AIR)
                result = subprocess.run([sys.executable, '-B', '-m', 'mugen_importer.combat', '--archive',
                    archive, '--policy', config, '--fighter-id', 'Probe', '--visual-id', 'probe', '--output', out],
                    cwd=ROOT / 'tools/MugenImporter', capture_output=True, timeout=30)
                approved = trigger == REPEAT
                self.assertEqual(0 if approved else 1, result.returncode, result.stderr)
                report = json.loads((out / 'import-report.json').read_text(encoding='utf8'))
                self.assertFalse(report['releaseAccepted'])
                self.assertEqual(approved, not report['gaps'])
                self.assertEqual(approved, bool(report[KEY]['linked']))
                self.assertEqual(approved, (out / 'fighter.json').exists())
                self.assertEqual(approved, (out / 'binding.json').exists())
