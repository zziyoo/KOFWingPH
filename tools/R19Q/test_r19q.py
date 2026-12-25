"""Regression tests for the R19-Q four-character import helpers."""
from __future__ import annotations

import json
import sys
import tempfile
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / 'tools/R19Q'))
sys.path.insert(0, str(ROOT / 'tools/R17'))

import apply_basic_bindings as bindings  # noqa: E402
import audit_characters as audit  # noqa: E402


def section(title: str, line: int, entries: list[tuple[str, str]]) -> dict:
    return {'section': title, 'line': line,
            'fields': [{'key': k, 'value': v, 'line': line + i + 1} for i, (k, v) in enumerate(entries)]}


def statedef(number: int, header: list[tuple[str, str]], controllers: list[dict]) -> dict:
    return {'path': 'synthetic.cns',
            'sections': [section(f'Statedef {number}', 1, header), *controllers]}


def write_json(path: Path, value: dict, eol: bytes = b'\n') -> bytes:
    data = (json.dumps(value, ensure_ascii=False, indent=2) + '\n').replace('\n', eol.decode()).encode('utf-8')
    path.parent.mkdir(parents=True, exist_ok=True)
    path.write_bytes(data)
    return data


def synthetic_profile(root: Path, visual: str = 'synthetic-char', fighter: str = 'SyntheticFighter',
                      actions: dict | None = None, parsed_states: list[dict] | None = None):
    directory = root / 'data/characters' / visual
    presentation_path = root / 'data/presentation' / f'{fighter}.json'
    base_binding = {
        'schemaVersion': 2, 'visualId': visual, 'scale': 1.0, 'fallback': 'idle',
        'clips': {'idle': {'action': 0, 'loop': True},
                  'crouch_guard': {'action': 151, 'loop': False},
                  'guard': {'action': 150, 'loop': False}},
        'states': {}, 'moves': {}, 'moveSounds': {}}
    data = bindings.format_binding(base_binding)
    directory.mkdir(parents=True, exist_ok=True)
    (directory / 'binding.json').write_bytes(data)
    presentation = {
        'schemaVersion': 1, 'fighterId': fighter, 'visualId': visual,
        'animations': [{'name': name, 'loop': False, 'framesPerStep': 1,
                        'frames': [{'width': 40, 'height': 110, 'offsetX': 0, 'offsetY': 0,
                                    'rotation': 0, 'color': '#ff00ff'}]}
                       for name in ('idle', 'crouch_guard', 'guard')],
        'states': {'Standing': 'idle', 'Blockstun': 'guard'}, 'moves': {}}
    pres_data = bindings.format_presentation(presentation)
    presentation_path.parent.mkdir(parents=True, exist_ok=True)
    presentation_path.write_bytes(pres_data)

    actions = actions or {0: 1, 47: 1, 101: 1, 106: 1, 150: 1, 151: 1, 152: 1}
    manifest = {'actions': [{'action': number, 'frames': [
                    {'group': 10, 'image': 0, 'x': 0, 'y': 0, 'time': 1, 'flip': '',
                     'sprite_index': 0 if valid else None}
                    for index in range(count)]}
                for number, count in actions.items() for valid in [True]]}
    write_json(directory / 'manifest.json', manifest)
    parsed = parsed_states if parsed_states is not None else [
        statedef(152, [('type', 'C')], [section('State 152, 1', 3, [('type', 'ChangeAnim'), ('value', '151')])]),
        statedef(101, [('type', 'C')], []),
        statedef(106, [('type', 'C')], [section('State 106, 1', 3, [('type', 'ChangeAnim'), ('value', '106')])]),
    ]
    write_json(root / 'local-mugen/r17/parsed' / f'{visual}.json', parsed)
    return directory, presentation_path


