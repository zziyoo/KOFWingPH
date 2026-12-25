# R19-B/C Real Import Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Compile an authorized real action through a reusable, fail-closed source pipeline and prove its runtime behavior.

**Architecture:** Parse bounded source expressions into an inert AST, combine trigger groups without losing repeated entries, and retain every source controller in a dependency IR. Lower only supported semantics into existing BattleCore fields; unresolved dependencies prevent complete status. Keep the source ZIP and private controller text out of Git.

**Tech Stack:** Python standard library, existing MugenImporter, .NET 8 BattleCore and Windows Vulkan.

**Spec:** User's R19-B/C and R18-G requirements in this conversation; existing contracts in `docs/R19A_GENERIC_IMPORT.md`.

## Global Constraints

- No character-name/state-number dispatch, source eval, placeholders or silently dropped conditions/controllers.
- Normal attacks 11 frames, specials 5; absent preinput remains disabled.
- Recovery derives from actual restored control, not just animation length.
- Preserve production roster/player files/packages; do not merge main without explicit authorization.
- Reuse worktrees, imports and build caches; no new full performance matrix or package copies.

## Review Focus

- Repeated trigger keys are AND within a group; numbered groups are OR, all gated by triggerall.
- Unknown expressions in an unproven branch stay dependencies; no invented zero values.
- Source `:=`, redirects and expressions never execute arbitrary Python.
- Uncompiled upstream states/controllers must not be counted as complete moves.
- Animation loops, hitpause and source execution order cannot be replaced by a guessed one-shot.

### Task 1: Synchronize and establish current baseline

- [x] Create `codex/r19-b-real-import` in the existing clean importer worktree; merge R18-F only.
- [x] Reuse missing authorized assets and run cumulative core tests, retaining actual counts/logs (4256/4256).

### Task 2: Expression AST and source IR (R19-B)

Files: create `mugen_importer/expressions.py`, `mugen_importer/source_ir.py`; tests `test_expressions.py`, `test_source_ir.py` under `tools/MugenImporter`.

Interfaces: `parse_expression(text) -> Expr`, `evaluate(expr, context) -> Fraction|str`, `trigger_expression(entries) -> Expr`; `build_ir(sources, air) -> dict`.

- [x] Write and run failing precedence, intervals, repeated trigger groups, missing-variable and inert assignment/redirect tests.
- [x] Implement bounded parser/evaluator and a source-location-preserving IR with dependencies and semantic gap categories.
- [x] Test malformed input, budgets, unknown functions, duplicate definitions and source-renumber independence; commit passing implementation (183/183 Python).

### Task 3: Real source lowering and runtime acceptance (R19-C)

Files: add `action_profile.py` and `action_assets.py` using shared source sections/AST and a bounded controller schedule; add real-source acceptance runner and generated fixtures; extend runtime presentation/tests.

- [x] Select the simplest real dependency-closed action from the authorized archive; preserve the original controllers and AIR.
- [x] Add failing source-to-runtime assertions before implementing each supported semantic.
- [x] Lower source conditions, state control, timeline and resources through shared mechanisms; reject unsupported dynamic branches.
- [x] Validate formal loader, real inputs on both seats, hit/guard/whiff when applicable, complete action/control timing and assets.
- [x] Count complete actions, partial states and unsupported dependencies separately; expand representative actions only when semantics are proved; commit evidence summaries.

### Task 4: R18-G and final delivery

Files: independent R18-G branch/docs and Stage32 evidence checks.

- [x] Investigate each of the eight skipped original probes; run extant original evidence or record exact missing paths.
- [x] Recheck candidate resources, move-list/runtime consistency, existing mode/key/pause practice regressions.
- [x] Mark human listening, pixel A/B and feel NOT TESTED unless actually performed.
- [x] Run final cumulative suites, review changes, push independent phase commits, verify remote hashes and record main merge proposal without merging.

## Execution ledger

- Baseline remote main `80861b3`; R18-F `23a79d0`; importer `cbd135d`. R18-P2 excluded.
- User authorized local implementation after cloud entry proved unavailable; no need to request implementation-method confirmation.
- User accepted a complete non-attacking action as the first real-data loop, with explicit action type and scope.

- R19-C achieved one real non-attacking action in the explicit human/neutral profile; attack/air/movement/cancel/helper expansion remains incomplete. See docs/R19C_REAL_ACTION_ACCEPTANCE.md; no full-character acceptance.
- Final source verification: core 4266/4266, Python 204/204, real-action Vulkan 4/4, native audio-channel semantics 1/1. Astra read-only review findings fixed with failing regressions before final rerun.
- R18-G source Vulkan 70/70; original Stage32 audit 13/13 with zero skips. Candidate export/remote-hash checks are recorded separately after completion.

- R18-F/G draft PR: https://github.com/zziyoo/KOFWingPH/pull/1 (head 85d0932); main merge requires the separately requested explicit authorization. Candidate resources 1290/7 and exported Vulkan 2/2 passed, stable package fingerprints unchanged.
- Latest R18-G synchronization e424b88 adds only export-tool --quit and candidate documentation; gameplay, importer and test sources match the freshly tested a11dc2d integration. No additional full importer package was exported.
- R19-B remote 1737abc; R19-C implementation 110a0db; independent branches pushed and remote hashes verified. Remaining representative-action expansion is explicitly incomplete, not accepted as runtime conversion.

- User explicitly approved R18-F/G integration; PR #1 merged as ee001ba. Fresh premerge functional suite 4252/4252; remote merge tree exactly matches verified feature tree. R19 synchronized main with no file changes.
