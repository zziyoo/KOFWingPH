"""MVP-D-Patch2 evidence: run, backdash and the four jump types.

Every scenario is driven through the real Godot Vulkan window with the frozen
default bindings (`W/S/A/D`, `J/U/K/I/P`), so the authoritative simulation sees
ordinary input events.  The script compares the observed NewKOF trajectory with
the fixed original Terry data in `local-mugen/terry98-source`:

  run.fwd = 6.14453125, run.back = -10,-4.2, yaccel = .56
  jump.neu = 0,-10, jump.fwd = 3.5, prejump anim 40 = 5 ticks
  State 55 (hop) y = -8; `jump` command / run link multiplies horizontal by 1.5

Usage:
  python tools/MvpDPatchValidation/patch2_movement_evidence.py --godot <godot console exe>
"""

from __future__ import annotations

import argparse
import json
import math
import re
import shutil
import subprocess
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
OUT = ROOT / 'build' / 'mvp-d-patch2'
SHOTS = ROOT / 'docs' / 'mvp-d' / 'screenshots' / 'patch2'
EVIDENCE = ROOT / 'docs' / 'mvp-d' / 'patch2' / 'evidence.json'

FIXED = 65536.0
RUN_SPEED = 6.14453125
WALK = 811 / 256
PREJUMP = 5
JUMP_NEU = 10.0
JUMP_FWD = 3.5
HOP = 8.0
YACCEL = 0.56
HYPER = 1.5
BACK_SPEED = 10.0
BACK_UP = 4.2
BACK_GRAVITY = 0.62
BACK_RETENTION = 0.9


class Scenario:
    def __init__(self, name, keys, quit_frame, shots=(), extra=(), kind=''):
        self.name = name
        self.keys = keys
        self.quit_frame = quit_frame
        self.shots = shots
        self.extra = extra
        self.kind = kind


SCENARIOS = [
    Scenario('run', ['100:down:D', '102:up:D', '104:down:D', '150:up:D'], 820,
             shots=[130, 160], kind='run'),
    Scenario('run-stop', ['100:down:D', '102:up:D', '104:down:D', '135:up:D'], 820,
             shots=[142], kind='run-stop'),
    Scenario('run-jump', ['100:down:D', '102:up:D', '104:down:D',
                          '120:down:W', '136:up:W'], 900, shots=[132], kind='run-jump'),
    Scenario('backdash', ['100:down:A', '102:up:A', '104:down:A', '106:up:A'], 820,
             shots=[112], kind='backdash'),
    Scenario('edge-backdash', ['100:down:A', '102:up:A', '104:down:A', '106:up:A'], 820,
             shots=[112], extra=['--training-spot=0'], kind='edge-backdash'),
    Scenario('jump-normal', ['100:down:W', '112:up:W'], 900, shots=[108], kind='jump-normal'),
    Scenario('jump-hop', ['100:down:W', '102:up:W'], 900, shots=[107], kind='jump-hop'),
    Scenario('jump-hyperhop', ['100:down:S', '102:up:S', '104:down:W', '106:up:W',
                               '104:down:D', '130:up:D'], 900, shots=[112], kind='jump-hyperhop'),
    Scenario('jump-super', ['100:down:S', '101:up:S', '102:down:W', '115:up:W',
                            '102:down:D', '130:up:D'], 900, shots=[112], kind='jump-super'),
    Scenario('air-normal-ja', ['100:down:W', '112:up:W', '112:down:J', '114:up:J'],
             900, shots=[114], kind='air-ja'),
    Scenario('air-hop-jb', ['100:down:W', '102:up:W', '108:down:U', '110:up:U'],
             900, shots=[110], kind='air-jb'),
    Scenario('air-hyper-jc', ['100:down:S', '102:up:S', '104:down:W', '106:up:W',
                              '114:down:K', '116:up:K'], 900, shots=[116], kind='air-jc'),
    Scenario('air-super-jd', ['100:down:S', '101:up:S', '102:down:W', '115:up:W',
                              '112:down:I', '114:up:I'], 900, shots=[114], kind='air-jd'),
    Scenario('air-normal-jcd', ['100:down:W', '112:up:W', '112:down:P', '114:up:P'],
             900, shots=[114], kind='air-jcd'),
    Scenario('run-hit', ['10:down:D', '12:up:D', '14:down:D', '120:up:D'], 900,
             extra=['--training-stance=Attack', '--training-spot=0'], kind='run-hit'),
    Scenario('run-attack', ['100:down:D', '102:up:D', '104:down:D', '112:up:D',
                            '114:down:J', '116:up:J'], 900, shots=[118], kind='run-attack'),
    Scenario('run-special', ['100:down:D', '102:up:D', '104:down:D',
                             '120:down:J', '122:up:J', '140:up:D'], 900,
             shots=[124], kind='run-special'),
    Scenario('crossup-super', ['100:down:S', '101:up:S', '102:down:W', '115:up:W',
                               '102:down:D', '130:up:D'], 950, shots=[120], kind='crossup'),
    Scenario('run-ab', ['100:down:D', '102:up:D', '104:down:D',
                        '120:down:O', '122:up:O', '140:up:D'], 900,
             shots=[124], kind='run-ab'),
    Scenario('run-cd', ['100:down:D', '102:up:D', '104:down:D',
                        '120:down:P', '122:up:P', '140:up:D'], 900,
             shots=[124], kind='run-cd'),
    Scenario('run-throw', ['100:down:D', '102:up:D', '104:down:D',
                           '120:down:K', '122:up:K', '140:up:D'], 900,
             shots=[124], kind='run-throw'),
    Scenario('dummy-run', [], 820, shots=[220],
             extra=['--training-stance=RunToward'], kind='dummy-run'),
    Scenario('dummy-backdash', [], 820, shots=[150],
             extra=['--training-stance=BackDash'], kind='dummy-backdash'),
    Scenario('dummy-superjump', [], 860, shots=[160],
             extra=['--training-stance=SuperJump'], kind='dummy-superjump'),
]

