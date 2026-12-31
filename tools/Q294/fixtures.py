"""Small, source-only test subjects. Write archives solely to the caller's private temporary directory."""
from pathlib import Path
from struct import pack_into
from zipfile import ZipFile

ROOT = Path(__file__).resolve().parents[2]


def empty_sprite():
    # One blank PCX in a minimal SFF v1 for native c.load. Tests never render.
    header = bytearray(512)
    header[:12] = b'ElecbyteSpr\0'
    header[15] = 1
    pack_into('<IIII', header, 16, 1, 1, 512, 32)
    pcx = bytearray(128)
    pcx[:4] = bytes([10, 5, 1, 8])
    pcx[65] = 1
    pack_into('<HHHH', pcx, 4, 0, 0, 1, 0)
    pack_into('<H', pcx, 66, 2)
    pcx.extend(bytes([0, 0, 12]) + bytes(768))
    record = bytearray(32)
    pack_into('<IIhhHHHB', record, 0, 0, len(pcx), 0, 0, 200, 0, 0, 0)
    return header + record + pcx


BASE = '''[Data]
life = 1000
power = 3000
[Size]
ground.back = 13
ground.front = 17
air.back = 12
air.front = 16
[Movement]
stand.friction = .8
crouch.friction = .75
yaccel = .5
stand.friction.threshold = 2
crouch.friction.threshold = 0
'''
COMMANDS = '''[Command]
name = "jab"
command = x
time = 1
[Command]
name = "holdfwd"
command = /F
time = 1
[Statedef -1]
[State -1]
type = ChangeState
trigger1 = ctrl && command = "jab"
value = 73
'''
RETURN_AIR = ''.join(f'[Begin Action {n}]\n200,0,0,0,3\n' for n in (0, 5, 6, 10, 11, 12, 47))
EXTRA_AIR = '''[Begin Action 401]
Clsn2Default: 1
Clsn2[0] = 11,0,-13,-39
200,0,5,0,2,H
LoopStart
Clsn1: 1
Clsn1[0] = 7,-25,39,-11
200,0,0,8,1,V
200,0,0,0,2
[Begin Action 402]
200,0,0,0,1
200,0,0,0,-1
[Begin Action 403]
200,0,0,0,3
[Begin Action 404]
200,0,2,3,1,HV
200,0,0,0,1
'''
EXTRA = '''
[Statedef -2]
[State -2, remains outside the positive phase]
type = VarAdd
trigger1 = 1
v = 58
value = 1

[Statedef 73]
type = S
movetype = A
physics = S
ctrl = 0
anim = 401
sprpriority = 3
juggle = 7
velset = 3.5,0
poweradd = var(3)
[State 73, use live facts]
type = VarSet
trigger1 = time = 0
v = 5
value = p2bodydist x
[State 73, persist]
type = VarAdd
trigger1 = 1
persistent = 2
v = 1
value = 1
[State 73, move]
type = PosAdd
trigger1 = time = 1
x = 2
[State 73, recorded]
type = HitDef
triggerall = var(1) > 0
trigger1 = AnimElem = 2
attr = S, NA
damage = 10 + var(1), 3
pausetime = 2, 3
guard.pausetime = 1, 2
ground.velocity = -3.5,0
hitsound = S1,1
[State 73, live pause]
type = VarAdd
trigger1 = movehit = 1
ignorehitpause = 1
persistent = 0
v = 2
value = 5
[State 73, pause]
type = PosFreeze
trigger1 = time = 2
value = 1
[State 73, first transfer]
type = ChangeState
trigger1 = time >= 4
trigger1 = p2dist x < 65
value = 86
ctrl = 0
[State 73, second transfer]
type = SelfState
trigger1 = animtime = 0
value = 87
ctrl = 0

[Statedef 86]
type = C
movetype = A
physics = C
anim = 402
ctrl = 0
velset = 4,0
[State 86, float write]
type = VarSet
trigger1 = time = 0
fv = 0
value = .75
[State 86, float read]
type = VelMul
trigger1 = time = 0
x = fvar(0)
[State 86, hit]
type = HitDef
trigger1 = animelemtime(2) = 0
attr = C,NA
damage = 20,3
pausetime = 3,4
[State 86, end]
type = ChangeState
trigger1 = time = 4
value = 11
ctrl = 1

[Statedef 87]
type = A
movetype = A
physics = A
anim = 403
velset = 1.25,-1.25
ctrl = 0
[State 87, switch]
type = ChangeAnim
trigger1 = time = 1
value = 404
elem = 2
[State 87, active]
type = StateTypeSet
trigger1 = time = 2
movetype = I

[Statedef 90]
type = S
movetype = A
physics = N
anim = 401
velset = 0,0
ctrl = 0
[State 90, RNG on both ifelse arms]
type = VarSet
trigger1 = time = 0
v = 0
value = ifelse(1,random,random)
[State 90, CNS evaluates inline binary RHS]
type = VarAdd
trigger1 = time < 0 && random > 0
v = 0
value = 100
[State 90, skip numbered conditional]
type = VarSet
triggerall = time < 0
trigger1 = random > 0
v = 0
value = 999
[State 90, short branch and inline write]
type = VarSet
trigger1 = time = 2
v = 4
value = cond(time,(var(3) := random),random)
[State 90, active]
type = HitDef
trigger1 = time = 1
attr = S, SA
damage = 25 + random%10,2
pausetime = 2,4
[State 90, reset]
type = MoveHitReset
trigger1 = time = 3
[State 90, end]
type = ChangeState
trigger1 = time = 7
value = 0
ctrl = 1

[Statedef 91]
type = S
physics = N
anim = 402
ctrl = 0
[State 91, pre-barrier]
type = VarSet
trigger1 = time = 1
v = 0
value = random
[State 91, competing unimplemented instruction]
type = Helper
trigger1 = time = 1
trigger1 = command = "jab"
stateno = 86
[State 91, fallback must not steal]
type = ChangeState
trigger1 = time = 1
value = 11
ctrl = 1

[Statedef 92]
type = S
physics = N
anim = 401
[State 92, unsupported condition]
type = ChangeState
trigger1 = numhelper(42)
value = 0
[State 92, fallback]
type = ChangeState
trigger1 = 1
value = 11

[Statedef 93]
type = S
physics = N
anim = 401
[State 93, loop]
type = ChangeState
trigger1 = 1
value = 93

[Statedef 94]
type = U
movetype = U
physics = U
[State 94, inherited]
type = Turn
trigger1 = time = 1
[State 94, motion]
type = VelAdd
trigger1 = time = 1
x = 2.5
[State 94, fresh]
type = ChangeAnim
trigger1 = time = 3
value = 401
[State 94, end]
type = ChangeState
trigger1 = time = 9
value = 0
ctrl = 1
'''


def archive(path, cmd=COMMANDS, code=EXTRA, air=EXTRA_AIR, *, version='1.0', common=True, additional=None):
    definition = f'''[Info]
name = "Local action sample"
displayname = "Local action sample"
mugenversion = {version}
[Files]
cns = actor.cns
cmd = actor.cmd
st = actor.cns
anim = actor.air
sprite = actor.sff
'''
    if common:
        definition += 'stcommon = common1.cns\n'
    if additional:
        definition += 'st1 = extra.cns\n'
    with ZipFile(path, 'x') as z:
        z.writestr('actor.def', definition)
        z.writestr('actor.cmd', cmd)
        z.writestr('actor.cns', BASE + code)
        z.writestr('actor.air', RETURN_AIR + air)
        z.writestr('actor.sff', empty_sprite())
        if additional:
            z.writestr('extra.cns', additional)
    return path


def owned(directory):
    combined = ROOT/'tests/fixtures/whole-import'
    text = (combined/'owned.cns').read_text()
    start = text.index('[Statedef 73]')
    return [archive(directory/'combined.zip', text[:start], text[start:], (combined/'owned.air').read_text()),
            archive(directory/'different.zip'), archive(directory/'legacy.zip', version='04,14,2002')]
