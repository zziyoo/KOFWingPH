# Q397D — original Terry super projectile helper through recovery

The neutral moving-owner SuperPause candidate now continues through the
real state 3000/3010 follow-up. Source Explod6040 explicitly sets shadow=0;
the pinned engine initializes shadow RGB to zero and skips shadow drawing
when the packed color is zero. Only the literal zero operand is admitted
here, with a distinct authored provenance flag. The original four-field
EnvShake (time, ampl, freq, phase) is compiled and returned as an
owner-sourced visual receipt; no renderer parity is claimed.

The original helper state3020 owns an aerial HP HitDef. The existing
independent SP helper path now accepts this authored A,HP class (including
historical proof validation); the separate native Projectile host remains
SP-only, and root strikes remain NA/SA/HA. Matching geometry, source
HitDef, owner, target and receiver checks still apply. This is not a
generic unverified hit. The helper's white one-tick EnvColor with under=1
is admitted only on its actual first hit with a bound target, active
owned helper HitDef and a source controller; the receipt carries its own
instance and native actor IDs. Parent variable writes, hit counts,
falling recovery and real single damage payment are preserved through
the existing common runtime. No new air guarding is admitted.

The targeted test covers original X/Y super inputs, both sides and two
distances, checking the Q397C 28-tick startup, source attack helper,
source visual receipts, one paid near hit (276 light / 269 heavy) and far whiff, with
no extra payments, actual launch/landing/get-up and both actors returning
to neutral. Every step's checkpoint and presentation receipts are
replayed. Native original engine window/visual/audio acceptance, floor
guard or already-hit super cases, and Kyo follow-up remain separate gates.

Private source banks are rebuilt using the Q376/Q380 pipeline. Run:
```
dotnet run --project tools/Q397D/Check -- <private-data>
PYTHONPATH=tools/MugenImporter python -m unittest discover -s tools/MugenImporter/tests -p 'test_q397*.py'
```