MOVE_RE = re.compile(
    r'logic=(\d+) fighter=(\d+) id=(\S+) state=(\w+) move=(\S*) elapsed=(\d+) '
    r'phase=(-?\d+) stop=(\d+) stun=(\d+) facing=(\w+) '
    r'x=(-?\d+) y=(-?\d+) vx=(-?\d+) vy=(-?\d+) health=(\d+) attacks=(\S*)')
MOVEMENT_RE = re.compile(
    r'logic=(\d+) fighter=(\d+) state=(\w+) jump=(\w+) mt=(\d+) phase=(-?\d+) '
    r'stun=(\d+) x=(-?\d+) y=(-?\d+) vx=(-?\d+) vy=(-?\d+)')
SPRITE_RE = re.compile(
    r'logic=(\d+) state=(\w+) move=(\S*) frozen=(\w+) facing=(\w+) '
    r'clip=(\S+) action=(-?\d+) tick=(-?\d+) frame=(-?\d+)')


def q(raw: str | int) -> float:
    return int(raw) / FIXED


def keys_args(steps) -> list[str]:
    return ['--ui-logic-key=' + step for step in steps]


def run_scenario(godot: Path, scenario: Scenario) -> tuple[str, Path]:
    folder = OUT / scenario.name
    if folder.exists():
        shutil.rmtree(folder)
    folder.mkdir(parents=True)
    shot_folder = SHOTS / scenario.name
    if shot_folder.exists():
        shutil.rmtree(shot_folder)
    shot_folder.mkdir(parents=True)
    command = [
        str(godot), '--path', str(ROOT),
        '--rendering-method', 'forward_plus', '--rendering-driver', 'vulkan',
        '--audio-driver', 'Dummy', '--',
        '--ui-maxfps=60', '--ui-logic', '--frozen-default-bindings',
        '--ui-auto-start=training',
        f'--ui-shot-dir={shot_folder.as_posix()}',
        '--ui-shot-logic=' + ','.join(str(frame) for frame in scenario.shots),
        f'--ui-quit-frame={scenario.quit_frame}',
        '--move-audit', '--sprite-frame-audit',
        *scenario.extra,
        *keys_args(scenario.keys),
    ]
    log = folder / 'run.log'
    with log.open('wb') as stream:
        result = subprocess.run(command, cwd=ROOT, stdout=stream, stderr=subprocess.STDOUT,
                                timeout=300)
    text = log.read_bytes().decode('utf-8', errors='replace')
    if result.returncode != 0:
        raise RuntimeError(f'{scenario.name}: Godot exit {result.returncode}; see {log}')
    for line in text.splitlines():
        if line.startswith(('ERROR:', 'SCRIPT ERROR:')):
            raise RuntimeError(f'{scenario.name}: {line}')
    return text, shot_folder


