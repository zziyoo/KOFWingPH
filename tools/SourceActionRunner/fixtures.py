"""Small, source-only test subjects. Write archives solely to the caller's private temporary directory."""
from io import BytesIO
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
crouch.sizebox = -11,-33,15,0
attack.dist = 120
attack.dist.width = 95,4
xscale = 1.25
yscale = .875
height = 56
[Velocity]
walk.fwd = 2.5
walk.back = -1.75
run.fwd = 5.25,0
run.back = -3.5,-1.5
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
[Command]
name = "low"
command = /D+a
time = 1
[Command]
name = "kick"
command = b
time = 1
[Command]
name = "strong"
command = y
time = 1
[Command]
name = "motion"
command = D, DF, F, x
time = 15
[Statedef -1]
[State -1, prior tick and selection writes]
type = VarAdd
triggerall = ctrl
trigger1 = command = "holdfwd"
trigger2 = command = "jab"
v = 3
value = 2
[State -1, multi-step before jab]
type = ChangeState
triggerall = ctrl
trigger1 = command = "motion"
value = 90
[State -1, crouching]
type = ChangeState
triggerall = ctrl
trigger1 = command = "low"
trigger1 = statetype = C
value = 86
[State -1, near before fallback]
type = ChangeState
triggerall = ctrl
triggerall = command = "kick"
trigger1 = p2bodydist x < 25
value = 97
[State -1, winner writes]
type = VarSet
trigger1 = ctrl && command = "kick"
v = 6
value = 1
[State -1, kick before simultaneous jab]
type = ChangeState
trigger1 = ctrl && command = "kick"
value = 96
[State -1, control and animation override]
type = ChangeState
trigger1 = ctrl && command = "strong"
value = 94
anim = 401
ctrl = 0
[State -1, regular jab]
type = ChangeState
trigger1 = ctrl && command = "jab"
value = 73
'''
RETURN_AIR = ''.join(f'[Begin Action {n}]\n200,0,0,0,3\n' for n in (0, 5, 6, 10, 11, 12, 20, 21, 47, 100, 105))
EXTRA_AIR = '''[Begin Action 401]
Clsn2Default: 1
Clsn2[0] = 11,0,-13,-39
200,0,5,0,2,H,AS180D256,1.25,.75,12.5
LoopStart
Clsn1: 1
Clsn1[0] = 7,-25,39,-11
200,0,0,8,1,V,A1
200,0,0,0,2,,SAS120D45
[Begin Action 402]
200,0,0,0,1
200,0,0,0,-1
[Begin Action 403]
200,0,0,0,3
[Begin Action 404]
200,0,2,3,1,HV,S
200,0,0,0,1,,SS52D106
[Begin Action 405]
200,0,0,0,2
200,0,4,0,0
200,0,5,0,0
200,0,6,0,1
200,0,9,0,2
[Begin Action 406]
200,0,0,0,0
200,1,0,0,2
200,2,0,0,1
[Begin Action 407]
200,0,0,0,1
LoopStart
200,1,0,0,0
200,2,0,0,2
[Begin Action 408]
200,0,0,0,1
200,1,0,0,2
200,2,0,0,0
[Begin Action 409]
200,0,0,0,1
200,1,0,0,0
200,2,0,0,-1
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
trigger1 = gethitvar(xvel)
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
elem = 3
elemtime = 1
[State 94, end]
type = ChangeState
trigger1 = time = 9
value = 0
ctrl = 1

[Statedef 95]
type = S
movetype = A
physics = N
anim = 401
ctrl = 0
[State 95, living subjects]
type = VarSet
triggerall = numhelper(41) = 0
trigger1 = !numtarget && !numexplod(1) && !numproj && !numprojid(2)
trigger1 = enemynear,ctrl
v = 6
value = enemy,life
[State 95, helper]
type = VarSet
triggerall = numhelper(41) > 0
trigger1 = helper(41),stateno = 55
v = 7
value = helper(41),var(3)
[State 95, end]
type = ChangeState
trigger1 = animtime = 0
value = 0
ctrl = 1

