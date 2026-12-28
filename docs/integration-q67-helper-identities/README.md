# Q67-G — Actual dynamic Helper ID evaluation and owned identity lifetime

Independent candidate from Q66-G `e9d9534e1606f4985f1d43f03972f2f1d1bae8af`, keeping the concurrently developed CloneZero root branch independent. The private product comes from the exact authorized Rugal archive using the Q66-G fresh/own variable invariant. The pinned native source has separate Helper ID, runtime character ID, and target state; live lookup filters owner and creation order and skips DestroySelf in the same frame. NumHelper and Helper lookup use ID <= 0 as wildcard, unlike exact nonnegative identity comparison. The local bounded allocator does not implement native capacity defaults or pool slot reuse.

## Actual-source product

All 14 genuine dynamic Helper creation ID operands are compiled from their ASTs, with unique source site hashes, authored target state numbers (12 distinct targets), literal state owner availability, trigger hashes, five admissible bank values, and a separately derived finite candidate range. All 14 predicates are parseable, but predicate evaluation/selection is **not** claimed. Source trigger hash is bound; no root global execution is implied. Private product SHA-256: `3965b8d81b9c4eed5209dcd96db6c062e99d8439d85312216ead84018b09d352`. Three hash-seed regenerations were byte-identical; two bad source input rejections. Do not commit the product or original inputs.

## Execution boundary

The opt-in Core identity component evaluates exact ASTs at a caller-selected creator event, validates the creator state, stable root and seat, finite own-bank value and source identity range, then latches the ID, site, birth bank and target state into an independent monotonic instance ID. A later change in the creator bank cannot rewrite an existing ID. Multiple matching source IDs remain distinct; owner-isolated, creation-order indexed lookup and same-frame retirement are implemented. Missing, foreign, capacity-exhausted, misidentified, forged and out-of-domain calls are rejected. JSON snapshots validate all live records against their exact source sites and birth-bank receipts.

This is **identity-only runtime**, not an actual Helper state execution or an alteration to SourceObjectPlan/BattleSimulation. The selected creator event must be provided by a future actual source scheduler, and the own-bank writes must be authoritatively executed. Helper body, command/global scheduling, position, pause, parent writes, actual rendering/physics/collision, native frame-by-frame sampling and linked role are not claimed. The existing literal gate stays closed; no visibility change; actual whole packages **0/5**.

## Verification

- Python exact source regeneration and 14 source selectors; two rejected source input cases.
- C# red unimplemented entry to green actual AST identity runtime.
- 140 source-site/bank/seat cases, 700 births, 560 retirements, 2,100 serialized restores, 1,400 lookup/count/identity checks, 847 rejection cases. Additional 128-instance capacity fill and owner count checks. Rebirth serial not reused, prior receipts retain exact IDs, same-frame destroyed identities immediately unavailable.
- Q66-G 12/12 unit tests and Q8 82/82 regression.
- Release Core compiles, existing CS8602 warning; no full suite, Godot, or actual native engine run.

```sh
export PYTHONPATH=tools/MugenImporter:tools/Q8
python3 tools/Q67/dynamic_helper_ids.py --archives "$ARCHIVES" --engine "$IKEMEN" --out "$PRIVATE_PRODUCT"
python3 tools/Q67/test_dynamic_helper_ids.py --archives "$ARCHIVES" --engine "$IKEMEN"
dotnet run --project tools/Q67/IdentityCheck -c Release -- "$PRIVATE_PRODUCT"
python3 tools/Q66Graph/test_finite_dependencies.py
python3 -m unittest discover -s tools/Q8 -p 'test_*.py'
```

Next: link one actual source creator plus its authored helper body (prefer the dynamic global creator entering 10000 with DestroySelf and two ParentVarSet sites), first proving fresh-own bank initialization and exact firing, then same-frame child queue, writeback, and dismissal. Use the existing battle object host when all relevant controller/clock constraints are proven instead of introducing a replacement combat system.
