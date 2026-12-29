# Q248-T — actual forward jump preparation and first flight step

Parent: Q246-T `a96ef17bb394a34e40ab70d4ba9ccc836248ff6e`. The previous gate settled a bounded crouching-normal exchange, including its actual postcontact receiver tail. This is a separate source movement slice, not a change to the official roster, dispatcher, game rules or released package.

## Scope and evidence

The two independently captured Q198 native runs contain the same four mirror routes (both physical seats, forward/up held versus a one-frame tap). The Jumper enters authored state 40 at the actual F366 idle transition; six positive-body updates lead to a same-update 50/55 transfer at F371. The gate starts with the external actual idle frontier and stationary, idle crouching peer; it derives the preparation and positive source body from there. The peer position, human selector, prior negative scheduler, and both actors' global/root RNG are explicitly outside this slice. The four routes share the admitted facing-relative distance 30 and the same cleared stage geometry. Arbitrary prior states, AI, opposite-direction inputs, mid-preparation release/repress patterns, superjump, and cross-up after flight starts remain refused rather than extrapolated.

- Authentic source product admits the actual state 40/50/55 controller tables, their needed original AIR clocks and launch constants. The evaluator executes the reached guards, ordered bank/velocity/animation/transfer effects, and records presentation requests as controller sites (it does not render or play them). The private original product must not be redistributed.
- The physical command clock consumes the exact 372 samples from tick zero for each mirror route. Both possible facing interpretations are checked for absence of the superjump command, and the actual facing's relevant held-command names match the native pre-body observations. The actual key-controlled helper's buffer-9 source invariant is zero from the already-reviewed zero-initialized birth: the exact complete helper controller inventory has only the two corresponding set/decrement writers, and no matching superjump chord occurred. A distinct synthetic Down→Up control positively recognizes the command on both facings; the actual forward preparation gate rejects it. This establishes the absent-helper-request dependency, not an execution claim for other helper state or AI.
- On time zero the native prepared body still retains the previous idle animation and control until the source header executes; the authored preparation resets direction state, has five finite AIR ticks and then applies the true velocity/transfer at animation expiry. The held route enters 50 and the tap route enters 55; their respective first positive body selects the correct animation and control. The first X/Y integration and binary32 gravity are computed from the source constants; no later observed animation, velocity, or bank is assigned to the computed cursor.
- The source body and action-stage RNG remain unchanged within the jumper's own positive work. On one mirrored seat the other physical actor advances global RNG after that work, so global end RNG is expressly not attributed to this body.
- The evaluator stops after the first airborne action/end receipt; later flight, floor entry, landing and facing change need separate source-owned evidence. Full-character closure remains 0/5.

## Verification

| Gate | Result |
|---|---:|
| Independently captured actual mirror routes | 4 |
| Physical history samples, checked under both facings | 1,488 |
| Serialized physical sample restores at the preparation boundary | 24 |
| Actual preparation updates / source cursor restores | 24 / 24 |
| Ordered nested positive body entries / controller sites | 28 / 62 |
| Held / tap launches | 2 / 2 |
| Checks | 6,908 |
| Rejected admissions/mutations | 217 |
| Positive superjump-command controls | 2 |

Red: the previous Core does not have this source-owned preparation gate. The first full candidate run exposed a test's incorrect attribution of the other seat's later global RNG to this positive body; the native pre/body/action values remain identical under both physical orders. The corrected local-scope comparator and all original held/tap source gates pass. Mutating the pinned source rejects; malformed cursor timings, bad peer/facing or human input, unproved helper buffer, unsupported directions/profile, and calls after the first flight step also reject.

## Reproduction (private)

`tools/Q248/jump_prep_product.py` generates the pinned source product from the authorized original archive. `native_jump_prep_cases.py` authenticates the exact old paired Q198 raw trace manifest and regenerates the private preparation projection. Run the first script with `PYTHONPATH=tools/MugenImporter`; use the same paired capture directory previously supplied to Q244/Q246. `tools/Q248/JumpPrepCheck` takes, in order, the generated private source product, paired projection, original reviewed Q222 detector, command, opening body-mode and physical command products. Use .NET 8. The previous seven historical invocation modes and Q246 full-tail gate remain unchanged in behavior.

Do not publish the original archive, private products, or native rows. This work uses already authenticated native observations, not a newly executed source binary or a playable fighter. The reference engine's historical source manifest was independently reproduced in a separate tooling candidate; those new public synthetic tests are not evidence for this original jump body.

The paired projection also requires all 48 actual pre-collision root scale observations in each independent run (both seats, all six preparation/launch ticks) to be exactly 1; regeneration gives the same private product bytes. The first-step animation and physics conventions were checked against the previously pinned official reference `5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0` (`src/anim.go` blob `5c9d9c061f2e47d33d06b25bb32fb76bbf4543f6`, `src/char.go` blob `82c17cfd35a9a404979b97f0aa708b10a441e837`). The native infinite-last-frame action has total time -1, so its fresh AnimTime is 1 and the later AIR tick increments it to 2; the grounded prep action has five finite ticks. The source gravity and integration order match the actual first-flight binary32 positions and velocities. This does not imply other scales, stages, bind/corner-push contexts, or further airborne ticks are supported.

All eight prior linked invocation modes (`fulltail`, `tail`, `return`, `recovery`, `thawed`, `frozen`, `due`, `linked`) exited 0. Every scoped PASS line is exactly identical to the Q246 receipts. The new Q248 standalone test also exited 0, and both private products regenerated byte-for-byte. The existing unrelated nullable warning is unchanged. No full repository Core regression or new original native run is claimed by this source-only slice.
