# Q291 — one source session, including the actual guarded return

The ordinary bound-capture importer now has an optional six-file v4 product (`--include-guard`). The existing multi-role admission facade exposes a separately typed `LoadPartialBoundSession` entry, which validates ordered source banks, exact manifest, inventory, individual member hashes, and explicit non-roster/non-battle scope. It loads v3 and v4; v1/v2 remain unchanged. A single serializable session cursor accepts physical input, derives the capture root from the neutral origin, authenticates the capture interruption, and advances the receiver-owned fall without external observations at phase boundaries. It rejects mixed phase shapes, tampered receipts and new input after capture. This is a partial source runtime, not formal whole-role admission.

The new receiver branch compiles original authored standing walk/guard/guard-hit/guard-return controller sequences and actual AIR boxes. It uses source back speed, guard distance, original chip, hitshake and slide defaults, and the receiver's source global NotHitBy clause for guard states 130–154. Crucially, the second strike overlaps but has the source special-throw attribute covered by that authored mask, so it cannot capture the guarding receiver. The same runtime computes the first contact, chip (3 under original root multipliers), retreat, guard start/hold, hitshake, slide and both controls returning; it refuses unsupported input switching and non-standing guard rather than faking the neutral result.

## Reproduction with private inputs

```sh
cd tools/MugenImporter
python -m mugen_importer "$KYO" "$PRIVATE/guarded" --bound-capture 1410 1415 1420 --receiver-archive "$RUGAL" --engine "$ENGINE" --include-guard
Q288_ARCHIVES="$ARCHIVES" Q288_ENGINE="$ENGINE" python -m unittest discover -s tests -p test_bound_capture_package.py
Q287_ARCHIVES="$ARCHIVES" Q287_ENGINE="$ENGINE" Q283_ARCHIVE="$TERRY" Q283_ENGINE="$ENGINE" python -m unittest discover -s tests -p '*admitted_route.py'
cd ../..
LD_LIBRARY_PATH="$LIBS" python tools/Q288/native_capture.py --capture "$NATIVE_HOST" --out "$PRIVATE/fresh"
LD_LIBRARY_PATH="$LIBS" python tools/Q291/native_guard.py --build "$NATIVE_HOST" --tapes "$PRIVATE/fresh" --out "$PRIVATE/guard-wide"
dotnet run -c Release --project tools/Q291/SessionCheck -- "$PRIVATE/guarded" "$Q290_V3_PACKAGE" "$PRIVATE/fresh" "$Q290_HIT_VARIANTS" "$PRIVATE/guard-wide"
```

Original native binary reused at the pinned engine revision, not newly compiled. Twenty fresh/frozen original traces (13,840 native frames) equal Q290 after normalization; 20 newly varied guard tapes (13,876 native frames) cover both seats, neutral gaps 40/70/100/130, shorter/longer down hold, releasing back before A and delayed A. The 18 prior varied hit tapes (12,500 native frames) are also rerun in Core. 58 unified sessions: 34 complete capture/owned-wake, 24 complete guarded return; 10,068 exact step/restoration ticks, including native controller state, binary32 motion, chip, pause, guard clock and throw immunity, borrowed and receiver state ownership and wake masks. Both controls are compared at the guard return. Neutral v3 and v4 cursors are equal apart from the manifest ID. Wrong bank, wrong file digest, extra package file, forged entry and interruption, unsupported guarded input and continuation after terminal rejected. Existing actual Terry and Zero/Krizalid certified packages recompile through their existing registry.

Guard product SHA-256: `cf3ed68c890b6a4c0e13b234044cddb21c498295909cd55ef25b0c23292a046b`. V4 manifest SHA-256: `4dfafb690a21f6239fdf777e1cf0572c4f74345b980e56140bc9eb594d06fd78`. Existing four source products unchanged. Root scope is centered, fixed stage, controlled physical command, receiver neutral or held back throughout. Arbitrary opposing actions, alternative cancels, changing guard height or direction, power, arbitrary state -1 priorities and global modifiers, full battle host and roster remain outside the verified contract. Only source files are committed; all private original archives, generated products and traces stay private.

Next: broaden structurally compiled controller capabilities and make ordinary role import less dependent on exact per-route profiles across all five actual source banks, rather than another small Kyo-only proof.
