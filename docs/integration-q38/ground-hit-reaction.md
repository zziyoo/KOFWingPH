# Q38 — committed ordinary grounded source reaction and delayed payment

Base Q37 `71445444eacbc7891fffa65320c19bea8391b323`. The existing opt-in grounded combat host now commits the isolated stationary nonlethal ordinary contact. No change to existing guard-only domains or default roster.

- Actual hit detection/acquisition, immutable CNS HitDef owner, paired receiver, finite owned AIR and source literal clocks are required. Ordinary ground velocity zero, opposing stationary roots; no competing contact, launch, KO, throw, objects, global pause, dynamic damage or non-neutral multipliers. No hidden path may fall back to legacy Hitstun.
- At contact, life and power remain unchanged; Hit event amount zero. Attacker's remaining HitPause is the authored pause count after the native contact-tick decrement; receiver has no ordinary legacy HitPause. On the next active actionRun, life debit and capped MH/GH power grant occur exactly once; the new SourceGroundHitDamage event exposes actual debit.
- Serialized pending SourceGroundHitReactionState owns source state 5000/5010 then 5001/5011, exact shake and hit counters, immutable payment/initial account values, site, move, frame and owner fingerprint. Legacy Hitstun is a conservative nonterminal state projection only; source AIR cursor is retained, not a Godot render acceptance. New root schema Q38/C/SourceGroundHitReaction; old optional-null JSON is unchanged. At negative native HitTime, actual body requests ctrl/DefenceMulSet and state 0 or 11; the same actionRun executes authentic selected stand/crouch body, commits first AIR tick. Further input on the following root phase starts its owned action.
- At return the combo projection is cleared; no nonzero source displacement or chained hits. This is not full native animation, audiovisual effects, arbitrary global code or full original-role import.

## Reproduction and observed evidence

With pinned public source and Q8_IKEMEN/PYTHONPATH set as in Q37, regenerate Q37 test archives using `tools/Q8/ground_hit_contact_archive.py`. Then:
```sh
python3 -B -m unittest discover -s tools/Q8 -p 'test_*.py' -q
dotnet run --project tools/Q8/GroundHitReactionCheck/GroundHitReactionCheck.csproj -c Release -- /tmp/q37-owner-v2
dotnet run --project tools/Q8/GroundHitContactCheck/GroundHitContactCheck.csproj -c Release -- /tmp/q37-owner-v2
dotnet run --project tools/Q8/GuardClockFieldsCheck/GuardClockFieldsCheck.csproj -c Release -- /tmp/q35-clocks-v2
dotnet run --project tools/Q8/CommonGroundHitCheck/CommonGroundHitCheck.csproj -c Release -- /tmp/q36-hit
```
New red build lacked the source reaction/event, green: 16 actual contacts, 16 deferred debits, 16 returns, 16 actual next attacks, 528 live steps and byte-identical checkpoint/event restores, 128 schema/site/clock/payment/input rejections. Both seats, S/C, 0/3 shake, 0/2 attacker pause, ordinary power and near-cap power. Q37 verifier now observes committed contact: 8 contacts/restores, 120 live steps, 10 receipt rejections. Q35: 72 actual guard contacts/1728 steps/restores, 72 returns/payment, 116 motion. Q36: 432 local sequences, 5040 restored local ticks, 432 returns; 82 Python passed. Build retained prior CS8602 warning. No full Core/Godot/native comparison or whole package linked claimed. Main unchanged.

After these scoped tests, access to all five authorized private source ZIPs recovered through the user's file library. CRC integrity checked privately; next stage must reconcile SHA with frozen 14-row evidence and run actual matrix rather than extending synthetic scope. No user package, bytes or asset derived content committed.
