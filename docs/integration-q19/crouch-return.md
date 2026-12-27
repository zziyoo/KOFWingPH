# Q19 — exact authored crouching attack return to public 11

Parent: `4a57f7c73b63fe3be44868baf47c144c6d84a4c7`.
New explicit `controlled-posture-common-crouch-return-v1` extends
Q18's isolated walk/crouch/jump/posture host to fixed literal ground
attack returns to source 0 or selected public 11. This is not
generic conditional state-transfer support.

## Compiler and runtime contract

The new domain explicitly declares 0 as Standing and 11 as Crouching.
The importer proves the entire source entry predicate and posture,
A/N lock and owned finite AIR/HitDef, and exact final authored
ChangeState with ctrl=1 at AnimTime=0. Only C attacks can return to
11; S attacks must still return to 0. C attacks may instead retain
their literal 0 return. No unknown target, conditional state transfer,
different time or source body shadow is accepted. Each new common
entry contains the exact returnState, matched by the lowered
RootNeutralReturn and selected dependency. Old domains and source
wire are unchanged.

The attack converter's certified AIR-end return metadata drives
the runtime boundary (the source ChangeState is lowered to the
bounded terminal, not independently executed twice). For return
11, the actual candidate becomes Crouching and the selected public
State11 initializes its own AIR11 and executes its first body tick.
The outgoing command cannot steal this boundary. Source11 is
observed even if Down was released during the attack. At the next
host input decision, held Down permits the next legal owned C
command; released Down takes the existing public 12→0 path.
The source state may not be bypassed by a buffered or "cancel"
action; direct follow-up after the first returned tick is verified,
not a newly admitted combo-cancel rule. While attack-to-source
returns are limited to the certified zero-motion contract,
unsupported pause/collision/other interruption parity is not claimed.

The Core program loader permits C/N→11 only when the fighter owns
the matching new source contract. The new owning scope rejects
standing-to-11, inconsistent declared and compiled targets, and
attempts to smuggle the new return through the older interface.
Source entries still use exact one-button inputs per posture and
the proven host walk/jump/crouch contracts.

## Verification (cloud)

* Focused Q8–Q19 Python **43/43**, including mixed real return targets,
  wrong posture, dynamic/wrong-time return, older domain rejection
  and late archive-gap revocation.
* Actual BattleSimulation, 16 original-fixture battles (both roles,
  both seat/roster orders, near/far, held/released Down):
  **2,400 steps / 2,400 serialized restores**, 64 crouching attack
  starts and 16 standing starts; 48 literal 11 returns and 32 literal
  0 returns; 24 immediate legal next-tick crouching entries after
  returned 11, 24 host release→12→0 paths, 40 crouch preparations,
  40 confirmed hits with exact original per-action damage,
  320 locked-edge input attempts. Five invalid definition edits
  and three invalid returned crouch cursors rejected. The initial
  source11 tick and animation cursor are checked on every return.
* Q18's 16 generated JSON artifacts byte-identical; Q18 actual 800
  Step/restores and 16 walk/stop/command lifecycles rerun unchanged.
  Existing CS8602 warning only (removed the intermediate new
  compiler warning before final check).
* No private original packages, native Ikemen, full Core/O2 or
  Godot/Windows run. Original complete package closure remains 0/5;
  formal roster, main and actual original assets/binaries untouched.

```sh
export Q8_IKEMEN=/path/to/pinned-ikemen
export PYTHONPATH=tools/MugenImporter:tools/Q8
python3 -B -m unittest discover -s tools/Q8 -p 'test_*.py' -v
python3 -B tools/Q8/crouch_return_archive.py --out /tmp/q19-return --ikemen-root "$Q8_IKEMEN"
dotnet run --project tools/Q8/CrouchReturnCheck/CrouchReturnCheck.csproj -c Release -- /tmp/q19-return
```
