"""Opponent-only Ikemen test fixture. No redirects that write to another actor."""

DEFINITION = """[Info]
name = "9001 Test"
displayname = "9001 Test"
mugenversion = 1.0
localcoord = 320,240
[Files]
cmd = fixture.cmd
cns = kfm.cns
st = fixture.cns
stcommon = common1.cns
sprite = kfm.sff
anim = fixture.air
sound = kfm.snd
"""

COMMAND = """[Command]
name = "a"
command = a
time = 1
[Statedef -1]
"""

ANIM = """
[Begin Action 8100]
Clsn1: 1
 Clsn1[0] = -5,-5,5,5
0,0, 0,0, -1

[Begin Action 8101]
Clsn1: 1
 Clsn1[0] = 140,-70,230,-60
Clsn2: 1
 Clsn2[0] = -13,-79,16,0
0,0, 0,0, 1
0,0, 0,0, -1
"""


def windows_bytes(text):
    return text.replace('\n', '\r\n').encode('ascii')


def sample(name, fields, when='1'):
    return f"""
[State -2, {name}]
type = PrintToConsole
trigger1 = RoundState = 2
trigger1 = {when}
ignorehitpause = 1
text = "CZ9 {name} %d {' '.join(['%v'] * len(fields))}"
params = var(0), {', '.join(fields)}
"""


def states(mode):
    text = """[Statedef -2]
[State -2, clock]
type = VarAdd
trigger1 = RoundState = 2
v = 0
value = 1
ignorehitpause = 1
"""
    text += sample('roots', ['GameTime', 'ID', '(enemy,ID)', 'NumProj', '(enemy,NumProj)',
                             'GetHitVar(projid)', 'GetHitVar(playerid)', '(enemy,GetHitVar(projid))',
                             '(enemy,GetHitVar(playerid))', 'ProjHitTime(8100)', '(enemy,ProjHitTime(9001))'])
    # Zero has an ambient 8000 helper. Check index 2 against the native actor ID.
    text += sample('helper', [f'(enemy,helperindex(2),{v})' for v in
                              ('ID','StateNo','GetHitVar(projid)','GetHitVar(playerid)','NumProj')],
                   '(enemy,NumHelper) >= 2')
    for name, prefix in [('in', ''), ('out', 'enemy,')]:
        for i in range(2):
            fields = [f'({prefix}ProjVar(-1,{i},{v}))' for v in
                      ('projid', 'teamside', 'facing', 'pos x', 'pos y', 'vel x', 'vel y', 'time', 'projhits')]
            text += sample(name, fields, f'({prefix}NumProj) > {i}')
    if mode not in ('strike', 'strike_late'):
        def shot(clock, projectile_id):
            return f"""
[State -2, shot]
type = Projectile
trigger1 = var(0) = {clock}
attr = S,SP
projid = {projectile_id}
projanim = 8100
projremove = 1
projremovetime = 48
offset = 15,-65
velocity = 10,0
damage = 43,0
hitflag = MAF
pausetime = 0,2
getpower = 0,0
givepower = 0,0
ground.hittime = 10
ground.velocity = -2
"""
        text += shot(21, 8100)
        if mode == 'repeat':
            text += shot(23, 8102)
        if mode == 'pause':
            text += """
[State -2, freeze during the first reflected flight ticks]
type = Pause
trigger1 = var(0) = 34
time = 4
movetime = 4
"""
        if mode == 'miss':
            text += """
[State -2, no target]
type = NotHitBy
trigger1 = 1
value = SCA,AP
time = 2
"""
    else:
        swing = 32 if mode == 'strike' else 38
        text += f"""
[State -2, swing]
type = ChangeState
trigger1 = var(0) = {swing}
value = 8101

[Statedef 8101]
type = S
movetype = A
physics = S
anim = 8101
ctrl = 0

[State 8101, long strike through shield and root]
type = HitDef
trigger1 = Time = 0
attr = S,NA
damage = 43,0
hitflag = MAF
pausetime = 0,2
getpower = 0,0
givepower = 0,0
ground.hittime = 10
ground.velocity = -2

[State 8101, end]
type = ChangeState
trigger1 = Time = 3
value = 0
ctrl = 1
"""
    return text


MODES = ('hit', 'strike', 'repeat', 'pause', 'miss', 'strike_late')


def scenario(mode, seat):
    forward = 'right' if seat == 1 else 'left'
    keys = [['down'], ['down', forward], [forward, 'x']]
    inputs = [dict(seat=seat - 1, startRS2=8 + i * 2, lenRS2=2, buttons=k)
              for i, k in enumerate(keys)]
    return dict(name=f'{mode}_p{seat}', maxFrames=230, seed=1337,
                inputs=inputs, assertInputs=[], suppressAi=True)
