"""Actual Godot per-frame launch animation acceptance for Clone Zero's 260 ground slam.

Runs the real Game.tscn shell with a temporary CloneZero-only roster (derived from
data/roster.json; hidden remains true in the committed roster), schedules real
keyboard inputs through ``--ui-logic-key``, and checks the per-frame
``[SpriteFrameAudit]`` clip/action sequence produced by FighterVisual.

Usage:
  python tools/CloneZero/godot_launch_audit.py --godot <Godot console exe>
"""
from __future__ import annotations

import argparse
import json
import re
import subprocess
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
OUT = ROOT / 'docs' / 'clone-zero-import' / 'godot-launch-audit.json'
WORK = ROOT / 'build' / 'clone-zero-native' / 'godot'

EXPECTED_P2_CLIPS = [
    ('launch_Shake', 5030, 'AirHitstun'),
    ('launch_Lift', 5030, 'AirHitstun'),
    ('launch_Rise', 5035, 'AirHitstun'),
    ('launch_Fall', 5050, 'AirHitstun'),
    ('launch_Impact', 5100, 'Knockdown'),
    ('launch_Bounce', 5160, 'AirHitstun'),
    ('launch_LyingImpact', 5170, 'Knockdown'),
    ('launch_Lying', 5110, 'Knockdown'),
    ('launch_Wakeup', 5120, 'Wakeup'),
]
INPUT_KEYS = [
    '26:down:D', '42:down:J', '46:up:J', '34:down:Up', '42:up:Up',
]


def build_roster() -> str:
    source = json.loads((ROOT / 'data' / 'roster.json').read_text(encoding='utf-8'))
    clone = next(c for c in source['characters'] if c['fighterId'] == 'CloneZero2000')
    assert clone.get('hidden') is True, 'committed roster must keep CloneZero hidden'
    WORK.mkdir(parents=True, exist_ok=True)
    path = WORK / 'roster-audit.json'
    # Temporary audit roster only: un-hide the entry and make it the sole selectable
    # character so both seats use CloneZero; the committed roster is never modified.
    path.write_text(json.dumps({'schemaVersion': 1, 'characters': [{**clone, 'hidden': False}]},
                               ensure_ascii=False, indent=2), encoding='utf-8')
    return 'res://' + path.relative_to(ROOT).as_posix()


def parse_audit(log: str) -> list[dict]:
    pattern = re.compile(
        r'\[SpriteFrameAudit\] fighter=(\d+) logic=(\d+) state=(\w+) .*? '
        r'clip=(\S+) action=(\d+) tick=(-?\d+) frame=(\d+) sprite=(\S+)')
    rows: dict[tuple[int, int], dict] = {}
    for line in log.splitlines():
        match = pattern.search(line)
        if not match:
            continue
        fighter, logic = int(match.group(1)), int(match.group(2))
        rows[(fighter, logic)] = {
            'fighter': fighter, 'logic': logic, 'state': match.group(3),
            'clip': match.group(4), 'action': int(match.group(5)),
            'tick': int(match.group(6)), 'frame': int(match.group(7)),
            'sprite': match.group(8),
        }
    return [rows[key] for key in sorted(rows)]


