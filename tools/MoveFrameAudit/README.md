# R17-Q frame audit

Run from the repository root with the two locally generated Terry profiles available:

```powershell
dotnet run --project tools/MoveFrameAudit -- . build/r17q/frames
```

The tool loads the same JSON as the game. It records every existing move in both modes, including automatic variants. `MoveFrameData` supplies inclusive, one-based strike/grab/emission intervals. Independent projectile lifetime is excluded from owner recovery.

Ground whiffs are compared tick for tick against `BattleSimulation`. Automatic contact chains use the real `FighterStateMachine`; additional near-target hit/guard attempts record actual collisions and freeze time separately. A contact attempt can miss because of geometry or target eligibility; its events are preserved rather than classified as a hit. System actions without offense are identified separately.

Air attacks remain in `AirAttack` until landing, so a configured final Recovery value of one is not the player's recovery time. Three height examples (24, 80, 160 world units, zero initial vertical speed) use real gravity and landing recovery. These examples demonstrate variable duration; they are not an exhaustive list of jump trajectories.

`summary.json` is the compact index. Each `<mode>-<moveId>.json` contains configured phases, computed windows, the effective state chains and raw simulation ticks. The tool does not edit any fighter data and does not measure GPU performance.