def parse_moves(text: str, seat: int = 0) -> dict[int, dict]:
    rows = {}
    for line in text.splitlines():
        if not line.startswith('[MoveAudit]'):
            continue
        match = MOVE_RE.search(line)
        if not match or int(match.group(2)) != seat:
            continue
        attacks = match.group(16)
        rows[int(match.group(1))] = {
            'state': match.group(4), 'move': match.group(5),
            'phase': int(match.group(7)), 'stun': int(match.group(9)),
            'jump': 'None', 'mt': 0,
            'facing': match.group(10),
            'x': q(match.group(11)), 'y': q(match.group(12)),
            'vx': q(match.group(13)), 'vy': q(match.group(14)),
            'attacks': [] if attacks in ('', '-') else attacks.split(';'),
        }
    for line in text.splitlines():
        if not line.startswith('[MovementAudit]'):
            continue
        match = MOVEMENT_RE.search(line)
        if not match or int(match.group(2)) != seat or int(match.group(1)) not in rows:
            continue
        row = rows[int(match.group(1))]
        row['jump'] = match.group(4)
        row['mt'] = int(match.group(5))
    return rows


def parse_sprites(text: str) -> dict[int, dict]:
    rows = {}
    for line in text.splitlines():
        if not line.startswith('[SpriteFrameAudit]') or 'fighter=0' not in line:
            continue
        match = SPRITE_RE.search(line)
        if match:
            rows[int(match.group(1))] = {
                'state': match.group(2), 'clip': match.group(6), 'action': int(match.group(7)),
            }
    return rows


def first_frame(rows: dict[int, dict], predicate, after: int = -1) -> int:
    for frame in sorted(rows):
        if frame > after and predicate(rows[frame]):
            return frame
    return -1


def require(condition: bool, message: str, failures: list[str]) -> None:
    if not condition:
        failures.append(message)


def original_jump(vy0: float, vx: float) -> dict:
    y = 0.0
    vy = vy0
    x = 0.0
    apex = 0.0
    frames = 0
    while True:
        y += vy
        vy -= YACCEL
        x += vx
        frames += 1
        apex = max(apex, y)
        if y <= 0:
            break
        if frames > 240:
            raise AssertionError('original jump did not land')
    return {'air_frames': frames, 'apex': apex, 'distance': x,
            'initial_vy': vy0, 'initial_vx': vx}


def verify_run(rows: dict[int, dict], failures: list[str], name: str) -> dict:
    started = first_frame(rows, lambda row: row['state'] == 'Running')
    require(started >= 0, f'{name}: never entered Running', failures)
    if started < 0:
        return {}
    moving = [frame for frame in sorted(rows)
              if rows[frame]['state'] == 'Running' and rows[frame]['x'] > rows[started]['x']]
    require(bool(moving), f'{name}: Running never produced forward displacement', failures)
    deltas = []
    previous = None
    for frame in sorted(rows):
        row = rows[frame]
        if row['state'] != 'Running':
            previous = None
            continue
        if previous is not None:
            deltas.append((frame, row['x'] - previous))
        previous = row['x']
    steady = [(frame, delta) for frame, delta in deltas if abs(delta - RUN_SPEED) < 1e-4]
    require(bool(steady), f'{name}: no frame moved at run.fwd={RUN_SPEED}', failures)
    startup = [frame for frame in sorted(rows)
               if rows[frame]['state'] == 'Running' and rows[frame]['mt'] < 3]
    require(all(abs(rows[f]['x'] - rows[started]['x']) < 1e-9 for f in startup),
            f'{name}: run started moving before the 3-frame startup', failures)
    return {'entry': started, 'steady_speed': RUN_SPEED,
            'first_steady_frame': steady[0][0] if steady else -1,
            'startup_frames': len(startup)}