[Statedef 96]
type = S
movetype = A
physics = N
anim = 401
ctrl = 0
velset = 1,0
[State 96, carry the override through hitpause]
type = Width
trigger1 = time = 2
player = 6.25, -4
edge = 1, 2
[State 96, alternate width]
type = Width
trigger1 = time = 4
value = -45
[State 96, dynamic distance]
type = VarSet
trigger1 = 1
ignorehitpause = 1
fv = 9
value = p2bodydist x
[State 96, requests]
type = PlaySnd
trigger1 = time = 1
value = S1, var(6)
channel = 0
[State 96, attr]
type = NotHitBy
trigger1 = !time
value = SCA, NA, NT
time = 3
[State 96, dynamic hit]
type = HitDef
trigger1 = AnimElem = 2
attr = S, SA
hitflag = MAF
guardflag = MA
animtype = Medium
priority = 4, Hit
damage = floor((ifelse(var(6),34,19)-var(21))*fvar(7)), 0
pausetime = 2,4
guard.pausetime = 3
guard.dist = 74,6
getpower = 20, 10
givepower = 12, 6
hitsound = S1,2
guardsound = F2,0
sparkno = S777
guard.sparkno = 40
sparkxy = -10, -32
ground.type = Low
ground.velocity = -2.5, 0
air.velocity = -1.25, -4
ground.hittime = 10
ground.slidetime = 12
[State 96, distance]
type = AttackDist
trigger1 = time = 3
value = 52
[State 96, end]
type = ChangeState
trigger1 = time >= 6
value = 0
ctrl = 1

[Statedef 97]
type = S
movetype = A
physics = N
anim = 401
ctrl = 0
[State 97, random]
type = VarRandom
trigger1 = time = 0
v = 13
range = 50,30
[State 97, range]
type = VarRangeSet
trigger1 = time = 0
first = 16
last = 20
value = var(13) + random%5
[State 97, float range]
type = VarRangeSet
trigger1 = time = 0
first = 12
last = 15
fvalue = min(2.5, max(1.25, var(13)*.05))
[State 97, source constants]
type = VarSet
trigger1 = !time
fv = 16
value = const(size.height) + const(size.attack.dist) + const(size.xscale) + const(size.air.back)
[State 97, data]
type = VarSet
trigger1 = !time
v = 25
value = const(data.life) + const(data.power)
[State 97, random default]
type = VarRandom
trigger1 = time = 1
v = 14
[State 97, hit]
type = HitDef
trigger1 = time = 1
attr = S, SA
damage = var(17), 3
[State 97, match current activation]
type = VarAdd
trigger1 = hitdefattr = SC, AA
trigger1 = hitdefattr != SC, NA
v = 21
value = 1
[State 97, relative AIR]
type = VarSet
trigger1 = SelfAnimExist(401) && !AnimExist(9001)
v = 22
value = AnimElemNo(1)
[State 97, prior AIR]
type = VarSet
trigger1 = time > 0
v = 23
value = AnimElemNo(-1)
[State 97, next loop]
type = VarSet
trigger1 = time > 0
v = 24
value = AnimElemNo(7)
[State 97, change type]
type = StateTypeSet
trigger1 = time = 4
movetype = I
[State 97, end]
type = ChangeState
trigger1 = time = 10
value = 0
ctrl = 1

[Statedef 98]
type = C
movetype = A
physics = C
anim = 405
ctrl = 0
[State 98, skipped]
type = VarAdd
trigger1 = animelem = 2
trigger1 = animelem = 3
trigger1 = animelem = 4
v = 30
value = 1
[State 98, seek to skipped source index]
type = ChangeAnim
trigger1 = time = 4
value = 405
elem = 2
[State 98, current]
type = VarSet
trigger1 = 1
v = 31
value = AnimElemNo(0)
[State 98, repeated motion]
type = PosAdd
trigger1 = 1
persistent = 3
x = 1.25
[State 98, repeated during pauses]
type = VelAdd
trigger1 = time >= 2
persistent = 2
ignorehitpause = 1
x = .75
[State 98, actual crouching size]
type = VarSet
trigger1 = 1
fv = 20
value = p2bodydist x
[State 98, end]
type = ChangeState
trigger1 = time >= 9
trigger1 = AnimTime = 0
value = 11
ctrl = 1

[Statedef 99]
type = S
physics = N
anim = 401
ctrl = 0
[State 99, competing guarded read]
type = ChangeState
triggerall = time >= 1
trigger1 = command = "jab"
trigger2 = var(9)
trigger2 = gethitvar(xvel)
value = 11
ctrl = 1
[State 99, fallback]
type = ChangeState
trigger1 = time >= 1
value = 0
ctrl = 1

[Statedef 101]
type = S
physics = N
ctrl = 0
anim = 406 + var(6)
[State 101, optional direct seek]
type = ChangeAnim
trigger1 = time = 1 && var(7) > 0
value = anim
elem = var(7)
[State 101, live element]
type = VarSet
trigger1 = 1
var(31) = AnimElemNo(0)
[State 101, forwards]
type = VarSet
trigger1 = 1
var(32) = AnimElemNo(2)
[State 101, backwards]
type = VarSet
trigger1 = AnimElemTime(1) >= 1
var(33) = AnimElemNo(-1)
[State 101, end]
type = ChangeState
trigger1 = time = 9
value = 0
ctrl = 1

