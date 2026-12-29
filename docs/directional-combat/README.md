# Live directional combat rules

This candidate is based on main `2899adfc`. The new roster switch is enabled
for the normal managed game; historical/research playback keeps its previous
semantics unless explicitly launched with `--directional-combat-rules`.
No default imported role/resource, special command window, move damage or
force-knockdown eligibility is changed.

- A torso/limb strike resolves its ground hit and launch direction using the
  accepted world hitbox's authored facing (including owner-independent helper
  facing), not the centers' relative X. Guard push remains legacy. Projectiles
  keep their own existing SpawnFacing/velocity orientation.
- Eligible automatic air-tech begins a fresh ballistic trajectory. X is
  the defender's authored horizontal jump speed in the accepted attack
  direction; Y starts at the speed yielding the authored positive recovery
  rise, or a 20-world-unit rise when the old non-rising setting is zero.
  Gravity is unchanged; neither the old horizontal drift nor the pose's
  descent limiter can change the new trajectory. Contact eligibility,
  forced knockdown, hitstop and KO handling are unchanged. Manual authored
  air-tech keeps its configured speeds and gravity with facing latched at
  the accepted launch; old snapshots have the legacy zero direction.
- At the first controllable ground turn tick, actual opposing position
  determines facing. The movement edge history and retained movement
  gestures are mirrored as axes change, with no newly fabricated key edge.
  Already recognized move commands retain their original identity and clocks.
  66/44 are classified against the latest orientation of the same physical
  inputs. Ordinary jump uses the latest nonneutral raw direction at launch;
  shadow-hop preserves the completed physical horizontal direction rather
  than inverting on a turn. A plain free AB dodge is a movement gesture:
  select the authored forward/back/neutral dodge from the latest directional
  input, with the buffered physical direction as the fallback. Missing AB
  move-window fields use the existing player movement buffer; explicit zero
  and blacklists, guard-cancel costs, attacking moves and special commands
  are untouched. Consumption still uses the original recognized gesture.
- Live managed games disable air guard globally. Melee, helper and projectile
  settlements require a grounded defender before accepting any guard.
  Ground block, existing authored guard parameters and historical playback
  are unaffected. Visual projection also receives the disabled-air-guard
  setting. Research can explicitly opt in with `--disable-air-guard`.
- Airborne and locked states do not turn just because the opponent crosses;
  the original stage end turn still occurs in controllable neutral states
  and rebases the same input history. Exact X ties retain the old facing.

The 60 Hz snapshots carry the committed velocity, held edges, pending
movement intent and, for authored launch recovery, the attack direction.
The historical v29 wire preserves its pinned field layout and rejects
nonzero directed launch state (as well as an explicitly live rules roster)
rather than silently stripping it.
Tests compare restored and uninterrupted arcs and actual airborne cross
into buffered AB. The targeted gate now covers 40 scenarios, including
three real shipped Terry mode definitions and both fighter seats,
guard/air-guard/projectile controls, and manual authored air-tech.
The Windows export, rendered animation and live multiplayer are separate
validation; a managed Release Godot project build is checked independently.

## Verification

- Eight initial direction cases and four later AB/air-guard cases reproduced
  the old behavior. The final 40-case directional suite passes, including
  the three shipped Terry modes with both seats and actual directional AB
  input through a crossing, not only a single generic roll fixture.
- Managed Release project build: no warnings/errors (compile gate only).
- Full comparison on this cloud checkout: 7,058 legacy tests, of which
  6,016 passed, 1,016 failed, 26 skipped, and all 40 new cases passed
  on the candidate (6,056 passed, 1,016 failed, 26 skipped, 7,098 total).
  Initially five historical baseline literal-dispatch tests could not
  resolve the pinned git fixture; a separate baseline rerun after verifying
  the existing object passed all five. The corrected baseline and candidate
  legacy (test name, outcome) multisets are **exactly equal**. Generated/
  private research fixture omissions and existing assertions remain visible.
  The first full candidate run also exposed the v29 layout guard; the
  explicit zero-only extension exclusion restored its old wire layout,
  and directed states now fail closed in that historical codec.
