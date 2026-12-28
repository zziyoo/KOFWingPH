# Q79 — source attacker and receiver return to neutral

Base Q78 e60e2aba. New explicit private Krizalid owned State 0 proof and tagged Q79/C/ActualRugalReturn checkpoint. Q75–Q78 existing entry modes and their prior boundaries remain unchanged. No default behaviors or formal roster are changed.

Krizalid does not use the public State 0 for this route: its own source CNS defines four controllers (ChangeAnim, VelSet Y, VelSet X, death transfer). The new product compiles that exact owner body, all trigger groups and source animation 0 durations. It executes actual neutral body in the receiver's return tick, so the receiver changes from actual 5001 reaction to animation 0 with Time/AIR 1. The source-owned idle cursor continues with its actual 164-tick animation, still a quiet stationary receiver with no full global-state scheduler.

After the receiver terminal frame, the Rugal target relation is released at the next root phase, matching native actionUpdate/next actionPrepare removal. Root reads NumTarget=0; authored -2 resets fvar20 to 1, peer hit-time observation returns to -1 and its life/power remain paid. Attacker still runs actual State 200 Time 19 and 20, then the actual State 0 return body and AIR on the terminal tick. MoveHit age remains active until that transfer, then clears; both actors are standing while the root can execute its actual source walking and stopping. The source global bank, power HUD, once-only hit receipt and receiver recovery origin are preserved through all subsequent snapshots. No new attack edge after this paid hit is admitted yet; explicit bounded idle/stand/walk, no invented second hit, guard, wall push, native round/KO or complete second root.

## Results

* 24 sessions, 1,584 actual BattleSimulation steps and byte-exact checkpoint re-executions, 24 source contacts and payments, 24 authentic receiver returns and 24 attacker returns, 432 subsequent input-driven walk ticks, 48 rejected second attacks or tampered idle histories. Both seats, two seeds, three contact gaps, two palettes. Source RNG, exact peer idle clock, target release scaling, actual own motion/friction/position, unchanged paid life and power, no duplicate events checked.
* Q78: 696 actual host steps/restores, 24 contacts/payments/receiver returns, 240 frozen and 288 active recovery ticks, 72 rejects. Q77: 444 host steps/restores, 12 contacts/12 misses, 264 standalone receiver steps, 60 rejects.
* Q76: 1,280 actual host steps/restores, 32 starts/returns and HitDef requests; Q75: 1,616 actual host checkpoints. No legacy admission was widened.
* Three byte-identical private peer products (default, PYTHONHASHSEED 11 and 29): SHA256 6807901713acb3a0b6a320c88018c8d76deafc0dd25dc051a4d582c04e17fc09. Existing CS8602 retained.

Reproduce from the pinned private sources and prior Q75–Q78 products:

```sh
export PYTHONPATH=tools/MugenImporter:tools/Q8
python3 tools/Q79/peer_neutral.py --archives "$ARCHIVES" --engine "$ENGINE" --out peer.json
dotnet run -c Release --project tools/Q79/ReturnCheck -- global.json slice.json ids.json motion/Rugal2002.json horizontal.json normal.json contact.json peer.json
```

No native live engine, Godot/audio rendering, full Core or O2 historic test run in this round. Private archive, source products and binaries not committed. Full five-package whole-character closure remains 0/5. Next: a bounded repeated contact history using actual attacker power and receiver remaining life through a second human command and acquisition, then a shared two-active-owner scheduler.
