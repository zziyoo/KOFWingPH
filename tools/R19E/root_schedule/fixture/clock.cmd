[Command]
name = "first"
command = x
time = 1

[Command]
name = "second"
command = y
time = 1

[Command]
name = "chain"
command = a
time = 1

[Command]
name = "interrupt"
command = z
time = 1

[Command]
name = "selfpause"
command = b
time = 1

[Statedef -1]
[State -1, self allowance]
type = Pause
trigger1 = Command = "selfpause"
time = 7
movetime = 3
endcmdbuftime = 2

[State -1, read later]
type = VarSet
trigger1 = RoundState = 2
var(3) = var(2)
ignorehitpause = 1

[State -1, an evaluated side effect survives a failed branch]
type = VarSet
triggerall = Command = "first"
triggerall = (var(4) := var(4) + 1)
trigger1 = StateType = A
var(8) = 7

[State -1, interrupt]
type = ChangeState
trigger1 = Command = "interrupt"
trigger1 = StateNo = 701
trigger1 = HitPauseTime > 0
value = 705
ignorehitpause = 1

[State -1, replace the pending state]
type = ChangeState
trigger1 = StateNo = 703
trigger1 = Command = "chain"
value = 704

[State -1, wins on simultaneous press]
type = ChangeState
trigger1 = Ctrl
trigger1 = Command = "first"
value = 701

[State -1, only considered if earlier branches fell through]
type = ChangeState
trigger1 = Ctrl
trigger1 = Command = "second"
value = 702