class BasicBindingTests(unittest.TestCase):
    def test_source_derived_clips_are_added_and_guard_clip_is_renamed(self):
        with tempfile.TemporaryDirectory() as temp:
            root = Path(temp)
            directory, presentation_path = synthetic_profile(root)
            changes = bindings.apply_character('synthetic-char', 'SyntheticFighter', root)
            binding = json.loads((directory / 'binding.json').read_text(encoding='utf-8'))
            self.assertNotIn('crouch_guard', binding['clips'])
            self.assertEqual(151, binding['clips']['guard_crouch']['action'])
            self.assertEqual(47, binding['clips']['landing']['action'])
            self.assertEqual(151, binding['clips']['air_guard']['action'])  # from ChangeAnim 151
            self.assertEqual(101, binding['clips']['run_stop']['action'])
            self.assertEqual(106, binding['clips']['back_dash_land']['action'])
            presentation = json.loads(presentation_path.read_text(encoding='utf-8'))
            self.assertEqual('landing', presentation['states']['Landing'])
            self.assertEqual('air_guard', presentation['states']['AirBlockstun'])
            self.assertEqual('run_stop', presentation['states']['RunStop'])
            self.assertEqual('back_dash_land', presentation['states']['BackDashLanding'])
            self.assertIn('guard_crouch', [a['name'] for a in presentation['animations']])
            self.assertTrue(changes)
            # Idempotent second pass.
            self.assertEqual([], bindings.apply_character('synthetic-char', 'SyntheticFighter', root))

    def test_air_guard_falls_back_to_action_152_only_when_valid(self):
        with tempfile.TemporaryDirectory() as temp:
            root = Path(temp)
            synthetic_profile(root, parsed_states=[statedef(101, [], [])])
            bindings.apply_character('synthetic-char', 'SyntheticFighter', root)
            binding = json.loads((root / 'data/characters/synthetic-char/binding.json').read_text(encoding='utf-8'))
            self.assertEqual(152, binding['clips']['air_guard']['action'])

    def test_missing_source_action_refuses_to_bind(self):
        with tempfile.TemporaryDirectory() as temp:
            root = Path(temp)
            synthetic_profile(root, actions={0: 1, 150: 1, 151: 1, 152: 1, 106: 1})
            with self.assertRaises(SystemExit):
                bindings.apply_character('synthetic-char', 'SyntheticFighter', root)

    def test_crlf_input_is_preserved(self):
        with tempfile.TemporaryDirectory() as temp:
            root = Path(temp)
            directory, presentation_path = synthetic_profile(root)
            for path in (directory / 'binding.json', presentation_path):
                path.write_bytes(path.read_bytes().replace(b'\n', b'\r\n'))
            bindings.apply_character('synthetic-char', 'SyntheticFighter', root)
            for path in (directory / 'binding.json', presentation_path):
                raw = path.read_bytes()
                self.assertIn(b'\r\n', raw)
                self.assertNotIn(b'\n', raw.replace(b'\r\n', b''))


class BindingAuditTests(unittest.TestCase):
    def build(self, root: Path, mutate=None):
        visual = 'synthetic-char'
        directory = root / 'data/characters' / visual
        directory.mkdir(parents=True, exist_ok=True)
        air = root / 'local-mugen/r17/raw' / visual / 'synthetic.air'
        air.parent.mkdir(parents=True, exist_ok=True)
        air.write_text('[Begin Action 200]\n1010,0, 0,0, 2\n1010,1, 0,0, 2\n', encoding='latin1')
        frames = [{'group': 1010, 'image': 0, 'x': 0, 'y': 0, 'time': 2, 'flip': '', 'sprite_index': 0},
                  {'group': 1010, 'image': 1, 'x': 0, 'y': 0, 'time': 2, 'flip': '', 'sprite_index': 1}]
        manifest = {'actions': [{'action': 200, 'frames': frames}],
                    'sprites': [{'index': 0, 'group': 1010, 'image': 0, 'region': {}},
                                {'index': 1, 'group': 1010, 'image': 1, 'region': {}}]}
        binding = {'clips': {'move_200': {'action': 200, 'clock': 'move',
                                          'frameSchedule': [0, 0, 1, 1], 'loop': False}}}
        if mutate:
            mutate(manifest, binding)
        (directory / 'manifest.json').write_text(json.dumps(manifest), encoding='utf-8')
        (directory / 'binding.json').write_text(json.dumps(binding), encoding='utf-8')
        return audit.audit_binding(visual, root)

    def test_clean_profile_has_no_issues(self):
        with tempfile.TemporaryDirectory() as temp:
            result = self.build(Path(temp))
            self.assertEqual(0, result['issueCount'], result['clipIssues'])

    def test_frame_index_key_and_first_definition_mismatches_are_reported(self):
        def mutate(manifest, binding):
            manifest['actions'][0]['frames'][1]['sprite_index'] = 0
        with tempfile.TemporaryDirectory() as temp:
            result = self.build(Path(temp), mutate)
            issues = {row['issue'] for row in result['clipIssues']}
            self.assertIn('sprite_key_mismatch', issues)

        def duplicate(manifest, binding):
            manifest['sprites'].append({'index': 2, 'group': 1010, 'image': 0, 'region': {}})
            manifest['actions'][0]['frames'][0]['sprite_index'] = 2
        with tempfile.TemporaryDirectory() as temp:
            result = self.build(Path(temp), duplicate)
            issues = {row['issue'] for row in result['clipIssues']}
            self.assertIn('sprite_not_first_index', issues)

    def test_schedule_and_source_air_differences_are_reported(self):
        def mutate(manifest, binding):
            binding['clips']['move_200']['frameSchedule'] = [0, 1]
        with tempfile.TemporaryDirectory() as temp:
            result = self.build(Path(temp), mutate)
            self.assertIn('schedule_mismatch', {r['issue'] for r in result['clipIssues']})

        def air_mismatch(manifest, binding):
            manifest['actions'][0]['frames'][0]['x'] = 5
        with tempfile.TemporaryDirectory() as temp:
            result = self.build(Path(temp), air_mismatch)
            self.assertIn('air_frames_differ', {r['issue'] for r in result['clipIssues']})


