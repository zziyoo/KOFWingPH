[Command]
name = "pause"
command = b
time = 1

[Command]
name = "super"
command = c
time = 1

[Command]
name = "jab"
command = x
time = 1

[Command]
name = "last"
command = z
time = 1

[Command]
name = "borrow"
command = y
time = 1

[Statedef -1]
[State -1, freeze]
type = Pause
trigger1 = Command = "pause"
time = 7
movetime = 0
endcmdbuftime = 2

[State -1, super freeze]
type = SuperPause
trigger1 = Command = "super"
time = 7
movetime = 0
endcmdbuftime = 2
darken = 0
anim = -1
p2defmul = 1

[State -1, create contact]
type = ChangeState
triggerall = Ctrl
trigger1 = Command = "jab"
trigger2 = Command = "last"
value = 701

[State -1, foreign code owner]
type = ChangeState
trigger1 = Ctrl
trigger1 = Command = "borrow"
value = 779
