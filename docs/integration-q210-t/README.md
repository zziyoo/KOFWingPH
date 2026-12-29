# Q210-T — authored down/getup with direct native system-variable evidence

Parent Q208-T `8e5be6d1171e72715fb51bcb39f12f46d0b23bd9`. This source-owned slice continues 5101→5110 second contact to the original 5110 down and 5120 getup bodies and the actual state-0 control request. It includes original sysvar writes, ordered controller AST, same-tick nested state execution, deferred destination move type, finite/infinite AIR, per-entry `persistent=0`, local motion, control and source requests for invulnerability, palette, effect, fall damage and sound. The latter are controller receipts, not production collision or visual/audio effect integration. The source guard/attack common scheduler and standing body after final request remain separate.

## Direct verification of the previously unobserved sysvars

The previous native observer did not directly expose sysvar 0/1/2. The exact Q198 observation-only file (`baa715e0bfddb0113a8245a59bbd951d6d8ebaa3cc445ac166c68028319925a2`) was extended in two isolated original-engine copies to read three entries from `c.cnssysvar`. The source gameplay and existing native observation order were unchanged. The new exact observer SHA-256 is `7eb6e8061cca3031ae9646f136027b5173768d72e854305d709e887d87250215`. Two independently compiled instrumented binaries have SHA-256 `4ab92188700e31e7d8aae821b6c1816cd6f078f9a7d3c69d8eda28bf0df97495` and `919953ba5cd687a72e6cf50d2824c95e352893d07b6ec695ebc6a5d1190f52fd`. Both runs agree exactly. Removing only the added observation recreates every original Q198 observation for these four routes: 115,060 unchanged Q182 rows, 49,776 direct sysvar samples; BIRTH rows also unchanged. No new native state injection or copied future state into the model.

Actual example 0-b-near:
- Tick 435 initial second landing enters 5110 with sysvars `[0,8,0]`, executes source impact assignment and counter increment to `[0,2,1]`.
- Tick 438 source `persistent=0` animation change enters the held 5110 AIR; the once-only controller must not execute again on the same state entry.
- Tick 447 at counter 12, 5110 immediately requests 5120, whose own source condition requests 5110 again in the **same host tick**. The second 5110 body does not reset sysvar2; it increments to 13, resets impact sysvar1 to 0, and its own entry-local persistence allows the animation change again. All three native bodies and both transfers are separately observed.
- Tick 448 at counter 13, original 5110 calls 5120 again; its guard no longer requests 5110. Source getup AIR completes at Time 25 on tick 473. The original source subsequently requests state 0 with control true (the actual nested standing body is not invented by this model).

Source-private product SHA-256 `a5053b43bbe98b5c15004565500ad5ca02f5846064afc8450f983b8a3224f8d5`; projection SHA-256 `e421e1567868fa8c649ec5593bb2fa94596a0c7e3ed6d585d4768b86e24aed4d` linked to exact Q208 projection `7ddbf4a309dd0154f13fa6749fa64da4c099917a3b0053c5e0d1f0df99dcd2a4`. Four native routes, 156 consecutive host ticks/156 cursor restores, 168 ordered body executions, four triple-body ticks, four actual standing returns; 8,192 comparisons including bit-exact motion, raw observed sysvars, previous/move/control, animation clocks, ordered controller sites and transfer order. No source-local RNG. Only the quiet, alive, non-immediate-getup path with the proved incoming sysvars is admitted; no claim about KO, fast recovery, interrupted/air defense, actual throw invulnerability or full global source execution.

## Private reproduction

On separate copies of the already prepared Q198 native sources, apply the pinned read-only observer extension. Compile original engine tests (Go 1.27, `go test -vet=off -c -o Q210.test ./src`, inherited original native dependencies and toolchain; original Go vet reports nonconstant format strings). Run the same original tests using the same package DEF for SUBJECT and CONTROL, SLOT=1, SEAT=0/1 and Q182=b-near/b-back; leave NOEXTRA unset. Gzip each completed test stdout, under run1 and run2. Preserve the origin logs and do not edit the original proof.

```sh
python tools/Q210/extend_sysvar_observer.py "$PRIVATE_NATIVE_COPY/src/q182_observer.go"
python tools/Q210/down_product.py "$AUTHORIZED_TERRY_ZIP" "$PRIVATE/q210-down-product.json"
python tools/Q210/native_down_cases.py "$Q198_NATIVE_PROOF" "$Q210_NATIVE_PROOF" "$PRIVATE/q208-bounce-cases.json" "$PRIVATE/q210-down-cases.json"
dotnet run --project tools/Q210/DownCheck -- "$PRIVATE/q210-down-product.json" "$PRIVATE/q210-down-cases.json"
```

Test-first missing implementation red. Removing entry-local `persistent=0` suppression fails native 0-b-near F439 (expected source sites 2, mutated 2,15); exact original restored. Foreign source byte mutation and wrong previous-state admission refused. Q208 parent fresh 2,923 checks, 60 host ticks/restores, 64 bodies and four second landing requests. No full repository Core or Godot suite claim. No private products, original assets, native logs/binaries in the candidate. Whole-character closure remains 0/5; this closes only the witnessed quiet trip response sequence at the true state-0 request.
