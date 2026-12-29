"""Reviewed clocks against synthetic ZIPs and aggregate historical evidence."""
from collections import Counter
import json
from pathlib import Path
import tempfile
import unittest
import zipfile

from mugen_importer.combat import compile_character
from mugen_importer.expressions import trigger_expression
from mugen_importer.projectile_audit import audit, trigger_dependencies
from mugen_importer.projectile_interactions import KEY, source_digest
from mugen_importer.projectile_timing import clock_terms, resolve_tick

ROOT = Path(__file__).resolve().parents[3]
FIX = ROOT / 'tests/fixtures/generic-import/interactions'
CNS = (FIX / 'sample.cns').read_text(encoding='utf8')
AIR = (FIX / 'sample.air').read_text(encoding='utf8')
WHEN = 'trigger1 = animelem = 2'
AGREE = 'triggerall = time = 7\ntrigger1 = AnimElem = 3, = 1\ntrigger2 = AnimElemTime(3) = 1'


def shot(trigger, lifetime=90, pid=9):
    row = CNS[CNS.index('[State 200, wave]'):CNS.index('[State 200, finish]')]
    return (row.replace(WHEN, trigger).replace('projremovetime = 90', f'projremovetime = {lifetime}')
            .replace('projid = 9', f'projid = {pid}'))


def source(*rows):
    return CNS.replace(shot(WHEN), ''.join(rows))


def reviewed(script, air=AIR, ids=(9,)):
    policy = json.loads((FIX / 'policy.json').read_text(encoding='utf8'))
    spec = policy[KEY]
    spec['reviewedSourceSha256'] = source_digest({'source.cmd': script}, air)
    spec['projectiles'] = [dict(spec['projectiles'][0], projId=pid) for pid in ids]
    return policy


