# R19C — actual bounded native-root opening host

Parent: `6eda44e26af6ea34305cb4688baf8fc027dd2012`.
This is the ordinary two-root, pre-fight host for an explicitly authored
`5900 → State 0, ctrl=0` transfer. It is **not** an import or acceptance
of a real character's State 190 chain.

## Why the previous route was insufficient

Fixed public reference:
[Ikemen GO 5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0](https://github.com/ikemen-engine/Ikemen-GO/tree/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0).
The fixed `src/char.go` Git blob is
`82c17cfd35a9a404979b97f0aa708b10a441e837`; `src/system.go` is
`3d1adce48d8ad64babb590fe865af41966612029`. The following are static
source-order anchors, not a full original-engine match measurement:

- [Char.ctrl and Char.inputWait](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/char.go#L5765-L5768):
  `ctrl` is not an intro timer gate. `inputWait` (9546–9560) has time-over
  and later outro restrictions, not a generic pre-fight restriction.
- [Char.actionRun](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/char.go#L12434-L12470):
  the actual negative-state order precedes the positive state; -1 is
  still reachable during the intro. Ground actions cannot be arbitrarily
  locked for an authored `ctrl=1` source simply by labeling it intro.
- [System.resetRound](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/system.go#L2529-L2574):
  control is false, the native banks are reset by their own thresholds,
  and 5900 receives animation zero or the actual least available action.
- [System.action](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/system.go#L2829-L2843)
  updates the round before character states;
  [System.stepRoundState](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/system.go#L3312-L3359)
  enables control on the actual round boundary, and only forces a new
  State 0 entry if the current state differs from zero. The ongoing
  match time starts then. The stationary admitted roots cannot observe
  the native position reset through any unproved spatial controller.

The ordinary source input-only intro previously explicitly refused a
native 5900 entry. The old authored native entry was immediately playable
(`ctrl=1`) and could not just be run inside that synthetic lock. It
continues to follow its previous first-live-tick behavior.

## Admission, authority and phases

`nativeOpeningHost: true` is an explicit source-domain opt-in, only with
`nativeRoundEntry: true`, actual `rootNeutralState: 0`, the independently
proved stationary neutral program and final unconditional
`ChangeState 0, ctrl=0`. The previous admitted `ctrl=1` importer does
not accept this new route and vice versa. Source neutral headers exclude
an overriding ctrl declaration; the earlier native guards and globally
owned write scope remain constrained. The plan's `openingHost: true`
is explicit or absent. The isolated import report identifies a required
host link and does not claim standalone final linking.

The actual `MatchSession.BeginNativeSourceOpening` establishes the
schedule before the first frame, with both opted-in native root
providers in an ordinary nontraining match. The pre-intro and intro
durations are counts of actual pre-fight actor ticks, **not** unverified
screenpack countdown literals. The bounded domain permits a positive
pre-intro of at most 120 ticks and an intro of at most 480. The existing
team-opening and native opening clocks are mutually exclusive.
Both have separate admission and neither silently replaces the other.

Every native opening frame uses real MatchSession/BattleSession scheduler
and commit paths. The root global bank and palette transaction execute
the existing ordered source -2 pass, the fresh native birth executes
5900, and the actual linked State 0 executes Time=0 in that same tick.
The same owned State 0 AIR/state cursor advances on subsequent ticks.
Independent root entry screen effects and local root PalFX use their
existing transactions. Existing recognition samples real input, with
action lock and normal buffer expiry; no playable move, physics or damage
runs while the source has no control. The round clock is unchanged.
The source match GameTime counts actual committed ticks, including the
opening, and is carried across rounds. At the first gameplay step
the existing live battle logic runs without re-entering State 0 or
resetting its AIR cursor.

Explicitly refused: missing/edited/foreign host schedule, unmarked
ctrl=0, marked ctrl=1, nonzero terminal, mixed opt-in seats, competing
opening/retirement host, training, target acquisition/relations and
early object spawning. Unlike a generalized native intro graph there
is no new admission for RoundState-dependent native writers, arbitrary
ctrl changes, native movement, attacks, freezes, or object programs
during the opening. User-level scheduler pause is noncommitting;
no unsupported source freeze is fabricated.

The host schedule is a retained completed receipt throughout each live
round. Its snapshot format uses the new independent bounded long-format
offset 2621440000. Restores require the exact authoritative schedule,
correct root plan and actual neutral cursor for unfinished opening ticks.
After the boundary, the regular battle may own movements, attacks, and
other existing domains; the receipt does not force the neutral cursor
to persist. New rounds clear the receipt and bind a new schedule.
Ordinary configurations omit the default field and preserve their old
serialized shape.

## Actual tests

The original public fixture generator
`tools/R19F/native_opening_host_acceptance.py` constructs a real source
State 0 and authored 5900, using the previous paired, generated native
palette/identity/independent-screen-effect corpus and the strictly
proved default neutral AfterImage case. No private package or identity
was read or copied. Prior core red:
`Source pre-intro requires an authoritative fresh team-side match opening`;
the prior source registry separately refused the new explicit domain.
The source positive/negative test suite and core runtime tests retain
the old ctrl=1 path and reject an altered or unbound host.

The old action-only lane is unchanged. The actual five-tick opening
runs both root state cursors, local colors, an independently owned
effect and all five frame observers. The extended bilateral tests
cover early input expiration, a late input triggering on the first
live tick, opposite-seat isolation, scheduler freeze, snapshot replay
and second-round clock/entry behavior.

Cloud full BattleCore (same .NET 8.0.419 host and existing public
fixtures): **5431 collected, 5331 passed, 100 historical fixture failures,
zero skipped**, compared to the retained raw full receipt on
`2f5a7a437e23d986be01479c3d3df759a77d7998` (**5426 / 5326 / 100 / 0**).
Compared the whole multiset of test names and outcomes; the 100 failure
names, normalized error texts and project stack frames are identical.
Five additions are successful (one already published AfterImage test and
four opening-host cases); no older test was removed or changed in outcome.
The source importer dependency-suite comparison is **50 → 52 passing**,
zero skips/errors/expected failures, exactly the two new source tests.
The two mirrored opening tests each commit 78 first-round ticks and
six second-round ticks, check 27 + 6 independent restored next steps
against the actual match, and reject the missing/altered schedule.

Actual pinned Linux Godot 4.7.2 Mono
(`ed1daf0bf`, headless, actual public imported textures/materials and
the existing projection layer) built successfully and ran the native
opening through its normal scheduler and actual frame clock:
4 root palette samples, 3 independent screen-effect samples, 2 at a
colored owner, 66 restored samples / second-round GameTime 65 with
5 actual pre-fight ticks. The old `ctrl=1` native presentation control
reran and retained 4 / 3 / 2 color/effect samples, 61 restored samples
and second-round GameTime 60. The probe checks the real AIR sprite
visibility, shader parameters and independent ownpal effect nodes, not
render pixels; it does not activate the ordinary GameRoot menu/intro flow.
No Windows/Vulkan or complete original-engine match is claimed. The
real original-package dependency counts are not recomputed, and the last
authorized same-source audit still reports zero complete real-character
links/runs.

Next: a separately proved native opening state graph (including its own
animation clock, explicit random/identity decision order, actual source
transfers and boundary to State 0), plus presentation host scheduling
integration where applicable. The actual common State 0 Turn and death
transfer keep their prior explicit missing-capability status.
