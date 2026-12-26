"""Native evidence capture for Clone Zero State 700/705/750/755 emergency dodge.

Runs the pinned R19T instrumented runtime against the authorized raw package and
writes a compact, sanitized JSON bundle (no raw traces, engine binaries or
private assets).  The committed bundle is replayed by BattleCore tests.
"""
from __future__ import annotations

import argparse
import json
from pathlib import Path

import native_compare as compare
import native_probe as probe

ROOT = Path(__file__).resolve().parents[2]
OUT = ROOT / 'build/clone-zero-dodge-native'
DOC = ROOT / 'docs/clone-zero-import/dodge-native.json'

CASES = [
    dict(name='dodge_fwd', p1_x=-70, p2_x=-10, frames=220, max_rel=55,
         inputs=[compare.press(['x', 'a'], 5, 2)]),
    dict(name='dodge_fwd_mirror', p1_x=70, p2_x=10, frames=220, max_rel=55,
         inputs=[compare.press(['x', 'a'], 5, 2)]),
    dict(name='dodge_back', p1_x=-70, p2_x=-10, frames=220, max_rel=55,
         inputs=[compare.press(['left'], 5, 20), compare.press(['x', 'a'], 10, 2)]),
    dict(name='dodge_from_run', p1_x=-300, p2_x=300, frames=240, max_rel=60,
         inputs=[compare.press(['right'], 5, 2), compare.press(['right'], 9, 20),
                 compare.press(['x', 'a'], 20, 2)]),
    dict(name='dodge_crouch_reject', p1_x=-70, p2_x=-10, frames=220, max_rel=30,
         inputs=[compare.press(['down'], 5, 20), compare.press(['x', 'a'], 8, 2)]),
    dict(name='dodge_guard_back755', p1_x=-70, p2_x=-10, frames=220, max_rel=55, p1_power=2000,
         inputs=[compare.press(['left'], 10, 20), compare.press(['b'], 5, 2, seat=1),
                 compare.press(['x', 'a'], 13, 1)]),
    dict(name='dodge_guard_fwd705', p1_x=-70, p2_x=-10, frames=220, max_rel=55, p1_power=2000,
         inputs=[compare.press(['left'], 10, 3), compare.press(['b'], 5, 2, seat=1),
                 compare.press(['x', 'a'], 13, 1)]),
    dict(name='dodge_guard_back755_mirror', p1_x=70, p2_x=10, frames=220, max_rel=55, p1_power=2000,
         inputs=[compare.press(['right'], 10, 20), compare.press(['b'], 5, 2, seat=1),
                 compare.press(['x', 'a'], 13, 1)]),
    dict(name='dodge_guard_low_power_reject', p1_x=-70, p2_x=-10, frames=220, max_rel=55, p1_power=900,
         inputs=[compare.press(['left'], 10, 20), compare.press(['b'], 5, 2, seat=1),
                 compare.press(['x', 'a'], 13, 1)]),
    dict(name='dodge_fwd_vs_strike', p1_x=-70, p2_x=-10, frames=220, max_rel=50,
         inputs=[compare.press(['x', 'a'], 5, 2), compare.press(['b'], 5, 2, seat=1)]),
    dict(name='dodge_fwd_after_window_hit', p1_x=-70, p2_x=-10, frames=240, max_rel=50,
         inputs=[compare.press(['x', 'a'], 5, 2), compare.press(['b'], 26, 2, seat=1)]),
]

FIELDS = ('st', 'tm', 'x', 'y', 'f', 'lf', 'pw', 'an', 'ae', 'at', 'spt', 'pm', 'sm', 'pz', 'hp', 'sh')


def hitby_text(actor):
    return '|'.join(f'{int(h["flag"])}:{int(bool(h["not"]))}:{int(h["time"])}'
                    for h in actor.get('hitby') or [] if h.get('time', 0) > 0)


