# Q36: selected public nonfalling ordinary ground hit bodies

Base Q35 `bc1e0b667640177324e5ff3789feecbb4745469d`.
This advances the ordinary-hit side of the generic source library,
separately from the previously linked isolated guard host. It is an
actual source-compiled local body product, **not** a live ordinary
BattleSimulation contact, native counter implementation, visual
presentation or full role closure.

## Exact selected source

Pinned Ikemen GO `5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0`.
common1.cns.zss SHA-256
`d801465c831877ce8c8833a30ab500307501599a88b9abbf662b95d25f6341d0`;
bytecode.go
`919cedce3dcd2ca81bdf7da261873ecffecfe7bc2727ed5bb7024fb0d78a25b8`.
The existing archive resolver proves state ownership and source
digests. The selected public 5000/5001/5010/5011 and complete
two function trees at 464/479 are parsed from the pinned source.
New parser branch handles multiple arguments, nested IfElse,
intervals, named locals, multiline conditions, HitVelSet, exact
DefenceMulSet and feedback amplitude arrays. The previous source
scopes are unaffected. All six tree SHA digests are checked by the
runtime, including **unexecuted** air/high-reaction branches.

The local execution admits groundType 1/2 and animType 0/1/2
(light/medium/hard; char.go 559–573), Y/fall and posY zero,
unit scale and 18 uniquely owned finite AIR actions. All these
actions are required; competing state/functions, duplicate/missing
or attacking AIR, held/loop AIR, bad contacts and air/knockdown
paths are not accepted. Source file and AIR digests plus contact
parameters bind the snapshot fingerprint.

- 5000 selects shake AIR 5000+animType or 5010+animType;
  5010 uses 5020+animType. It repeats ChangeAnim each active shake
  phase. Standing feedback occurs **before** the shake-over transfer,
  crouch feedback after it and hence is skipped on the transfer phase.
- 5001/5011 header inherits AIR; HitVelSet reads raw native world X
  times facing. At AnimTime=0 the exact function selects
  5005/5015/5025 + animType. It applies native velMul(.6) before
  the position pass whenever time >= slideTime, then native S/C
  friction and standing cutoff. HitOver requests zero velocity,
  DefenceMulSet(1), ctrl=1 and return 0/11; target body not executed.
- AIR is a finite local clock, not an asserted full native animation
  subsystem. External Paused, HitShakeOver and HitOver observations
  explicitly drive the isolated body. No fabricated native timers,
  attack contact, life/power or haptic delivery.

### Source phase evidence for Q37

char.go 11674–11675 installs ordinary hitshake and ground slide;
11730–11752 sets grounded hit time from ground.hittime, then adds
one for positive legacy Mugen hit time. 11776 selects the actual
gethit animtype. 13078 explicitly clears incoming receiver
hitPauseTime when ordinary CSF_gethit is committed. The setter at
14303 is **inside the ReversalDef branch**, not an ordinary
defender hitpause; do not introduce a second freeze from
pausetime[1] on the ordinary receiver. The normal attacker pause
is set at 14308 and decremented in tick 13152. Native actionRun
12549–12553 pays life in MT_H; 12587/12636 decrements shake then
hit clock when eligible, and 12657–12664 pays the two power
accounts. The appropriate next host must derive these facts from
literal source owner and actual collision, not reuse Q35 guard
hit-time defaults or old symmetric Hitstop.

## Reproduction

```sh
export PYTHONPATH=tools/MugenImporter:tools/Q8
export Q8_IKEMEN=/path/to/pinned/ikemen
python3 -B -m unittest discover -s tools/Q8 -p 'test_*.py' -q
python3 -B tools/Q8/common_ground_hit_archive.py --out /tmp/q36-hit
dotnet run --project tools/Q8/CommonGroundHitCheck/CommonGroundHitCheck.csproj -c Release -- /tmp/q36-hit
python3 -B tools/Q8/guard_clock_fields_archive.py --out /tmp/q36-old
dotnet run --project tools/Q8/GuardClockFieldsCheck/GuardClockFieldsCheck.csproj -c Release -- /tmp/q36-old
```

- 77/77 Python, selected source and full AST, shadow and malformed
  AIR/function rejection.
- 432 distinct local sequences (two owned actor AIR libraries,
  two postures, two ground types, three anim types, two facings,
  three observed shake times and three slide times).
  5040 ordered local steps and 5040 serialized restores, 1344 pauses,
  792 feedback requests, 432 knockback and terminal 0/11 requests,
  1584 animation writes, 2088 nonzero local displacements,
  432 defence reset requests, 48 immediate knockback+terminal,
  13 invalid source/contact/clock/owner checks and four signed-zero
  restorations. Independent expected interpreter checks each step.
- Q35 actual controlled guard regression: 72 actual paid contacts,
  1728 steps/checkpoint/event restores, previous phase and negative
  counts retained. One existing CS8602 warning.
- No full .NET/Godot/native-executable or authorized original package
  matrix run. Original role closure 0/5; main unchanged. No binary
  or private archive uploaded.

Next: derive actual ordinary HitDef contact/owner receipt including
legacy +1 and receiver freeze distinction, then bind to the real
ordinary hit host and defer source payment/execute the real return.
