# Q166 — two real sequential normal actions in one source-owned graph

Parent Q165 `54abb21737148cdbab7e6ab8bcdac78167bc651c` (full first grounded
receiver recovery and both authored standing returns). This explicit
**Q166/SourceOpeningGraphContinuousSecondInput** lane continues that same
living BattleSimulation/BattleSession graph. It does not start a fresh
fight after the first settled hit, replay the source trace as state, or
replace source bodies with a standing adapter.

## Original-engine authority

Twelve original-native runs continue the six original mirror seeds in two
physical-input schedules. Each runs 414 ticks; all 625,124 pre-second-action
Q/BIRTH prefix observations through t342 match the earlier original-native
authority exactly. There are 18 accepted contacts across the twelve traces:

- Six routes: the original attacker presses the same light normal again at
  t344, runs its actual State 200 and four HitDef controller executions,
  but the distance after the first slide is outside its hit geometry.
  No second collision or payment is invented; the real authored return
  is t356.
- Six routes: the first receiver walks toward the first attacker
  (t344–355), brakes and really re-enters source State 0 at t356, then
  attacks at t358. The second true source collision is t361, its payment
  is t362, the new receiver actually enters source State 5001 at t375,
  the new attacker returns at t381, and the receiver returns at t385.
  Both roots are controlled through t413, including the second reserve
  helper timeout and actual return body.

See [native prefix and contact comparison](native-comparison.json).
The private traces and compiled source products are not published.

## Reentrant source lifecycle

The completed first contact is archived separately from the active contact
ledger only after both source returns and target release. It preserves the
actual source life, power, banks, physical motion and cumulative RNG
position. The second normal owns a new source entry (including its RNG
and persistent controller scopes), and evaluates source AIR geometry
against the current positions, rather than reusing the first collision.
Reverse-contact staging is calculated from the current attack/defense
multipliers and the actual new HitDef. On the paid update the source
power increment is added to the existing power, not substituted for it;
the previous damage and previously retained meter survive. In the first
mirror the first victim remains at 946 life, the former attacker is then
reduced to 962. Other seeds retain the actual old 46 power and reach 61
after the second receiving-power award; other source mode configurations
clear power during the following source negative pass.

The same recovery controller and physical clocks from Q165 execute the
second 5000→5001→0 chain. Controller persistence is scoped to the new
attack, not suppressed by a historical paid hit. Both contact archives
are independently validated as completed checkpoints. The new active
ledger becomes empty on return; the original contact boundaries are never
re-tested against slid coordinates. Each authored dust effect uses its
own entry and expiry; first/second dust ID0 disappears before the action
following AIR age21. Source spark age15, receiver masks, target ownership,
and attacker's HitDef release retain their actual source cadence.
The actual reserve helper's original source 9901/9902 rows execute the
second transition (changing owner role on the reverse hit) and transfer
back to State9900 after its own Time>50 condition. Its same-pass nested
State9900 body really executes, retaining the same actor ID and local/root
banks; it is not a host-invented retirement clock.

The graph keeps the previous Q165 and older marker, byte format and
terminal rules untouched when the new opt-in is absent. The new lane
bounds repeated inputs to two normal entries, rejects malformed history
or additional contact/command continuation, and preserves the source
states, per-root clocks and old contacts at restore. Native comparisons
consume actual original input levels and initial source seed/palette
facts, but the runtime never consumes the native output observations.

## Reproduce

Use the same private product pins as Q165, its original native harness and
the same pinned original engine. Produce the new native traces with:

~~~sh
python tools/Q160/native_root.py --engine /private/ikemen --archives /private/archives --out /private/q164-native --recovery-observation
python tools/Q166/native_second.py --base /private/q164-native --out /private/q166-native
~~~

The second script only changes physical input levels, harness run length
and read-only auxiliary observation window. It checks the exact two
Q164 instrumented probe hashes, runs the original engine, and compares
every first-terminal prefix. It can also compare existing private logs
with `--compare-only`.

Use the Q165 graph runner as documented in
[Q165 reproduction](../importer-q165/README.md), adding `Q166_HOST=1`
and changing the log directory to `/private/q166-native`.

## Actual complete host execution

The final Release BattleSimulation/BattleSession differential completed
**12 × 414 = 4,968 real frames**, with the canonical checkpoint
restore and replay at every frame. All original-native action schedules,
controller/actor clocks, motion, bank writes, source RNG transitions and
accepted-contact facts matched. This is six second whiffs plus six reverse
second contacts and payments, with both source bodies returning in every
route. The original first payment is preserved: 18 total actual accepted
contacts/once-only payments, 24 normal entries and 24 normal returns,
42 evaluated HitDefs, 120 authored walking passes, 29,304 shared RNG draws,
62,820 ordered actor invocations, 9,936 complete root passes (-3/-2/-1
each), and 42,930 helper passes. Both reserve HUD transitions and
same-pass returns to 9900 match. There are 7,974 refusal probes, including
7,854 source-contact/continuation-specific checks. The negative evidence
includes tampered first/second archive, marker, payout/HP/dust/mask/target
history, redundant third normal, and terminal clock refusal.
See [actual host receipts](receipt.json).

The original Q165 lane was re-executed on the exact first-contact native
fixtures; its final receipt is byte-identical. The final Core Release
suite is identical to Q165 by name, ID, result and multiplicity:
**7,076 cases — 6,935 passed, 115 failed, 26 skipped**. Matrix SHA256:
`4a829f5d3d98b0ab59e0222fb646ad84653f5b6e71b439b9725bee65fd6e2423`.
There are no new/missing tests or differing outcomes. The full suite is
**not green**: the existing historical failures and skips remain.
See [Core comparison](core-comparison.json).
All **14 prior final receipts** (Q165, Q164, Q163, Q160–Q155, Q154,
Q153 expanded/base, Q147 and Q144 default) were independently re-executed
and match byte-for-byte. See [legacy comparison](legacy-comparison.json).
The full Core result remains explicitly non-green. Python syntax checks
and the original native prefix comparison also passed. No Godot or network
test was performed.

Scope remains the actual repeated grounded far light-normal/whiff and
reverse-contact mirror lane. Third action, other moves, guard/air/KO,
arbitrary match composition, presentation and network are not proven.
Entire-package importer closure remains **0/5**; no visible role enabled.
