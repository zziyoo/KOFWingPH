# Q122 — portable grounded positive-body source product

Exact parent Q121 `f5894ba69edb25d4de68509293aef29b75f8d725`. Q92 already linked six new Krizalid normals as well as the previously shared light-punch entries; Q98/Q105 linked other bounded original special paths. Do not reimplement those paths or imply that this round replaces their native duel evidence.

The remaining Krizalid ground routes in Q92 are 210 (far heavy punch), 231 (near light kick), 240 (far heavy kick), and 440 (crouch heavy kick). Their source mechanisms include consecutive HitDef sites, the second/third site's MoveContact and opponent posture predicates, temporary Width requests, HitBy, and the Trip HitDef. The new opt-in Python compiler consumes the original ordered command-entry trigger groups, original state headers, actual AIR durations, controller parameters and parsed expression trees. It supports the bounded controller grammar rather than encoding behavior by state number. It retains every original collision declaration privately, including the degenerate hurt rectangle, but explicitly does not authorize geometry or execute collision. Unrecognized controller or parameter is rejected; no implicit substitution.

Native default normal-hit getpower/givepower are derived from the pinned `data/common.const` and the float32/truncation order in `char.go`, not guessed from damage or previous Rugal source. Explicit authored power is deliberately outside this product's bounded grammar. Omitted AnimType/air.hitTime fields in the Trip request remain omitted rather than synthesized.

## Executed gates

- 32 local executions (4 new source bodies × both facings × 4 explicitly supplied contact/posture observation grids), 848 serialized-cursor restore comparisons, 52 HitDef requests, 72 Width requests, 78 HitBy requests, 69 refusal tests. No real contact, HitPause, payment or native duel is implied by the observation grid.
- Isolated entry selection checks original near/far predicate (18 inclusive), rejects selected original routes outside the product instead of silently choosing a different body. Exact sequence of reached effects and terminal ChangeState requests verified. A mutated returned request cannot modify future execution.
- Same compiler/evaluator also executes the five previously supported original single-hit controls 211, 230, 241, 410, 430. They are portability controls, not new runtime coverage.
- Go probe directly extracts pinned `Animation.AnimTime` and `Animation.AnimElemTime`, comparing 106 action-clock cases and 1,083 exact values. This is native clock evidence, not a native combat recording.
- Existing expression (16), source IR (4), State200 (14) Python tests passed, 34 total. Full Core/O2/native duel not run; no BattleCore code changed.
- Private four-body product SHA-256 `9c7ad3c08dab83ac0fa0938d1af56054ef44266b8253fbad945bebdd7521365c`. Repeated generation identical.

## Run

Using the authorized local Krizalid archive and matching native source tree; common.const from the pinned native edition has SHA-256 `bc05f649e5403c28754ad06880c2cae18ba7354063e02f3d1e2b1234c48b5081`.

```sh
python tools/Q122/check.py "$PRIVATE_KRIZ" "$PINNED_ENGINE" "$PINNED_CONST" /tmp/q122-bank.json
python tools/Q122/native_clock.py /tmp/q122-bank.json "$PINNED_ENGINE" "$PINNED_GO"
cd tools/MugenImporter
for t in test_expressions.py test_source_ir.py test_state200.py; do
  python -m unittest discover -s tests -p "$t" || exit
done
```

The product issues **local requests only**. No negative-state scheduler, actual physical movement, Width application, active HitBy filtering, actual overlap, target epoch, damage, guard, HitPause, receiver recovery, host continuation, role generation, dependency closure or final link is added. Five-role whole import remains 0/5. Next bind an explicitly pinned product to the existing shared mixed host, including actual observation/ownership and scheduled activation. No original archive, product, source body, geometry or raw trace is committed.