def project_case(case, rows, done, meta):
    start = done['rs2FirstFrame']
    last = case['max_rel']
    frames = []
    for row in rows:
        if row.get('phase') != 'before-command':
            continue
        frame = row['frame']
        if not start <= frame <= start + last:
            continue
        roots = sorted((a for a in row['actors'] if a['role'] == 'root'), key=lambda a: a['p'])
        p1, p2 = roots
        item = {'f': frame - start}
        for key in FIELDS:
            item['p1' + key] = p1[key]
            if key in ('st', 'tm', 'x', 'y', 'f', 'lf', 'pw', 'spt', 'hp', 'sh'):
                item['p2' + key] = p2[key]
        item['p1hb'] = hitby_text(p1)
        item['p2hb'] = hitby_text(p2)
        frames.append(item)
    if [item['f'] for item in frames] != list(range(last + 1)):
        raise SystemExit(f'{case["name"]}: incomplete frame projection 0..{last}')
    return {'case': case['name'], 'kind': 'dodge',
            'stage': {'p1_x': case['p1_x'], 'p2_x': case['p2_x'], 'p2_y': case['p2_y'],
                      'p1_y': case['p1_y'], 'wide': case['wide'],
                      'noScreenWall': case['noScreenWall']},
            'scenario': meta['scenario'], 'traceSha256': meta['traceSha256'],
            'p1Life0': 1500, 'p2Life0': 1500, 'frames': frames}


