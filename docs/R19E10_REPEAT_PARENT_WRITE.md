# R19-E10: bounded late ParentVarSet on an independently clocked direct Helper

## Baseline and scope

Parent: `4c1a03950add2221ea124b850ae15645b4483e27` (E9, complete CI #106). E10 is an optional source-compiler and wire admission extension only. It does not add an unrestricted source interpreter, change the default fighter data, change the public roster, or certify an entire imported character.

The exact opt-in is `repeatOwnedRootParentWrite: true`, with schemaVersion 2 and all three prior true own-minus-three/repeat/clock markers. The E9 single direct, stationary, inputless normal -2 Helper, positive literal ID, mandatory owned NumHelper(id)=0 gate, and explicit pause budgets remain mandatory.

Only ParentVarSet with a signed literal integer value is admitted. Its actual parent must be the exact same-seat root, the destination must be a declared, independently root-written integer slot, and each of its global writers must be a literal VarSet. The interval is the union of native initial zero and those authored literal stores; the Helper cannot widen it. Root copy sources and destinations, root VarAdd targets, dynamic values, parent reads, parent adds, floats, other actors, nested births, and body ignorehitpause remain blocked. The only admitted ParentVarSet conditions in this stage are literal true and literal Time=n inside the already proved body, with persistence 0/1. Parent writes after a retirement controller are blocked pending a separate native order proof. The source and C# gates enforce the same restricted authority; C# verifies the readers' asserted root intervals and rejects a checkpoint outside the proved interval before advancing it.

No timing or ownership path was replaced. The existing SourceControllerProgram.AdvanceObjectLogic dispatches ParentVarSet to SourceObjectPlan.WriteParent; a direct instance writes the copied late bank selected by its OwnerSeat, not the earlier global view, a same-index local variable, or an opponent bank.

## Pinned source evidence

The pinned Ikemen-GO source is commit `5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0`.

- [char.go, lines 5196–5218](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/char.go#L5196-L5218): parent resolution uses the exact parent ID, not a search by helper type or source ID.
- [char.go, lines 8307–8355](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/char.go#L8307-L8355): distinct local/parent assignment types and direct integer assignment. Blob `82c17cfd35a9a404979b97f0aa708b10a441e837`.
- [bytecode.go, lines 10307–10337](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/bytecode.go#L10307-L10337): the executing controller evaluates its operands and chooses the parent destination. Blob `f8e6981c11a59f191220192473ba185c3e5bb9f1`.
- [char.go, lines 13948–14027](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/char.go#L13948-L14027): priority of ordinary roots over idle Helpers and same-tick newborn insertion. The E7–E9 ordering and pause proofs remain in force.

This is source-grounded interpretation plus actual NewKOF execution of original fixtures, not a new native replay claim. A static inventory of the earlier three same-ID bodies in the authorized corpus found 16 ParentVarSet rows with literal values: Terry has three constant predicates and one redirected conditional in body 40000, and ten local-variable predicate candidates in body 9900; CloneZero body 30000 has two redirected/compound predicates with ignorehitpause=1. The predicate classification is lexical; the source-level applicability of each full body remains blocked by other dependencies. These are useful next candidates, not 16 imported controllers or a completed fighter.

## Original regression

The fixture writes root var(36) to 0/7 by authored -3 stores, observes it separately in -3 and -2, and checks it in an actual CMD route and root HitDef. The own helper's local var(36) is 3; two distinct late parent stores publish 5 on Time=0 and 2 on Time=2. The observed sequence (frame labels are the input frame before the commit):

| Input frame | Before late helper | Actual late write | Root observations |
|---|---:|---:|---|
| 4, newborn | 7 | 5 | -3/-2 do not see 5; real command selects State410 |
| 5 | 5 | none | both observe 5 |
| 6 | 5 | 2 | both still observe 5 |
| 7, retire | 2 | none | both see not-5; helper removed |
| 8, newborn | 2 | 5 | real HitDef reads old 2, deals 3, not 6 |

The real close-range attack, both seats, both signed directions, dual equal source IDs with different owner-specific published values, and serialized checkpoint replays are exercised. Signed root range [-7,0] yields -5/-2 (not a clamped or absolute value). Unconditional persistence 0 and 1 are distinguished, including the publication on the final retirement tick before DestroySelf. Ordinary root hitstop freezes the root scan but not the independent idle helper; granted scripted pause credit permits a late write while the root is frozen. Exhausted credit holds the helper clock. Lethal real HitDef on the next birth frame discards the late spawn/write at verdict; the earlier committed parent integer remains. Round transitions retain or reset authored cells according to IntPersistIndex, while always clearing old Helper identities. Forged root intervals, copy source/destination, dynamic/add/undeclared writes, disallowed conditions/controller order, missing marker, and invalid checkpoint values reject.

## Verification

- Red compiler: exact E9 rejects the new source marker. Red C# wire: exact E9 rejects unsupported field. Source and wire negative cross-phase examples (post-retirement store and unproved dynamic parent predicate) were independently observed red before the final guard fixes.
- Final focused cloud C# suite: **213 passed / 0 failed / 0 skipped** (36 new E10 cases), including E3–E9/F54 compatibility. Existing CS8602 warning unchanged. Full CI is requested separately; this sparse run is not the entire BattleCore suite.
- Final selected Python suite: **44 passed / 0 failed** (5 new E10 test methods, with positive/negative subcases).
- Exact E9 reconstruction verified all 276 production non-UID source blobs. Rebuilt actual E9 and E10 and compared 111 P1/P2/dual, independent-clock checkpoint hash rows byte-for-byte. Locked digest:
  `7dc9a841309f6d973dd7465fda2ead55c77d3de7fb6aa93a3fe594780beae27d`.
- All five previously authorized ZIPs and full member inventories were verified (41/45/43/61/41 members). [Standard](r19-e10-five-case/standard-receipt.json), [ordered](r19-e10-five-case/ordered-receipt.json) and [neutral](r19-e10-five-case/neutral-receipt.json) matrices rerun with final compiler fingerprint `2f258401be28276fe7475ead6fca7398421f6a977dcc3964cf6301e8ddb908e2`. All 14 case rows, totals and common gap layers exactly match E9. Compiler receipt scope is registered-source-compile-only. Fully linked, runtime verified and release accepted cases all remain **0**.

No private archive bytes, extracted media, original code corpus, private file names or local paths are included. The independent CloneZero branch, main, release package and public roster are not part of this change.

## Next bounded work

Prove conditional ParentVarSet with only helper-owned, interval-proved integer predicates (Terry body 9900 lexical inventory has ten candidates); or independently prove native state header defaults if required by the next real corpus. Keep foreign/parent read, nested, movement, inherited input, global copy, and body hitpause semantics isolated until demonstrated. A successful synthetic fixture and unchanged five-case matrix are not grounds for claiming whole-character conversion.
