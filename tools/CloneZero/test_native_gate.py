"""Original negative cases for the Clone Zero native evidence gate.

Run with: python tools/CloneZero/test_native_gate.py
No engine invocation is required; these tests pin rejection of stale or
incomplete evidence before any native probe result is accepted.
"""
from __future__ import annotations

import copy
import json
import sys
import tempfile
import unittest
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
import native_compare as nc  # noqa: E402


def case_by_name(name: str) -> dict:
    return next(c for c in nc.build_cases() if c['name'] == name)


def chain265_summary_2a() -> dict:
    return {
        'p1StateSet': [0, 265, 400], 'p2StateSet': [0, 5000, 5001],
        'p1Runs': [
            {'st': 400, 'first': 6, 'last': 19, 'frames': 14},
            {'st': 265, 'first': 20, 'last': 63, 'frames': 44},
            {'st': 0, 'first': 64, 'last': 200, 'frames': 137},
        ],
        'p2Runs': [
            {'st': 0, 'first': 0, 'last': 8, 'frames': 9},
            {'st': 5000, 'first': 9, 'last': 20, 'frames': 12},
            {'st': 5001, 'first': 21, 'last': 30, 'frames': 10},
            {'st': 0, 'first': 31, 'last': 32, 'frames': 2},
            {'st': 5000, 'first': 33, 'last': 44, 'frames': 12},
            {'st': 5001, 'first': 45, 'last': 62, 'frames': 18},
            {'st': 0, 'first': 63, 'last': 200, 'frames': 138},
        ],
        'lifeChanges': [
            {'f': 10, 'sourceFrame': 9, 'damage': 56, 'p1State': 400, 'p1Time': 4,
             'p2State': 5000, 'p2Time': 0, 'p1HitDefDamage': 56},
            {'f': 34, 'sourceFrame': 33, 'damage': 90, 'p1State': 265, 'p1Time': 14,
             'p2State': 5000, 'p2Time': 0, 'p1HitDefDamage': 90},
        ],
        'guardEvents': [],
        'p1Recovered': True, 'p2Recovered': True,
        'damage': 146, 'p2InitialLife': 1500, 'minP2Life': 1354,
        'p1Var9': [{'f': 0, 'v9': 0, 'ownState': 0, 'targetState': 0,
                    'targetStateType': 'S', 'targetMoveType': 'I'}],
        'p2Var9': [{'f': 0, 'v9': 0, 'ownState': 0, 'targetState': 0,
                    'targetStateType': 'S', 'targetMoveType': 'I'}],
        'traceFrames': 200,
    }


def chain265_summary_5c() -> dict:
    return {
        'p1StateSet': [0, 215, 265], 'p2StateSet': [0, 5000, 5001],
        'p1Runs': [
            {'st': 215, 'first': 6, 'last': 55, 'frames': 50},
            {'st': 265, 'first': 56, 'last': 99, 'frames': 44},
            {'st': 0, 'first': 100, 'last': 200, 'frames': 101},
        ],
        'p2Runs': [
            {'st': 0, 'first': 0, 'last': 11, 'frames': 12},
            {'st': 5000, 'first': 12, 'last': 56, 'frames': 45},
            {'st': 5001, 'first': 57, 'last': 68, 'frames': 12},
            {'st': 5000, 'first': 69, 'last': 80, 'frames': 12},
            {'st': 5001, 'first': 81, 'last': 98, 'frames': 18},
            {'st': 0, 'first': 99, 'last': 200, 'frames': 102},
        ],
        'lifeChanges': [
            {'f': 13, 'sourceFrame': 12, 'damage': 125, 'p1State': 215, 'p1Time': 7,
             'p2State': 5000, 'p2Time': 0, 'p1HitDefDamage': 125},
            {'f': 70, 'sourceFrame': 69, 'damage': 90, 'p1State': 265, 'p1Time': 14,
             'p2State': 5000, 'p2Time': 0, 'p1HitDefDamage': 90},
        ],
        'guardEvents': [],
        'p1Recovered': True, 'p2Recovered': True,
        'damage': 215, 'p2InitialLife': 1500, 'minP2Life': 1285,
        'p1Var9': [{'f': 0, 'v9': 0, 'ownState': 0, 'targetState': 0,
                    'targetStateType': 'S', 'targetMoveType': 'I'}],
        'p2Var9': [{'f': 0, 'v9': 0, 'ownState': 0, 'targetState': 0,
                    'targetStateType': 'S', 'targetMoveType': 'I'}],
        'traceFrames': 200,
    }