class NormalBlockerTests(unittest.TestCase):
    def state(self, *controllers):
        header = section('Statedef 200', 1, [('type', 'S'), ('anim', '200')])
        return ('synthetic.cns', header, list(controllers))

    def hitdef(self, **overrides):
        values = {'type': 'HitDef', 'trigger1': 'time = 0', 'attr': 'S, NA',
                  'damage': '23, 0', 'animtype': 'Light', 'guardflag': 'MA', 'hitflag': 'MAF',
                  'pausetime': '9, 10', 'ground.type': 'High', 'ground.hittime': '10',
                  'ground.slidetime': '10', 'ground.velocity': '-4.5', 'air.velocity': '-1.4,-3',
                  'getpower': '10, 10', 'givepower': '15, 15'}
        values.update(overrides)
        return section('State 200, hit', 5, list(values.items()))

    def test_minimal_constant_state_is_convertible(self):
        state = self.state(
            self.hitdef(),
            section('State 200, snd', 20, [('type', 'PlaySnd'), ('trigger1', 'AnimElem = 2'), ('value', '1,0')]),
            section('State 200, end', 25, [('type', 'ChangeState'), ('trigger1', 'AnimTime = 0'),
                                           ('value', '0'), ('ctrl', '1')]))
        self.assertEqual([], audit.normal_move_reasons(state)[0])

    def test_dynamic_damage_priority_slide_and_multi_hit_are_blocked(self):
        cases = [
            (self.hitdef(damage='Ceil(78*var(50)/100)'), 'dynamic_damage:'),
            (self.hitdef(priority='3, Hit'), 'priority:'),
            (self.hitdef(**{'ground.slidetime': '8'}), 'slide_duration:'),
            (self.hitdef(**{'guard.velocity': '5'}), 'guard_pull:'),
            (self.hitdef(**{'ground.velocity': '-1,-7'}), 'ground.velocity_multi_value:'),
        ]
        for controller, expected in cases:
            with self.subTest(expected=expected):
                reasons, _ = audit.normal_move_reasons(self.state(controller))
                self.assertTrue(any(reason.startswith(expected) for reason in reasons), reasons)
        multi = self.state(self.hitdef(), self.hitdef())
        self.assertIn('hitdef_count:2', audit.normal_move_reasons(multi)[0])
        extra = self.state(self.hitdef(), section('State 200, pos', 30, [('type', 'PosAdd'), ('x', '10')]))
        self.assertIn('controller:posadd', audit.normal_move_reasons(extra)[0])

    def test_missing_state_is_reported(self):
        self.assertEqual(['source_state_missing'], audit.normal_move_reasons(None)[0])


class LocalAssetAuditTests(unittest.TestCase):
    def test_real_local_audit_has_zero_visual_and_binding_defects(self):
        required = ROOT / 'data/characters/kyo-orochi/manifest.json'
        if not required.exists() or not (ROOT / 'local-mugen/r17/raw/kyo-orochi').exists():
            self.skipTest('authorized local sources or generated preview assets are not present')
        for visual, fighter, *_ in __import__('import_characters').CHARACTERS:
            with self.subTest(visual=visual):
                report = audit.audit_character(visual, fighter, fighter, ROOT)
                self.assertEqual(0, report['visual']['pixelMismatch'])
                self.assertEqual(0, report['visual']['dimensionMismatch'])
                self.assertEqual([], report['visual']['rawFileMismatches'])
                self.assertTrue(all(report['visual']['sourcesMatch'].values()))
                self.assertTrue(report['visual']['sourceBlackEqualsAtlas'])
                self.assertEqual(0, report['binding']['issueCount'], report['binding']['clipIssues'])
                self.assertTrue(all(report['binding']['requiredClips'].values()))
                self.assertFalse(report['binding']['legacyCrouchGuardNamePresent'])
                self.assertEqual([], report['presentation']['missingRequiredStates'])
                self.assertEqual({}, report['presentation']['statesReferencingMissingAnimation'])
                self.assertEqual(0, report['blockers']['normalConvertible'])
                if visual == 'clone-zero-2000':
                    # Stage-1 Clone Zero normals use dynamicDamage/damageRules which the
                    # strict R19Q subset audit does not model; dedicated acceptance lives
                    # in tests/BattleCore.Tests/CloneZeroImportTests.cs + docs/clone-zero-import.
                    self.assertGreaterEqual(report['blockers']['normalBlocked'], 17)
                else:
                    self.assertEqual(12, report['blockers']['normalBlocked'])


if __name__ == '__main__':
    unittest.main()
