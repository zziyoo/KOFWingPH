[Command]
name = "strike"
command = x
time = 1

[Command]
name = "light"
command = a
time = 1

[Command]
name = "unit"
command = b
time = 1

[Command]
name = "half"
command = c
time = 1

[Command]
name = "freeze"
command = y
time = 1

[Command]
name = "super"
command = z
time = 1

[Statedef -1]
[State -1, freeze opponent]
type = Pause
trigger1 = RoundState = 2 && Command = "freeze"
time = 8
movetime = 8

[State -1, freeze opponent without additional defence]
type = SuperPause
trigger1 = RoundState = 2 && Command = "super"
time = 8
movetime = 8
p2defmul = 1
unhittable = 0
anim = -1
darken = 0

[State -1, calibrated attack]
type = ChangeState
triggerall = RoundState = 2 && StateType = S
trigger1 = Ctrl
trigger1 = Command = "strike" || Command = "light" || Command = "unit" || Command = "half"
trigger2 = StateNo = 200 && Time > 0 && Command = "light"
value = 200
