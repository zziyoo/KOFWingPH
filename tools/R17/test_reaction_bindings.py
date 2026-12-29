import json
import unittest

from import_characters import ROOT, CHARACTERS


class ReactionBindingTests(unittest.TestCase):
    def test_runtime_and_profile_snapshots_match_without_private_assets(self):
        for visual, fighter, *_ in CHARACTERS:
            with self.subTest(visual=visual):
                runtime = ROOT / 'data/characters' / visual / 'binding.json'
                profile = ROOT / 'tools/R17/profiles' / f'{visual}.binding.json'
                binding = json.loads(runtime.read_text('utf8'))
                self.assertEqual(binding, json.loads(profile.read_text('utf8')))
                presentation = json.loads((ROOT / 'data/presentation' / f'{fighter}.json').read_text('utf8'))
                self.assertEqual(set(binding['clips']), {a['name'] for a in presentation['animations']})
                for state, clip in presentation['states'].items():
                    self.assertIn(clip, binding['clips'], state)

    def test_historical_required_clips_and_states_except_unavailable_air_guards(self):
        reports = json.loads((ROOT / 'docs/r19-binding-integration/gaps.json').read_bytes())
        unsupported = {'rugal-2002': ('missingSprites', [9999, 0]),
                       'clone-zero-2000': ('explicitBlanks', [-1, 0])}
        for visual, fighter, *_ in CHARACTERS:
            with self.subTest(visual=visual):
                report = reports[visual]
                clips = json.loads((ROOT / f'tools/R17/profiles/{visual}.binding.json').read_bytes())['clips']
                states = json.loads((ROOT / f'data/presentation/{fighter}.json').read_bytes())['states']
                required = {'idle', 'walk', 'walk_back', 'crouch', 'pre_jump', 'jump', 'jump_forward',
                            'jump_back', 'guard', 'guard_crouch', 'air_guard', 'landing', 'hurt',
                            'air_hurt', 'knockdown', 'wakeup'}
                basic = {'Standing', 'Walking', 'Crouching', 'PreJump', 'Airborne', 'Hitstun',
                         'AirHitstun', 'Blockstun', 'AirBlockstun', 'Knockdown', 'Wakeup', 'Landing'}
                self.assertEqual({'air_guard'} if visual in unsupported else set(), required - clips.keys())
                self.assertEqual({'AirBlockstun'} if visual in unsupported else set(), basic - states.keys())
                self.assertEqual(report['previewClips'], len(clips))
                self.assertEqual(151, clips['guard_crouch']['action'])
                self.assertEqual(47, clips[states['Landing']]['action'])
                if visual in unsupported:
                    category, key = unsupported[visual]
                    self.assertEqual([key], [r[3:] for r in report[category] if r[0] == 152])
                    self.assertIn('NoAirGuard', report['rejected']['air_guard'])
                    self.assertIn(152, report['inheritedEntryStates'])
                    self.assertTrue(any(a['unconditionalMinusTwo'] for a in report['noAirGuard']))
                else:
                    self.assertEqual(152, clips[states['AirBlockstun']]['action'])
                    self.assertEqual(['stcommon'], report['missingDependencies'])
                    self.assertFalse(report['rejected'])
