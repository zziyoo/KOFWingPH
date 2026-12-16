# AiAudit

Headless Release harness for the R14 generic battle AI. No Godot dependency.

```powershell
dotnet run --project tools/AiAudit/AiAudit.csproj -c Release -- `
  --root . --out build/ai-audit.json --suite core
# quick subset (~6 s):
dotnet run --project tools/AiAudit/AiAudit.csproj -c Release -- `
  --root . --out build/ai-audit-quick.json --suite quick
```

`--suite core` runs:

- **60 match scenarios**: Kai mirror and Terry mirror, each 4 difficulties × 3 tactics × 2 seeds;
  Terry mode 2 plus cross-fighter pairs. 15-second rounds through `MatchSession`.
- **29 custom scenarios**: Terry mirror / cross with injected 1000/3000 meter, and two synthetic
  fighters (`SynthRush`: fast normals + hit-confirm cancels + projectile + super + throw;
  `SynthZoner`: crouch-only low, slow projectile, anti-air, super, throw) across difficulty×tactic.

Reported metrics are derived only from committed `BattleEvent`s and `AiPolicyState` transitions.
The same seed and scenario list reproduce all counts, hits, decisions and outcomes; elapsed time
and GC allocation are the only non-deterministic fields.

Metric definitions:

- `hitsPer1000Frames`: `Hit` + `ProjectileHit` + `ThrowHit` events per 1,000 simulated frames.
- `whiffRate`: attack actions that never produced a hit/block contact divided by attack actions.
- `invalidCommands`: a new attack/cancel decision whose target move did not start within its
  command-plan press window + 4 frames without being interrupted by damage or round end.
- `insufficientSuperAttempts`: selected `TargetMove` whose effective cost/MAX requirement was not
  satisfied by the state at the decision frame.
- `comboCompletionRate`: landed hits within 90 frames of a decision whose action is `Combo`
  divided by `Combo` decisions.
- `multiHitSequenceRate`: authoritative defender `Combo.Count` reaching 2 divided by hit sequences.

R13/R14 recorded runs are in `docs/r14/ai-audit-*.json`; the analysis is in `docs/R14_ACCEPTANCE.md`.