[Statedef 102]
type = S
movetype = A
physics = N
anim = 401
ctrl = 0
[State 102, branch on live contact]
type = ChangeState
triggerall = time = 1
trigger1 = MoveContact
trigger2 = MoveReversed
value = 103
[State 102, later alternative]
type = ChangeState
trigger1 = time >= 1
value = 0
ctrl = 1

[Statedef 103]
type = S
movetype = A
physics = N
anim = 402
ctrl = 0
movehitpersist = hitcount > 0 && var(7)
hitcountpersist = var(6)
poweradd = hitcount + uniqhitcount + guardcount
[State 103, current contact]
type = VarSet
trigger1 = time = 0
var(34) = movehit + 100 * moveguarded + 10000 * movereversed
[State 103, retained counts]
type = VarSet
trigger1 = 1
var(35) = hitcount + 100 * uniqhitcount + 10000 * guardcount
[State 103, clear guard contact only]
type = MoveHitReset
trigger1 = MoveGuarded
[State 103, after reset]
type = VarSet
trigger1 = time = 0
var(36) = movecontact
[State 103, transfer again in the same tick]
type = SelfState
trigger1 = MoveReversed
value = 86
ctrl = 0
[State 103, end]
type = ChangeState
trigger1 = time >= 3
value = 0
ctrl = 1

[Statedef 110]
type = S
movetype = A
physics = N
anim = 401
ctrl = 0
[State 110, activate once]
type = HitDef
trigger1 = time = 1
trigger1 = var(8)
attr = S, NA
damage = 30 + random%7, 2
guard.dist = 67, 8
pausetime = 5, 6
[State 110, independent range]
type = AttackDist
trigger1 = time = 2
value = 87, 9
[State 110, enter]
type = ChangeState
trigger1 = time = 3
value = 111

[Statedef 111]
type = S
movetype = A
physics = N
anim = 402
ctrl = 0
hitcountpersist = var(6)
movehitpersist = hitcount > 0
hitdefpersist = movecontact && var(7)
[State 111, observe inherited attribute]
type = VarAdd
trigger1 = HitDefAttr = S, NA
var(37) = 1
[State 111, transfer again]
type = SelfState
trigger1 = time = 1
value = 112

[Statedef 112]
type = S
movetype = A
physics = N
anim = 401
ctrl = 0
hitdefpersist = 1
[State 112, keep or replace]
type = HitDef
trigger1 = time = 2
attr = S, SA
damage = 19,1
pausetime = 1,2
[State 112, read old]
type = VarAdd
trigger1 = HitDefAttr = S, NA
var(38) = 1
[State 112, read new]
type = VarAdd
trigger1 = HitDefAttr = S, SA
var(39) = 1
[State 112, reset on exit]
type = ChangeState
trigger1 = time = 5
value = 0
ctrl = 1
'''


def archive(path, cmd=COMMANDS, code=EXTRA, air=EXTRA_AIR, *, version='1.0', common=True, additional=None, base=BASE, author=None):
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
    if author is not None:
        definition=definition.replace('[Files]',f'author = "{author}"\n[Files]')
    if common:
        definition += 'stcommon = common1.cns\n'
    if additional:
        definition += 'st1 = extra.cns\n'
    with ZipFile(path, 'x') as z:
        z.writestr('actor.def', definition)
        z.writestr('actor.cmd', cmd)
        z.writestr('actor.cns', base + code)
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


def paired_definitions(path):
    """Same archive and byte-identical DEF/CMD, different relative CNS."""
    payload = archive(BytesIO(), air=EXTRA_AIR+'[Begin Action 0]\n200,0,0,0,3\n',
                      additional='[Statedef 73]\ntype = S\nanim = 403\n')
    with ZipFile(payload) as source, ZipFile(path, 'x') as target:
        for prefix in ('left', 'right'):
            for name in source.namelist():
                data = source.read(name)
                if prefix == 'right' and name == 'actor.cns':
                    data = data.replace(b'anim = 401', b'anim = 404', 1)
                target.writestr(prefix+'/'+name, data)
    return path


def repository_samples(directory):
    # Preserve the repository-authored bodies and AIR. Add only the DEF harness,
    # neutral animations and data sections absent from the standalone sources.
    for folder, stem in (('r19-e2', 'pilot'), ('r19-e3', 'routes'), ('generic-import', 'sample')):
        base = ROOT/'tests/fixtures'/folder/stem
        text = base.with_suffix('.cns').read_text()
        start = text.index('[Command]')
        split = text.index('[Statedef ', text.index('[Statedef -1]') + 1)
        data = BASE if '[Size]' not in text[:start] else BASE[:BASE.index('[Size]')] + text[:start]
        yield archive(directory/(stem+'.zip'), text[start:split], text[split:], base.with_suffix('.air').read_text(),
                      base=data)
