# R19C — distinct authored stationary opening state and actual FIGHT transfer

Parent: `7c8b4d227d8ecdb2986433dd276e220f7d522ea6`.
This stage expands the already validated native opening host, not a
character-specific State 190 implementation.

## Exact boundary and evidence

Fixed public reference, same source and hashes as
[R19C native opening host](R19C_NATIVE_OPENING_HOST.md).
The native `System.stepRoundState` at
[system.go:3312–3359](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/system.go#L3312-L3359)
sets the actively fighting actor's control before actionRun, and invokes
`selfState(0,-1,-1,1)` only if it is not already in State 0. The
[implicit animation evidence](R19C_IMPLICIT_ANIM_EVIDENCE.md) distinguishes
an authored state header animation assignment from leaving the prior AIR
and its current playback time intact. The earlier host admitted only a
real unconditional `5900 → 0, ctrl=0` exit. This stage additionally
admits a **separately owned, explicit, nonzero stationary state**, whose
own finite AIR/control program actually runs during the opening. The
engine's FIGHT transfer then reaches the real authored State 0. It is
neither a gameplay Move nor a replacement for State 0.

The source domain must declare `nativeOpeningHost: true`,
`nativeOpeningState: N` (distinct positive state, not 5900), and the
actual `rootNeutralState: 0`. The genuine source final exit from
native 5900 must select N with `ctrl=0`. Other authored incoming
transfers or Helper ownership of N are disallowed; the source state
cannot have an early control/exit, movement, unproved presentation
history or additional interpreter. The fixture initially collided with
a legitimate existing Helper state; the final intentional negative
case preserves this exact missing/ambiguous ownership gate. The two
positive fixtures use different original state numbers 1701 and 1719,
not a hardcoded engine/controller dispatch.

`native_opening_neutral.py` calls the existing neutral source program
lowerer and AIR resource proof; both finite control clocks are needed.
The newly generated intro program references the actual root bank,
uses its explicit AIR header, and can execute the existing proved
Time/Anim/AnimTime/local bank predicates and stationary controller
subset. The actual FIGHT host is represented as a dependency edge to
real State 0, not a fictional authored ChangeState. Both AIR tables
must be compatible: runtime admission checks matching duration, loop,
hold, frame boundaries and each ordered hurtbox. The standing
program's linked AIR corpus includes intro animations (because an
implicit State 0 may inherit their live cursor). The source report
separates local generation, intra-archive closure and the required
ordinary-match host link. No standalone released character is claimed.

The prior narrow default AfterImage certificate can apply to the real
State 0 reached at this boundary only after the intro is itself completely
proved and the same raw closed-corpus exclusion demonstrates that no
other history producer exists. The new intro cannot introduce additional
AfterImage history or a different visual controller.

## Core execution and replay

The typed plan owns a second compiled `SourceRootNeutralProgram`
when 5900's target differs from 0. No new generic interpreter or
special character name/state ID dispatch was introduced. The real
host binds the two actual state identities with independent cursors,
keeps the existing root global phase and independent effects, and
executes each actual opening program on every committed opening tick.
At the host's FIGHT boundary, only the roots still in their distinct
opening state undergo the real State 0 entry. The already-in-State-0
root's state and animation clock are not restarted.

Initial development exposed a real invariant failure: installing a
fresh State 0 cursor whose EntryFrame is the *uncommitted* current
frame into a BattleState violates the historical snapshot contract.
The final implementation instead passes its seed only within the
existing step, into the already established positive source controller
phase after live input arbitration. No committed-snapshot validation
was weakened. A real accepted first-playable-frame command can
supersede State 0's pending positive controller pass. The next ordinary
battle state consumes the fresh seed only for a stationary root that
actually executes it, with exactly the existing pause/retirement
behavior.

A separate distinct-state format offset `5242880000` binds the two
actual source states in the retained host schedule. The old direct
State 0 opening format and all previous no-host snapshots omit these
fields and preserve their old format. A forged different state
selection with the original cursor or a mismatched replay host is
rejected. New rounds bind a new schedule, carry authoritative GameTime
and form fresh opening/state cursors.

## Original fixtures and red/green evidence

- The original source registry refused `nativeOpeningState` before
  implementation; with the actual source graph generated, the old
  BattleCore loader explicitly refused `openingNeutral` for both
  original seat orderings. Both were real fail-before checks.
- Source tests prove explicit owned nonzero state selection, no motion,
  no early state transfer, no forced control, no missing target, and
  no Helper-ID collision. Hidden state or omitted resource substitutions
  cannot make those pass. The positive explicit State 0 AIR-header
  fixture tests native reset versus inheritance separately.
- Both mirrored actual match loops execute 65 committed first-round
  ticks and 6 second-round ticks: at Time=2 the opening's real own
  bank guard changes its AIR; at FIGHT the actual inherited State 0
  clock continues the displayed animation instead of restarting it.
  Every one of the 71 restored next-steps per mirrored case is compared
  byte-for-byte to the actual match. Round time only advances during
  the 60 gameplay ticks, and source GameTime is 65 at the second round.
- Additional actual tests reject missing program, mismatched state,
  inconsistent AIR geometry and missing finite clock. A forged host
  state and edited snapshot are rejected. The first live buffered
  command actually starts P1's move, while P2's explicitly authored
  State 0 `anim=0` resets and executes the actual Time=0 ChangeAnim.
  A mixed direct-State-0/intro pair proves the direct root is not
  restarted by the other root's FIGHT transition.

Final real same-host core regression (.NET 8.0.419, existing public
fixtures): **5436 collected, 5336 passed, 100 historical fixture
failures, zero skipped** against the immediately preceding actual full
`7c8b4d227d8ecdb2986433dd276e220f7d522ea6` receipt (5431 / 5331 / 100 / 0).
The entire multiset of names/outcomes was compared; the historical 100
names, normalized errors and project stacks are identical, exactly five
new cases passed, none removed. Related targeted native tests **10/10**.
Same-host source comparison **52 → 54 passed**, no skip, error, removed
name or expected failure, exactly two new source tests. The two source
test methods exercise three positive and six negative variants.

Actual pinned Linux Godot 4.7.2 Mono (`ed1daf0bf`) built and ran the
original generated native intro roots through the actual scheduler and
real imported sprite/material/effect layer: 4 root-color samples,
3 independent opening effects (2 overlapping a colored owner), 66
restored samples, actual opening states 1701 / 1719 and second-round
GameTime 65. The 0 / 0 direct opening control retained those same counts
and 65 GameTime. The immediately playable 17 / 17 former native entry
control retained color/effect counts 4/3/2, 61 restored samples and
GameTime 60. The observable texture/material checks are not pixel-level
render measurements or a claim of full production menu integration.

## Remaining scope

This is a single stationary opening state per root. It does not yet
admit the source 190 chooser's own ordered VarRandom/identity decision
branches, intermediate ChangeState chains or opening movement, gameplay
control, attack, special freeze, sound or object creation. Those require
a genuine ordered source transition/runtime proof and the actual
190→191…195→0 path. Real State 0's conditional Turn and death transition
also remain explicit gaps. This stage does not rerun private source
packages, publish any real character, change formal players or run
Windows/Vulkan. Dependency closure for the last private same-source
audit remains unchanged.
