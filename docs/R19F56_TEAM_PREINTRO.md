# R19-F56B2: first team-side pre-intro helper

This experimental isolated source domain has two distinct pre-fight
providers. Earlier F54/F55 output has its same RoundState=1 mode-zero
guard. The new timed, control-locked route has an exact source condition:
RoundState=0, RoundsExisted=0, the actual same-seat helper count is zero,
and the actor is the untouched living root. It does not perform a fake
mode-zero or one-shot check. A retired helper can be recreated on a later
eligible pre-intro frame. An actual helper can cross into phase 1 and
finish, but no new instance of this creator is born in phase 1 or live.

The isolated host must call the match's explicit `PrimeSourceOpeningInputs`
with real ordered pre-intro and intro samples on a fresh paused match.
Regular `PrimeOpeningInputs` is not a second entry for that source domain.
An opted-in later round cannot skip its explicit opening on the strength
of a previously retained mode; direct live Step at frame zero is refused.
Both team-side ages are taken from actual completed match rounds under
this two-seat model (draws count; a changed actor does not reset the
side's age). Native no-team fallback, adjustable team topology, and the
unrelated post-match RoundState=0 are not admitted by this host. Later
rounds require the existing genuine carried mode on a retained native
slot. If a replaced actor lacks a ready mode and its exact native
creation guard is false, no default or synthetic helper is invented;
live runtime rejects the incomplete root.

The host admits at most 120 supplied pre-intro samples and the same
11 ordinary intro samples, without advancing match timer, root
movement, collision, or active play. It assumes stationary live roots
with no competing opening writer and excludes authored root opening
state transitions from its claim. Native keyctrl command sampling in this
period is admitted only with a live timer and no no-input or freeze path.
Native RoundState=0 is only one
predicate inside the full engine's prelude: native reset enters
State 5900 before its own 190/0 path, and a real imported character
must separately close its root start/intro and its helper body.

The optional schedule, explicit round/side ages, and frame cursor
are preserved in `BattleCheckpoint` before live handoff. The paired
simulation checks that the restored schedule equals its committed
schedule and matches current authoritative match ages. The first
live tick consumes the completed opening marker; it cannot consume a
partial timeline, unresolved palette provider, or active pause. Old
checkpoints with no such domain retain their prior format and fields.
This validates deterministic continuation with the same battle plan;
it does not install a renderer or native scene host or add general
practice/replay entry into an arbitrary native opening phase.

Pinned reference: [native RoundState and separate pre-intro](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/system.go#L1887-L1910),
[side-specific RoundsExisted and the distinct teamless fallback](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/char.go#L6353-L6358),
[native command update and input wait](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/char.go#L13861-L13952),
[accepted rounds and Turns advance both side counters](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/system.go#L4401-L4446),
[native first round root State 5900](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/system.go#L2556-L2574).
