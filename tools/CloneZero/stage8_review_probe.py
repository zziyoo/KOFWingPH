"""Fresh Stage 8 captures. Point --runtime at a writable, isolated Ikemen copy."""
import argparse
import csv
import json
from pathlib import Path

import native_compare as compare
import native_probe as probe


def cases():
    original = {case['name']: case for case in compare.build_cases()}
    for name in (*compare.GC_255_SPECS, *compare.AIR_COMBO_REPLAY_SPECS,
                 *compare.AIR_COMBO_KO_SPECS, 'hit_640', 'block_640'):
        yield original[name]
    for crouch in (False, True):
        stance = 152 if crouch else 150
        for power in (979, 980, 981, 990, 999, 1000):
            for edge in (12, 13, 22, 23):
                yield compare.case(
                    f'audit_gc{stance}_p{power}_k{edge}', 'audit_gc', p1_x=-70, p2_x=-10,
                    wide=True, no_screen_wall=True, frames=210, p1_power=power,
                    inputs=[compare.press(['down', 'left'] if crouch else ['left'],
                                          0 if crouch else 10, 120),
                            compare.press(['b'], 5, 2, seat=1), compare.press(['y', 'b'], edge, 1)])


def supplementary_cases():
    seed = compare.AIR_COMBO_REPLAY_SPECS['ac_250_far_hit']
    yield compare.case('audit_late_superpause_250', 'audit_pause', p1_x=seed['p1_x'], p2_x=seed['p2_x'],
                       wide=True, no_screen_wall=True, p1_power=3000,
                       inputs=[*seed['inputs'], compare.press(['x', 'a', 'y'], 70, 1)])
    yield compare.case('audit_whiff_640', 'audit_air', p1_x=-70, p2_x=140, wide=True, no_screen_wall=True,
                       inputs=[compare.press(['up'], 5, 8), compare.press(['y', 'b'], 13, 2)])
    for edge in (10, 11, 14):
        for power in (980, 999):
            yield compare.case(f'audit_gc150_p{power}_k{edge}', 'audit_gc', p1_x=-70, p2_x=-10,
                               wide=True, no_screen_wall=True, frames=210, p1_power=power,
                               inputs=[compare.press(['left'], 9, 120), compare.press(['b'], 5, 2, seat=1),
                                       compare.press(['y', 'b'], edge, 1)])


def movement_cases():
    for name, hold, chord in [('audit_run_cd250', 28, 14), ('audit_runstop_cd250', 13, 22)]:
        yield compare.case(name, 'audit_route', p1_x=-70, p2_x=275, wide=True, no_screen_wall=True,
                           inputs=[compare.press(['right'], 5, 1), compare.press(['right'], 8, hold),
                                   compare.press(['y', 'b'], chord, 1)])


