# Q34: exact source grounded guard recoil

Base Q33 `83cb81ab2c719bc14df94565cbf7952b0c015516`.

The isolated actual ground guard host admits nonzero explicitly
authored negative integer guard velocity (-1 to -8), at most 16
hit-time ticks, and verified zero inherited ground/guard cornerpush.
The Q33 delayed chip/power and Q32 complete return remain active.
Independent slide/control time and implicit velocity defaults in
actual move lowering remain outside this revision.

## Source ownership and exact runtime geometry

Pinned char.go 11584 and 11653–11669 choose native guarded world
gethit X, bytecode.go HitVelSet 10869–10892 multiplies by own facing;
common1.cns.zss 357–373 sets local velocity at Time=0, clears it
on slide time or HitOver, applies the high/low switch before transfer.
Q28's proved local physics pass uses native position-before-friction
and the actual standing/crouch friction cutoff (char.go 9972–9983).
The prior source receipt verifies effective zero cornerpush
(char.go 977–1000). Q34 requires an explicit guard.velocity field
and explicit ground.cornerpush.veloff=0 for nonzero velocity, records
motionCornerpush=0, and validates actual structural BlockKnockback
against the same source value. No arbitrary policy velocity.
The old legacy linear friction field is not used for this path.

The real blocked contact starts in source shake, with **no** initial
displacement and with legacy world velocity/friction cleared.
Q29 produces source local displacement and post-physics velocity;
the actual host multiplies by receiver facing for world X,
projects exact binary32 to signed 16.16, confirms exact round trip
(including signed zero), and checks native binary32 position addition
equals the committed fixed position. Both actors' nonexact birth X
are refused at contact. On each admitted continuation the source
displacement enters the normal candidate position **before** stage
clamp, push and collision. The final committed coordinates must
match those candidate values, other root anchored, with no extra
contact, push, crossing, wall clamp, competing movement or KO.
Outside the exact domain the whole attempted step is rejected
instead of silently using approximate or clamped physics.

The optional motion owner retains initial receiver X, other root X,
and current committed X; the native velocity remains in the existing
clock cursor and legacy velocity stays zero. A nonzero-motion
checkpoint has versioned Q34/C/SourceGuardMotion or
Q34/C/SourceGuardMotion+Payment; old zero-motion shapes remain
unchanged. Missing motion receipt or wrong cornerpush proof fails.
Guard hit terminal still executes actual 130/131, possible same-tick
140, followed by source 0/11. Camera, rendering, sound, native engine
and general wall behavior remain unproved.

## Gates

```sh
export PYTHONPATH=tools/MugenImporter:tools/Q8
export Q8_IKEMEN=/path/to/pinned/ikemen
python3 -B -m unittest discover -s tools/Q8 -p 'test_*.py' -q
python3 -B tools/Q8/guard_motion_host_archive.py --out /tmp/q34-paid --ikemen-root "$Q8_IKEMEN"
python3 -B tools/Q8/guard_motion_host_archive.py --zero --out /tmp/q34-zero --ikemen-root "$Q8_IKEMEN"
dotnet run --project tools/Q8/GuardMotionHostCheck/GuardMotionHostCheck.csproj -c Release -- /tmp/q34-paid /tmp/q34-zero
python3 -B tools/Q8/guard_payment_host_archive.py --out /tmp/q34-old-paid --ikemen-root "$Q8_IKEMEN"
dotnet run --project tools/Q8/GuardPaymentHostCheck/GuardPaymentHostCheck.csproj -c Release -- /tmp/q34-old-paid
python3 -B tools/Q8/guard_reaction_host_archive.py --out /tmp/q34-old-zero --ikemen-root "$Q8_IKEMEN"
dotnet run --project tools/Q8/GuardReactionHostCheck/GuardReactionHostCheck.csproj -c Release -- /tmp/q34-old-zero
python3 -B tools/Q8/public_guard_archive.py --out /tmp/q34-old-guard --ikemen-root "$Q8_IKEMEN"
dotnet run --project tools/Q8/PublicGuardCheck/PublicGuardCheck.csproj -c Release -- /tmp/q34-old-guard
```

- 71/71 Python, explicit -4/-8 accepted, large, fractional, positive,
  nonzero cornerpush rejected.
- Two independent eight-move actors, actual guard velocity -4/-6,
  other-owned friction .5/.75. Separate authored paid and zero-payment
  variants. Forty actual scenarios including mirrored seats/roster,
  standing/crouching/alternating Down, wall and non-roundtrip origin.
  32 actual committed guard contacts, 740 actual steps and exact
  checkpoint+event replays, 96 nonzero displacement steps, 60 stand
  and 60 crouch knockback physics observations; 24 complete returns,
  16 first paid next-action receipts, 8 wall step refusals and 8
  origin contact refusals, 34 motion/corner owner negative checks.
- Q33 paid regression 12 complete loops, 356 steps/restores, 48
  negative checks; Q32 zero-motion 580+202 actual steps/restores,
  Q27 1100 steps/restores and previous real contact refusal.
- Existing CS8602 warning. No full .NET/Godot/native-executable or
  original five-package run in this round. Full original closure
  remains 0/5; main unchanged. No binary or private assets uploaded.

Next: actual importer independently lower guard.slidetime and
guard.ctrltime plus legacy guard.hittime / guard.velocity defaults
without rewriting source or conflating structural legacy timers.
Check Q28 distinct source clocks, zero shake and slide, early Ctrl;
the active host still explicitly forbids unproved cancel or
additional hit while in the protected source reaction.
