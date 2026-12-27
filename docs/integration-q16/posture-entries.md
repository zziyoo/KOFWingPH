# Q16 — distinct standing and crouching source command entries

Parent: `b8e2e6e38670a72ba0ad4e0078a470fbca46ee89`.
New opt-in `controlled-posture-common-crouch-jump-set-v1` extends
Q15 with an explicit entry posture and up to eight owned grounded
actions, two to eight in total with both postures required. Same
physical button is proved usable for two different actual source
states when the exact authored CMD predicates separate S and C.
Duplicate button within the same posture remains rejected. No other
scope can claim this broader root-neutral return.

## Scope

One exact one-tick mapped button per owned command, full predicate
`statetype=S or C` (one literal posture), ctrl, and the named command.
Each distinct state header matches the command posture, A/N, ctrl=0,
owned finite AIR and HitDef, exact final ChangeState0 at AnimTime=0
with ctrl=1, and no extra controllers/objects/cancels. Source program
validation now admits the scoped C/N→0 return only when the owning
fighter also satisfies the new posture-host contract. Existing JSON
and earlier host schemas remain unchanged.

The actual runtime admits a standing exact-button entry from source
0 and a Down+single exact-button entry from the committed public source
11. Command recognition/body filtering distinguishes actions with the
same physical button by actual admissible posture. No entry from
source 10 or 12, air, locked action, opposite pose, multiple buttons
or horizontal direction is inferred. Source C attack returns to
public 0; the held Down path can begin the verified crouch preparation
again on the next frame. This is not a C attack returning directly to
11, general cancel, special motion, guard-recovery, or native
negative-state scheduler. Q15 source crouch and Q13 source jump
contracts remain intact. Source closure credit is only for this
isolated fixture host.

## Verification (cloud)

Red: root scope rejected the new posture; after compiler succeeded,
Core loader rejected the C/N root-neutral return. Green after explicit
owning-fighter scope gate and actual simulation:

* Focused Q8–Q16 Python **35/35**, including two distinct commands per
  posture, eight commands with shared physical buttons across poses,
  invalid competing button in one posture, wrong source posture,
  old scope rejection, late archive-gap revocation.
* Four-command source packages (two original distinct roles),
  both roster orders and seats, near/far: **1,040 steps / 1,040**
  serialized restores, 16 standing and 16 crouching starts,
  32 source0 returns, 16 actual hits (8 crouching), 16 crouch
  preparations, 224 incompatible or locked input attempts.
* Eight-command source packages (all four physical buttons for each
  pose, same physical button distinct owned S/C states), same paired
  seats/near/far: **1,760 steps / 1,760** restores, 32 standing and
  32 crouching starts, 64 source0 returns, 32 confirmed hits
  (16 crouching). Seven invalid definition edits rejected across
  the two checks, including competing same-pose button and attempted
  older-scope bypass.
* In total 2,800 new actual BattleSimulation steps/restores, 48
  standing + 48 crouching entries and returns, 48 confirmed hits.
  Q15 sixteen generated JSON artifacts byte-identical; Q15 800 actual
  steps/restores, prior crouch/jump/command checks unchanged. Known
  CS8602 warning remains.
* No full O2/Core, native Ikemen, Godot/Windows, or private source
  package access. Those gates are not claimed; real original
  complete-package coverage remains 0/5. No formal character, main,
  source artwork, binary or private data changed.

```sh
export Q8_IKEMEN=/path/to/pinned-ikemen
export PYTHONPATH=tools/MugenImporter:tools/Q8
python3 -B -m unittest discover -s tools/Q8 -p 'test_*.py' -v
python3 -B tools/Q8/posture_archive.py --out /tmp/q16-posture --ikemen-root "$Q8_IKEMEN"
dotnet run --project tools/Q8/PostureCheck/PostureCheck.csproj -c Release -- /tmp/q16-posture
```
