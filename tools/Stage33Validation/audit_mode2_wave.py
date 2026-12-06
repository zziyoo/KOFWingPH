"""Stage 33 P0/P1 audit: original 1050/1070 contract and generated Mode 2 profile.

Run with NEWKOF_TERRY_AUDIT pointing at the repository root:
    NEWKOF_TERRY_AUDIT=<root> py -3.11 tools/Stage33Validation/audit_mode2_wave.py
"""

import hashlib
import json
import os
from pathlib import Path
import re
import subprocess
import sys
import tempfile

ROOT = Path(__file__).resolve().parents[2]
ZIP = ROOT / 'local-mugen' / 'terry.zip'
ZIP_SHA = '299203338248952735fd33b4951aba84b39580123290abd8ac70387580ff4698'
SOURCE = ROOT / 'local-mugen' / 'stage31-native-audit' / 'engine' / 'chars' / 'terry'
PROFILE = ROOT / 'data' / 'imported-characters' / 'terry98-stage33-wave-r1'
PARENT = ROOT / 'data' / 'imported-characters' / 'terry98-stage32-tackle-r2'
BUILDER = ROOT / 'tools' / 'Stage33Validation' / 'build_mode2_wave.py'


def require(condition, message):
    if not condition:
        raise AssertionError(message)


def digest(path):
    return hashlib.sha256(path.read_bytes()).hexdigest()


def lines(name):
    return (SOURCE / name).read_bytes().decode('latin-1').splitlines()


def state_block(rows, number):
    start = next(index for index, row in enumerate(rows) if row.strip() == f'[Statedef {number}]')
    end = next((index for index in range(start + 1, len(rows)) if rows[index].strip().startswith('[Statedef')),
               len(rows))
    return rows[start:end]


