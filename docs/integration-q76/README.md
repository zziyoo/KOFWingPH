# Q76 — source Rugal normal entry, whiff, recovery in BattleSimulation

Base Q75 32ceed1f. Opt-in optional fourth source body product; old Q75 snapshot discriminator and omitted default fields remain supported. Q76/C/ActualRugalNormal identifies the extended host. One Rugal active owner against a fixed quiet Rugal or Krizalid anchor, not full fighters.

The compiler obtains the actual CMD x / holdx definitions (1 tick), the -1 transfer target for ordinal 36, State 200 header and all four controllers, its seven AIR elements and actual attack boxes, and the peers' source standing hurtbox extent and body front widths. The existing Q73 predicate is evaluated in order. Once its actual far route reaches ordinal 36, the negative list terminates (452 sites visited that tick), applies the authored attack header and runs the positive body, then the Q68 helper. The new body evaluates the actual random sound gate before the time condition on every active tick including recovery, executes the single authored HitDef at AnimElem 4 offset 1, and consumes its HitSound random draw on the same shared RNG stream. Damage, get/give power and selected sound sample are source-derived receipts. All static HitDef parameters are preserved in the private product, but there is no real hit/guard settlement. The HitDef receipt is latched through the whiff, cleared on actual return to State 0, and checked against the finite admitted payload and clocks. Positive ChangeState executes the existing owned State 0 body in the same tick including its real ChangeAnim. No synthetic contact or sound playback.

The source-facing body gap is used for the far condition, but admission also requires a strict no-overlap horizontal envelope from the authored attack and all standing peer hurtboxes. Thus no boundary or near-route equivalence is claimed. Attack from walking, repeated edges during attack, simultaneous direction plus button, near contact, other normal/special/throw routes and arbitrary latch/RNG states are rejected. No real contact, avatar visibility, actual intro or win is added.

## Results

* 16 combinations, 1,280 real BattleSimulation steps and byte-exact checkpoint restores, 32 State 200 starts/returns/HitDef activation receipts, 48 sound requests, 96 walking ticks between attacks, 603,520 negative-controller visits, 112 rejected cases. No damage or false contact. Both seats, two seeds, two source peers, palettes 1 and 11. Independent Park-Miller, damage arithmetic and AIR/time assertions.
* Q75: 1,616 real BattleSimulation steps/restores, 762,752 visits, 912 motion ticks, 16 births, 96 rejects.
* Q73: 640 steps/restores, 302,080 visits, 1,920 RNG draws, 32 births, 640 diagnostics, 128 rejects.
* Q65: 5,520 steps/restores, 92 requests, 18 rejects.
* Normal private product regenerated under default/11/29 Python hash seeds byte-identical SHA256 28cc347919f0dd19e48b694cb1a91c4587ede211a0587598d5a9a0fb54a43c51. Existing CS8602 compile warning only.

Reproduce using Q75 private inputs and pinned engine, plus:
```sh
export PYTHONPATH=tools/MugenImporter:tools/Q8
python3 tools/Q76/normal.py --archives "$ARCHIVES" --out normal.json
dotnet run -c Release --project tools/Q76/NormalCheck -- global.json slice.json ids.json motion/Rugal2002.json horizontal.json normal.json
```
No native Ikemen, Godot visuals/audio, full Core or O2 historical replay exercised in Q76. No original packages or private generated products/binaries committed. Full five-package closure remains 0/5. Next: actual Rugal and Krizalid target receiving bodies, geometry, contact timing, hit/guard payment and recovery; only then widen the no-contact boundary.
