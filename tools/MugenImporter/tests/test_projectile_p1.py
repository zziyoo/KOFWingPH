"""A matched fixed camera, stationary P1 and no projectile after-animation."""
import json
from pathlib import Path
import subprocess
import sys
import tempfile
import unittest
import zipfile

from mugen_importer.combat import compile_character
from mugen_importer.projectile_audit import audit
from mugen_importer.projectile_interactions import KEY, source_digest
from test_projectile_timing import ROOT

FIX = ROOT / 'tests/fixtures/generic-import/p1'
SHOT = (FIX / 'shot.cns').read_text(encoding='utf8')
AIR = (FIX / 'shot.air').read_text(encoding='utf8')
POST = 'postype = P1'
HIT = 'projhitanim = -1'
PAIR = 'projedgebound = 24\nprojstagebound = 24'


def policy_for(text=SHOT):
    policy = json.loads((FIX / 'policy.json').read_text(encoding='utf8'))
    if text != SHOT:
        policy[KEY]['reviewedSourceSha256'] = source_digest({'shot.cns': text}, AIR)
    return policy


def compile_shot(text, policy):
    return compile_character({'shot.cns': text}, AIR, policy, 'Probe', 'probe')


class SourceP1(unittest.TestCase):
    def accepted(self, text, mode='ikemenDefault40', bound=40):
        policy = policy_for(text)
        policy[KEY]['projectiles'][0]['edgeBoundSource'] = mode
        fighter, binding, report = compile_shot(text, policy)
        self.assertEqual([], report['gaps'])
        self.assertFalse(report['releaseAccepted'])
        link, = report[KEY]['linked']
        self.assertEqual(('ikemenP1', mode, bound, 5),
                         tuple(link[k] for k in ('flightSource', 'edgeBoundSource', 'edgeBound', 'spawnTick')))
        self.assertEqual(('P1', -1, -1, -1),
                         tuple(link[k] for k in ('postype', 'projhitanim', 'projremanim', 'projcancelanim')))
        shot, = fighter['moves'][0]['projectiles']
        self.assertEqual((2, 9, bound, 8, 0, 16, 60), (shot['sourcePriorityPoints'], shot['sourceProjectileId'],
                         shot['edgeBound']['numerator'], shot['speedX']['numerator'], shot['speedY']['numerator'],
                         shot['hit']['offsetForward']['numerator'], shot['hit']['offsetUp']['numerator']))
        self.assertTrue(shot['timeline']['removeAfterFirstContact'])
        self.assertTrue(shot['timeline']['contactOnSpawnFrame'])
        self.assertTrue(all(s['contactOnEdge'] for s in shot['timeline']['hitSpans']))
        self.assertFalse(binding['effects'])
        return link

    def rejected(self, text, policy=None):
        fighter, binding, report = compile_shot(text, policy or policy_for(text))
        self.assertTrue(report['gaps'])
        self.assertFalse(fighter['moves'] or binding or report[KEY]['linked'] or report['releaseAccepted'])

    def test_defaults_and_explicit_literals_have_distinct_receipts(self):
        for origin in ('p1', 'P1', None):
            for hit in ('-1', None):
                text = SHOT.replace(POST, 'postype = '+origin if origin else '').replace(HIT, HIT if hit else '')
                with self.subTest(origin=origin, hit=hit):
                    link = self.accepted(text)
                    self.assertEqual(origin is None, link['defaultPostype'])
                    self.assertEqual(hit is None, link['defaultHitAnim'])
        self.accepted(SHOT.replace(HIT, HIT + '\n' + PAIR), 'matchedFixedBounds', 24)

    def test_old_policy_never_infers_new_permissions(self):
        for key in ('flightSource', 'edgeBoundSource', 'prioritySource'):
            policy = policy_for()
            del policy[KEY]['projectiles'][0][key]
            self.rejected(SHOT, policy)
        for key, value in [('flightSource', 'P1'), ('countSource', 'ownerAtFrameStart'),
                           ('edgeBoundSource', 'matchedFixedBounds')]:
            policy = policy_for()
            policy[KEY]['projectiles'][0][key] = value
            self.rejected(SHOT, policy)
        self.rejected(SHOT.replace(POST, 'postype=p1'), policy_for())

    def test_incompatible_lifecycle_controller_and_reference_points(self):
        for old, variants in [
            (POST, ['postype = '+v for v in ('P2', 'front', 'var(0)', 'p1+0', 'p1\npostype=p1')]),
            (HIT, ['projhitanim = '+v for v in ('301', '0', '-2', 'F-1', 'var(1)', '-1+0', '-1\nprojhitanim=-1')]),
            ('projhits = 1', ['projhits = 2', 'projhits = -1']),
            ('projremove = 1', ['projremove = 0']),
            ('velocity = 8,0', ['velocity = '+v for v in ('8,1', '0,0', '-8,0', '7+1,0', '8,0,1')]),
            ('offset = 16,-60', ['offset = '+v for v in ('41,0', '16.5,0', '16,0,1', 'var(1),0')]),
            ('velset = 0,0', ['velset = 1,0', '', 'velset = 0,0\n[State 200, move]\ntype=PosAdd\ntrigger1=time=5\nx=1']),
            ('physics = N', ['physics = S']), ('type = S\nmovetype', ['type = C\nmovetype']),
            ('animelem = 2', ['time=5 && !NumProj', 'time=5 && !NumProjID(9)', 'time=5 && var(0)']),
        ]:
            for value in variants:
                with self.subTest(value=value):
                    self.rejected(SHOT.replace(old, value))
        for extra in ('projremanim=-1', 'projcancelanim=301', 'projheightbound=-240,1', 'projdepthbound=1',
                      'sparkno=-1', 'p2stateno=5000', 'redirectid=1', 'projscale=1,1', 'accel=1,0',
                      'edgebound=40', 'projedgebound=40', 'projstagebound=40', PAIR):
            with self.subTest(extra=extra):
                self.rejected(SHOT.replace(HIT, HIT + '\n' + extra))

    def test_explicit_bounds_must_cover_birth_and_match(self):
        for pair in ('projstagebound=24', 'projedgebound=24', 'edgebound=24',
                     PAIR.replace('24', '15'), PAIR.replace('24', '25', 1), PAIR + '\nedgebound=24'):
            text = SHOT.replace(HIT, HIT + '\n' + pair)
            policy = policy_for(text)
            policy[KEY]['projectiles'][0]['edgeBoundSource'] = 'matchedFixedBounds'
            self.rejected(text, policy)

    def test_p1_route_and_state_execution_are_not_inferred(self):
        for old, value in [
            ('statetype = S', 'statetype = A'),
            ('statetype = S', 'statetype = S\ntrigger1 = statetype = A'),
            ('statetype = S', 'statetype = S\ntrigger1 = time >= 30'),
            ('statetype = S', 'statetype = S\ntrigger1 = command="wave" && var(0)'),
            ('trigger1 = ctrl', 'trigger1 = stateno = 200'),
            ('[Statedef -1]', '[Statedef -2]'),
            ('[Statedef 200]', '[ Statedef 200]'),
            ('[State 200, wave]', '[ State 200, wave]'),
            ('[State 200, wave]', '[Comment]\n[State 200, wave]'),
            ('[State 200, wave]', '[State]\n[State 200, wave]'),
            ('value = 200', 'value = 1/3*600'),
            ('anim = 200', 'anim = 1/3*600'),
            ('projanim = 300', 'projanim = 1/3*900'),
            ('damage = 40,3', 'damage = 1/3*120,3'),
            ('poweradd = 20', 'poweradd = 1/3*60'),
            ('value = 0', 'value = 0+0'),
            ('projremovetime = 90', 'projremovetime = 1/3*270'),
        ]:
            with self.subTest(value=value):
                self.rejected(SHOT.replace(old, value))

    def test_no_new_response_or_unreviewed_extra_projectile(self):
        for key in ('reflectable', 'destructibleByStrikes'):
            policy = policy_for()
            policy[KEY]['projectiles'][0]['interaction'][key] = True
            self.rejected(SHOT, policy)
        second = SHOT[SHOT.index('[State 200, wave]'):SHOT.index('[State 200, finish]')]
        second = second.replace('projid = 9', 'projid = 10').replace(POST, '').replace(HIT, '')
        second = second.replace('projpriority = 2', 'edgebound = 40')
        self.rejected(SHOT.replace('[State 200, finish]', second + '[State 200, finish]'))

    def test_zip_review_never_upgrades_inventory_to_runtime_evidence(self):
        for dimensions, text, valid in [
            ('320,240', SHOT, True), ('640,480', SHOT, False),
            ('320,240', SHOT.replace(POST, 'postype = P2'), False),
            ('320,240', SHOT.replace(HIT, 'projhitanim = 301'), False),
            ('320,240', SHOT.replace(HIT, 'p2stateno = 5000'), False),
        ]:
            with self.subTest(dimensions=dimensions, valid=valid), tempfile.TemporaryDirectory() as temp:
                folder = Path(temp)
                archive, config, out = folder / 'shot.zip', folder / 'policy.json', folder / 'out'
                with zipfile.ZipFile(archive, 'w') as z:
                    z.writestr('shot.def', '[Info]\nmugenversion=1.1\nlocalcoord=' + dimensions +
                               '\n[Files]\ncmd=shot.cmd\nanim=shot.air\n')
                    z.writestr('shot.cmd', text)
                    z.writestr('shot.air', AIR)
                config.write_text(json.dumps(policy_for(text)), encoding='utf8')
                result = audit(archive, policy=config)
                self.assertEqual('compiled' if valid else 'rejected', result['review']['status'])
                self.assertFalse(result['coreVerified'] or result['nativeVerified'] or result['releaseAccepted'])
                cmd = subprocess.run([sys.executable, '-B', '-m', 'mugen_importer.combat', '--archive',
                                      archive, '--policy', config, '--fighter-id', 'Probe', '--visual-id', 'probe',
                                      '--output', out], cwd=ROOT / 'tools/MugenImporter', capture_output=True, timeout=30)
                self.assertEqual(0 if valid else 1, cmd.returncode, cmd.stderr)
                report = json.loads((out / 'import-report.json').read_text(encoding='utf8'))
                self.assertEqual(valid, not report['gaps'])
                self.assertEqual(valid, bool(report[KEY]['linked']))
                self.assertFalse(report['releaseAccepted'])
                for name in ('fighter.json', 'binding.json'):
                    self.assertEqual(valid, (out / name).exists())
