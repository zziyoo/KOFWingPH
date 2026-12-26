import json
from pathlib import Path
import tempfile
import unittest
import zipfile

from mugen_importer.__main__ import run
from mugen_importer.reaction_bindings import from_archive
from test_sff import fixture


AIR = """[Begin Action 47]
7,8,0,0,2
7,9,0,0,3
[Begin Action 150]
7,9,0,0,-1
[Begin Action 151]
7,8,0,0,-1
[Begin Action 152]
7,8,0,-50,-1
"""
LAND = "[Statedef 52]\ntype=S\nanim=47\n"
CROUCH = """[Statedef 152]
type=C
[State 152, guard]
type=ChangeAnim
trigger1=1
value=151
"""
ASSERT = """[Statedef -2]
[State -2, guard]
type=AssertSpecial
trigger1=1
flag2=NoAirGuard
ignorehitpause=1
"""


class ArchiveReactionTests(unittest.TestCase):
    def generate(self, air=AIR, code=LAND, extra=''):
        tmp = tempfile.TemporaryDirectory()
        self.addCleanup(tmp.cleanup)
        root = Path(tmp.name)
        self.archive = root / 'fighter.zip'
        with zipfile.ZipFile(self.archive, 'w') as z:
            z.writestr('test.sff', fixture())
            z.writestr('test.air', air)
            z.writestr('test.def', '[Files]\nst=test.cns\nanim=test.air\nsprite=test.sff\n' + extra)
            z.writestr('test.cns', code)
            z.writestr('decoy.cns', ASSERT)
        run(self.archive, root / 'out', 'unregistered', act='', atlas_size=32, reaction_bindings=True)
        self.manifest, self.binding, self.report = [
            json.loads((root / 'out' / (name + '.json')).read_bytes())
            for name in ('manifest', 'binding', 'reaction-report')]
        self.assertEqual(self.report['clips'], self.binding['clips'])
        self.assertEqual(self.report['states'], self.binding['states'])
        for name in self.report['rejected']:
            self.assertNotIn(name, self.binding['clips'])
            self.assertNotIn(name, self.binding['states'].values())
        return self.report['rejected']

    def test_same_sprite_distinct_air_offset_and_missing_common(self):
        self.assertEqual({}, self.generate(extra='stcommon=absent.cns'))
        self.assertEqual(['stcommon'], self.report['missingDependencies'])
        self.assertEqual({'guard_crouch': 151, 'air_guard': 152, 'landing': 47},
                         {k: v['action'] for k, v in self.binding['clips'].items()})
        self.assertEqual({'Landing': 'landing', 'AirBlockstun': 'air_guard'}, self.binding['states'])
        self.assertFalse(self.report['noAirGuard'])
        from mugen_importer.combat import archive_inputs
        from mugen_importer.component_assets import export
        sources, _, _, provenance = archive_inputs(self.archive)
        for name, clip in [('air_guard', 151), ('other', {'action': 151})]:
            alias = dict(visualId='unregistered', clips={name: clip}, states={'AirBlockstun': name})
            with self.assertRaisesRegex(ValueError, 'AIR 151'):
                export(self.archive, self.archive.parent / 'invalid', sources, provenance,
                       {'moves': [1]}, alias, {'gaps': [], 'sourceObjectPlan': {}})

    def test_never_clone_crouch_or_infer_air_from_state_152(self):
        for air in (AIR.replace('-50', '0'), AIR.split('[Begin Action 152]')[0],
                    AIR + '[Begin Action 152]\n7,9,0,0,-1\n'):
            self.assertIn('air_guard', self.generate(air, LAND + CROUCH))
        for extra in (',H,A', ',invalid', '\\ninterpolate offset'):
            self.assertIn('unsupportedAirRow', self.generate(AIR.strip() + extra)['air_guard'])
        self.assertIn('air_guard', self.generate(code=LAND + CROUCH.replace('152', '154').replace('=C\n', '=A\n')))

    def test_noairguard_and_missing_positive_key_are_independent(self):
        self.assertEqual(['NoAirGuard'], self.generate(code=LAND + ASSERT)['air_guard'])
        reasons = self.generate(AIR.replace('7,8,0,-50', '9999,0,0,0'), LAND + CROUCH + ASSERT)
        self.assertEqual(['NoAirGuard', 'missingSprite'], reasons['air_guard'])
        self.assertEqual([[152, 3, 0, 9999, 0]], self.report['missingSprites'])
        self.assertFalse(self.report['explicitBlanks'])
        self.assertEqual([152], self.report['inheritedEntryStates'])
        self.assertTrue(self.report['noAirGuard'][0]['unconditionalMinusTwo'])

    def test_conditional_flag_does_not_certify_global_ban(self):
        self.assertFalse(self.generate(code=LAND + ASSERT.replace('trigger1=1', 'trigger1=Time=0')))
        self.assertFalse(self.report['noAirGuard'][0]['unconditionalMinusTwo'])

    def test_partial_landing_missing_sprite_blank_and_inherited_entry(self):
        self.assertEqual(['missingSprite'], self.generate(AIR.replace('7,9,0,0,3', '7,99,0,0,3'))['landing'])
        self.assertEqual(['explicitBlank'], self.generate(AIR.replace('7,9,0,0,3', '-1,0,0,0,3'))['landing'])
        self.assertFalse(self.report['missingSprites'])
        self.assertEqual([[47, 0, 1, -1, 0]], self.report['explicitBlanks'])
        self.assertIn('landing', self.generate(code='[Statedef 52]\ntype=S\n'))
        self.assertEqual([52], self.report['inheritedEntryStates'])
        for code in (LAND + LAND, LAND.replace('47', '151'), LAND + 'anim=47\n'):
            self.assertIn('landing', self.generate(code=code))

    def test_modified_manifest_is_never_a_proof(self):
        self.generate()
        for key, value in [('time', 4), ('x', 9), ('flip', 'H'), ('sprite_index', 0), ('sprite_index', None)]:
            with self.subTest(key=key, value=value):
                frame = self.manifest['actions'][0]['frames'][1]
                old, frame[key] = frame[key], value
                with self.assertRaises(ValueError):
                    from_archive(self.archive, self.manifest)
                frame[key] = old
        self.manifest['sources']['zip_sha256'] = '0' * 64
        with self.assertRaisesRegex(ValueError, 'DEF archive'):
            from_archive(self.archive, self.manifest)