def verify_run_stop(rows, failures, name):
    entry = first_frame(rows, lambda row: row['state'] == 'Running')
    stop = first_frame(rows, lambda row: row['state'] == 'RunStop', after=entry)
    require(entry >= 0 and stop >= 0, f'{name}: missing Running -> RunStop', failures)
    after = first_frame(rows, lambda row: row['state'] == 'Standing', after=stop)
    require(after >= 0, f'{name}: RunStop did not return to Standing', failures)
    stationary = [frame for frame in range(stop, after if after > stop else stop + 1)
                  if frame in rows and abs(rows[frame]['x'] - rows[stop]['x']) > 1e-9]
    require(not stationary, f'{name}: RunStop kept moving', failures)
    return {'run_entry': entry, 'stop': stop, 'standing': after,
            'run_stop_frames': after - stop if after >= 0 else -1}


def verify_backdash(rows, failures, name, edge=False):
    entry = first_frame(rows, lambda row: row['state'] == 'BackDash')
    landed = first_frame(rows, lambda row: row['state'] == 'BackDashLanding', after=entry)
    standing = first_frame(rows, lambda row: row['state'] == 'Standing', after=landed)
    require(entry >= 0, f'{name}: never entered BackDash', failures)
    if entry < 0:
        return {}
    airborne = [frame for frame in sorted(rows)
                if rows[frame]['state'] == 'BackDash' and rows[frame]['y'] > 0]
    require(bool(airborne), f'{name}: BackDash never left the ground', failures)
    require(landed >= 0, f'{name}: BackDash never landed (BackDashLanding)', failures)
    require(standing >= 0, f'{name}: BackDashLanding never returned to Standing', failures)
    start_x = rows[entry]['x']
    end_x = rows[landed]['x'] if landed >= 0 else start_x
    if edge:
        # 贴边急退：第一帧就被边界钳制，X 不再后移，但纵向轨迹必须完整。
        require(abs(end_x - start_x) < 1e-9,
                f'{name}: edge BackDash moved outside the clamped stage edge', failures)
        require(start_x <= -150.0, f'{name}: not spawned near the left stage edge', failures)
        require(min(row['x'] for row in rows.values()) >= start_x - 1e-9,
                f'{name}: crossed the stage minimum', failures)
    else:
        require(end_x < start_x, f'{name}: BackDash did not move backwards', failures)
    if airborne:
        takeoff = airborne[0]
        require(abs(rows[takeoff]['vx'] + BACK_SPEED) < 1e-4,
                f'{name}: takeoff vx is not -10', failures)
        require(abs(rows[takeoff]['vy'] - BACK_UP) < 1e-3,
                f'{name}: takeoff vy is not 4.2', failures)
    apex = max(rows[frame]['y'] for frame in sorted(rows) if rows[frame]['state'] == 'BackDash')
    return {'entry': entry, 'landed': landed, 'standing': standing,
            'apex': apex, 'distance': end_x - start_x,
            'air_frames': landed - entry if landed >= 0 else -1}


