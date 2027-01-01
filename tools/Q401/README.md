# Q401 — dense consecutive aerial reception and exact airborne NoChainID

The existing dense root admission pays the previous pending hit before
collision. It now also permits the receiver's pending own 5020 airborne
hit entry, only when the prior receipt is the same airborne reception,
its owner, posture and position agree with the live receiver, the
post-controller receiver remains airborne, and all existing exact distinct
HitDef, same issuer, ledger, pending-entry and uncontested geometry
checks pass. No concurrent, foreign or unrelated pending reception is
admitted.

The legacy parser now admits the exact literal identical id/nochainid
selector on A,SA as well as S,SA; other selector/attribute forms stay
unlinked. The existing same-owner prior-hit restriction remains unchanged.

Original role 3 heavy DP versus role 4: both seats and two spacings,
six distinct native HitDefs near, no payments far, authored foreign
finisher then receiver's own landing/get-up, both stand. Full rollback
each frame. Native visual/audio/window comparison remains separate.

```
dotnet run --project tools/Q401/Check -c Release -- <private-data> --role 3 --motion '~F,D,DF,y' --both --strict --q401
PYTHONPATH=tools/MugenImporter python -m unittest discover -s tools/MugenImporter/tests -p 'test_q401*.py'
```
