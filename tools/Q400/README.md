# Q400 — local positive StopSnd and unopposed MISS qualification

The positive legacy controller admits a single literal local channel in
0..255. No redirect, dynamic channel, global stop (-1), helper or borrowed
state scope is admitted. The normal imported-round step exposes the
source-owned root play/stop receipts with the native actor ID. These are
presentation requests, not a claim that the sound renderer is integrated.
An unopposed root HitDef with MISS trade type can qualify if the defender
has no active HitDef or reversal, is idle or receiving a hit, and there is
no helper/projectile or guard-point contest. Competing trade logic and
state transfer remain gated.

Actual role-2 light far input now returns both fighters to standing. Its
local channel 28 starts the authored loop at tick 27 and stops it at tick 43,
in either seat; zero damage payments. Near light and both heavy distances
advance to the still-unlinked ordered capture: zero-damage native receipt,
exact HitDef ID, no paid damage, and atomic refusal. Those six are explicitly
not claimed as complete.

```
dotnet run --project tools/Q400/Check -c Release -- <private-data> --role 2 --motion '~F,DF,D,DB,B,x' --both --strict --q400
dotnet run --project tools/Q400/Check -c Release -- <private-data> --role 2 --motion '~F,DF,D,DB,B,y' --both --strict --q400
PYTHONPATH=tools/MugenImporter python -m unittest discover -s tools/MugenImporter/tests -p 'test_q400*.py'
```
