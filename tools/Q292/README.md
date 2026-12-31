# Q292 — shared DEF-bound command recognition

The simple whole-character audit of all five authorized archives still emits **zero admitted moves**: dynamic state -1/global route conditions, source-owned neutral return, and inherited animation are significant remaining boundaries. Reducing a static gap by guessing input semantics would be wrong. This stage instead removes the need for ad hoc per-move physical command clocks and preserves the complete authored command banks as a reusable compiled input product.

`SourceCommandBank` executes original CMD expressions for the verified legacy syntax family: strict and lenient relative directions, diagonals, double-tap expansion, explicit strict-step modifier, press/release/charge/hold, simultaneous AND keys, same-frame directional-to-button ordering, independent overall and step timers, buffering through hitpause/pause end, legacy hold propagation and same-name alias invalidation. Source physical logical A/B/C/X/Y/Z/Start/D/W/M are explicit; they do not silently alias NewKOF normalized attack buttons. Caller owns device mapping and SOCD, supplies facing each frame, and can query active names for the next source route layer. JSON checkpoints retain age counters and every definition's clock. Source parser preserves disabled AI sentinel definitions and optional default engine common.cmd aliases, instead of discarding or remapping them to generic special moves.

## Private reproduction

```sh
cd tools/MugenImporter
python -m mugen_importer "$ARCHIVE" "$PRIVATE/character-bank.json" --engine "$ENGINE" --command-bank
python -m mugen_importer "$ARCHIVE" "$PRIVATE/character-common-bank.json" --engine "$ENGINE" --command-bank --include-common-commands
python -m mugen_importer.combat --archive "$ARCHIVE" --policy "$POLICY" --source-domain "$DOMAIN" --fighter-id Role --visual-id role --output "$PRIVATE/ordinary" --command-bank-engine "$ENGINE" --command-bank-common
Q292_ARCHIVES="$ARCHIVES" Q292_ENGINE="$ENGINE" python -m unittest discover -s tests -p test_command_bank.py
cd ../..
python tools/Q292/native.py --engine "$ENGINE" --banks "$PRIVATE/own-banks" --out "$PRIVATE/native-own"
python tools/Q292/native.py --engine "$ENGINE" --banks "$PRIVATE/common-banks" --out "$PRIVATE/native-common"
python tools/Q292/edges.py --out "$PRIVATE/edges"
python tools/Q292/native.py --engine "$ENGINE" --banks "$PRIVATE/edges" --out "$PRIVATE/native-edges"
dotnet run -c Release --project tools/Q292/CommandCheck -- "$PRIVATE/own-banks" "$PRIVATE/native-own" 473
dotnet run -c Release --project tools/Q292/CommandCheck -- "$PRIVATE/common-banks" "$PRIVATE/native-common" 563
dotnet run -c Release --project tools/Q292/CommandCheck -- "$PRIVATE/edges" "$PRIVATE/native-edges" 23
```

Native comparator: at the exact pinned engine revision, freshly compile its original platform-independent command parser, age buffer, command state and CommandList methods, with only platform logging/input-device stubs (not a complete Ikemen game build or battle). It compares parser structure including legacy transforms, then replays physical tapes including deliberately exercised positive patterns, both facings and facing changes, charge, mixed directions, hitpause and pause buffering. Each frame compares SHA-256 over exact ages, all command prefixes/step timers and buffer times. The test also compares exact active-row sets, alias-name queries and JSON-restored states. All source products are generated from the user's private DEF-selected CMD files; no reference output is a Core input.

| Actual command bank | Own rows | Exercised positive rows | With default common rows | Positive rows with common |
|---|---:|---:|---:|---:|
| Krizalid | 84 | 64 | 102 | 66 |
| Kyo | 98 | 47 | 116 | 49 |
| Rugal | 105 | 54 | 123 | 56 |
| Zero | 98 | 47 | 116 | 49 |
| Terry | 88 | 88 | 106 | 90 |
| Total | 473 | 300 | 563 | 310 |

The remaining original 173 rows are CPU sentinel patterns (153 zero-time and 20 Krizalid repeated directions in one frame), none incorrectly activated in human input evidence. The common configuration adds 80 blank aliases and 10 actual tag-command rows; ordinary combat import emits the same private command-bank data byte-for-byte and marks stateRoutesLinked=false/battleAdmitted=false.

Own bank: 34,197 physical ticks, 3,227,095 exact row-clock comparisons; common configuration: 34,317 ticks, 3,856,153 row-clock comparisons. 2,215 sampled serialized restoration checks across the two actual configurations. Additional 23 synthetic edges run separately (6,137 ticks, 198 restorations). Previous ordinary registry tests and actual Terry, Zero/Krizalid and Kyo/Rugal profile recompilation regressions pass. Command compiler rejects unproved engine source, malformed syntax, unsupported * / OR modes and arbitrary external common files rather than guessing. This is **input recognition**, not native AI, state -1 selection, battle host, map, resource or roster certification. No original assets, raw CMD products, native executable or traces are committed.

Next, feed this shared command bank into a source-authenticated ordered state -1 selector and common action execution for multiple roles, preserving unresolved branches as explicit barriers rather than deleting them.