def chain265_block_summary() -> dict:
    return {
        'p1StateSet': [0, 215, 265], 'p2StateSet': [0, 20, 120, 140, 150, 151],
        'p1Runs': [
            {'st': 215, 'first': 6, 'last': 43, 'frames': 38},
            {'st': 265, 'first': 44, 'last': 87, 'frames': 44},
            {'st': 0, 'first': 88, 'last': 200, 'frames': 113},
        ],
        'p2Runs': [
            {'st': 0, 'first': 0, 'last': 10, 'frames': 11},
            {'st': 120, 'first': 11, 'last': 11, 'frames': 1},
            {'st': 150, 'first': 12, 'last': 42, 'frames': 31},
            {'st': 151, 'first': 43, 'last': 56, 'frames': 14},
            {'st': 150, 'first': 57, 'last': 66, 'frames': 10},
            {'st': 151, 'first': 67, 'last': 83, 'frames': 17},
            {'st': 140, 'first': 84, 'last': 84, 'frames': 1},
            {'st': 20, 'first': 85, 'last': 130, 'frames': 46},
            {'st': 0, 'first': 131, 'last': 200, 'frames': 70},
        ],
        'lifeChanges': [],
        'guardEvents': [
            {'f': 12, 'state': 150, 'tm': 0, 'p1State': 215, 'p1Time': 7,
             'p1HitDefDamage': 125, 'p2Life': 1500, 'p2MoveType': 'H'},
            {'f': 57, 'state': 150, 'tm': 0, 'p1State': 265, 'p1Time': 14,
             'p1HitDefDamage': 90, 'p2Life': 1500, 'p2MoveType': 'H'},
        ],
        'p1Recovered': True, 'p2Recovered': True,
        'damage': 0, 'p2InitialLife': 1500, 'minP2Life': 1500,
        'p1Var9': [{'f': 0, 'v9': 0, 'ownState': 0, 'targetState': 0,
                    'targetStateType': 'S', 'targetMoveType': 'I'}],
        'p2Var9': [{'f': 0, 'v9': 0, 'ownState': 0, 'targetState': 0,
                    'targetStateType': 'S', 'targetMoveType': 'I'}],
        'traceFrames': 200,
    }


def throw_summary() -> dict:
    return {
        'p1StateSet': [0, 20, 810], 'p2StateSet': [0, 5100, 5101, 5110, 5120, 820, 822],
        'p1Runs': [
            {'st': 20, 'first': 6, 'last': 9, 'frames': 4},
            {'st': 810, 'first': 10, 'last': 88, 'frames': 79},
            {'st': 0, 'first': 89, 'last': 200, 'frames': 112},
        ],
        'p2Runs': [
            {'st': 0, 'first': 0, 'last': 9, 'frames': 10},
            {'st': 820, 'first': 10, 'last': 62, 'frames': 53},
            {'st': 822, 'first': 63, 'last': 91, 'frames': 29},
            {'st': 5100, 'first': 92, 'last': 95, 'frames': 4},
            {'st': 5101, 'first': 96, 'last': 114, 'frames': 19},
            {'st': 5110, 'first': 115, 'last': 144, 'frames': 30},
            {'st': 5120, 'first': 145, 'last': 171, 'frames': 27},
            {'st': 0, 'first': 172, 'last': 200, 'frames': 29},
        ],
        'lifeChanges': [
            {'f': 60, 'sourceFrame': 59, 'before': 1500, 'after': 1313, 'damage': 187,
             'p1State': 810, 'p1Time': 49, 'p2State': 820, 'p2Time': 49,
             'p1HitDefDamage': 0, 'p1Var5': 0, 'p2Defense': 1},
        ],
        'guardEvents': [],
        'p1Recovered': True, 'p2Recovered': True,
        'damage': 187, 'p2InitialLife': 1500, 'minP2Life': 1313,
        'p1Var9': [{'f': 0, 'v9': 0, 'ownState': 0, 'targetState': 0,
                    'targetStateType': 'S', 'targetMoveType': 'I'}],
        'p2Var9': [{'f': 0, 'v9': 0, 'ownState': 0, 'targetState': 0,
                    'targetStateType': 'S', 'targetMoveType': 'I'}],
        'traceFrames': 200,
        'throw': {
            'grabFrame': 10,
            'grab': {'p1State': 810, 'p1Time': 0, 'p2State': 820, 'p2Time': 0},
            'damage': {
                'f': 60, 'sourceFrame': 59, 'sinceGrab': 49, 'damage': 187,
                'p1State': 810, 'p1Time': 49, 'p2State': 820, 'p2Time': 49,
            },
            'release': {'f': 63, 'sinceGrab': 53, 'p1State': 810, 'p1Time': 53,
                        'p2State': 822, 'p2Time': 1},
            'p1RecoveredFrame': 89, 'p2RecoveredFrame': 172,
            'p1Sequence': [810, 0],
            'p2Sequence': [820, 822, 5100, 5101, 5110, 5120, 0],
        },
    }


