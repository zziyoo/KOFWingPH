# Q396 — root ReversalDef with native own-state transfer

The pinned engine initializes omitted NumHits to 1 in HitDef.reset; its
ReversalDef compiler and bytecode execute the shared HitDef parameters after
the reversal mask. On a real matching reversal, the native collision path
changes P1 state and clears control immediately, and stateChange2 runs the
destination header only after hitpause. Its hit-count update precedes the
normal state header's reset. Preserve the previous explicit zero-count
no-transfer domain.

Admission is deliberately limited to a literal own destination in a bounded
legacy root ReversalDef, a standing normal-physics attack destination with no
ignore-hitpause controllers or hit/contact persistence, and no P2 state
transfer. Real source attack-box overlap and attribute compatibility are still
required. Unknown/unsupported transfers refuse without advancing the round.

The source Kyo light and heavy inputs with Rugal's actual normal attack
exercise both destination states (1305/1310) on both sides. Reversal itself
does not invent damage; the subsequent source HitDef is independently resolved.
Check source ownership, pending time-zero state, 11/13 frozen ticks, native
default count, deferred entry animation/count reset and power, one actual
45-damage follow-up (90 raw against Rugal's defense), eventual standing,
and every logical tick through rollback. A forged pending checkpoint is
rejected. No airborne guarding or third-party assets are introduced.

Compile private banks with Q376/Q380, then:
```
dotnet run --project tools/Q396/Check -- <private-data>
PYTHONPATH=tools/MugenImporter python tools/MugenImporter/tests/test_q396_reversal_transfer.py
```

The original 8 previously blocked single-move Kyo matrix routes now complete
(4 hit, 4 whiff); the remaining 8 unselected Kyo paths are super commands
requiring their actual meter prerequisites. This is not a whole-character
import or new engine/renderer parity test.
