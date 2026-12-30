# Q252-T — Original crossed landing, turn, and neutral return

Exact parent: `7d1da14d77b9f13fae23e837acbc092b677994fb` (Q250). This is an explicit positive-state source gate, not a live BattleSession or a complete fighter. No asset, original private source product, private trace, or role visibility change enters Git.

## Actual chain and boundary

Execute the admitted Q248 preparation and Q250 forward motion/push gate first. The resulting computed state-52 entry retains source-local X velocity, positive Y overshoot and old animation/control, before the header. Four genuine mirrored routes in two existing independent Q198 native captures start the new gate at F407 normal or F400 short. They then return to state 0 at F418 or F411 respectively.

- Native floor header 52 sets ground posture, animation 47, control off and both velocity components to positive zero. For prior state 50/55, source site 0 resets system variable 3 to zero. Site 2 immediately transfers into 53, not a one-tick artificial delay.
- In the admitted crossed topology, the other quiet crouching actor is behind the old facing and farther than the combined ground push widths. Its stationary placement is explicitly provided at the current boundary, not inferred from the desired next animation. In the nested 53 body, the ordered source triggers select animation 48, turn the actor (including the horizontal zero sign bit), snap Y to 0, request the authored sound site and enable control. Source animation ticks only once. The first grounded pose is 53, time 1, anim48, AnimTime −4, turned, control true, Vx negative zero. The next normal standing integration normalizes stationary zero, as in the observed actual engine.
- The admitted turn and landing body execute on the same actionRun in which the air position already updated; a second artificial ground integration would erase the signed zero too early. Later anim48 expires and site 7 selects anim5, which expires six ticks later. At +11, site 8 requests 0 and enables control; the original neutral body executes on that tick. The actual root-neutral mode variable 10 = 0 is an **external current bank observation** from both prior native runs, not reconstructed from the expected animation. Under human var59 = −1 and surviving root state, original sites 0, 1, and 4 select anim0, reset velocities, request afterimage cleanup. The final neutral action is state0/time1/anim0/AnimTime −48; end AIR −47.
- The original trigger AST, transfer requests, source header fields, finite animation durations and before/header/body/action/end poses are compared in their native order. All local positive-body and action-stage RNG observations are unchanged. Global RNG and negative/controller scheduling remain outside this slice. No sound, effect or renderer implementation is claimed.
- Explicit guard refuses other previous landing states (e.g. 105), hard landing, unknown bank or AI, non-neutral input, unsupported peer topology or motion, forged floor position/gravity/power, and cursor motion/clock mutations. Control and standing zero motion are only proved for these four quiet crossed routes. Other actor's body and turn and full root variable bank remain unproved here.

## Private products and replay

Reuse exact Q250 flight/push and authenticated Q198 projections. The additional source-only product generator resolves original state0 and AIR0/1/5/47/48; the native return projection records only the observed current root mode bank and identifies the exact first neutral body. It verifies the existing raw manifest for both captures and requires their projections to agree. Neither generated product is published.

```sh
set -eu
umask 077
export PYTHONPATH="$PWD/tools/MugenImporter"
python3 tools/Q252/idle_return_product.py "$TERRY_ZIP" "$PRIVATE/idle.json"
python3 tools/Q252/native_idle_return_cases.py "$Q198_PAIR" "$PRIVATE/native-idle.json"
# The first eleven args are identical to the Q250 documented invocation:
dotnet run --project tools/Q250/FlightCheck -- \
  "$Q250_FLIGHT" "$Q250_PUSH" "$Q250_NATIVE_FLIGHT" "$Q250_NATIVE_PUSH" \
  "$Q248_JUMP_SOURCE" "$Q248_NATIVE_PREP" "$Q222_DETECTOR" "$Q222_COMMAND" \
  "$Q222_BODY_MODE" "$Q222_PHYSICAL" "$Q220_OPENING" \
  "$PRIVATE/idle.json" "$PRIVATE/native-idle.json"
```

The additional mode is opt-in (args 12/13); Q250 retains its 11-argument invocation, counters and receipt. See previous Q250/Q248/Q246 private commands for the older scoped gates.

## Acceptance

| Evidence | Result |
|---|---:|
| Actual Q250 computable forward flight/ground-entry ticks and restores | 130 / 130 |
| Landing and neutral-return ticks, serialized restores | 48 / 48 |
| Ordered positive bodies / reached source sites | 56 / 48 |
| Nested pre-header transitions | 8 |
| Cross-behind turns / return to neutral | 4 / 4 |
| Additional landing checks / intentional refusals | 1,263 / 314 |
| All retained historical scoped invocations | 10 / 10 |

Red: the exact parent lacks the landing API (CS0246). A second negative test also caught a forged pre-header gravity input being accepted in the first green implementation (Q252 refusal tests); tighten the handoff against the pinned binary32 gravity, velocity, position, life, power and control. The corrected final candidate passes all 314 refusals, including the new velocity and power mutants. The original Q250 receipt matches exactly (10,155 checks, 917 refusals), and the two original-derived additional private products were independently regenerated byte-for-byte from the exact source/capture inputs. All eight Q246 linked modes, Q248 preparation and the old 11-argument Q250 mode passed and matched all scoped PASS lines exactly. Existing CS8602 warning remains; no new warnings after the nullable bank cleanup.

No new private native engine execution, actual roster/game import, full repository test, real hardware, or generalized negative scheduler is claimed. Full-role closure remains 0/5. Next work: compose the already proved Q189 crouch host with the pair's actual crossing and push, using only the peer initial frontier and real physical input rather than the peer future pose.