class AllReportedVar9EvidenceTests(unittest.TestCase):
    def test_all_116_reported_cases_pass_strict_var9_and_counts_are_31_p1_zero_p2(self):
        root = Path(__file__).resolve().parents[2]
        report = json.loads((root / 'docs/clone-zero-import/native-probe.json').read_text(encoding='utf-8'))
        cases = {c['name']: c for c in nc.build_cases()}
        self.assertEqual(116, len(report['cases']))
        p1_nonzero = []
        p2_nonzero = []
        for summary in report['cases']:
            name = summary['case']
            self.assertIn(name, cases)
            payload = {k: v for k, v in summary.items() if k not in ('case', 'kind')}
            errors = nc.validate(cases[name], payload)
            self.assertEqual([], errors, f'{name}: {errors}')
            if any(e['v9'] == 1 for e in summary['p1Var9']):
                p1_nonzero.append(name)
            if any(e['v9'] == 1 for e in summary['p2Var9']):
                p2_nonzero.append(name)
        self.assertEqual(31, len(p1_nonzero))
        self.assertEqual([], p2_nonzero)
        # Native KO sample keeps var(9)=1 until P2 enters StateType L (5100), then resets;
        # local engine clears on KO round lifecycle instead (documented, not native parity).
        ko = next(x for x in report['cases'] if x['case'] == 'special260_ko')
        lying = next(r['first'] for r in ko['p2Runs'] if r['st'] == 5100)
        latch_until_clear = [(e['f'], e['v9'], e['targetState'], e['targetStateType'])
                             for e in ko['p1Var9']]
        self.assertEqual([(0, 0, 0, 'S'), (26, 1, 5000, 'A'), (40, 0, 5100, 'L')], latch_until_clear)
        self.assertEqual(lying, 39)  # rel39 enters L, rel40 State -2 reset takes effect



