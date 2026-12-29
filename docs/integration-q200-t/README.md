# Q200-T — original receiver admission and hitshake clock

Parent Q198-T `fb8f7c6272dc697a3be87ac0450f2904a384c88a`. A source-owned slice accepts the actual first-contact outcome and evaluated HitDef from the earlier crouch normal path. The source-private receiver program is bound to the authorized Terry common state owner. It derives guard state 150/152, grounded hit state 5000, or trip state 5070, as well as compatible source hitshake and hit-time inputs from the actual HitDef and authenticated reaction metadata. At native collision finish, the receiver changes its state number and move type before the destination header takes effect: the prior stance/physics and animation survive until the next receiver action pass. The source header is then loaded and the original ordered controllers run.

The receiver owns StateTime, current reaction animation, shake countdown and hit-time decrement across the authored source bodies. The actual command clock supplies held-down and the peer facing boundary; no observed next-state or time feeds the evolving cursor. The real source transfer requests 151, 153, 5001 or 5071. The slice stops at those requests: their motion, body execution, subsequent recovery and full BattleSession integration are not yet included. It does not mutate the production roster or fighter states.

## Validation

- Private source product SHA-256 `d52aad65985167a9ae09a39bcc245317ee533821858ef4e4a880522a2bd07f07`; exact native receiver projection SHA-256 `c517ae8f342ae1136c8e80fa6a16bc05dfc5c62884802411ae8fa91c69daad2f`. It is linked to the Q198 contact proof and both original independently equal native runs, rather than a synthetic receiver timeline.
- 24 real contact admissions: eight non-trip hits, twelve standing/crouching guards, four trips. 312 consecutive native receiver hitshake body ticks and 24 actual source destination requests. Real receiver frames reflect the delayed state header—source initial state 5000 keeps previous standing physics, and initial state 5070 keeps previous standing type until the next action header activates its airborne type.
- Missing implementation red. The first actual comparison caught the premature header activation in the source 5000 route, then fixed it using the native deferred header; a controlled mutation that decrements hit-time while still in hitshake fails the first actual source 400 hit at tick 369 (expected 10, mutated 9). The exact original implementation is restored for the final run. Final 5,842 assertions, 312 serialized cursor replays and 24 transfers; forged negative shake/time and prematurely loaded header refused. Prior Q198 contact/payment gate reran unchanged: 9,333 checks / 1,016 collision ticks / 24 payments / 352 noncontact overlaps. No full repository Core or Godot suite rerun claimed.

## Private reproduction

```sh
python tools/Q200/receiver_product.py "$AUTHORIZED_TERRY_ZIP" "$PRIVATE/receiver-product.json"
python tools/Q200/native_receiver_cases.py "$Q198_NATIVE_PROOF" "$PRIVATE/contact-final.json" "$PRIVATE/receiver-cases.json"
dotnet run --project tools/Q200/ReceiverCheck -c Release -- "$PRIVATE/selector.json" "$PRIVATE/crouch-body.json" "$PRIVATE/posture.json" "$PRIVATE/geometry-product.json" "$PRIVATE/receiver-product.json" "$PRIVATE/receiver-cases.json"
```

No private source product, original archive, raw native trace or binary is included. Whole-character closure remains 0/5 until the future full owner/scheduler integration.