def verify_jump(rows, sprites, failures, name, kind):
    expected = {
        'jump-normal': ('HighJump', JUMP_NEU, 0.0, 'jump'),
        'jump-hop': ('ShortHop', HOP, 0.0, 'jump_hop'),
        'jump-hyperhop': ('HyperHop', HOP, JUMP_FWD * HYPER, 'jump_hop'),
        'jump-super': ('SuperJump', JUMP_NEU, JUMP_FWD * HYPER, 'jump_forward'),
        'run-jump': ('SuperJump', JUMP_NEU, JUMP_FWD * HYPER, 'jump_forward'),
    }[kind]
    jump_kind, vy0, vx0, clip = expected
    entry = first_frame(rows, lambda row: row['state'] == 'Airborne')
    require(entry >= 0, f'{name}: never became Airborne', failures)
    if entry < 0:
        return {}
    row = rows[entry]
    require(row['jump'] == jump_kind, f'{name}: JumpKind {row["jump"]} != {jump_kind}', failures)
    require(abs(row['vy'] - (vy0 - YACCEL)) < 1e-3,
            f'{name}: first Airborne vy {row["vy"]} != {vy0 - YACCEL}', failures)
    require(abs(row['vx'] - vx0) < 1e-3,
            f'{name}: first Airborne vx {row["vx"]} != {vx0}', failures)
    sprite = sprites.get(entry)
    require(sprite is not None and sprite['clip'] == clip,
            f'{name}: sprite clip {sprite and sprite["clip"]} != {clip}', failures)
    air_frames = [frame for frame in sorted(rows) if rows[frame]['state'] == 'Airborne']
    apex = max(rows[frame]['y'] for frame in air_frames)
    landing = first_frame(rows, lambda row: row['state'] == 'Landing' or row['state'] == 'Standing',
                          after=air_frames[-1])
    require(landing >= 0, f'{name}: never landed', failures)
    model = original_jump(vy0, vx0)
    require(abs(apex - model['apex']) <= 1.0,
            f'{name}: apex {apex:.2f} != original {model["apex"]:.2f}', failures)
    require(abs(len(air_frames) - model['air_frames']) <= 1,
            f'{name}: air frames {len(air_frames)} != original {model["air_frames"]}', failures)
    return {'entry': entry, 'jump': row['jump'], 'initial_vy': row['vy'],
            'initial_vx': row['vx'], 'apex': apex, 'air_frames': len(air_frames),
            'original': model, 'sprite': sprite, 'landing': landing}


def verify_air_attack(rows, sprites, failures, name, move_prefix):
    attack = first_frame(rows, lambda row: row['state'] == 'AirAttack')
    require(attack >= 0, f'{name}: never entered AirAttack', failures)
    if attack < 0:
        return {}
    move = rows[attack]['move']
    require(move.startswith(move_prefix), f'{name}: move {move} does not start with {move_prefix}', failures)
    active = [frame for frame in sorted(rows)
              if rows[frame]['state'] == 'AirAttack' and rows[frame]['attacks']]
    require(bool(active), f'{name}: air attack produced no active hitbox', failures)
    sprite = sprites.get(attack)
    require(sprite is not None and sprite['clip'].startswith('air_'),
            f'{name}: air attack sprite clip {sprite and sprite["clip"]} is not an air animation', failures)
    landing = first_frame(rows, lambda row: row['state'] in ('Landing', 'Standing'), after=attack)
    require(landing >= 0, f'{name}: air attack never landed', failures)
    return {'attack_frame': attack, 'move': move, 'active_hitbox_frames': len(active),
            'sprite': sprite, 'landing': landing}


def verify_run_attack(rows, sprites, failures, name, expected_prefix):
    running = first_frame(rows, lambda row: row['state'] == 'Running')
    attack = first_frame(rows, lambda row: row['state'] in ('Startup', 'Active', 'Recovery'), after=running)
    require(running >= 0, f'{name}: never entered Running', failures)
    require(attack >= 0, f'{name}: run was not cancellable into an attack', failures)
    if attack < 0:
        return {}
    move = rows[attack]['move']
    require(move.startswith(expected_prefix),
            f'{name}: run attack move {move} does not start with {expected_prefix}', failures)
    sprite = sprites.get(attack)
    require(sprite is not None and sprite['action'] not in (0, 20, 21, 100, 101),
            f'{name}: run attack sprite {sprite and sprite["action"]} is a movement/idle action', failures)
    return {'running': running, 'attack': attack, 'move': move, 'sprite': sprite}