def run_air_combo_audit(godot: str) -> int:
    roster = build_roster()
    log_path = WORK / 'air_combo_audit.log'
    # P1 HeavyPunch=K, HeavyKick=I (default bindings, --frozen-default-bindings).
    # Walk forward briefly then press K+I chord -> ground State 250 CD.
    keys = [
        '20:down:D', '34:up:D',
        '38:down:K', '38:down:I', '42:up:K', '42:up:I',
    ]
    command = [
        godot, '--path', str(ROOT),
        '--rendering-method', 'forward_plus', '--rendering-driver', 'vulkan',
        '--audio-driver', 'Dummy', '--',
        '--ui-roster=' + roster,
        '--ui-auto-start=duel', '--ui-maxfps=60', '--ui-logic',
        '--frozen-default-bindings', '--ui-quit-frame=420',
        '--sprite-frame-audit', '--move-audit', '--visual-audit',
        *['--ui-logic-key=' + key for key in keys],
    ]
    result = subprocess.run(command, cwd=ROOT, capture_output=True, timeout=240)
    log = (result.stdout + result.stderr).decode('utf-8', errors='replace')
    log_path.write_text(log, encoding='utf-8')
    if result.returncode != 0:
        print(f'godot exited {result.returncode}; see {log_path}')
        return 1
    for line in log.splitlines():
        if line.startswith(('ERROR:', 'SCRIPT ERROR:')):
            print(line)
            return 1
    samples = parse_audit(log)
    p2 = [row for row in samples if row['fighter'] == 1]
    p1 = [row for row in samples if row['fighter'] == 0]
    p2_clips: list[dict] = []
    for row in p2:
        if not p2_clips or p2_clips[-1]['clip'] != row['clip']:
            p2_clips.append({k: row[k] for k in ('logic', 'clip', 'action', 'state', 'tick')})
    seq = [(c['clip'], c['action'], c['state']) for c in p2_clips]
    expected = [
        ('air_combo_231', 231, 'AirHitstun'),
        ('air_combo_232', 232, 'Knockdown'),
        ('air_combo_5120', 5120, 'Wakeup'),
    ]
    ok = any(seq[i:i + len(expected)] == expected for i in range(len(seq) - len(expected) + 1))
    clip_ticks = {name: sorted({row['tick'] for row in p2 if row['clip'] == name})
                  for name in ('air_combo_231', 'air_combo_232', 'air_combo_5120')}
    # Exact local tick sets (reaction.Ticks per snapshot, defender not hitstop-frozen).
    ticks_ok = (clip_ticks['air_combo_231'] == list(range(0, 35))
                and clip_ticks['air_combo_232'] == list(range(1, 30))
                and clip_ticks['air_combo_5120'] == list(range(1, 28)))
    healths = [int(m.group(1)) for m in re.finditer(
        r'\[MoveAudit\] logic=\d+ fighter=1 .*? health=(\d+) ', log)]
    p2_health = min(healths) if healths else None
    p1_moves = sorted({row['move'] for row in samples if False} | {
        m.group(1) for m in re.finditer(r'move=(CloneZero2000Normal250)\b', log)})
    report = {
        'runtime': 'actual Godot 4.7.2 Mono / Vulkan Game shell (Game.tscn managed)',
        'inputs': keys,
        'temporaryRoster': 'build/clone-zero-native/godot/roster-audit.json (derived; committed hidden=true)',
        'p2HealthMin': p2_health,
        'p1Move250Seen': bool(p1_moves),
        'p2ClipTransitions': p2_clips,
        'expectedAirComboClips': expected,
        'airComboSequenceMatched': ok,
        'clipTicksExact': ticks_ok,
        'clipTickRanges': {k: ([v[0], v[-1], len(v)] if v else None) for k, v in clip_ticks.items()},
        'notes': 'Real K+I chord triggers ground 250 CD; P2 renders air_combo_231 (action 231), '
                 'air_combo_232 (action 232) and air_combo_5120 (action 5120) via FighterVisual.',
    }
    out = ROOT / 'docs' / 'clone-zero-import' / 'godot-air-combo-audit.json'
    out.write_text(json.dumps(report, ensure_ascii=False, indent=2) + '\n', encoding='utf-8')
    print(f'p2HealthMin={p2_health} seqMatched={ok} ticksExact={ticks_ok} p1Move250={bool(p1_moves)}')
    if not ok or not ticks_ok or p2_health != 855 or not p1_moves:
        print('seq:', seq[:30])
        print('tick ranges:', report['clipTickRanges'])
        return 1
    return 0


