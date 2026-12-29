"""Single-hit source priority requires its own reviewed policy and paired Clsn2."""
from collections import Counter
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
from test_projectile_timing import AIR, CNS, ROOT, WHEN, reviewed, shot, source


def script(value=3):
    return CNS.replace('projhits = 1', 'projhits = 1\nprojpriority = ' + str(value))


def policy_for(text):
    policy = reviewed(text)
    entry = policy[KEY]['projectiles'][0]
    entry['prioritySource'] = 'ikemenSingleHit'
    del entry['interaction']['priority']
    return policy


class SourcePriority(unittest.TestCase):
    def test_explicit_priority_separate_from_clash_capacity_and_damage(self):
        for n in (1, 2, 64):
            text = script(n)
            policy = policy_for(text)
            policy['projectileMaxAlive'] = 4
            fighter, _, report = compile_character({'source.cmd': text}, AIR, policy, 'Probe', 'probe')
            self.assertEqual([], report['gaps'])
            shot, = fighter['moves'][0]['projectiles']
            self.assertEqual((n, 9, 4), (shot['sourcePriorityPoints'], shot['sourceProjectileId'], shot['maxAlive']))
            self.assertEqual((1, 40), (shot['interaction']['clashHits'], shot['hit']['damage']))
            self.assertNotIn('priority', shot['interaction'])
            link, = [r for r in report[KEY]['linked'] if r['controller'] == 'Projectile']
            self.assertEqual(('ikemenSingleHit', n), (link['prioritySource'], link['sourcePriorityPoints']))
            self.assertFalse(report['releaseAccepted'])

    def test_no_field_dropping_or_implicit_conversion(self):
        texts = [script(v) for v in ('', 'var(1)', '2+1', '1.0', '-1', 0, 65, '4\nprojpriority=4')]
        texts += [CNS, script().replace('projhits = 1', 'projhits = 2'),
                  script().replace('projremove = 1', 'projremove = 0'),
                  script().replace('pausetime = 0,3', 'pausetime = 1,3'),
                  script().replace('projremove = 1', 'projremove = 1\npriority = 1, Hit'),
                  script().replace('projremove = 1', 'projremove = 1\nprojreflection = 1')]
        for text in texts:
            self.refused(text, policy_for(text))
        self.refused(script(), reviewed(script()))
        for key, value in (('prioritySource', 'other'), ('priority', 0), ('clashHits', 2),
                           ('clashesWithProjectiles', False), ('clashBoxSource', 'attack')):
            policy = policy_for(script())
            entry = policy[KEY]['projectiles'][0]
            (entry if key in entry else entry['interaction'])[key] = value
            self.refused(script(), policy)

    def refused(self, text, policy):
        fighter, binding, report = compile_character({'source.cmd': text}, AIR, policy, 'Probe', 'probe')
        self.assertTrue(report['gaps'])
        self.assertFalse(fighter['moves'] or binding or report[KEY]['linked'] or report['releaseAccepted'])

    def test_count_gate_cannot_observe_reordered_birth_phases(self):
        gated = shot('trigger1=Time=5 && !NumProj').replace('projhits = 1', 'projhits = 1\nprojpriority = 2')
        for text in (source(gated, shot(WHEN, pid=10)), source(shot(WHEN, pid=10), gated)):
            policy = policy_for(text)
            policy[KEY]['projectiles'][0]['countSource'] = 'ownerAtFrameStart'
            self.refused(text, policy)
        text = source(gated)
        policy = policy_for(text)
        policy[KEY]['projectiles'][0]['countSource'] = 'ownerAtFrameStart'
        fighter, _, report = compile_character({'source.cmd': text}, AIR, policy, 'Probe', 'probe')
        self.assertEqual([], report['gaps'])
        row, = fighter['moves'][0]['projectiles']
        self.assertEqual((2, 'Owner'), (row['sourcePriorityPoints'], row['spawnWhenEmpty']))

    def test_an_unreviewed_controller_cannot_borrow_the_field_whitelist(self):
        first = shot(WHEN).replace('projhits = 1', 'projhits = 1\nprojpriority = 2')
        text = source(first, first.replace('projid = 9', 'projid = 10'))
        self.refused(text, policy_for(text))
        mixed = reviewed(text, ids=(9, 10))
        mixed[KEY]['projectiles'][0] = policy_for(text)[KEY]['projectiles'][0]
        self.refused(text, mixed)
        _, _, report = compile_character({'source.cmd': text}, AIR, mixed, 'Probe', 'probe')
        self.assertIn('mixed projectile priority rules', report['gaps'][0]['reason'])

    def test_inventory_separates_literal_dynamic_and_contact_conflicts(self):
        for value, kind in [(7, 'priorityLiteral'), ('var(1)', 'priorityExpression'),
                            (0, 'priorityOutOfRange'), (65, 'priorityOutOfRange'),
                            ('4\nprojpriority=3', 'priorityDuplicate')]:
            with tempfile.TemporaryDirectory() as tmp:
                archive = Path(tmp) / 'one.zip'
                text = script(value)
                with zipfile.ZipFile(archive, 'w') as z:
                    z.writestr('one.def', '[Files]\ncmd=source.cmd\nanim=sample.air\n')
                    z.writestr('source.cmd', text)
                    z.writestr('sample.air', AIR)
                config = Path(tmp) / 'policy.json'
                config.write_text(json.dumps(policy_for(text)), encoding='utf8')
                result = audit(archive, policy=config)
                row = result['projectile']
                self.assertEqual(1, row['sourcePriority'])
                self.assertEqual(1, row[kind])
                self.assertEqual(int(value == 7), row['priorityPairNeedsReview'])
                self.assertEqual('compiled' if value == 7 else 'rejected', result['review']['status'])
                out = Path(tmp) / 'out'
                cmd = subprocess.run([sys.executable, '-B', '-m', 'mugen_importer.combat', '--archive',
                    archive, '--policy', config, '--fighter-id', 'Probe', '--visual-id', 'probe', '--output', out],
                    cwd=ROOT / 'tools/MugenImporter', capture_output=True, timeout=30)
                ok = value == 7
                self.assertEqual(0 if ok else 1, cmd.returncode, cmd.stderr)
                receipt = json.loads((out / 'import-report.json').read_text(encoding='utf8'))
                self.assertFalse(receipt['releaseAccepted'])
                self.assertEqual(ok, not receipt['gaps'])
                self.assertEqual(ok, bool(receipt[KEY]['linked']))
                for filename in ('fighter.json', 'binding.json'):
                    self.assertEqual(ok, (out / filename).exists())

    def test_archived_source_fields_are_syntax_counts_only(self):
        from mugen_importer.projectile_interactions import priority_kind
        counts = Counter()
        for path in (ROOT / 'docs/r17/contracts').glob('*.json'):
            for item in json.loads(path.read_text(encoding='utf8'))['mechanismControllers']:
                entries = [(v['key'].lower(), v['value'].strip()) for v in item['fields']]
                row = dict(entries)
                if row['type'].lower() != 'projectile' or 'projpriority' not in row:
                    continue
                literal = priority_kind([v for k, v in entries if k == 'projpriority']) == 'priorityLiteral'
                single = all(row.get(k, '1') == '1' for k in ('projhits', 'projremove'))
                counts[literal, single] += 1
        self.assertEqual({(True, True): 25, (True, False): 7, (False, False): 4}, counts)
