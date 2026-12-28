# Q165 — first grounded receiver slide and both actual standing returns

Parent: Q164 `194dfa71865865ef2a88657c045e9aef23b69d92`. The new
opt-in **Q165/C/SourceOpeningGraphGroundRecovery** lane extends the real
authoritative ordered source graph into the first paid grounded receiver
slide and both authored standing bodies (native t332–342, committed frame
343). Q164 still ends at receiver State 5000/time 13 with shake zero and
refuses that next tick. Ordinary game behavior and the old hidden lane
markers/checkpoints are unchanged.

## Actual source authority and lifecycle

- On the first unlocked receiving action, source State 5000 runs its repeated
  animation row, then the grounded change-state controller transfers into
  5001 **in the same action pass**. Source State 5001 executes its eight
  ordered controllers. It derives local velocity from the hit's world
  x-velocity and the receiver's facing, advances position before 0.85 ground
  friction and applies the pinned engine's unit-origin cutoff of 1.
- The source finite AIR 5000 is followed by held AIR 5005. Its infinite
  element time progresses independently from the receiver's hit time.
  Upon HitOver the authored velocity, defense, immunity and state transfer
  controllers run, and the real authored State 0 body executes in that same
  pass. The first mirror moves from x40 to x71.56914 and settles at vx0.
- The original attacker advances contact time without double payment,
  switches to idle movement, returns through its authored State 0 at t338
  and keeps the actual target until the receiver returns at t342. The
  active HitDef target set / hit count clear at the attacker's return;
  the target / targeted-by ledger clears only on the receiver's return.
  These clocks are not conflated.
- Source RNG on the 5001 entry requests dust in two of six mirrors. The
  dust is an authored root Explod (default ID 0), not a second contact
  spark; it contributes to the root's actual effect list and capacity.
  The original 6000 hit spark's source AIR duration totals 15. **Correction
  to the Q164 preparatory narrative:** the last visible spark is t333 with
  age15 in all six mirrors; it is retired before t334 action. The 6051
  dust AIR duration totals 21; its observed age at this terminal is 10.
  The receiver's final immunity mask is [1,7,1].
- The ground-recovery checkpoint stores an immutable prior paid-contact anchor
  rather than re-testing the original overlap against slid positions. The
  evolving contact, motion, effect age, mask and cursor remain independently
  validated; the original anchor is itself an accepted earlier checkpoint.
  Repeated restore/replay uses only computed source state and shared RNG,
  never the next native observation as a runtime input.

The selected private original State5001 product is pinned at
`d281d3e6414cd3c91f87e8a642a1f9c0f2c7dca039d9425d6a10ee32e35dcb63`.
Q165 additionally generates the source effect-lifetime product
`2b147b7ddd7b74b26b2feeee73a3c2373210fb5720d07b0f867f7122aab460bb`;
the generator also verifies the already-pinned ground-width constants
for the new, bounded root -2 edge-body-distance queries. Both effect-lifetime
generations (each itself compiled twice) are byte-identical.
No source archives, raw script products, native traces, audio, artwork, or
game binaries are published in this candidate.

## Native differential and exact receipts

The final six mirrors run the actual BattleSimulation and BattleSession entry
points: **2,058 committed frames** plus canonical checkpoint restore/replay at
every frame (66 newly integrated updates across six scenes). 25,230 ordered
actor invocations, 4,116 root passes (-3/-2/-1 each), 16,992 helper bodies,
12,186 shared RNG draws, 144 normal passes, six actual contacts and once-only
payments, six attacker returns and six grounded receiver returns. All
native source banks, action and AIR clocks, positions/velocities, target
lifecycle, effect ages/capacity and masks match. 1,602 refusal checks (1,542
contact-specific) retain the domain boundary; the recovery marker and auxiliary ledger, nested anchor, target ledger, hit
time, mask and dust tamper cases are refused. Anchor identity is explicitly
validated. See [actual host receipt](receipt.json).

An additional component-only check runs the 66 receiver body updates from
the actual Q164 terminal. It takes the observed pre-positive random seed as
an explicit isolated-component boundary, verifies the native receiver motion,
AIR, hit time, dust and return request, and round-trips each input. It does
not claim to execute the whole host; the full host result above independently
executes the shared RNG chain. See [component comparison](component-comparison.json).

During differential development, the old lane refused t332, then the newly
reached edge-body-distance query, the first live spark retirement, a t341
helper's same-pass HitOver, and the mirrored dust ID0 root effect exposed
concrete mismatches. Each was handled at the corresponding source/runtime
boundary rather than loosening the comparator. The final original six native
mirrors and source logical effect lifetime product are preserved privately.

## Reproduction

Generate the receiver and effect-lifetime products from the same authorized
source and pinned original engine:

~~~sh
python tools/Q164/products.py /private/terry.zip /private/ikemen /private/q159-contact.json /private/q164-receiver.json
python tools/Q165/products.py /private/terry.zip /private/q164-receiver.json /private/q165-effects.json
python tools/Q160/native_root.py --engine /private/ikemen --archives /private/archives --out /private/q164-native --recovery-observation
~~~

Run the true graph and its complete native differential:

~~~sh
Q165_HOST=1 Q165_RECOVERY_PRODUCT=/private/q164-receiver.json Q165_EFFECT_PRODUCT=/private/q165-effects.json Q164_THAW=1 Q163_FREEZE=1 Q160_PAYMENT=1 Q160_RESERVE_PRODUCT=/private/q160-reserve.json Q156_WIN_PRODUCT=/private/q156-win-hud.json Q157_WALK_PRODUCT=/private/q157-walk.json Q158_NORMAL_PRODUCT=/private/q158-normal.json Q159_CONTACT_PRODUCT=/private/q159-contact.json dotnet run --project tools/Q153/PersistentCheck -c Release -- /private/q144/detector.json /private/q144/command.json /private/q146-bodies.json /private/q147-cmd.json /private/q148-root.json /private/q164-native /private/q145/opening.json /private/q152-stand.json
~~~

For the isolated body comparison, omit `Q165_HOST=1`, keep
`Q165_RECOVERY_PRODUCT`, set `Q165_TRACE=/private/component.json` and run
the same command; then:

~~~sh
python tools/Q165/compare.py /private/q164-native /private/component.json
~~~

## Compatibility and scope

The final Release Core suite completed **7,076 cases**: 6,935 passed,
115 failed and 26 skipped, exactly identical to Q164 by test name, ID,
outcome and multiplicity (matrix SHA256
`4a829f5d3d98b0ab59e0222fb646ad84653f5b6e71b439b9725bee65fd6e2423`).
No new failures, missing tests or changed outcomes. The full suite is
**not green**: the historical failures and skips are retained.
See [Core comparison](core-comparison.json).

All **13 prior final receipts** (Q164, Q163, Q160–Q155, Q154, Q153
expanded/base, Q147 and Q144 default) were re-executed and their final
receipt lines matched byte-for-byte. See [legacy comparison](legacy-comparison.json).
Reproduce the comparison with `tools/Q165/verify_receipts.py` using the
private receipt folders. Python syntax checks and deterministic source
effect-product generation checks also passed. No Godot or network test
was performed.

The scope is the first paid unguarded grounded far light-punch mirror
through both actual standing returns. Additional player input, another
contact, other attack states, guard/air variants, KO, a full match,
Godot/presentation and network execution remain unproved for this lane.
Whole-package importer closure remains **0/5**. No visible role is enabled.
