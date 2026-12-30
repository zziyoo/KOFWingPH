# Q254-T — Paired crossing, crouch turn, and computed push carry

Exact parent `439ff5fadfc5d024fb0a1deaeddbdb894ea76106` (Q252). This opt-in source host composes the proved original Q248 jump preparation, Q250 flight+push, Q252 landing, and Q178/Q189 owner-authored crouch body/scheduler. It does not promote an original full character or alter live BattleSession, roster, default rules or release data.

## Authority and real route

The initial **end of F371** consists of the computed Q248 launch and one explicitly admitted native quiet-crouching peer frontier: state 11, prior state 10, time 26, AIR11 at its saturated end, zero motion and opposite facing at gap 26.5. The earlier peer preparation, negative/root banks and human identity are external to this gate. After that point, the only ongoing inputs are the actual physical keys of both actors and the external human/neutral mode facts already admitted by Q250/Q252. No future peer positions, animation states, clock or facing from the recorded trace enter the host.

- The next peer command phase uses the **previous committed pair** X positions and the existing Q189 native binary32 relative-distance epsilon. The source crouch host runs state11, computes the turn (including negative zero Vx) and animation6 without reading the actual expected turn frame. The same authored posture body independently yields pre-collision action and the saturated next animation clock; its result is checked against the existing Q189 host. Only the scoped held-Down, quiet crouch positive body is admitted.
- Before turn expiry, the actual time-positive state11 body has no reached site. When anim6 reaches AnimTime 0, the original site1 requests animation11. The computed pre-collision action uses the actual current AIR clock and displayed element; the animation ticks only at the end. Native `command/prepared/pre-1/body/action/preCollision` are separate comparison points.
- The computed peer pre-collision pose enters the Q250 flight/push gate. It calculates the equal-priority size and Clsn2 overlap and symmetrical displacements; both post-collision poses and next committed poses derive from this one operation. No later observed X is assigned to either actor. If flight reaches ground, the already proved pre-header state52 event precedes the Q252 landing/neutral body. In the separated landing domain the peer remains quiet, so no extra push or stage clamp is invented.
- Pair cursor carries history-consistent peer clock and accumulated displacement, validates the initial mirrored relation to the actual launch, cross-checks the opposite accumulated push during flight, and revalidates the pre-header floor from total flight ticks and original spacing. The landing phase clock is tied to the floor's actual positive-state AIR time and subsequent time rather than a user-supplied frame ID.
- The quad-mirror route follows normal forward hold and short tap. Original peer auto-turn occurs at F383 normal / F384 short, and site1 at F389 / F390; all are consequences of the previously committed positions and finite AIR, not scheduled at these frame numbers. Both landing actors return to neutral at the already proved F418 / F411. The scope has 174 paired updates. Peer scale is checked against the actual unit-scale projection. No local positive body consumes RNG; the global negative scheduler and the external neutral mode bank remain unlinked.
- Unsupported initial spacing/facing/control, other physical inputs, AI, second or mid-animation peer turn, malformed restored cursor, unproved topology, missing phase and unknown landing bank fail closed. The actual private capture rows supply comparison points only.

## Reproduction

Use the same authorized original ZIP, authenticated paired Q198 raw traces and private products as in Q250/Q252. The existing `tools/Q178/posture_product.py` generates the exact pinned original crouch product. The new `tools/Q254/native_peer_crossing_cases.py` authenticates each raw trace using its existing manifest and projects initial frontier, two-seat input and subsequent peer oracles; the two historical native captures agree. Keep all generated products outside Git.

```sh
set -eu
umask 077
python3 tools/Q178/posture_product.py "$TERRY_ZIP" "$PRIVATE/posture.json"
python3 tools/Q254/native_peer_crossing_cases.py "$Q198_PAIR" "$PRIVATE/native-peer.json"
dotnet run --project tools/Q250/FlightCheck -- \
  "$Q250_FLIGHT" "$Q250_PUSH" "$Q250_NATIVE_FLIGHT" "$Q250_NATIVE_PUSH" \
  "$Q248_JUMP_SOURCE" "$Q248_NATIVE_PREP" "$Q222_DETECTOR" "$Q222_COMMAND" \
  "$Q222_BODY_MODE" "$Q222_PHYSICAL" "$Q220_OPENING" \
  "$Q252_IDLE" "$Q252_NATIVE_IDLE" "$PRIVATE/posture.json" "$PRIVATE/native-peer.json"
```

Only the 15-argument mode runs the new pair gate. Historical 11/13-argument modes retain their original counters and behavior. No raw source archive, private product, projection, or user asset enters the repository.

## Evidence

| Evidence | Result |
|---|---:|
| Actual paired updates / serialized pair restores | 174 / 174 |
| Peer command-phase turns / authored source state11 sites | 4 / 4 |
| Air-ground push updates from computed pairs | 14 |
| Computed jumper floor entries / neutral returns | 4 / 4 |
| Additional checks / expected refusals | 10,707 / 1,405 |
| Prior scoped gate invocations | 11 / 11 |

Red: the exact parent lacks the new pair host (CS0246). Green first passed with the calculated peer body. An additional negative test found that changing both the saved initial peer X and present peer X could bypass the first frontier's relation to the original launch; the new validation rejects that, and also rejects corrupt landing pair phase clocks. Final green2 passes all above checks and refusals. Both private products were regenerated byte-for-byte from their original authenticated inputs; these are historical native captures, not a new private engine run. The Q250 and Q252 old lines are unchanged, and all eight Q246 scoped modes plus Q248 preparation, Q250 flight and Q252 landing again exit zero with scoped PASS lines identical to the previous products. No new compiler warning beyond inherited CS8602.

This is a scoped source component, not full role, game, arbitrary movement, general helper scheduler, GPU, or complete repository acceptance. Full-role closure remains 0/5. The next handoff is to include initial quiet crouch peer's six positive preparation updates before F371, so the computed pair can enter Q254 without an observed intermediate peer frontier.