class NativeGateNegativeTests(unittest.TestCase):
    def test_gc_rejection_requires_pre_guard_shake_and_power_frames(self):
        name = 'gc255_150_k12_reject'
        root = Path(__file__).resolve().parents[2]
        report = json.loads((root / 'docs/clone-zero-import/native-probe.json').read_text(encoding='utf-8'))
        summary = next(case for case in report['cases'] if case['case'] == name)
        c = case_by_name(name)
        self.assertEqual([], nc.validate(c, summary))
        frames = summary['perFrame']
        for frame, change in ((12, {'p1st': 250}), (13, {'p1pw': 2020}), (22, {'p1st': 151})):
            with self.subTest(frame=frame, change=change):
                forged = {**summary, 'perFrame': [({**row, **change} if row['f'] == frame else row) for row in frames]}
                self.assertTrue(nc.validate(c, forged))
        self.assertTrue(nc.validate(c, {**summary, 'perFrame': []}))

    def test_empty_movement_trace_rejected(self):
        c = case_by_name('walk_forward')
        empty = {'p1StateSet': [], 'p2StateSet': [], 'p1Runs': [], 'p2Runs': [],
                 'lifeChanges': [], 'guardEvents': [],
                 'movement': {'frames': 0, 'runs': []}}
        errors = nc.validate(c, empty)
        self.assertIn('no movement trace', errors)
        # A trace that exists but never leaves idle / never moves is also rejected.
        idle = {
            'p1StateSet': [0], 'p2StateSet': [0], 'lifeChanges': [], 'guardEvents': [],
            'movement': {
                'frames': 50, 'xDelta': 0, 'yMin': 0, 'yMax': 0, 'recovered': False,
                'runs': [{'st': 0, 'first': 0, 'last': 49, 'frames': 50, 'xDelta': 0,
                          'xMonotonic': 'flat', 'yMin': 0, 'yMax': 0}],
            },
        }
        errors = nc.validate(c, idle)
        self.assertTrue(any('missing movement state 20' in e for e in errors), errors)
        self.assertTrue(any('xDelta' in e for e in errors), errors)

    def test_265_single_aggregated_damage_146_rejected(self):
        c = case_by_name('special265_from_2a_hit')
        valid = chain265_summary_2a()
        self.assertEqual([], nc.validate(c, valid))
        aggregated = copy.deepcopy(valid)
        aggregated['lifeChanges'] = [{
            'f': 34, 'sourceFrame': 33, 'damage': 146,
            'p1State': 265, 'p1Time': 14, 'p2State': 5000, 'p2Time': 0,
            'p1HitDefDamage': 90,
        }]
        errors = nc.validate(c, aggregated)
        self.assertTrue(any('expected two damage events' in e for e in errors), errors)
        # Two events with the right total but wrong source/timing are also rejected.
        wrong_source = copy.deepcopy(valid)
        wrong_source['lifeChanges'][1]['p1State'] = 400
        self.assertTrue(nc.validate(c, wrong_source))
        wrong_timing = copy.deepcopy(valid)
        wrong_timing['lifeChanges'][1]['sourceFrame'] = 34
        wrong_timing['lifeChanges'][1]['f'] = 35
        self.assertTrue(nc.validate(c, wrong_timing))

        c5 = case_by_name('special265_from_5c_hit')
        valid5 = chain265_summary_5c()
        self.assertEqual([], nc.validate(c5, valid5))
        agg5 = copy.deepcopy(valid5)
        agg5['lifeChanges'] = [{
            'f': 70, 'sourceFrame': 69, 'damage': 215,
            'p1State': 265, 'p1Time': 14, 'p2State': 5000, 'p2Time': 0,
            'p1HitDefDamage': 90,
        }]
        self.assertTrue(nc.validate(c5, agg5))

    def test_265_block_requires_two_guard_events(self):
        c = case_by_name('special265_from_5c_block')
        valid = chain265_block_summary()
        self.assertEqual([], nc.validate(c, valid))
        single = copy.deepcopy(valid)
        single['guardEvents'] = single['guardEvents'][:1]
        errors = nc.validate(c, single)
        self.assertTrue(any('expected two guard events' in e for e in errors), errors)
        damaged = copy.deepcopy(valid)
        damaged['lifeChanges'] = [{'f': 12, 'sourceFrame': 11, 'damage': 1,
                                   'p1State': 215, 'p1Time': 6, 'p2State': 150,
                                   'p2Time': 0, 'p1HitDefDamage': 125}]
        damaged['damage'] = 1
        damaged['minP2Life'] = 1499
        self.assertTrue(nc.validate(c, damaged))

    def test_throw_wrong_damage_frame_or_unrecovered_rejected(self):
        c = case_by_name('throw_C_hit')
        valid = throw_summary()
        self.assertEqual([], nc.validate(c, valid))

        wrong_tick = copy.deepcopy(valid)
        wrong_tick['throw']['damage']['sourceFrame'] = 60
        wrong_tick['throw']['damage']['sinceGrab'] = 50
        wrong_tick['lifeChanges'][0]['sourceFrame'] = 60
        wrong_tick['lifeChanges'][0]['f'] = 61
        errors = nc.validate(c, wrong_tick)
        self.assertTrue(any('throw damage tick 50 != 49' in e for e in errors), errors)

        unrecovered = copy.deepcopy(valid)
        unrecovered['throw']['p2RecoveredFrame'] = None
        unrecovered['throw']['p2Sequence'] = [820, 822, 5100, 5101, 5110, 5120]
        unrecovered['p2Recovered'] = False
        errors = nc.validate(c, unrecovered)
        self.assertTrue(any('P2 did not recover after throw' in e for e in errors), errors)
        self.assertTrue(any('P2 throw state sequence' in e for e in errors), errors)

        wrong_release = copy.deepcopy(valid)
        wrong_release['throw']['release']['sinceGrab'] = 52
        errors = nc.validate(c, wrong_release)
        self.assertTrue(any('throw release tick 52 != 53' in e for e in errors), errors)

    def test_trace_integrity_rejects_gaps_duplicates_and_broken_roots(self):
        payload = {'name': 'probe', 'maxFrames': 3, 'seed': 1337,
                   'inputs': [], 'assertInputs': [], 'suppressAi': True}

        def actor(p):
            return {'role': 'root', 'p': p, 'st': 0, 'tm': 0, 'x': 0, 'y': 0, 'lf': 1500,
                    'mt': 'I', 'v9': 0}

        def base_rows():
            return [
                {'rec': 'start', 'scenario': 'probe', 'maxFrames': 3, 'seed': 1337, 'frame': 0},
                *[{'rec': 'trace', 'phase': 'before-command', 'frame': i, 'roundState': 2,
                   'actors': [actor(1), actor(2)]} for i in range(3)],
                {'rec': 'done', 'scenario': 'probe', 'maxFrames': 3, 'frame': 2, 'rs2FirstFrame': 0},
            ]

        rows = base_rows()
        self.assertEqual([], nc.validate_trace_rows(rows, payload, 'probe'))

        duplicate = base_rows()
        duplicate[2]['frame'] = 2
        self.assertTrue(any('duplicate trace frames' in e for e in
                            nc.validate_trace_rows(duplicate, payload, 'probe')))

        gap = base_rows()
        del gap[2]
        self.assertTrue(any('not contiguous' in e for e in
                            nc.validate_trace_rows(gap, payload, 'probe')))

        missing_root = base_rows()
        missing_root[1]['actors'] = [actor(1)]
        self.assertTrue(any('root actors' in e for e in
                            nc.validate_trace_rows(missing_root, payload, 'probe')))

        missing_field = base_rows()
        del missing_field[1]['actors'][0]['lf']
        self.assertTrue(any('missing' in e for e in
                            nc.validate_trace_rows(missing_field, payload, 'probe')))

        missing_var9 = base_rows()
        del missing_var9[1]['actors'][0]['v9']
        self.assertTrue(any('missing' in e and 'v9' in e for e in
                            nc.validate_trace_rows(missing_var9, payload, 'probe')))

        bool_v9 = base_rows()
        bool_v9[1]['actors'][0]['v9'] = True
        self.assertTrue(any('v9' in e for e in
                            nc.validate_trace_rows(bool_v9, payload, 'probe')))
        float_v9 = base_rows()
        float_v9[1]['actors'][0]['v9'] = 0.0
        self.assertTrue(any('v9' in e for e in
                            nc.validate_trace_rows(float_v9, payload, 'probe')))

        bad_done = base_rows()
        bad_done[-1]['frame'] = 1
        self.assertTrue(any('done record mismatch' in e for e in
                            nc.validate_trace_rows(bad_done, payload, 'probe')))

    def test_cache_digest_and_stale_fingerprint_rejected(self):
        payload = {'name': 'probe', 'maxFrames': 3, 'seed': 1337,
                   'inputs': [], 'assertInputs': [], 'suppressAi': True}

        def actor(p):
            return {'role': 'root', 'p': p, 'st': 0, 'tm': 0, 'x': 0, 'y': 0, 'lf': 1500,
                    'mt': 'I', 'v9': 0}

        rows = [
            {'rec': 'start', 'scenario': 'probe', 'maxFrames': 3, 'seed': 1337, 'frame': 0},
            *[{'rec': 'trace', 'phase': 'before-command', 'frame': i, 'roundState': 2,
               'actors': [actor(1), actor(2)]} for i in range(3)],
            {'rec': 'done', 'scenario': 'probe', 'maxFrames': 3, 'frame': 2, 'rs2FirstFrame': 0},
        ]
        with tempfile.TemporaryDirectory() as tmp:
            d = Path(tmp)
            trace = d / 'probe.ndjson'
            trace.write_text('\n'.join(json.dumps(r) for r in rows) + '\n', encoding='utf-8')
            (d / 'probe.scenario.json').write_text(json.dumps(payload), encoding='utf-8')
            (d / 'probe.stderr.log').write_text('R19T_PROBE_DONE probe\n', encoding='utf-8')
            digest = nc.trace_digest(trace)
            _, bad_gate = nc.gate_trace('probe', trace, d / 'probe.stderr.log',
                                        d / 'probe.scenario.json', payload,
                                        expected_digest='0' * 64)
            self.assertTrue(any('trace digest mismatch' in e for e in bad_gate['errors']))
            _, good_gate = nc.gate_trace('probe', trace, d / 'probe.stderr.log',
                                         d / 'probe.scenario.json', payload,
                                         expected_digest=digest)
            self.assertEqual([], good_gate['errors'])

        meta = {'engineHash': 'new', 'probeSourceHash': 'p', 'rawSourceHash': 'r',
                'stageHash': 's', 'stage': 'stages/x.def', 'scenario': payload,
                'kind': 'movement', 'traceSha256': 'abc'}
        summary = {'traceSha256': 'abc', 'evidenceFingerprint': nc.evidence_fingerprint(meta)}
        self.assertTrue(nc.summary_matches_meta(summary, meta))
        stale_meta = {**meta, 'engineHash': 'old'}
        self.assertFalse(nc.summary_matches_meta(summary, stale_meta))
        stale_trace = {**meta, 'traceSha256': 'def'}
        self.assertFalse(nc.summary_matches_meta(summary, stale_trace))


