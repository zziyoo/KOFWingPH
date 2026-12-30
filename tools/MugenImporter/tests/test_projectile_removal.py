"""Only inert, finite, explicitly reviewed projectile endings may be shown."""
import unittest

from mugen_importer.combat import compile_character
from mugen_importer.projectile_interactions import KEY, source_digest
from test_projectile_p1 import AIR, HIT, SHOT, policy_for

ART = AIR + """
[Begin Action 301]
1,1,0,0,1
1,1,0,0,2
[Begin Action 302]
1,1,0,0,1
1,1,0,0,1
[Begin Action 303]
1,1,0,0,2
"""
H = 'projhitanim=301'
C = 'projcancelanim=303'
R = 'projremanim=302'
NONE = 'projremanim=-1'
ZERO = 'guard.dist=0,0'
ALL = '\n'.join([H, R, C, ZERO])


def attempt(fields, air=ART, *, opt=True, priority=True, flight=True):
    text = SHOT.replace(HIT, fields)
    policy = policy_for(text)
    spec = policy[KEY]
    spec['reviewedSourceSha256'] = source_digest({'s.cmd':text}, air)
    selector = spec['projectiles'][0]
    if opt is not False:
        selector['removalSource'] = 'ikemenFinite' if opt is True else opt
    if not flight:
        del selector['flightSource']
    if not priority:
        del selector['prioritySource']
    return compile_character({'s.cmd':text}, air, policy, 'Probe', 'probe')


class RemovalTests(unittest.TestCase):
    def reject(self, *args, **kwargs):
        fighter, binding, report = attempt(*args, **kwargs)
        self.assertTrue(report['gaps'])
        self.assertFalse(fighter['moves'] or binding or report[KEY]['linked'] or report['releaseAccepted'])

    def test_unmodified_old_p1_and_no_implicit_upgrade(self):
        fighter, binding, report = attempt(HIT, AIR, opt=False)
        self.assertFalse(report['gaps'])
        self.assertNotIn('removalAnimations', fighter['moves'][0]['projectiles'][0])
        self.assertNotIn('removalSource', report[KEY]['linked'][0])
        self.assertNotIn('projectileHit_ProbeProjectile9', binding['clips'])
        for settings in ({'opt':False}, {'priority':False}, {'flight':False}):
            self.reject(ALL, **settings)
        for opt in (None, 1, 'implicit', 'IkemenFinite'):
            self.reject(ALL, opt=opt)

    def test_native_action_alias_and_wrapping_sprite_keys_are_unsafe(self):
        header = '[Begin Action 302]'
        shadow = '[Begin Action +302]\nClsn1Default: 1\nClsn1[0]=-60,-14,60,14\n-1,0,0,0,3\n'
        for replacement in (shadow + header, '[ Begin Action 302]', '[Begin   Action 302]',
                            '[Begin Action ３０２]', '[Begin Action 4294967598]'+ '\n' + header):
            with self.subTest(header=replacement):
                self.reject(ALL, ART.replace(header, replacement))
        for keys in ('65537,1', '1,65537', '-2,1', '1,-2'):
            with self.subTest(keys=keys):
                self.reject(ALL, ART.replace('1,1,0,0,2', keys+',0,0,2'))

    def test_fallback_chain_and_negative_overrides(self):
        for fields, expected in [
            (ALL, (301, 302, 303)), (H+'\n'+ZERO, (301, 301, 301)),
            (R+'\n'+ZERO, (-1, 302, 302)), (H+'\n'+NONE, (301, -1, -1)),
            (C, (-1, -1, 303)), (H+'\n'+ZERO+'\nprojcancelanim=-1', (301, 301, -1)),
            ('\n'.join([H, NONE, C]), (301, -1, 303)),
        ]:
            with self.subTest(fields=fields):
                fighter, binding, report = attempt(fields)
                self.assertEqual([], report['gaps'])
                self.assertFalse(report['releaseAccepted'])
                row = fighter['moves'][0]['projectiles'][0]['removalAnimations']
                self.assertEqual(dict(action=300, frames=90), row['flight'])
                link, = report[KEY]['linked']
                self.assertEqual('ikemenFinite', link['removalSource'])
                self.assertEqual(expected, tuple(link[k] for k in ('projhitanim','projremanim','projcancelanim')))
                self.assertEqual('projremanim' not in fields, link['defaultRemoveAnim'])
                self.assertEqual('projcancelanim' not in fields, link['defaultCancelAnim'])
                for name, action in zip(('hit', 'remove', 'cancel'), expected):
                    clip = f'projectile{name.title()}_ProbeProjectile9'
                    if action == -1:
                        self.assertNotIn(name, row)
                        self.assertNotIn(clip, binding['clips'])
                    else:
                        self.assertEqual(dict(action=action, frames=3 if action == 301 else 2), row[name])
                        self.assertEqual(action, binding['clips'][clip]['action'])
                        self.assertFalse(binding['clips'][clip]['loop'])

    def test_rejects_lingering_threat_or_projectile_logic(self):
        for fields in (H, R, H+'\n'+C, HIT, 'projcancelanim=-1', 'projremanim=-2', 'projcancelanim=0',
                       'projcancelanim=300', 'projcancelanim=999', 'projcancelanim=301+2',
                       'projcancelanim=F303', 'projcancelanim=var(0)', ALL+'\n'+C,
                       ALL+'\nremvelocity=1,0', ALL+'\nprojremove=0', ALL+'\nprojmisstime=1',
                       ALL.replace(ZERO,'guard.dist=0'), ALL.replace(ZERO,'guard.dist=0,1'),
                       ALL.replace(ZERO,'guard.dist.width=0,0'), ALL.replace(H,'projhitanim=-2')):
            with self.subTest(fields=fields):
                self.reject(fields)

    def test_rejects_ambiguous_unbounded_or_collidable_after_actions(self):
        for frame in ('', 'LoopStart\n1,1,0,0,2', '1,1,0,0,-1', '1,1,0,0,0', '1,1,0,0,601',
                      '1,1,0,0,2,H', '1,1,1,0,2', 'Clsn1: 1\nClsn1[0]=-4,-4,4,4\n1,1,0,0,2',
                      'Clsn2Default: 1\nClsn2[0]=-4,-4,4,4\n1,1,0,0,2'):
            with self.subTest(frame=frame):
                self.reject(ALL, ART.split('[Begin Action 303]')[0] + '[Begin Action 303]\n' + frame)
        self.reject(ALL, ART + '[Begin Action 302]\n1,1,0,0,2\n')
