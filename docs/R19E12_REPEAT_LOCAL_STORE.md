# R19E12 — conditional literal stores in an independently owned helper

Baseline E11 `74a4fe9dc63775e506aa6f6142d0cdad15114b41` (CI #108 three jobs passed). This is a narrow opt-in runtime and compiler increment; no complete original character is claimed.

## Source evidence

Pinned Ikemen-GO `5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0`:
- `char.go` blob `82c17cfd35a9a404979b97f0aa708b10a441e837` lines 8253–8265 own integer lookup defaults to zero; 8307–8335 own VarSet (scType=0 and varType=0) targets the executing actor, not its parent; 8347–8354 exact native integer write.
- `bytecode.go` blob `f8e6981c11a59f191220192473ba185c3e5bb9f1` lines 10307–10337 evaluates authored index/value then executes VarSet; 5189–5215 evaluates each controller's predicate first; the E11 truthiness, equality and trigger-group evidence remains applicable.
- Read-only AST inventory of the authorized executable Terry98 body 9900: 28 VarSet (21 literal, 7 dynamic); 16 literal rows with pure E11 predicates and a closed subset of 14 literal-store-owned cells, including 15 conditional rows and one unconditional. This count does not claim the whole body is converted. Other controllers, 8 dynamic VarRandom ranges, external life/team predicates, presentation and state transfers remain blocked.

## Contract

`repeatOwnedLocalPredicateStore: true` is schema 2 and requires the complete E11/E10/E9/E8/E7 marker chain. Only the single direct, inputless, independent neutral owner helper can use it. Canonical literal integer destination, literal signed value (source authoring uses the existing bounded integer literal parser), persistence 0/1, ordinary body clock, and raw E11 pure local predicate. The native bank begins at zero even for a cell whose sole writer is conditional and never fires. Every declared cell must have a real authored local literal writer; no arbitrary initial values. Whole raw AST checked before folding, independently checked lowered wire. Same-tick source order remains exact. E12 opted body does not allow VarAdd or other competing writers, dynamic operands, float/random/assignment, external reads, padded or out-of-range cells, post-retirement stores, or body ignorehitpause. Older plans remain unchanged.

Existing program execution and scheduler are reused. In E12 only, checkpoint local values must equal the literal of the latest fired local VarSet, ties by later source order; if none fired, zero. Life/clock/identity and existing parent interval guards are unchanged. This is a value-versus-firing-history consistency check, not a full replay proof of every possible forged history.

## Verification

- Test-first compiler and C# loaded wire both failed on the absent marker; green after implementation. Four checkpoint mutants (older same-tick literal, unwritten conditional cell, future writer's value and out-of-domain value) were accepted when the new guard was temporarily removed; all four reject after restoring it.
- Original fixture: root var36=7, helper own var36=0. Pre-write ParentVarSet sees own zero and writes 4; successive local conditional literal writes set -1 then -3, later same-pass parent predicate reads -3 and publishes 5. The real root -3/-2/CMD still see old 7. At time2 a grouped conditional sets own var30=2, a later store reads this and writes own var36=2, parent publishes 2. A never-fired var35 remains zero. A false group retains prior value, alternate OR group executes, actual persistence 0/1 changes the final read before retirement. Real root HitDef at next birth reads old 2 for damage 3 before late 5.
- Covers both seats, same SourceID isolated seats, independent pause budgets and owner hitstop, exact same-frame ordering and re-birth, snapshot replay each step, forged input marker/grammar/bank/value and writer lifetime, and unchanged old scope acceptance. Rebuilt exact E11 and generated 111 checkpoint hash rows (three 37-step scenarios, true E11 local predicate, both seats/dual and pause variation); E12 bytes identical, locked digest `985c3390ea26c6bf07f4e636ea0931329cef931bd8167ab97d46ea2399144cfa`.
- Focused cloud core **277 passed / 0 failed / 0 skipped** (+34); selected Python **54 passed / 0 failed / 0 skipped** (+5 parameterized methods). Existing nullable CS8602 unchanged. Full CI for exact new commit pending; no Windows run.
- All five authorized archives exact hashes and verified 41/45/43/61/41 members; 14 standard/ordered/neutral compile rows, totals and common gap layers identical to E11. Compiler SHA-256 `dc997d72a24b27fbd953a4837fc9836fc67f59941ffb54948b09489ea1b2bde2`; whole linked/runtime verified/release accepted all zero. Only redacted compile receipts in docs/r19-e12-five-case; manifest hashes differ by workspace.

No main, official package, roster, DS branch, private archive, engine binary or original material changes.
