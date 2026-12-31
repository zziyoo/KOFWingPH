# Q294 live route-fact adapter

The ordered Q293 selector can now derive typed facts from the actual source root, source round, owned AIR and live object inventory rather than a native observation dictionary. Widths are local signed Clsn3 edges. P2 root identity, flat ground and unbound geometry are separate authority flags. Missing integer cells, unknown helper/projectile inventories, unknown widths and undefined AIR elements remain absent and refuse on reached reads. The adapter freezes its input collections before deferred lookup. Enemy root redirects, first-created helper redirects, source ID counts, and the sparse float/int variables remain separate.

`BattleSimulation.ReadStandingSourceRouteFacts` is an **inspection boundary for real committed standing roots**, not a replacement for -1 execution. It verifies source pair identity, standing, control, no active freeze/foreign borrowed state/guard/recovery, and the actual no-projectile host authority, and derives facts from the two runtime roots. It excludes same-tick direction preparation and does not invent AIR/helper inventories. The general post--3/-2 scheduler and positive state transition installation remain unlinked; no general roster admission is granted. The full live adapter accepts explicit AIR/geometry/ownership only from a host that owns those domains.

## Reproduce

Generate the Q293 synthetic fixtures and run LiveCheck:

```
python tools/Q293/fixtures.py "$P/fixture"
dotnet run --project tools/Q294/LiveCheck -- "$P/fixture/bank.json" "$P/fixture/selection.json" "$P/fixture/redirect.json"
```

ActualCheck loads the exact Q271B admitted mixed Zero/Krizalid source products (23 Q105 source products, exchange, sweep, receiver, borrowed and global cue). It consumes only physical inputs from the previously verified native logs, derives all route facts from actual BattleSimulation state, and compares selected target and independent runtime post-step state with native trace. It replays serialized checkpoints and checks wrong-bank refusal. All generated role products and native records stay private. Arguments: products-v2, exchange.json, attack.json, receiver.json, Q293 products directory, Q271 native plain gzip directory, borrow-0.json, borrow-globals.json.

## Verified scope

- Q271A extra: ten native traces, 3,760 matching actual host frames; 1,536 accepted standing contexts, 20/20 selected state matches, zero refusals, 156 restores, 64 wrong-bank rejections.
- Q271B regression: 24 native traces, 9,112 matching actual host frames; 3,248 accepted standing contexts, 24/24 selected state matches, zero refusals, 276 restores, 128 wrong-bank rejections.
- These are two real role banks and both seats, not all five roles or a fully integrated source-state executor. No source archive, native trace, generated body product or binary is published.