def verify_crossup(rows, rows2, failures, name):
    entry = first_frame(rows, lambda row: row['state'] == 'Airborne')
    require(entry >= 0, f'{name}: never jumped', failures)
    if entry < 0:
        return {}
    crossed = [frame for frame in sorted(rows)
               if rows[frame]['state'] == 'Airborne' and frame in rows2
               and rows[frame]['x'] > rows2[frame]['x']]
    require(bool(crossed), f'{name}: jump never crossed over the opponent', failures)
    landing = first_frame(rows, lambda row: row['state'] in ('Standing', 'Landing'), after=entry)
    require(landing >= 0, f'{name}: never landed', failures)
    facing = rows[landing]['facing'] if landing >= 0 else '?'
    require(facing == 'Left', f'{name}: did not turn to the opponent after crossing (facing {facing})', failures)
    return {'jump_entry': entry, 'crossed_at': crossed[0] if crossed else -1,
            'landing': landing, 'facing_after': facing}


def verify_dummy(rows, failures, name, state=None, jump=None):
    state_frame = first_frame(rows, lambda row: row['state'] == state) if state else -1
    jump_frame = first_frame(rows, lambda row: row['jump'] == jump) if jump else -1
    if state:
        require(state_frame >= 0, f'{name}: dummy never entered {state}', failures)
    if jump:
        require(jump_frame >= 0, f'{name}: dummy never performed {jump}', failures)
    return {'state_frame': state_frame, 'jump_frame': jump_frame}


def verify_run_throw_blocked(rows, opponent_rows, failures, name):
    running = first_frame(rows, lambda row: row['state'] == 'Running')
    require(running >= 0, f'{name}: never entered Running', failures)
    throw_move = first_frame(rows, lambda row: row['move'].startswith('TerryHeavyPunchThrow'))
    require(throw_move < 0, f'{name}: run incorrectly started a throw move', failures)
    grabbed = first_frame(opponent_rows, lambda row: row['state'] == 'Thrown')
    require(grabbed < 0, f'{name}: opponent was grabbed during run', failures)
    return {'running': running, 'throw_move': throw_move, 'grabbed': grabbed}


def verify_run_hit(rows, failures, name):
    running = first_frame(rows, lambda row: row['state'] == 'Running')
    hit = first_frame(rows, lambda row: row['state'] in ('Hitstun', 'AirHitstun', 'Blockstun'), after=running)
    require(running >= 0, f'{name}: never entered Running', failures)
    require(hit >= 0, f'{name}: running fighter was never hit/blocked', failures)
    return {'running': running, 'reaction': hit,
            'reaction_state': rows[hit]['state'] if hit >= 0 else ''}


