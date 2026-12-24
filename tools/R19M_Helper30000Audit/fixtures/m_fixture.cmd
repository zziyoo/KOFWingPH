; R19M original minimal fixture for helper ID 30000 lifecycle.
; All command names and helper names are synthetic.
[Statedef -1]

[State -1, Spawn Helper 30000]
type = Helper
trigger1 = !NumHelper(30000)
trigger1 = !var(59)
helpertype = Normal
name = "M Probe"
stateno = 30000
id = 30000
pos = 9999,9999
keyctrl = 1
pausemovetime = 2147483647
supermovetime = 2147483647

[State -1, Keep Helper In State 30000]
type = ChangeState
triggerall = IsHelper(30000)
trigger1 = StateNo != 30000
value = 30000

[State -1, Sync Root Flag]
type = VarSet
triggerall = !IsHelper
trigger1 = NumHelper(30000)
trigger1 = Helper(30000), var(59)
var(59) = Helper(30000), var(59)
ignorehitpause = 1
