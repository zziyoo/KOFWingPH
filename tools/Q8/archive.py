"""Small original ZIPs for the public common-state linker. No external character data."""
import argparse
import json
from pathlib import Path
import struct
import subprocess
import sys
import zipfile

ROOT = Path(__file__).resolve().parents[2]
CASES = {
    'Amber': (310, 1310, 'x', 13, 2, '.82'),
    'Slate': (817, 1817, 'b', 19, 4, '.91'),
}


def sprite(color):
    # One original two-colour diamond, 8 x 8, in an SFF v1 PCX record.
    pcx = bytearray(128)
    pcx[:4] = bytes([10, 5, 1, 8])
    pcx[65] = 1
    struct.pack_into('<HHHH', pcx, 4, 0, 0, 7, 7)
    struct.pack_into('<H', pcx, 66, 8)
    pcx.extend(int(abs(x * 2 - 7) + abs(y * 2 - 7) <= 8) for y in range(8) for x in range(8))
    pcx.extend(b'\x0c' + (b'\0\0\0' + bytes(color)).ljust(768, b'\0'))
    header = bytearray(512)
    header[:12] = b'ElecbyteSpr\0'
    header[15] = 1
    struct.pack_into('<IIII', header, 16, 1, 1, 512, 32)
    return bytes(header) + struct.pack('<IIhhHHHB13x', 0, len(pcx), 4, 8, 7, 0, 0, 0) + pcx


def inputs(name):
    n, anim, key, damage, ticks, friction = CASES[name]
    definition = f"""[Info]
name={name}
mugenversion=1.0
localcoord=320,240
[Files]
cmd=entry.cmd
cns=body.cns
st=body.cns
stcommon=common1.cns
anim=art.air
sprite=art.sff
"""
    cmd = f"""[Command]
name="pulse"
command={key}
time=1
[Statedef -1]
[State -1, controlled ground input]
type=ChangeState
triggerall=statetype=S
trigger1=ctrl && command="pulse"
value={n}
"""
    cns = f"""[Movement]
stand.friction={friction}
yaccel=.5
[Statedef {n}]
type=S
movetype=A
physics=N
ctrl=0
anim={anim}
[State {n}, pulse]
type=HitDef
trigger1=time=2
attr=S, NA
damage={damage},1
guardflag=MA
hitflag=MAF
pausetime=2,3
guard.pausetime=1,2
ground.hittime=12
guard.hittime=6
ground.velocity=0
guard.velocity=0
getpower=10,5
givepower=5,3
[State {n}, finish]
type=ChangeState
trigger1=animtime=0
value=0
ctrl=1
"""
    air = f"""[Begin Action 0]
Clsn2Default:1
Clsn2[0]=-12,-63,12,0
7,0,0,0,{ticks}
7,0,0,-1,1
[Begin Action 5]
Clsn2Default:1
Clsn2[0]=-13,-62,13,0
7,0,0,0,2
[Begin Action {anim}]
Clsn2Default:1
Clsn2[0]=-14,-65,14,0
7,0,0,0,2
Clsn1:1
Clsn1[0]=3,-53,65,-16
7,0,1,0,2
7,0,0,0,{ticks}
"""
    air += ''.join(f'[Begin Action {a}]\n7,0,0,0,-1\n' for a in (41, 42, 43))
    return {'actor.def': definition, 'entry.cmd': cmd, 'body.cns': cns, 'art.air': air,
            'art.sff': sprite((214, 97, 25) if key == 'x' else (59, 111, 176))}


def landing_inputs(name, ticks=3):
    files = inputs(name)
    files['body.cns'] += """
[Statedef 52]
type=S
movetype=I
physics=S
ctrl=0
velset=0,0
anim=47
[State 52, return after the last element]
type=ChangeState
trigger1=AnimTime=0
value=0
ctrl=1
"""
    files['art.air'] += f"""
[Begin Action 47]
Clsn2Default:1
Clsn2[0]=-15,-37,15,0
7,0,0,1,1
7,0,0,0,{ticks}
"""
    return files


def package(path, files):
    with zipfile.ZipFile(path, 'x') as archive:
        for member, data in files.items():
            archive.writestr(zipfile.ZipInfo('actor/' + member), data)


def policy():
    result = json.loads((ROOT / 'tests/fixtures/r19-f23/policy.json').read_text())
    result['binding'] = dict(schemaVersion=2, scale=1, fallback=None, states={'Standing': 'idle'},
                             clips={'idle': dict(action=0, clock='phase', loop=True)})
    return result


def domain():
    return dict(schemaVersion=1, entryPostures=['S'], nativeTerminals={'0': 'Standing'},
                rootNeutralState=0, commonRootHost='controlled-standing-v1')


def generate(out, engine, name, *, files=None, scope=None, rules=None):
    out.mkdir(parents=True, exist_ok=False)
    package(out / 'actor.zip', inputs(name) if files is None else files)
    (out / 'policy.json').write_text(json.dumps(rules or policy()))
    (out / 'domain.json').write_text(json.dumps(scope or domain()))
    args = [sys.executable, '-B', '-m', 'mugen_importer.combat', '--archive', str(out / 'actor.zip'),
            '--policy', str(out / 'policy.json'), '--source-domain', str(out / 'domain.json'),
            '--fighter-id', name, '--visual-id', name.lower(), '--load-resources',
            '--output', str(out / 'out')]
    if engine:
        args += ['--ikemen-root', str(engine)]
    subprocess.run(args, check=True, cwd=ROOT / 'tools/MugenImporter')
    return tuple(json.loads((out / 'out' / (item + '.json')).read_text())
                 for item in ('fighter', 'binding', 'import-report'))


if __name__ == '__main__':
    parser = argparse.ArgumentParser()
    parser.add_argument('--out', type=Path, required=True)
    parser.add_argument('--ikemen-root', type=Path, required=True)
    args = parser.parse_args()
    for label in CASES:
        generate(args.out.resolve() / label, args.ikemen_root.resolve(), label)
        generate(args.out.resolve() / (label + 'Landing'), args.ikemen_root.resolve(), label,
                 files=landing_inputs(label, CASES[label][4]))