def verify_all(rows, opponent_rows, sprites, scenario: Scenario) -> tuple[dict, list[str]]:
    failures: list[str] = []
    details: dict = {}
    kind = scenario.kind
    if kind == 'run':
        details = verify_run(rows, failures, scenario.name)
    elif kind == 'run-stop':
        details = verify_run_stop(rows, failures, scenario.name)
    elif kind == 'backdash':
        details = verify_backdash(rows, failures, scenario.name)
    elif kind == 'edge-backdash':
        details = verify_backdash(rows, failures, scenario.name, edge=True)
    elif kind == 'run-hit':
        details = verify_run_hit(rows, failures, scenario.name)
    elif kind == 'run-attack':
        details = verify_run_attack(rows, sprites, failures, scenario.name, 'TerryStandLightPunch')
    elif kind == 'run-special':
        details = verify_run_attack(rows, sprites, failures, scenario.name, 'TerryBackKnuckle')
    elif kind == 'run-ab':
        details = verify_run_attack(rows, sprites, failures, scenario.name, 'TerryDodgeForward')
    elif kind == 'run-cd':
        details = verify_run_attack(rows, sprites, failures, scenario.name, 'TerryGroundBlowback')
    elif kind == 'run-throw':
        details = verify_run_throw_blocked(rows, opponent_rows, failures, scenario.name)
    elif kind == 'dummy-run':
        details = verify_dummy(opponent_rows, failures, scenario.name, state='Running')
    elif kind == 'dummy-backdash':
        details = verify_dummy(opponent_rows, failures, scenario.name, state='BackDash')
    elif kind == 'dummy-superjump':
        details = verify_dummy(opponent_rows, failures, scenario.name, jump='SuperJump')
    elif kind == 'crossup':
        details = verify_crossup(rows, opponent_rows, failures, scenario.name)
    elif kind in ('jump-normal', 'jump-hop', 'jump-hyperhop', 'jump-super', 'run-jump'):
        details = verify_jump(rows, sprites, failures, scenario.name, kind)
    elif kind.startswith('air-'):
        expected = {'air-ja': 'TerryAirLightPunch', 'air-jb': 'TerryAirLightKick',
                    'air-jc': 'TerryAirHeavyPunch', 'air-jd': 'TerryAirHeavyKick',
                    'air-jcd': 'TerryAirBlowback'}[kind]
        details = verify_air_attack(rows, sprites, failures, scenario.name, expected)
    return details, failures


def main() -> int:
    parser = argparse.ArgumentParser()
    parser.add_argument('--godot', required=True, type=Path)
    parser.add_argument('--only', default='', help='comma-separated scenario names')
    parser.add_argument('--retries', type=int, default=3,
                        help='attempts per scenario (physical key timing can slip under load)')
    args = parser.parse_args()
    selected = {name.strip() for name in args.only.split(',') if name.strip()}

    OUT.mkdir(parents=True, exist_ok=True)
    SHOTS.mkdir(parents=True, exist_ok=True)
    EVIDENCE.parent.mkdir(parents=True, exist_ok=True)

    evidence = {'model': 'fixed Terry original B1.5 98', 'scenarios': {}}
    failed = []
    for scenario in SCENARIOS:
        if selected and scenario.name not in selected:
            continue
        print(f'[{scenario.name}] running...', flush=True)
        details: dict = {}
        failures = ['not executed']
        shot_folder = OUT
        attempts = 0
        while attempts < max(1, args.retries):
            attempts += 1
            try:
                text, shot_folder = run_scenario(args.godot, scenario)
            except Exception as error:  # noqa: BLE001 - report and retry physical timing
                failures = [str(error)]
                print(f'[{scenario.name}] attempt {attempts} error: {error}', flush=True)
                continue
            rows = parse_moves(text)
            opponent_rows = parse_moves(text, 1)
            sprites = parse_sprites(text)
            details, failures = verify_all(rows, opponent_rows, sprites, scenario)
            details['frames'] = len(rows)
            if not failures:
                break
            print(f'[{scenario.name}] attempt {attempts} failed:', flush=True)
            for failure in failures:
                print(f'  - {failure}', flush=True)
        details['failures'] = failures
        details['attempts'] = attempts
        details['shots'] = sorted(path.name for path in shot_folder.glob('*.png'))
        evidence['scenarios'][scenario.name] = details
        status = 'PASS' if not failures else 'FAIL'
        print(f'[{scenario.name}] {status} frames={details.get("frames", 0)} '
              f'shots={len(details["shots"])} attempts={attempts}', flush=True)
        if failures:
            failed.append(scenario.name)

    evidence['result'] = 'PASS' if not failed else 'FAIL'
    evidence['failed'] = failed
    EVIDENCE.write_text(json.dumps(evidence, ensure_ascii=False, indent=2) + '\n', encoding='utf-8')
    print(f'evidence: {EVIDENCE}')
    return 0 if not failed else 1


if __name__ == '__main__':
    raise SystemExit(main())
