# Q78 — real Rugal hit payment and receiver return in BattleSimulation

Base Q77 d83c485. Explicit continuation flag on the Q77 contact-enabled source host, tagged Q78/C/ActualRugalFreeze. The older Q75/Q76/Q77 modes retain their exact refusal boundaries and default omitted fields.

The pending source contact is now followed by source root -3/-2/-1 and independent command-helper execution on every hitpause and recovery tick. The root positive body and AIR do not advance during its ten paused ticks; authored ignorehitpause global controllers and three source RNG draws still execute. The actual receiver 5000/5001 program steps independently. Source owner seat dictates whether root globals observe the receiver before or after its same-tick action; own power is read before deferred actionRun payment. The target is derived from the single accepted Q77 boundary, default HitDef ID zero, hitcount one, and actual receiver life/state/control/hittime/velocity. The original source fvar20 controller therefore writes 0.5 on the first hit; after deferred payment the original HUD scale expression produces 59/1000 on the subsequent root phase. Target retention during the receiver terminal action follows the pinned native actionRun/actionUpdate order. The host commits the actual one-time damage and 59/15 power payment with a single Hit event, and projects the source attacker freeze and peer hitstun/position. At the first active tick after freeze, the actual positive body resumes (extra source RNG per tick) while the receiver moves through the authored public reaction.

The receiver returns to 0 on elapsed 22, with the attacker at actual State 200 Time/AIR 19. Further frames remain explicitly rejected until the receiver idle/root scheduler and final attacker return are linked. No silent switch to ordinary battle logic; no second active root/global receiver implementation, role visibility, guard, alternate move or native intro. The source-derived quiet Krizalid receiver still does not run its complete negative-state table. Source contact origin is carried in all recovery checkpoints and reconstructed before resuming. This is a bounded one-hit continuation, not a whole-role import.

## Checks

* 24 sessions (two seats, two seeds, three precise source contact gaps, two palettes), 696 actual BattleSimulation steps and byte-identical checkpoint restores, 24 contacts and exactly 24 host damage/power events, 240 frozen-root ticks, 288 active root ticks, 24 real receiver returns, 249,216 global controller sites during continuation, 72 rejects. Root time/AIR/position frozen as appropriate, independent receiver continuation and projection, RNG, hitcount scaling, power HUD order, payment and terminal rejection checked.
* The existing Q77 cases retain 24 sessions, 444 host steps/restores, 12 contacts and 12 misses, 264 standalone receiver steps/restores, 12 payments/returns, 60 rejects.
* Q76: 1,280 actual steps/restores, 32 starts/returns/HitDefs, 48 sounds, 96 walk ticks, 603,520 visits, 112 rejects. Q75: 1,616 actual checkpoints, 762,752 visits, 912 motion steps, 16 births, 96 rejects.
* No new original-package source products; exact Q73/Q75/Q76/Q77 private products reused. Existing CS8602 warning retained.

Reproduce with prior authorized source products:
```sh
dotnet run -c Release --project tools/Q78/FreezeCheck -- global.json slice.json ids.json motion/Rugal2002.json horizontal.json normal.json contact.json
```
No newly sampled Ikemen, Godot, full Core or O2 historic suite run. No original source archives, generated private products or binaries committed. Main and formal visibility unchanged; five-package whole-role closure remains 0/5.
