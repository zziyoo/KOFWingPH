[Command]
name = "launch"
command = x
time = 1

[Statedef -1]
[State -1, read pending]
type = VarSet
trigger1 = StateNo = [17,18]
trigger1 = Time = 0 && Ctrl
var(21) = Var(20) + 1

[State -1, replace]
type = ChangeState
trigger1 = StateNo = 17 && Var(21) = 42 && 0
value = 19
ctrl = 1

[State -1, tail]
type = VarSet
trigger1 = StateNo = [17,19]
trigger1 = Time = 0
var(22) = 1

[State -1, start]
type = ChangeState
trigger1 = StateNo = 0 && Ctrl && Command = "launch"
value = 410
ctrl = 0