class ProjectileTiming(unittest.TestCase):
    def compile(self, script, air, ids):
        return compile_character({'source.cmd': script}, air, reviewed(script, air, ids), 'Probe', 'probe')

    def success(self, script, air=AIR, ids=(9,)):
        fighter, _, report = self.compile(script, air, ids)
        self.assertEqual([], report['gaps'])
        self.assertFalse(report['releaseAccepted'])
        linked = [c for c in report[KEY]['linked'] if c['controller'] == 'Projectile']
        return fighter['moves'][0], linked

    def refused(self, script, air=AIR, ids=(9,)):
        fighter, binding, report = self.compile(script, air, ids)
        self.assertFalse(fighter['moves'])
        self.assertFalse(binding)
        self.assertTrue(report['gaps'])
        self.assertFalse(report[KEY]['linked'])
        self.assertFalse(report['releaseAccepted'])

    def test_independent_clocks_and_identical_or_branches(self):
        for trigger in (AGREE, 'trigger1 = AnimElem = 3,1', 'trigger1 = AnimElemTime(3) = 1',
                        'trigger1 = Time = 7 && (AnimElem = 3, = 1 || Time = 7)',
                        'trigger1 = Time = 7\ntrigger1 = AnimElem = 3,1'):
            with self.subTest(trigger=trigger):
                move, linked = self.success(source(shot(trigger)))
                self.assertEqual((7, 1, 9), tuple(move[k] for k in ('startupFrames', 'activeFrames', 'recoveryFrames')))
                self.assertEqual(1, len(move['projectiles']))
                self.assertEqual(7, linked[0]['spawnTick'])

    def test_separate_controls_have_separate_ages_and_no_geometry_after_expiry(self):
        move, linked = self.success(source(shot(AGREE, 12), shot('trigger1=AnimElem=3, 4', 10, 10)), ids=(9, 10))
        self.assertEqual((7, 4, 6), tuple(move[k] for k in ('startupFrames', 'activeFrames', 'recoveryFrames')))
        self.assertEqual([7, 10], [r['spawnTick'] for r in linked])
        self.assertEqual([0, 3], [p['spawnAtActiveFrame'] for p in move['projectiles']])
        self.assertEqual([[[1, 9], [10, 11]], [[1, 9]]], [r['ages'] for r in linked])
        self.assertEqual([90, 90], [r['airFrames'] for r in linked])
        self.assertEqual([12, 10], [r['lifetimeFrames'] for r in linked])
        for row, p in zip(linked, move['projectiles']):
            self.assertEqual(p['lifetimeFrames'], p['timeline']['movementFrames'])
            self.assertEqual(row['ages'][-1][1], p['timeline']['hitSpans'][-1]['lastFrame'])
        self.refused(source(shot(AGREE, 12), shot('trigger1=AnimElem=3, 4', 10)))

    def test_empty_repeated_out_of_range_and_untrusted_clocks_reject_the_entire_review(self):
        for trigger in (
                'trigger1 = time=0', 'trigger1 = time=16', 'trigger1 = time=17',
                'trigger1 = time=5\ntrigger1 = time=6', 'trigger1=time=5\ntrigger2=time=6',
                'triggerall=time=5\ntrigger1=time=5\ntrigger2=time=4',
                'trigger1=time=5\ntrigger3=time=5', 'trigger1=time=5\ntrigger0=time=5',
                'trigger1=time=5 || var(0)', 'trigger1=1 || time=5', 'trigger1=0 && time=5',
                'trigger1=time=5 && numprojid(9)=0', 'trigger1=time=foo', 'trigger1=Time = 7.0',
                'trigger1=Time = 7\nignorehitpause=1', 'trigger1=Time = 7\npersistent=2',
                'trigger1=AnimElem=0', 'trigger1=AnimElem=4', 'trigger1=AnimElem=2,1',
                'trigger1=AnimElem=3,-1', 'trigger1=AnimElem=3,>=0', 'trigger1=AnimElem=3 + 1',
                'trigger1=AnimElem=3>=0', 'trigger1=AnimElemTime(3)=11', 'trigger1=AnimElemTime(var(1))=0',
                'trigger1=time>=5\npersistent=0', 'trigger1=Time=1\n'*129):
            with self.subTest(trigger=trigger):
                self.refused(source(shot(trigger)))

    def test_bounded_prefix_does_not_extend_or_repeat_air(self):
        for age in [0, 1, -1, 91, 1201, '10 + 2', 'var(0)']:
            with self.subTest(age=age):
                self.refused(source(shot(WHEN, age)))
        for special in ['LoopStart\n0, 1, 0, 0, 80', '0, 1, 0, 0, -1', '0, 1, 0, 0, 0', '0, 1, 0, 0, 80,H']:
            self.refused(source(shot(WHEN, 2)), AIR.replace('0, 1, 0, 0, 80', special))
        _, links = self.success(source(shot(WHEN, 2)))
        self.assertEqual([[1, 1]], links[0]['ages'])
        _, links = self.success(source(shot(WHEN, 1200)), AIR.replace('0, 1, 0, 0, 80', '0, 1, 0, 0, 1191'))
        self.assertEqual([10, 1199], links[0]['ages'][-1])

    def test_default_unselected_shot_and_response_keep_the_old_contract(self):
        script = source(shot(AGREE, 12))
        policy = reviewed(script)
        del policy[KEY]
        _, _, report = compile_character({'source.cmd': script}, AIR, policy, 'Probe', 'probe')
        self.assertTrue(any('trigger' in g['reason'] for g in report['gaps']))
        self.refused(source(shot(WHEN), shot('trigger1=AnimElem=3, 1', 90, 10)))
        self.refused(source(shot(WHEN), shot(WHEN, 12, 10)))
        self.refused(CNS.replace('type = ReversalDef\n' + WHEN, 'type = ReversalDef\ntrigger1=AnimElem=2,=0'))
        self.refused(script.replace('projhits = 1', 'projhits = 2'))
        self.refused(script.replace('projhits = 1', 'projpriority = 8'))
        self.refused(script.replace('projremove = 1', 'projremove = 0'))

    def test_spawn_mask_cannot_represent_a_32nd_slot(self):
        ids = range(1, 33)
        body = source(*(shot(WHEN, 2, i) for i in ids))
        self.refused(body, ids=ids)
        ids = range(1, 32)
        move, _ = self.success(source(*(shot(WHEN, 2, i) for i in ids)), ids=ids)
        self.assertEqual(31, len(move['projectiles']))

    def test_zip_inventory_distinguishes_a_finite_prefix_from_an_extension(self):
        with tempfile.TemporaryDirectory() as tmp:
            archive = Path(tmp) / 'fixture.zip'
            path = Path(tmp) / 'policy.json'
            for trigger, ttl, clock, prefix, compiled in [
                    (AGREE, 12, True, True, True), (AGREE, 91, True, False, False),
                    ('trigger1=AnimElem=3,11', 90, False, False, False),
                    ('trigger1=time=7\ntrigger1=time=6', 12, False, True, False),
                    ('trigger1=time=7', 90, True, False, True)]:
                script = source(shot(trigger, ttl))
                with zipfile.ZipFile(archive, 'w') as z:
                    z.writestr('one.def', '[Files]\ncmd=source.cmd\nanim=sample.air\n')
                    z.writestr('source.cmd', script)
                    z.writestr('sample.air', AIR)
                path.write_text(json.dumps(reviewed(script)), encoding='utf8')
                result = audit(archive, policy=path)
                flags = result['projectile']
                self.assertEqual(int(clock), flags['exactOwnerTick'])
                self.assertEqual(int(not clock), flags['unsupportedTrigger'])
                self.assertEqual(int(prefix), flags['finiteLifetimePrefix'])
                self.assertEqual(int(ttl != 90), flags['lifetimeMismatch'])
                self.assertEqual('compiled' if compiled else 'rejected', result['review']['status'])

    def test_missing_owner_does_not_borrow_projectile_air(self):
        script = source(shot(AGREE, 12))
        air = AIR.replace('[Begin Action 200]', '[Begin Action 999]')
        with tempfile.TemporaryDirectory() as tmp:
            archive = Path(tmp) / 'fixture.zip'
            with zipfile.ZipFile(archive, 'w') as z:
                z.writestr('one.def', '[Files]\ncmd=source.cmd\nanim=sample.air\n')
                z.writestr('source.cmd', script)
                z.writestr('sample.air', air)
            flags = audit(archive)['projectile']
            self.assertEqual(1, flags['unresolvedOwnerClock'])
            self.assertEqual(1, flags['finiteLifetimePrefix'])
            self.assertNotIn('exactOwnerTick', flags)
        self.refused(script, air)

    def test_history_is_clock_evidence_only(self):
        # There are no complete owner AIRs here. Use a separate receipt's
        # finite prefix for the one uniquely matching archived controller.
        evidence = ROOT / 'docs/r19-root-command-projectile/shot.json'
        row = json.loads(evidence.read_text(encoding='utf8'))
        selector = (row['state'], str(row['projectileId']), str(row['projectileAnim']))
        matching = []
        sites = accepted = offsets = 0
        dependencies = Counter()
        for path in sorted((ROOT / 'docs/r17/contracts').glob('*.json')):
            for item in json.loads(path.read_text(encoding='utf8'))['mechanismControllers']:
                pairs = [(v['key'].lower(), v['value']) for v in item['fields']]
                fields = dict(pairs)
                if fields['type'].lower() != 'projectile':
                    continue
                if (item['state'], fields.get('projid'), fields.get('projanim')) == selector:
                    matching.append(clock_terms(pairs))
                sites += 1
                try:
                    terms = clock_terms(pairs)
                except ValueError:
                    condition = trigger_expression(pairs).document()
                    dependencies[tuple(sorted(set(trigger_dependencies(condition))))] += 1
                    continue
                accepted += 1
                offsets += int(any(element and age for element, age in terms))
        self.assertEqual((57, 20, 5), (sites, accepted, offsets))
        self.assertEqual({
            ('triggerProjectileCount', 'triggerVariable'): 16,
            ('triggerVariable',): 12,
            ('triggerProjectileCount',): 5,
            ('triggerHitContext', 'triggerProjectileCount'): 3,
            (): 1,
        }, dependencies)
        self.assertEqual([((row['element'], row['offset']),)], matching)
        self.assertEqual(row['triggerTime'], resolve_tick(matching[0], row['startupTicks']))

    def test_ancillary_controller_only_inherits_a_proved_shared_shot_clock(self):
        gate = 'trigger1=AnimElem=3,=1'
        sound = '[State 200, cue]\ntype=PlaySnd\n' + gate + '\nvalue=S0,2\n'
        effect = '[State 200, spark]\ntype=Explod\n' + gate + '\nanim=400\npos=2,-4\n'
        script = source(sound, shot(gate, 12), effect)
        air = AIR + '\n[Begin Action 400]\n0,1,0,0,3\n'
        _, binding, report = self.compile(script, air, (9,))
        self.assertEqual([], report['gaps'])
        self.assertEqual(7, binding['moveSounds']['ProbeState200'][0]['tick'])
        self.assertEqual(7, binding['effects']['ProbeState200'][0]['tick'])
        self.refused(script.replace(gate, 'trigger1=AnimElem=3,=2', 1), air)
        self.refused(script.replace('value=S0,2', 'value=var(1),2'), air)
        self.refused(script.replace('anim=400', 'anim=400\nignorehitpause=1'), air)
        self.refused(script.replace('type=PlaySnd', 'type=Helper'), air)
        self.refused(script.replace('type=Explod', 'type=HitDef'), air)

    def test_diagnostics_count_dynamic_inputs_even_on_short_circuited_branches(self):
        first = 'trigger1=Time=7 || (NumProjID(9)=0 && !var(1))'
        second = 'trigger1=AnimElem=3, >=1\ntriggerall=GetHitVar(damage)>0'
        body = source(shot(first), shot(second, 8, 10))
        with tempfile.TemporaryDirectory() as tmp:
            path = Path(tmp) / 'fixture.zip'
            with zipfile.ZipFile(path, 'w') as z:
                z.writestr('demo.def', '[Files]\ncmd=source.cmd\nanim=sample.air\n')
                z.writestr('source.cmd', body)
                z.writestr('sample.air', AIR)
            flags = audit(path)['projectile']
            self.assertEqual(2, flags['unsupportedTrigger'])
            for key in ('triggerProjectileCount', 'triggerVariable', 'triggerHitContext'):
                self.assertEqual(1, flags[key], key)
            self.assertNotIn('exactOwnerTick', flags)
        self.refused(body, ids=(9, 10))
