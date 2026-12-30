"""Only the explicitly bounded single-controller P1 count proof is admitted."""
import sys
import unittest

from mugen_importer.combat import compile_character
from mugen_importer.projectile_interactions import KEY
from test_projectile_timing import ROOT

sys.path.insert(0, str(ROOT / 'tests/ProjectileInteractions'))
from owner_count_fixture import source, policy
from reference_owner_counts import earlier


class ActiveOwner(unittest.TestCase):
    def compile(self, text, air, change=None):
        p = policy(text, air)
        if change:
            change(p, p[KEY]['projectiles'][0])
        return compile_character({'shot.cns': text}, air, p, 'WaveProbe', 'wave-probe')

    def reject(self, *args):
        fighter, binding, report = self.compile(*args)
        self.assertTrue(report['gaps'])
        self.assertFalse(fighter['moves'] or binding or report[KEY]['linked'] or report['releaseAccepted'])

    def test_reference_controllers(self):
        for path in ('last', 'hit', 'block', 'cancel', 'expire', 'edge', 'edgeRepeat'):
            for gate, value in [('id', 'ActiveSameIdUntilExit'), ('all', 'ActiveOwnerUntilExit')]:
                with self.subTest(path=path, gate=gate):
                    fighter, _, report = self.compile(*source(path, gate))
                    self.assertFalse(report['gaps'], report['gaps'])
                    link, = report[KEY]['linked']
                    shot, = fighter['moves'][0]['projectiles']
                    self.assertEqual((9, value, 1), (shot['sourceProjectileId'], shot['spawnWhenEmpty'], shot['maxAlive']))
                    self.assertTrue(link['requiresFreeNativeSlot'])
                    self.assertEqual(('ikemenP1Active', value, 5, 36 if path == 'edgeRepeat' else 16, True),
                                     tuple(link[k] for k in ('countSource', 'spawnWhenEmpty', 'spawnTick',
                                                             'lastSpawnTick', 'zeroGuardDistance')))
                    self.assertFalse(report['releaseAccepted'])

    def test_no_implicit_upgrade_or_ambiguous_capacity(self):
        text, air = source('last')
        for change in [lambda p, s: s.pop('countSource'),
                       lambda p, s: s.update(countSource='ownerAtFrameStart'),
                       lambda p, s: s.update(countSource='ikemenP1active'),
                       lambda p, s: s.pop('removalSource'),
                       lambda p, s: s.pop('flightSource'),
                       lambda p, s: s.pop('prioritySource'),
                       lambda p, s: s['interaction'].update(reflectable=True),
                       lambda p, s: s['interaction'].update(freezeDuringSuperPause=False),
                       lambda p, s: p.update(projectileMaxAlive=2)]:
            with self.subTest(change=change):
                self.reject(text, air, change)
        self.reject(*source('hit', endings=False))
        self.reject(*source('last', original_velocity=True))

    def test_rejects_earlier_controller_and_other_root_moves(self):
        for gate in ('all', 'id'):
            text, air = source('hit', gate)
            for pid in (9, 10):
                self.reject(earlier(text, pid), air)
            extra = text[text.index('[Statedef 200]'):].replace('200]', '201]', 1)
            self.reject(text + '\n' + extra.replace('projid = 9', 'projid = 10'), air)
            # A second neutral route has no proof for reentry, even when it targets the same move.
            route = text[text.index('[State -1, wave]'):text.index('[Statedef 200]')]
            self.reject(text.replace(route, route + route), air)

    def test_does_not_infer_slot_capacity_from_one_active_projectile(self):
        text, air = source('cancel')
        clip = '[Begin Action 303]\n-1, 0, 0, 0, 2'
        self.assertIn(clip, air)
        self.reject(text, air.replace(clip, clip[:-1] + '600'))

    def test_rejects_exit_retry_and_unproven_expressions(self):
        self.reject(*source('cancel', bounded=False))
        text, air = source('last')
        gate = 'trigger1 = NumProjID(9) = 0'
        for original, replacements in [
            ('trigger1 = Time < 17', ['', 'trigger1=Time<=17', 'trigger1=Time<16', 'trigger1=Time<18',
                                      'trigger1=Var(1)<17', 'trigger2=Time<17', 'trigger1=Time<17 || ctrl']),
            ('AnimElem = 2, >= 0', ['AnimElem=1,>=0', 'AnimElem=2', 'AnimElem=2,>=1', 'Time>=5']),
            (gate, ['trigger1=NumProjID(10)=0', 'trigger1=NumProjID(9)>0', 'trigger1=NumProjID(var(1))=0',
                    'triggerall=NumProj=0', 'trigger1=NumProj=0 || MoveHit', gate+'\n'+gate,
                    gate+'\npersistent=0', gate+'\nignorehitpause=1']),
            ('trigger1 = ctrl', ['trigger1 = ctrl\ntrigger1 = NumProj = 0']),
            ('guard.dist = 0,0', ['', 'guard.dist = 0,1']),
            ('ground.velocity = 0', ['', 'ground.velocity=-3']),
            ('guard.velocity = 0', ['', 'guard.velocity=-2']),
            ('ground.hittime = 1', ['', 'ground.hittime=12']),
            ('guard.hittime = 1', ['', 'guard.hittime=8']),
            ('pausetime = 0,0\nguard.pausetime = 0,0', ['pausetime=0,1\nguard.pausetime=0,0',
                                                         'pausetime=0,0\nguard.pausetime=0,1', '']),
            ('projhits = 1', ['projhits = 2', 'projhits = var(1)']),
            ('projremove = 1', ['projremove = 0']),
            ('projremanim = 302', ['projremanim = 304', 'projremanim = 305']),
        ]:
            for replacement in replacements:
                with self.subTest(replacement=replacement):
                    self.assertIn(original, text)
                    self.reject(text.replace(original, replacement), air)
        self.reject(text, air.replace('-1, 0, 0, 0, 12', '-1, 0, 0, 0, 11\n-1, 0, 0, 0, 1'))
