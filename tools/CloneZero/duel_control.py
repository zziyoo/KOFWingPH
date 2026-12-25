"""Generate an asset-free measuring opponent. All coordinates are in 320x240 units."""
from __future__ import annotations


DEFINITION = """[Info]
name = "Duel Caliper"
displayname = "Duel Caliper"
mugenversion = 1.0
localcoord = 320,240

[Files]
cmd = duel.cmd
cns = duel.cns
st = duel.cns
anim = duel.air
"""


def commands():
    parts = []
    for name, key in [('strike', 'x'), ('veil', 'a'), ('forward', 'b'), ('away', 'c'),
                      ('freeze', 'y'), ('super', 'z'), ('solid', '/s'), ('low', '/$D')]:
        parts.append(f"""[Command]
name = "{name}"
command = {key}
time = 1
buffer.time = 1
""")
    parts.append("""[Statedef -1]
[State -1, hold still]
type = Pause
trigger1 = RoundState = 2 && Command = "freeze"
time = 5
movetime = 5

[State -1, hold still with SuperPause]
type = SuperPause
trigger1 = RoundState = 2 && Command = "super"
time = 5
movetime = 5
p2defmul = 1
unhittable = 0
anim = -1
darken = 0

[State -1, strike]
type = ChangeState
trigger1 = RoundState = 2 && Ctrl && Command = "strike"
value = 200

[State -1, crouch]
type = ChangeState
trigger1 = RoundState = 2 && Ctrl && StateType = S && Command = "low"
value = 11
""")
    return '\n'.join(parts)


def animation(reach):
    parts = []
    boxes = [(0, None), (200, '0,-72,170,-14'), (201, '0,-12,4,-2'), (202, '47,-60,55,-36')]
    if reach == 203:
        boxes.append((203, '21,-16,65,-3'))
    for number, box in boxes:
        parts.append(f'[Begin Action {number}]')
        if box:
            parts.append(f'Clsn1: 1\nClsn1[0] = {box}')
        parts.append('Clsn2: 1\nClsn2[0] = -12,-85,12,0\n-1,0,0,0,-1\n')
    return '\n'.join(parts)


def hitdef(tick, priority, trade, damage):
    return f"""
[State 200, pulse {tick}]
type = HitDef
trigger1 = Time = {tick}
attr = S, NA
hitflag = MAF
guardflag = MA
priority = {priority},{trade}
hitonce = 1
damage = {damage},3
pausetime = 5,7
guard.pausetime = 5,4
ground.type = High
ground.hittime = 12
ground.slidetime = 0
ground.velocity = 0,0
guard.ctrltime = 10
guard.velocity = 0
air.type = High
air.hittime = 12
air.velocity = 0,-2
ground.cornerpush.veloff = 0
sparkno = -1
guard.sparkno = -1
id = {200 + tick}
"""


def states(priority=4, trade='Hit', reach=200, push=True, second=0, step=70):
    # The stand-in consumes the engine's actual hit/guard timers. It does
    # not implement any character's knockdown, bounce, walk or slide.
    parts = [f"""[Data]
life = 1500
attack = 100
defence = 100

[Size]
ground.back = 12
ground.front = 12
height = 85

[Statedef -2]
[State -2, push switch]
type = PlayerPush
trigger1 = 1
value = {int(push)} || Command = "solid"
ignorehitpause = 1

[State -2, relative step]
type = PosAdd
trigger1 = Command = "forward" || Command = "away"
x = IfElse(Command = "forward", {step}, -{step})

[State -2, ignore strikes]
type = NotHitBy
trigger1 = Command = "veil"
value = SCA
time = 5

[Statedef 5900]
type = S
movetype = I
physics = N
anim = 0

[State 5900, ready]
type = ChangeState
trigger1 = 1
value = 0
"""]
    for number, posture in [(0, 'S'), (10, 'C'), (11, 'C'), (12, 'S'), (20, 'S'), (120, 'U')]:
        parts.append(f"""
[Statedef {number}]
type = {posture}
movetype = I
physics = N
ctrl = 1
velset = 0,0
anim = 0
""")
    for number, posture in [(150, 'S'), (152, 'C'), (5000, 'S'), (5010, 'C'), (5020, 'A')]:
        parts.append(f"""
[Statedef {number}]
type = {posture}
movetype = H
physics = N
ctrl = 0
velset = 0,0
anim = 0

[State {number}, ready]
type = ChangeState
trigger1 = HitOver
value = 0
ctrl = 1
""")
    parts.append(f"""
[Statedef 200]
type = S
movetype = A
physics = N
ctrl = 0
velset = 0,0
anim = {reach}
""")
    parts.append(hitdef(0, priority, trade, 37))
    if second:
        next_tick = 2 if reach == 201 else 3
        parts.append(f"""
[State 200, extend]
type = ChangeAnim
trigger1 = Time = {next_tick}
value = 200
""")
        parts.append(hitdef(next_tick, second, 'Hit', 19))
    parts.append(f"""
[State 200, ready]
type = ChangeState
trigger1 = Time >= {6 if second else 3}
value = 0
ctrl = 1
""")
    return ''.join(parts)


def files(settings):
    return {f'duel.{key}': data.encode('ascii') for key, data in
            [('def', DEFINITION), ('cmd', commands()), ('cns', states(**settings)),
             ('air', animation(settings.get('reach', 200)))]}