def main():
    require(os.environ.get('NEWKOF_TERRY_AUDIT'), 'NEWKOF_TERRY_AUDIT must point at the repository root')
    require(ZIP.is_file() and digest(ZIP) == ZIP_SHA, 'pinned Terry ZIP changed')
    require(digest(SOURCE / 'Terry-S.cns') ==
            '60171bf640c7e8316d34e2b0ab001f663472bfd14dc66d174dcf5a8eebd8dc21',
            'pinned Terry-S.cns changed')
    cmd = lines('Terry.cmd')
    s = lines('Terry-S.cns')
    air = (SOURCE / 'Terry.air').read_bytes().decode('latin-1')

    # 1) CMD 1050 entry keeps the mode 2 guards and `!NumProj`.
    entry = next(row for row in cmd if row.strip().startswith('value') and row.split('=')[1].strip() == '1050' and
                 any('var(10) = 1 || var(10) = 2' in item for item in cmd))
    block = cmd[cmd.index(entry) - 6:cmd.index(entry) + 10]
    require(any('var(10) = 1 || var(10) = 2' in row for row in block), '1050 CMD mode guard missing')
    require(any('!NumProj' in row for row in block), '1050 CMD !NumProj missing')
    require(any('helper(99999),var(10) > 0' in row for row in block), '1050 CMD helper latch missing')

    # 2) State 1050 is a 52 tick root action that spawns Helper 1070 at AnimElem 7.
    root = state_block(s, 1050)
    require(any('anim     = 1050' in row for row in root), '1050 animation missing')
    require(any('stateno = 1070' in row for row in root), '1050 must spawn Helper 1070')
    require(any('AnimElem = 7' in row for row in root), '1050 helper trigger missing')
    action = re.search(r'\[Begin Action 1050\](.*?)\[Begin Action', air, re.S).group(1)
    durations = [int(match.group(1)) for match in re.finditer(r'^[-\d]+,[-\d]+,[-\d]+,[-\d]+,(-?\d+)', action, re.M)]
    require(sum(durations) == 52 and durations == [2, 2, 4, 2, 2, 2, 3, 22, 6, 7], 'Action 1050 timing changed')

    # 3) Helper 1070 creates a standard Projectile owned by the root and removes it after contact.
    helper = state_block(s, 1070)
    projectile = [row for row in helper if row.strip().startswith('type = Projectile')]
    require(len(projectile) == 2, 'State 1070 must keep the weak/strong Projectile controllers')
    for token in ('projID = 1000', 'projanim = 1071', 'projremove = 1', 'projremovetime = 1',
                  'projmisstime = 1', 'projpriority = 10'):
        require(any(token in row for row in helper), f'State 1070 missing {token}')
    require(any('velocity = Vel X, Vel Y' in row for row in helper), 'projectile velocity transfer missing')
    require(any('Root,NumProjID(1000)' in row for row in helper), 'root projectile occupancy query missing')
    require(any('x = 4' in row for row in helper) and any('x = 7' in row for row in helper),
            'weak/strong helper velocities changed')
    require('ifelse(root,var(6),13,11)' in '\n'.join(helper) and 'ifelse(root,var(6),15,13)' in '\n'.join(helper),
            'Mode 2 damage bases changed')
    require('floor(1*root,fvar(7))' in '\n'.join(helper), 'Mode 2 chip damage changed')
    # The projectile itself is the invisible sprite -1,0; the visible entity is Helper 1070.
    require('-1,0,0,0,-1' in re.search(r'\[Begin Action 1071\](.*?)\[Begin Action', air, re.S).group(1),
            'Action 1071 is no longer the invisible projectile hitbox')

    # 4) Generated profile: Mode 2 owns 1050/1070, default is untouched.
    mode2 = json.loads((PROFILE / 'mode2.fighter.json').read_text(encoding='utf-8'))
    default = json.loads((PROFILE / 'default.fighter.json').read_text(encoding='utf-8'))
    move = next(move for move in mode2['moves'] if move['moveId'] == 'TerryPowerWave1050')
    require((move['startupFrames'], move['activeFrames'], move['recoveryFrames']) == (14, 2, 36),
            'generated 1050 timing changed')
    require(move['requiresNoActiveProjectiles'], 'generated 1050 must keep !NumProj')
    require(not any(c['commandId'] == 'ReservedMode2Wave' for c in mode2['commands']),
            'placeholder ReservedMode2Wave survived')
    projectile = move['projectiles'][0]
    require(projectile['projectileTypeId'] == 'TerryPowerWave1070', 'generated entity identity changed')
    require((projectile['speedX']['numerator'], projectile['hit']['offsetForward']['numerator'],
             projectile['edgeBound']['numerator']) == (4, 64, 40), 'generated entity motion changed')
    require(projectile['timeline']['contactOnSpawnFrame'] and projectile['timeline']['removeAfterFirstContact'],
            'generated entity contact contract changed')
    require(not any(m['moveId'] == 'TerryPowerWave1050' for m in default['moves']),
            'default profile must not gain the Mode 2 wave')
    for name in ('default.fighter.json', 'default.binding.json', 'default.source.json'):
        require((PROFILE / name).read_bytes() == (PARENT / name).read_bytes(), f'{name} must stay byte-identical')
    routes = {m['moveId']: {c['targetMoveId'] for c in m.get('cancels', [])} for m in mode2['moves']}
    for source_move in ('TerryStandLightPunch205', 'TerryStandLightPunch200', 'TerryStandHeavyPunch215',
                        'TerryCrouchLightPunch400', 'TerryCrouchHeavyPunch410', 'TerryCrouchHeavyKick440',
                        'TerryBackKnuckle300'):
        require('TerryPowerWave1050' in routes[source_move], f'{source_move} lost the 1050 cancel')
    reserved = {m['moveId']: {c['commandId'] for c in m.get('reservedCancels', [])} for m in mode2['moves']}
    for source_move in ('TerryStandLightKick235', 'TerryStandHeavyKick245', 'TerryGroundBlowback250',
                        'TerryRisingUpper310'):
        require('TerryPowerWave1050' in reserved[source_move], f'{source_move} lost the reserved 1050 route')

    # 5) Determinism: two independent builds are byte-identical.
    with tempfile.TemporaryDirectory() as first, tempfile.TemporaryDirectory() as second:
        for output in (first, second):
            result = subprocess.run([sys.executable, str(BUILDER), '--output', output],
                                    capture_output=True, text=True)
            require(result.returncode == 0, f'builder failed: {result.stderr}')
        for name in ('mode2.fighter.json', 'mode2.binding.json', 'mode2.source.json'):
            require((Path(first) / name).read_bytes() == (Path(second) / name).read_bytes(),
                    f'{name} is not deterministic')

    evidence = {
        'zipSha256': ZIP_SHA,
        'terrySSha256': digest(SOURCE / 'Terry-S.cns'),
        'rootTicks': 52,
        'entity': 'standard Projectile projID 1000 created by Helper 1070',
        'spawnOffset': 64,
        'speed': {'weak': 4, 'strong': 7},
        'edgeBound': 40,
        'contactOnSpawnFrame': True,
        'removeAfterFirstContact': True,
        'damageBases': {'weak': [11, 13], 'strong': [13, 15], 'chip': 9},
        'profile': {name: digest(PROFILE / name) for name in
                    ('mode2.fighter.json', 'mode2.binding.json', 'mode2.source.json')},
        'defaultInherited': {name: digest(PARENT / name) for name in
                             ('default.fighter.json', 'default.binding.json', 'default.source.json')},
    }
    print(json.dumps(evidence, indent=2, sort_keys=True))


if __name__ == '__main__':
    main()
