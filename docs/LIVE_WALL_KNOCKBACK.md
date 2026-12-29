# Live per-frame corner knockback

The old E5 wall recoil required the current attack instance and a command ID of
5A–5D. Special moves, supers, projectile reactions, and recoil continuing after
the attacker recovered did not use that path.

Production managed battles enable `UsePerFrameWallKnockbackTransfer` through
`BattleScene.BuildBattleRoster`. The core records only the intended grounded
hit/block reaction displacement actually advanced on each tick, clamps both
positions, and transfers the signed part lost to the physical stage boundary to
the other fighter in the opposite direction. Partial wall contact transfers only
the untravelled part. If the other fighter is airborne (including authored
airborne motion at floor height), that tick is discarded, not buffered for later.
A grounded landing tick uses only the current recoil step. Both transfers are
resolved once before the existing body-push pass and cannot recursively transfer.
Ordinary movement, body-push, air-launch arcs and throw trajectories are not
reclassified as ground hit/block reaction movement.

The flag defaults off for historical research rosters and frozen replay; those
keep the original E5 rule. For managed research launches, it can be explicitly
enabled using `--per-frame-wall-knockback`. The legacy v29 replay encoder rejects
a live-rule roster instead of silently recording incompatible data. No new
authoritative state fields, character data changes, hitstun or friction changes.

Focused test:
```sh
dotnet test tests/BattleCore.Tests -c Release --filter 'FullyQualifiedName~PerFrameWallKnockbackTests|FullyQualifiedName~DirectionalCombatRulesTests|FullyQualifiedName~E5PlayerFeedbackTests|FullyQualifiedName~BlockKnockbackTests|FullyQualifiedName~KnockbackLaunchTests'
```
The tests include all three current Terry modes, normal/special-command/special/
super recoil, both sides, hit/block contacts, projectiles, partial/full/free
recoil, post-recovery recoil, air and landing, hitstop and legacy behavior.