def check_audit(case, frames):
    name = case['name']
    if case['kind'] == 'audit_gc':
        chord = case['inputs'][-1]['startRS2']
        power = case['p1Power']
        shake = 152 if 'down' in case['inputs'][0]['buttons'] else 150
        enter = 13 <= chord <= 22 and (power if chord == 13 else power + 20) >= 1000
        actual = [rel for rel, (guard, _) in frames.items() if guard['st'] == 255]
        if (actual[0] if actual else None) != (chord + 1 if enter else None):
            raise ValueError(f'{name}: 255 entry mismatch {actual}')
        for rel in range(12, 24):
            actor = frames[rel][0]
            pre_guard = 131 if shake == 152 else 130 if case['inputs'][0]['startRS2'] == 9 else 120
            expected_state = pre_guard if rel == 12 else shake if rel <= 22 else shake + 1
            expected_power = power + (20 if rel >= 14 else 0)
            if enter and rel > chord:
                expected_state, expected_power = 255, power + 20 - 1000
                if rel > chord + 9:
                    expected_power += 166
            if (actor['st'], actor['pw'], actor['lf']) != (expected_state, expected_power, 1500):
                raise ValueError(f'{name}: at {rel}, expected {expected_state}/{expected_power}/1500')
    elif case['kind'] == 'audit_pause':
        for rel in range(91, 109):
            actor = frames[rel][1]
            if (actor['st'], actor['tm'], actor['pz'], actor['sm']) != (5120, 12, True, 0):
                raise ValueError(f'{name}: wakeup should be frozen at {rel}')
        if frames[109][1]['tm'] != 13:
            raise ValueError(f'{name}: wakeup did not resume')
    elif case['kind'] == 'audit_air':
        if (frames[42][0]['st'], frames[43][0]['st'], frames[48][0]['st']) != (640, 52, 0):
            raise ValueError(f'{name}: whiff landing frame mismatch')
    elif case['kind'] == 'audit_route':
        chord = case['inputs'][-1]['startRS2']
        prior = 100 if name == 'audit_run_cd250' else 101
        if (frames[chord][0]['st'], frames[chord + 1][0]['st']) != (prior, 250):
            raise ValueError(f'{name}: ground CD route mismatch')

    wakeup_exit = {'ac_250_far_hit': 106, 'audit_late_superpause_250': 124}.get(name)
    if wakeup_exit is not None:
        for offset, timer in enumerate((4, 3, 2, 1, 0), start=-1):
            actor = frames[wakeup_exit + offset][1]
            active = max((h['time'] for h in actor['hitby'] if h['not'] and h['flag'] == 7), default=0)
            if active != timer or actor['st'] != (5120 if offset == -1 else 0):
                raise ValueError(f'{name}: post-wakeup SCA clock mismatch at {wakeup_exit + offset}')


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--runtime', type=Path, required=True)
    parser.add_argument('--raw', type=Path, required=True, help='Original package parent directory')
    parser.add_argument('--output', type=Path, required=True)
    parser.add_argument('--supplement', action='store_true')
    parser.add_argument('--movement', action='store_true')
    parser.add_argument('--repack', action='store_true', help='Validate and project an existing capture')
    args = parser.parse_args()
    compare.RUNTIME = probe.RUNTIME = args.runtime.resolve()
    compare.RUNTIME_CHAR = compare.RUNTIME / 'chars/clonezero'
    compare.ENGINE = compare.RUNTIME / 'Ikemen_GO.exe'
    compare.PROBE_SRC = compare.RUNTIME / 'src/r19t_probe.go'
    compare.RAW = args.raw.resolve()
    compare.verify_runtime_source()
    original = next(compare.RAW.iterdir())
    for path in original.iterdir():
        if path.suffix.lower() in ('.act', '.sff', '.snd'):
            loaded = compare.RUNTIME_CHAR / path.name
            if compare.sha256_file(loaded) != compare.sha256_file(path):
                raise SystemExit(f'runtime asset differs from authorized source: {path.name}')
    hashes = {key: compare.sha256_file(path) for key, path in
              [('engineHash', compare.ENGINE), ('probeSourceHash', compare.PROBE_SRC)]}
    hashes['rawSourceHash'] = compare.raw_source_hash()
    expected = json.loads((compare.ROOT / 'docs/clone-zero-import/native-probe.json')
                          .read_text(encoding='utf-8'))['gate']
    for key, actual in hashes.items():
        if expected[key] != actual:
            raise SystemExit(f'{key}: {actual} != {expected[key]}')

    manifest = {'gate': hashes, 'cases': {}}
    args.output.mkdir(parents=True, exist_ok=True)
    manifest_path = args.output / 'native-manifest.json'
    previous = json.loads(manifest_path.read_text(encoding='utf-8')) if args.repack else None
    fields = ('st', 'tm', 'x', 'y', 'f', 'hp', 'sh', 'spt', 'pw', 'lf', 'v9', 'stt', 'mt',
              'igd', 'ctrl', 'pm', 'sm', 'pz')
    with (args.output / 'native-frames.csv').open('w', encoding='utf-8', newline='') as stream:
        writer = csv.writer(stream, lineterminator='\n')
        writer.writerow(['case', 'rs2', *(f'p{p}_{k}' for p in (1, 2) for k in (*fields, 'not_hit_by'))])
        selected = movement_cases() if args.movement else supplementary_cases() if args.supplement else cases()
        for case in selected:
            name = case['name']
            stage, stage_hash = compare.ensure_stage(
                case['p1_x'], case['p2_x'], case['p2_y'], case['camera_x'], case['wide'],
                case['p1_y'], case['noScreenWall'])
            payload = compare.scenario_payload(case)
            extra = {key: payload[key] for key in ('p1Power', 'p2Life', 'suppressAi') if key in payload}
            directory = args.output / 'raw' / name
            trace = directory / f'{name}.ndjson'
            if previous is None:
                code, trace = probe.run(name, case['frames'], case['inputs'], compare.P1, compare.P2,
                                        directory, stage=stage, extra=extra)
                if code:
                    raise SystemExit(f'{name}: engine {code}')
            elif (previous['gate'] != hashes or previous['cases'][name]['stageHash'] != stage_hash):
                raise SystemExit(f'{name}: original capture fingerprints differ')
            rows, gate = compare.gate_trace(name, trace, trace.with_name(f'{name}.stderr.log'),
                                            trace.with_name(f'{name}.scenario.json'), payload,
                                            previous['cases'][name]['traceSha256'] if previous else None)
            if gate['errors']:
                raise SystemExit(f'{name}: {gate["errors"]}')
            if not case['kind'].startswith('audit_'):
                summary = compare.summarize(case, rows, gate['done'])
                errors = compare.validate(case, summary)
                if errors:
                    raise SystemExit(f'{name}: {errors}')
            start = gate['done']['rs2FirstFrame']
            last = 140 if case['kind'] != 'audit_gc' else 30
            manifest['cases'][name] = dict(scenario=payload, stage=stage, stageHash=stage_hash,
                                            traceSha256=gate['traceSha256'], rs2FirstFrame=start,
                                            maxRelativeFrame=last)
            frames = {}
            for row in rows:
                if row.get('phase') != 'before-command' or not start <= row['frame'] <= start + last:
                    continue
                roots = sorted((a for a in row['actors'] if a['role'] == 'root'), key=lambda a: a['p'])
                frames[row['frame'] - start] = roots
            if sorted(frames) != list(range(last + 1)):
                raise SystemExit(f'{name}: incomplete saved frame interval')
            check_audit(case, frames)
            for rel, roots in frames.items():
                values = []
                for actor in roots:
                    values.extend(actor[key] for key in fields)
                    values.append('|'.join(f'{h["flag"]}:{h["time"]}' for h in actor.get('hitby') or [] if h['not']))
                writer.writerow([name, rel, *values])
            stream.flush()
            print('captured', name, flush=True)
    manifest_path.write_text(json.dumps(manifest, indent=2) + '\n', encoding='utf-8')


if __name__ == '__main__':
    main()
