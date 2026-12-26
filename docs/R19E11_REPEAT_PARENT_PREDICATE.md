# R19E11 — local conditional direct-owner ParentVarSet

Baseline: E10 `5971bdb44555d0a5b759fc7c6be2829d0d5b2d8c` (CI #107 all three jobs passed). This is an explicitly opted-in local semantic increment on the experimental lane, not a complete source character import.

## Source evidence and scope

The pinned Ikemen-GO revision is `5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0`.

- `bytecode.go` blob `f8e6981c11a59f191220192473ba185c3e5bb9f1`, lines 2739–2740: integer variable lookup on the executing actor; lines 1337–1348: nonzero is true, including negative integers; lines 1894–1915: integer equality; lines 5189–5215: predicate evaluation precedes each controller in its actual order.
- `char.go` blob `82c17cfd35a9a404979b97f0aa708b10a441e837`, lines 8253–8265: own integer cells with native zero on an absent value. E10 parent identity and write anchors remain unchanged (5196–5218, 8307–8354).
- `compiler.go` blob `d83faf938e32869c1da03ee37be7405e14140a58`, lines 5969–6049 distinguish logical and bitwise operations; 7400–7460 combine triggerall and same-number triggers by AND, numbered groups by OR.

Static inspection of the authorized DEF-referenced Terry98 state 9900 finds ten ParentVarSet controllers with literal values: eight local literal equality combined with bare owned-variable truthiness, two local literal equality alone. This evidence does not close the helper body: other controllers include local conditional stores, random writes, movement/turn, presentation, state transition and header-axis requirements. No proprietary script text or assets are included.

## Contract

Schema 2 `repeatOwnedRootParentPredicate: true` requires the explicit E10 marker and its complete E7–E9 ancestor contract. Only the one direct, inputless, stationary, independently clocked repeating owned helper may use it. Parent values remain signed integer literals in the pre-proved independent root interval. ParentVarAdd, root-copy participation, out-of-range stores, body ignorehitpause, parent/root/foreign reads, dynamic selectors, and post-terminal stores remain rejected.

The raw source predicate (before any constant folding) permits literal boolean 0/1, truthiness of a canonical declared own integer cell 0–59, local cell equality/inequality versus signed literal int32, bounded Time=n, and pure AND/OR/NOT, including triggerall and numbered groups. No arithmetic, floats, bitwise operators, random, assignment, generic global queries or undeclared cells. Both source and loaded wire predicate are checked; a short-circuited branch cannot conceal an unsupported expression. Existing evaluator, independent clocks, exact parent publication, root intervals, reader bounds and snapshot validation are reused without modification. Older plans without the marker retain E10's narrow clock predicate.

## Verification

- Test-first source compile rejected the unsupported marker; test-first C# P1/P2 loader rejected the unsupported field. After implementation both passed. A deliberate isolated mutation removing raw AST validation admitted fourteen invalid predicates inside dead trigger groups; restoring the guard makes all fail closed.
- The original fixture uses same-index root/local cells: root var36 starts at 7, helper var36=3, local var30=-2 then 0 on time 2. On birth the grouped local predicate publishes 5 late; the root -3/-2 and real CMD see old 7. The next root observation sees 5; the helper reads its earlier same-pass zero store and publishes 2 at time 2. Retirement and rebirth retain existing order; a real HitDef at next birth uses previous 2 for damage 3 before late 5 is published.
- C# covers alternate true numbered group, a false group with unchanged root, nonzero signed truthiness, persistence 0/1, both seats, distinct same-ID seat-local predicates, independent pause and owner hitstop, real command and HitDef, checkpoint replay each step, rebirth, and malformed wire predicates. Python covers marker dependencies, local signed comparison, persistence, raw malformed/dead expressions including undeclared/padded/dynamic/float/bitwise/arithmetic/redirect/random/assignment, unsupported comparisons and clock outside lifetime.
- Rebuilt exact E10 and compared all 111 serialized checkpoint hash rows (P1, P2, both; 37 steps each with real inputs and paused variation) byte-for-byte against E11. Locked SHA-256: `852b9a2c3e037c311999d3fcb5b326cca3838d081be1486940b9a0f0fedafa7c`.
- Focused cloud core: **243 passed / 0 failed / 0 skipped** (30 new); selected Python: **49 passed / 0 failed / 0 skipped** (5 new tests with parameterized subcases). Existing nullable CS8602 warning unchanged. Full historical/core/presentation CI remains to be verified for this exact commit; no Windows run.
- All five authorized archive hashes and 41/45/43/61/41 member inventories verified. All 14 standard/ordered/neutral compile case rows, totals, common gap layers equal E10 exactly. Compiler fingerprint `8e5d58fc3c977d9a01d4c73160b0df40a509043ea3edf871b9e50443f87d4783`. Receipts are compile-only: whole linked, runtime verified and release accepted remain zero. Compare `docs/r19-e11-five-case/` to E10; absolute manifest hashes differ by workspace.

The next stage must still prove the other local state/controller capabilities independently; none is silently synthesized. No roster, main, DS lane, official build, private archives, binary or material changes.