def check_case(name, frames):
    by = {row['f']: row for row in frames}

    def expect(rel, p1st=None, p1x=None, p1an=None, p1tm=None, p1hb_contains=None, p2st=None):
        row = by[rel]
        if p1st is not None and row['p1st'] != p1st:
            raise SystemExit(f'{name}: rel {rel} p1st {row["p1st"]} != {p1st}')
        if p1x is not None and abs(row['p1x'] - p1x) > 0.0011:
            raise SystemExit(f'{name}: rel {rel} p1x {row["p1x"]} != {p1x}')
        if p1an is not None and row['p1an'] != p1an:
            raise SystemExit(f'{name}: rel {rel} p1an {row["p1an"]} != {p1an}')
        if p1tm is not None and row['p1tm'] != p1tm:
            raise SystemExit(f'{name}: rel {rel} p1tm {row["p1tm"]} != {p1tm}')
        if p1hb_contains is not None and p1hb_contains not in row['p1hb']:
            raise SystemExit(f'{name}: rel {rel} p1hb {row["p1hb"]} missing {p1hb_contains}')
        if p2st is not None and row['p2st'] != p2st:
            raise SystemExit(f'{name}: rel {rel} p2st {row["p2st"]} != {p2st}')

    def expect_empty_hb(rel):
        if by[rel]['p1hb']:
            raise SystemExit(f'{name}: rel {rel} p1hb unexpectedly {by[rel]["p1hb"]}')

    if name in ('dodge_fwd', 'dodge_fwd_mirror'):
        sign = 1 if name == 'dodge_fwd' else -1
        expect(6, p1st=700, p1tm=1, p1an=700, p1x=-70 * sign, p1hb_contains='9351:0')
        expect(13, p1st=700, p1x=-70 * sign)
        expect(14, p1st=700, p1x=-64.5 * sign)
        expect(30, p1st=700, p1x=23.5 * sign)
        expect(31, p1st=700, p1x=28.175 * sign)
        expect(38, p1st=700, p1tm=33, p1x=28.175 * sign)
        expect(39, p1st=0, p1x=28.175 * sign)
        expect(29, p1hb_contains='9351:0')
        expect_empty_hb(30)
        if any(row['p1lf'] != 1500 or row['p1pw'] != 0 for row in frames):
            raise SystemExit(f'{name}: dodge changed life/power')
        if name == 'dodge_fwd_mirror' and any(row['p1f'] != -1 for row in frames[6:39]):
            raise SystemExit(f'{name}: mirror facing not -1')
    elif name == 'dodge_back':
        expect(11, p1st=750, p1tm=1, p1an=750, p1x=-85.41, p1hb_contains='9351:0')
        expect(18, p1st=750, p1x=-85.41)
        expect(19, p1st=750, p1x=-92.91)
        expect(35, p1st=750, p1x=-212.91)
        expect(36, p1st=750, p1x=-219.285)
        expect(43, p1st=750, p1tm=33, p1x=-219.285)
        expect(44, p1st=0, p1x=-219.285)
        expect(34, p1hb_contains='9351:0')
        expect_empty_hb(35)
        if any(row['p1lf'] != 1500 or row['p1pw'] != 0 for row in frames):
            raise SystemExit(f'{name}: dodge changed life/power')
    elif name == 'dodge_from_run':
        expect(20, p1st=100)
        expect(21, p1st=700, p1tm=1, p1an=700, p1x=-243.18, p1hb_contains='9351:0')
        expect(28, p1st=700, p1x=-243.18)
        expect(29, p1st=700, p1x=-237.68)
        expect(45, p1st=700, p1x=-149.68)
        expect(46, p1st=700, p1x=-145.005)
        expect(53, p1st=700, p1tm=33, p1x=-145.005)
        expect(54, p1st=0, p1x=-145.005)
        expect(44, p1hb_contains='9351:0')
        expect_empty_hb(45)
    elif name == 'dodge_crouch_reject':
        if any(row['p1st'] in (700, 750) or row['p1an'] in (700, 705, 750, 755) for row in frames):
            raise SystemExit(f'{name}: dodge entered while crouching')
        expect(9, p1st=400)
        if any(row['p1lf'] != 1500 for row in frames):
            raise SystemExit(f'{name}: crouch case life changed')
    elif name in ('dodge_guard_back755', 'dodge_guard_fwd705', 'dodge_guard_back755_mirror'):
        if name == 'dodge_guard_fwd705':
            st, anim, exit_rel, final_x = 700, 705, 49, 61.1
            entry_x, move_start_x, move_end_x, friction_x = -70.0, -64.0, 56.0, 61.1
            move_start_rel, move_end_rel, friction_rel = 19, 39, 40
        elif name.endswith('mirror'):
            st, anim, exit_rel, final_x = 750, 755, 48, 275.65
            entry_x, move_start_x, move_end_x, friction_x = 70.0, 79.0, 268.0, 275.65
            move_start_rel, move_end_rel, friction_rel = 19, 40, 41
        else:
            st, anim, exit_rel, final_x = 750, 755, 48, -275.65
            entry_x, move_start_x, move_end_x, friction_x = -70.0, -79.0, -268.0, -275.65
            move_start_rel, move_end_rel, friction_rel = 19, 40, 41
        hb = '7:1:'
        expect(13, p1st=150)
        expect(14, p1st=st, p1tm=1, p1an=anim, p1x=entry_x, p1hb_contains=hb)
        expect(move_start_rel, p1st=st, p1x=move_start_x, p1hb_contains=hb)
        expect(move_end_rel, p1st=st, p1x=move_end_x, p1hb_contains=hb)
        expect(friction_rel, p1st=st, p1x=friction_x, p1hb_contains=hb)
        expect(exit_rel - 1, p1st=st, p1hb_contains=hb)
        expect(exit_rel, p1st=0, p1x=final_x)
        if by[14]['p1spt'] != 10 or by[24]['p1spt'] != 0:
            raise SystemExit(f'{name}: pause clock mismatch {by[14]["p1spt"]}..{by[24]["p1spt"]}')
        if any(row['p1pw'] != 1020 for row in frames[14:]):
            raise SystemExit(f'{name}: guard dodge power mismatch')
        if any(row['p1lf'] != 1500 for row in frames):
            raise SystemExit(f'{name}: guard dodge damaged P1')
    elif name == 'dodge_guard_low_power_reject':
        if any(row['p1st'] in (700, 750) or row['p1an'] in (700, 705, 750, 755) for row in frames):
            raise SystemExit(f'{name}: low power entered guard dodge')
        if any(row['p1pw'] != 920 for row in frames[14:]):
            raise SystemExit(f'{name}: low power changed meter')
        expect(13, p1st=150)
    elif name == 'dodge_fwd_vs_strike':
        expect(6, p1st=700, p1an=700)
        expect(38, p1st=700, p1tm=33)
        expect(39, p1st=0)
        expect(6, p2st=230)
        if any(row['p1lf'] != 1500 for row in frames):
            raise SystemExit(f'{name}: strike damaged dodging P1')
    elif name == 'dodge_fwd_after_window_hit':
        expect(6, p1st=700, p1an=700)
        expect(30, p1st=700, p1tm=25)
        expect(31, p1st=700, p1tm=26)
        expect(32, p1st=5000)
        expect(33, p1st=5000)
        if by[31]['p1lf'] != 1500 or by[33]['p1lf'] != 1382:
            raise SystemExit(f'{name}: post-window damage mismatch {by[31]["p1lf"]}->{by[33]["p1lf"]}')
    else:
        raise SystemExit(f'unknown dodge case {name}')


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--output', type=Path, default=OUT)
    parser.add_argument('--repack', action='store_true', help='Reuse captured raw traces and validate hashes')
    args = parser.parse_args()
    compare.verify_runtime_source()
    raw = next(compare.RAW.iterdir())
    for path in raw.iterdir():
        if path.suffix.lower() in ('.act', '.sff', '.snd'):
            loaded = compare.RUNTIME_CHAR / path.name
            if compare.sha256_file(loaded) != compare.sha256_file(path):
                raise SystemExit(f'runtime asset differs from authorized source: {path.name}')
    gate = {
        'engineHash': compare.sha256_file(compare.ENGINE),
        'probeSourceHash': compare.sha256_file(compare.PROBE_SRC),
        'rawSourceHash': compare.raw_source_hash(),
        'runtime': 'Ikemen-GO R19T instrumented scratch runtime',
        'traceIntegrity': 'sha256 trace digest + contiguous unique frames + root actors',
    }
    expected = json.loads((ROOT / 'docs/clone-zero-import/native-probe.json')
                          .read_text(encoding='utf-8'))['gate']
    for key in ('engineHash', 'probeSourceHash', 'rawSourceHash'):
        if gate[key] != expected[key]:
            raise SystemExit(f'{key}: {gate[key]} != {expected[key]}')
    args.output.mkdir(parents=True, exist_ok=True)
    manifest_path = args.output / 'manifest.json'
    previous = json.loads(manifest_path.read_text(encoding='utf-8')) if args.repack and manifest_path.exists() else None
    results = []
    for spec in CASES:
        name = spec['name']
        case = compare.case(name, 'dodge', p1_x=spec['p1_x'], p2_x=spec['p2_x'],
                            wide=True, no_screen_wall=True, inputs=spec['inputs'],
                            frames=spec['frames'], p1_power=spec.get('p1_power'))
        case['max_rel'] = spec['max_rel']
        stage, stage_hash = compare.ensure_stage(case['p1_x'], case['p2_x'], case['p2_y'],
                                                 case['camera_x'], case['wide'], case['p1_y'],
                                                 case['noScreenWall'])
        payload = compare.scenario_payload(case)
        extra = {key: payload[key] for key in ('p1Power', 'p2Life', 'suppressAi') if key in payload}
        directory = args.output / 'raw' / name
        trace = directory / f'{name}.ndjson'
        digest = None
        if previous is not None:
            meta = previous['cases'].get(name)
            if meta is None or previous['gate'] != gate or meta['stageHash'] != stage_hash:
                raise SystemExit(f'{name}: previous capture fingerprints differ')
            digest = meta['traceSha256']
        else:
            code, trace = probe.run(name, case['frames'], case['inputs'], compare.P1, compare.P2,
                                    directory, stage=stage, extra=extra)
            if code:
                raise SystemExit(f'{name}: engine rc={code}')
        rows, gate_result = compare.gate_trace(name, trace, trace.with_name(f'{name}.stderr.log'),
                                               trace.with_name(f'{name}.scenario.json'), payload, digest)
        if gate_result['errors']:
            raise SystemExit(f'{name}: {gate_result["errors"]}')
        meta = {'gate': gate, 'stage': stage, 'stageHash': stage_hash,
                'traceSha256': gate_result['traceSha256'], 'scenario': payload}
        projected = project_case(case, rows, gate_result['done'], meta)
        check_case(name, projected['frames'])
        results.append({'case': meta, 'result': projected})
        print('captured', name, flush=True)
    if previous is None:
        manifest = {'gate': gate, 'cases': {item['result']['case']: {
            'stage': item['case']['stage'], 'stageHash': item['case']['stageHash'],
            'traceSha256': item['case']['traceSha256'], 'scenario': item['case']['scenario']}
            for item in results}}
        manifest_path.write_text(json.dumps(manifest, indent=2) + '\n', encoding='utf-8')
    bundle = {'runtime': gate['runtime'], 'gate': gate,
              'cases': [item['result'] for item in results]}
    DOC.write_text(json.dumps(bundle, ensure_ascii=False, indent=1) + '\n', encoding='utf-8')
    print(f'wrote {DOC.name}: {len(results)} cases, {DOC.stat().st_size} bytes')


if __name__ == '__main__':
    main()
