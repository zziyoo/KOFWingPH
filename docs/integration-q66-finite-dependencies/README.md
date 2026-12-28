# Q66-G — Multi-owner finite target dependencies

Independent candidate from Q65 `5c883fefeadaf2c054ff000c54a216c21ca12421`; does not modify the concurrently developed Q66 root scheduler. This is a new opt-in importer analysis, not a change to the historical registry's executable link gates.

The finite expression interpreter bounds successfully evaluated integer operands without executing their predicates. It preserves both IfElse arms, treats comparisons as booleans, enumerates own posture partitions and native random remainder, and rejects unsupported or over-budget arithmetic. It does **not** collapse RNG consumption, invert triggers, prune unreachable code, or replace an actual runtime evaluator. The dependency inventory preserves distinct namespaces for executing state owner, actor-owned Helper creation, receiver SelfState, borrowed target state, object IDs and animation IDs. Missing or ambiguous states are explicit. A local body number being present is not proof of a valid native or core link.

An additional source-wide writer check proves a conservative invariant for an initially zeroed *own* integer bank, only within a closed authored writer corpus. It reads all definitions before selection, including parent/root writes, explicit range clears, random writers and literal-index assignment ASTs. Dynamic destination, unsupported same-slot writes, unknown controller, load state, or unproved external execution invalidate the proof. Unrelated static destinations do not poison a slot. No bank invariant is inferred for archives with unresolved common code; borrowed/external writers, arbitrary snapshots, or external variable mutation remain out of scope.

## Five original packages

| Owner | Dynamic sites in selected fields | Bounded without bank | Bounded with own-bank proof | Fresh own slots | Local state sites with all candidates present |
|---|---:|---:|---:|---:|---:|
| Terry98 | 100 | 39 | 39 | 17 | 14 |
| CloneZero2000 | 34 | 10 | 11 | 47 | 5 |
| Rugal2002 | 71 | 8 | 31 | 31 | 3 |
| KyoOrochiType | 14 | 8 | 8 | 0 | 6 |
| Krizalid | 6 | 6 | 6 | 0 | 5 |
| **Total** | **225** | **71** | **95** | **95** | **33** |

Rugal's dynamic helper creation ID was previously a first import blocker. All 14 actual sites now have finite numeric candidate sets from the same slot's 5 possible values/5 writer sites under the fresh-own invariant. Actual source expressions were independently enumerated (70 evaluations; each equals the arithmetic oracle and its abstract range). This still does not execute or allocate helpers, evaluate creator triggers, resolve lifetime or ID collisions, or permit external bank mutation. The existing fail-closed registry is unchanged; no new playable characters, runtime links, or whole-role package closure are claimed (**0/5**).

## Verification

Synthetic unit tests 12/12, with first import and later targeted red-to-green cases. Existing Q8 Python 82/82. Exact native source and all five private archive digests checked. Only aggregate counts and pins published; no original source, generated product, or binary. No native engine, Godot or whole BattleCore regression run.

```sh
export PYTHONPATH=tools/MugenImporter:tools/Q8
python3 tools/Q66Graph/test_finite_dependencies.py
python3 tools/Q66Graph/real_finite_dependencies.py --archives "$ARCHIVES" --engine "$IKEMEN" --out "$OUT"
python3 -m unittest discover -s tools/Q8 -p 'test_*.py'
```

Next: use the proven selector AST and bank invariant for dynamic Helper IDs in an actual owner-bound birth/lookup runtime with state and ID distinguished, using an explicit hidden scope; preserve multiple helper instances and independent lifetime under snapshot, and reject unsupported borrowers. Validate the 14 source sites, especially actual dynamic creation in Rugal, before relaxing any registry refusal.