def run_dodge_audit(godot: str) -> int:
    roster = build_roster()
    log_path = WORK / 'dodge_audit.log'
    # Default bindings: LightPunch=J, LightKick=U => source a+b (x+a) forward dodge.
    keys = ['30:down:J', '30:down:U', '32:up:J', '32:up:U']
    command = [
        godot, '--path', str(ROOT),
        '--rendering-method', 'forward_plus', '--rendering-driver', 'vulkan',
        '--audio-driver', 'Dummy', '--',
        '--ui-roster=' + roster,
        '--ui-auto-start=duel', '--ui-maxfps=60', '--ui-logic',
        '--frozen-default-bindings', '--ui-quit-frame=420',
        '--sprite-frame-audit', '--move-audit', '--visual-audit',
        *['--ui-logic-key=' + key for key in keys],
    ]
    result = subprocess.run(command, cwd=ROOT, capture_output=True, timeout=240)
    log = (result.stdout + result.stderr).decode('utf-8', errors='replace')
    log_path.write_text(log, encoding='utf-8')
    if result.returncode != 0:
        print(f'godot exited {result.returncode}; see {log_path}')
        return 1
    for line in log.splitlines():
        if line.startswith(('ERROR:', 'SCRIPT ERROR:')):
            print(line)
            return 1
    samples = parse_audit(log)
    p1 = [row for row in samples if row['fighter'] == 0]
    p1_clips: list[dict] = []
    for row in p1:
        if not p1_clips or p1_clips[-1]['clip'] != row['clip']:
            p1_clips.append({k: row[k] for k in ('logic', 'clip', 'action', 'state', 'tick')})
    dodge_rows = [row for row in p1 if row['clip'] == 'move_700']
    ticks = sorted({row['tick'] for row in dodge_rows})
    binding = json.loads((ROOT / 'data' / 'characters' / 'clone-zero-2000' / 'binding.json')
                         .read_text(encoding='utf-8'))
    schedule = binding['clips']['move_700']['frameSchedule']
    frames_by_tick: dict[int, int] = {}
    for row in dodge_rows:
        frames_by_tick.setdefault(row['tick'], row['frame'])
    expected = list(range(len(schedule)))
    ticks_ok = ticks == expected
    frames_ok = ticks_ok and all(frames_by_tick.get(t) == schedule[t] for t in expected)
    actions_ok = all(row['action'] == 700 for row in dodge_rows)
    move_ok = any(re.search(r'\[MoveAudit\].*fighter=0 .*move=CloneZero2000Special700\b', line)
                  for line in log.splitlines())
    transitions = [(c['clip'], c['action'], c['state'], c['tick']) for c in p1_clips]
    dodge_start = next((i for i, t in enumerate(transitions) if t[0] == 'move_700'), -1)
    seq_ok = (dodge_start >= 0 and transitions[0][0] == 'idle' and
              any(t[0] == 'idle' for t in transitions[dodge_start + 1:]))
    report = {
        'runtime': 'actual Godot 4.7.2 Mono / Vulkan Game shell (Game.tscn managed)',
        'inputs': keys,
        'temporaryRoster': 'build/clone-zero-native/godot/roster-audit.json (derived; committed hidden=true)',
        'p1ClipTransitions': p1_clips,
        'observedDodgeTicks': [ticks[0], ticks[-1], len(ticks)] if ticks else None,
        'expectedTickCount': len(expected),
        'dodgeTicksExact': ticks_ok,
        'dodgeActionsExact': actions_ok,
        'frameScheduleMatched': frames_ok,
        'frameScheduleObserved': [frames_by_tick.get(t) for t in ticks],
        'moveAuditSpecial700Seen': move_ok,
        'clipSequenceMatched': seq_ok,
        'notes': 'Real J+U chord triggers State 700; FighterVisual renders move_700 action 700 '
                 'for all 33 ticks with the authored frame schedule.',
    }
    out = ROOT / 'docs' / 'clone-zero-import' / 'godot-dodge-audit.json'
    out.write_text(json.dumps(report, ensure_ascii=False, indent=2) + chr(10), encoding='utf-8')
    print(f'ticks={len(ticks)} exact={ticks_ok} frames={frames_ok} actions={actions_ok} moveAudit={move_ok} seq={seq_ok}')
    if not (ticks_ok and frames_ok and actions_ok and move_ok and seq_ok):
        print(transitions[:20])
        print(report['frameScheduleObserved'])
        return 1
    return 0