class Special260AndCounterGateTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        path = Path(__file__).resolve().parents[2] / 'docs' / 'clone-zero-import' / 'native-probe.json'
        report = json.loads(path.read_text(encoding='utf-8'))
        cls.by_name = {case['case']: case for case in report['cases']}

    def _summary(self, name: str) -> dict:
        summary = copy.deepcopy(self.by_name[name])
        summary.pop('case', None)
        summary.pop('kind', None)
        return summary

    def test_260_ground_reaction_requires_per_frame_state_animation_and_hitpause(self):
        c = case_by_name('special260_hit')
        valid = self._summary('special260_hit')
        self.assertEqual([], nc.validate(c, valid))

        missing = copy.deepcopy(valid)
        missing.pop('perFrame', None)
        errors = nc.validate(c, missing)
        self.assertTrue(any('per-frame trace missing' in e for e in errors), errors)

        wrong_y = copy.deepcopy(valid)
        next(r for r in wrong_y['perFrame'] if r['f'] == 37)['p2y'] = 0
        self.assertTrue(any('5030 frame' in e for e in nc.validate(c, wrong_y)))

        wrong_state = copy.deepcopy(valid)
        next(r for r in wrong_state['perFrame'] if r['f'] == 43)['p2st'] = 5100
        self.assertTrue(any('5101 offset' in e for e in nc.validate(c, wrong_state)))

        wrong_anim = copy.deepcopy(valid)
        next(r for r in wrong_anim['perFrame'] if r['f'] == 65)['p2an'] = 5030
        self.assertTrue(any('5110 lying' in e for e in nc.validate(c, wrong_anim)))

        wrong_shake = copy.deepcopy(valid)
        next(r for r in wrong_shake['perFrame'] if r['f'] == 30)['p2sh'] = 4
        self.assertTrue(any('shake' in e for e in nc.validate(c, wrong_shake)))

        wrong_p1clock = copy.deepcopy(valid)
        next(r for r in wrong_p1clock['perFrame'] if r['f'] == 35)['p1tm'] = 21
        self.assertTrue(any('P1 time' in e for e in nc.validate(c, wrong_p1clock)))

        gap = copy.deepcopy(valid)
        gap['perFrame'] = [r for r in gap['perFrame'] if r['f'] != 60]
        self.assertTrue(any('missing contiguous' in e for e in nc.validate(c, gap)))

        wrong_x = copy.deepcopy(valid)
        next(r for r in wrong_x['perFrame'] if r['f'] == 44)['p2x'] += 0.5
        self.assertTrue(any('ground 5101 x' in e for e in nc.validate(c, wrong_x)))

        wrong_recovery = copy.deepcopy(valid)
        next(r for r in wrong_recovery['perFrame'] if r['f'] == 119)['p2st'] = 5120
        self.assertTrue(any('recovery offset 94' in e for e in nc.validate(c, wrong_recovery)))

    def test_260_block_requires_double_clock_and_guard_states(self):
        c = case_by_name('special260_block')
        valid = self._summary('special260_block')
        self.assertEqual([], nc.validate(c, valid))

        missing_guard = copy.deepcopy(valid)
        missing_guard['guardEvents'] = []
        self.assertTrue(any('expected one guard entry' in e for e in nc.validate(c, missing_guard)))

        damaged = copy.deepcopy(valid)
        damaged['lifeChanges'] = [{'f': 26, 'sourceFrame': 25, 'damage': 125,
                                   'p1State': 260, 'p1Time': 20, 'p2State': 150,
                                   'p2Time': 0, 'p1HitDefDamage': 125}]
        damaged['damage'] = 125
        damaged['minP2Life'] = 1375
        self.assertTrue(nc.validate(c, damaged))

        wrong_state = copy.deepcopy(valid)
        next(r for r in wrong_state['perFrame'] if r['f'] == 35)['p2st'] = 150
        self.assertTrue(any('block 151' in e for e in nc.validate(c, wrong_state)))

        wrong_shake = copy.deepcopy(valid)
        next(r for r in wrong_shake['perFrame'] if r['f'] == 28)['p2sh'] = 0
        self.assertTrue(any('block 150' in e for e in nc.validate(c, wrong_shake)))

        wrong_p1clock = copy.deepcopy(valid)
        next(r for r in wrong_p1clock['perFrame'] if r['f'] == 36)['p1tm'] = 20
        self.assertTrue(any('block P1 time' in e for e in nc.validate(c, wrong_p1clock)))

        gap = copy.deepcopy(valid)
        gap['perFrame'] = [r for r in gap['perFrame'] if r['f'] != 40]
        self.assertTrue(any('missing 25..52' in e for e in nc.validate(c, gap)))

    def test_counter_cancel_latch_gate_rejects_unlatched_entry(self):
        c = case_by_name('counter_cancel_5a_5b')
        valid = self._summary('counter_cancel_5a_5b')
        self.assertEqual([], nc.validate(c, valid))
        unlatched = copy.deepcopy(valid)
        unlatched['p1Var5AtEntry'] = 0
        self.assertTrue(any('cancel entry var(5)' in e for e in nc.validate(c, unlatched)))
        wrong_damage = copy.deepcopy(valid)
        wrong_damage['p1HitDefDamageMax'] = 56
        self.assertTrue(any('cancel entry latched HitDef' in e for e in nc.validate(c, wrong_damage)))

    def test_strict_var9_gate_rejects_fake_extra_missing_out_of_range_and_wrong_fields(self):
        # Existing observed zero timelines must reject fabricated nonzero writes on either seat.
        c200 = case_by_name('hit_200')
        valid200 = self._summary('hit_200')
        self.assertEqual([], nc.validate(c200, valid200))
        fake200 = copy.deepcopy(valid200)
        fake200['p1Var9'].append({'f': 10, 'v9': 1, 'ownState': 200, 'targetState': 5000,
                                  'targetStateType': 'A', 'targetMoveType': 'H'})
        errors = nc.validate(c200, fake200)
        self.assertTrue(any('P1 var(9) timeline' in e for e in errors), errors)

        c230 = case_by_name('hit_230')
        valid230 = self._summary('hit_230')
        self.assertEqual([], nc.validate(c230, valid230))
        self.assertEqual([(e['f'], e['v9']) for e in valid230['p1Var9']], [(0, 0), (15, 1), (49, 0)])
        fake230_p2 = copy.deepcopy(valid230)
        fake230_p2['p2Var9'].append({'f': 20, 'v9': 1, 'ownState': 200, 'targetState': 5000,
                                     'targetStateType': 'A', 'targetMoveType': 'H'})
        errors = nc.validate(c230, fake230_p2)
        self.assertTrue(any('P2 var(9) timeline' in e for e in errors), errors)

        extra230 = copy.deepcopy(valid230)
        extra230['p1Var9'].append({'f': 50, 'v9': 1, 'ownState': 230, 'targetState': 232,
                                   'targetStateType': 'A', 'targetMoveType': 'H'})
        self.assertTrue(any('P1 var(9) timeline' in e for e in nc.validate(c230, extra230)))

        missing230 = copy.deepcopy(valid230)
        del missing230['p1Var9'][1]
        self.assertTrue(any('P1 var(9) timeline' in e for e in nc.validate(c230, missing230)))

        out_of_trace = copy.deepcopy(valid230)
        out_of_trace['p1Var9'][2]['f'] = valid230['traceFrames']
        errors = nc.validate(c230, out_of_trace)
        self.assertTrue(any('outside trace range' in e for e in errors), errors)
        self.assertTrue(any('P1 var(9) timeline' in e for e in errors), errors)

        negative_frame = copy.deepcopy(valid230)
        negative_frame['p1Var9'][0]['f'] = -1
        errors = nc.validate(c230, negative_frame)
        self.assertTrue(any('outside trace range' in e for e in errors), errors)

        reordered = copy.deepcopy(valid230)
        reordered['p1Var9'][1], reordered['p1Var9'][2] = reordered['p1Var9'][2], reordered['p1Var9'][1]
        self.assertTrue(any('order/duplicate' in e for e in nc.validate(c230, reordered)))

        duplicate = copy.deepcopy(valid230)
        duplicate['p1Var9'][2]['f'] = duplicate['p1Var9'][1]['f']
        self.assertTrue(any('order/duplicate' in e for e in nc.validate(c230, duplicate)))

        wrong_state = copy.deepcopy(valid230)
        wrong_state['p1Var9'][1]['targetState'] = 5000
        self.assertTrue(any('P1 var(9) timeline' in e for e in nc.validate(c230, wrong_state)))

        wrong_posture = copy.deepcopy(valid230)
        wrong_posture['p1Var9'][1]['targetStateType'] = 'S'
        errors = nc.validate(c230, wrong_posture)
        self.assertTrue(any('StateType A / MoveType H' in e for e in errors), errors)
        self.assertTrue(any('P1 var(9) timeline' in e for e in errors), errors)

        wrong_own = copy.deepcopy(valid230)
        wrong_own['p1Var9'][1]['ownState'] = 200
        self.assertTrue(any('P1 var(9) timeline' in e for e in nc.validate(c230, wrong_own)))

        malformed = copy.deepcopy(valid230)
        malformed['p1Var9'][1]['v9'] = 2
        self.assertTrue(any('value invalid' in e for e in nc.validate(c230, malformed)))

        missing_timeline = copy.deepcopy(valid200)
        missing_timeline.pop('p1Var9')
        self.assertTrue(any('P1 var(9) frame timeline missing' in e
                            for e in nc.validate(c200, missing_timeline)))

        # Exact type gate: values equal to the expected values under Python == must still fail.
        for field, bad_value in (('v9', True), ('v9', 1.0), ('ownState', 230.0),
                                 ('targetState', 231.0), ('f', 15.0)):
            impostor = copy.deepcopy(valid230)
            impostor['p1Var9'][1][field] = bad_value
            self.assertTrue(nc.validate(c230, impostor),
                            f'{field}={bad_value!r} impostor unexpectedly passed strict gate')
        bool_zero = copy.deepcopy(valid200)
        bool_zero['p1Var9'][0]['v9'] = False
        self.assertTrue(nc.validate(c200, bool_zero))
        wrong_posture_type = copy.deepcopy(valid230)
        wrong_posture_type['p1Var9'][1]['targetStateType'] = 65
        self.assertTrue(nc.validate(c230, wrong_posture_type))
        bad_trace_type = copy.deepcopy(valid230)
        bad_trace_type['traceFrames'] = True
        self.assertTrue(any('traceFrames' in e for e in nc.validate(c230, bad_trace_type)))

    def test_var9_timeline_gate_rejects_missing_misplaced_and_fake_latches(self):
        for name in ('special260_hit', 'special260_air_hit'):
            c = case_by_name(name)
            valid = self._summary(name)
            self.assertEqual([], nc.validate(c, valid))
            self.assertEqual([e['v9'] for e in valid['p1Var9']], [0, 1, 0])
            latch = valid['p1Var9'][1]
            self.assertEqual(latch['targetStateType'], 'A')
            self.assertEqual(latch['targetMoveType'], 'H')

            no_latch = copy.deepcopy(valid)
            no_latch['p1Var9'] = [no_latch['p1Var9'][0], no_latch['p1Var9'][2]]
            self.assertTrue(any('P1 var(9) timeline' in e for e in nc.validate(c, no_latch)))

            shifted = copy.deepcopy(valid)
            shifted['p1Var9'][1]['f'] += 1
            self.assertTrue(any('P1 var(9) timeline' in e for e in nc.validate(c, shifted)))

            bad_type = copy.deepcopy(valid)
            bad_type['p1Var9'][1]['targetStateType'] = 'S'
            errors = nc.validate(c, bad_type)
            self.assertTrue(any('StateType A / MoveType H' in e for e in errors), errors)
            self.assertTrue(any('P1 var(9) timeline' in e for e in errors), errors)

            bad_origin = copy.deepcopy(valid)
            bad_origin['p1Var9'][0]['f'] = 1
            self.assertTrue(any('P1 var(9) timeline' in e for e in nc.validate(c, bad_origin)))

            p2_fake = copy.deepcopy(valid)
            p2_fake['p2Var9'].append({'f': 149, 'v9': 1, 'ownState': 5000,
                                      'targetState': 260, 'targetStateType': 'A',
                                      'targetMoveType': 'H'})
            self.assertTrue(any('P2 var(9) timeline' in e for e in nc.validate(c, p2_fake)))

        for name in ('hit_230', 'hit_430', 'hit_640'):
            c = case_by_name(name)
            valid = self._summary(name)
            self.assertEqual([], nc.validate(c, valid))
            self.assertEqual([e['v9'] for e in valid['p1Var9']], [0, 1, 0])
            shifted = copy.deepcopy(valid)
            shifted['p1Var9'][1]['f'] += 1
            self.assertTrue(any('P1 var(9) timeline' in e for e in nc.validate(c, shifted)))

        for name in ('special265_from_2a_hit', 'special265_from_5c_hit'):
            c = case_by_name(name)
            valid = self._summary(name)
            self.assertEqual([], nc.validate(c, valid))
            self.assertEqual([(e['f'], e['v9']) for e in valid['p1Var9']], [(0, 0)])
            fake = copy.deepcopy(valid)
            fake['p1Var9'].append({'f': 143, 'v9': 1, 'ownState': 265,
                                   'targetState': 5000, 'targetStateType': 'S',
                                   'targetMoveType': 'H'})
            self.assertTrue(any('P1 var(9) timeline' in e for e in nc.validate(c, fake)))


if __name__ == '__main__':
    unittest.main(verbosity=2)