def main() -> int:
    parser = argparse.ArgumentParser()
    parser.add_argument('--godot', required=True)
    parser.add_argument('--mode', choices=['ground-slam', 'air-combo', 'dodge'], default='ground-slam')
    args = parser.parse_args()
    if args.mode == 'air-combo':
        return run_air_combo_audit(args.godot)
    if args.mode == 'dodge':
        return run_dodge_audit(args.godot)
    roster = build_roster()
    log_path = WORK / 'launch_audit.log'
    command = [
        args.godot, '--path', str(ROOT),
        '--rendering-method', 'forward_plus', '--rendering-driver', 'vulkan',
        '--audio-driver', 'Dummy', '--',
        '--ui-roster=' + roster,
        '--ui-auto-start=duel', '--ui-maxfps=60', '--ui-logic',
        '--frozen-default-bindings', '--ui-quit-frame=620',
        '--sprite-frame-audit', '--move-audit', '--visual-audit',
        *['--ui-logic-key=' + key for key in INPUT_KEYS],
    ]
    result = subprocess.run(command, cwd=ROOT, capture_output=True, timeout=240)
    log = (result.stdout + result.stderr).decode('utf-8', errors='replace')
    log_path.write_text(log, encoding='utf-8')
    if result.returncode != 0:
        print(f'godot exited {result.returncode}; see {log_path}')
        return 1
    for line in log.splitlines():
        if line.startswith(('ERROR:', 'SCRIPT ERROR:')):
            print(line)
            return 1
    samples = parse_audit(log)
    p2 = [row for row in samples if row['fighter'] == 1]
    p2_clips: list[dict] = []
    for row in p2:
        if not p2_clips or p2_clips[-1]['clip'] != row['clip']:
            p2_clips.append({k: row[k] for k in ('logic', 'clip', 'action', 'state', 'sprite')})
    seq = [(c['clip'], c['action'], c['state']) for c in p2_clips]
    expected = [(clip, action, state) for clip, action, state in EXPECTED_P2_CLIPS]
    ok = any(seq[i:i + len(expected)] == expected for i in range(len(seq) - len(expected) + 1))
    healths = [int(m.group(1)) for m in re.finditer(
        r'\[MoveAudit\] logic=\d+ fighter=1 .*? health=(\d+) ', log)]
    p2_health = min(healths) if healths else None
    p2_hit_log = re.search(r'\[MoveAudit\] logic=(\d+) fighter=1 .*? state=AirHitstun .*? y=(-?\d+) ', log)
    hit_y = int(p2_hit_log.group(2)) / 65536.0 if p2_hit_log else None
    rise = [c for c in p2_clips if c['clip'] == 'launch_Rise']
    report = {
        'runtime': 'actual Godot 4.7.2 Mono / Vulkan Game shell (Battle.tscn managed)',
        'inputs': INPUT_KEYS,
        'temporaryRoster': 'build/clone-zero-native/godot/roster-audit.json (derived; committed hidden=true)',
        'p2HitHeight': hit_y,
        'p2HealthAfter260': p2_health,
        'p2ClipTransitions': p2_clips,
        'expectedLaunchSequence': expected,
        'launchSequenceMatched': ok,
        'riseFrames': len(rise),
        'notes': 'Real key input schedule: P1 walks forward then 6A; P2 high-jumps and is hit airborne '
                 'at ~63.25 height, exercising launch_Lift/launch_Rise(5035)/launch_Fall(5050) through wakeup.',
    }
    OUT.write_text(json.dumps(report, ensure_ascii=False, indent=2) + '\n', encoding='utf-8')
    print(f'hitY={hit_y} p2Health={p2_health} riseFrames={len(rise)} sequenceMatched={ok}')
    if not ok or p2_health != 875 or not rise:
        print(seq)
        return 1
    return 0


if __name__ == '__main__':
    raise SystemExit(main())
