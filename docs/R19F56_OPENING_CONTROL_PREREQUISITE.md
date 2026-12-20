# R19-F56A: authored control at input-helper birth

A keyctrl-enabled native Helper is initially requested with Ctrl enabled,
not born as an ordinary control-locked root. At its first action the shared
-1 phase precedes initialization of its buffered StateDef. Its command list
is still absent until the later native tick. After initialization an
explicit authored Ctrl=0 keeps the supported helper inert, while Ctrl omitted
preserves its earlier control. The inert keyctrl=0 instantaneous F54 helper
does not gain this input path; its earlier sidecar remains valid.

F56 requires an explicit Ctrl=0 for timed input helpers. The first shared
-1 guard may exclude this opening with literal RoundState=2. Otherwise the
first guard must be Ctrl and the source must be a pure ChangeState with a
positive named Command on every possible Boolean route. On birth the CMD is
necessarily false, and Ctrl is false on later eligible samples. Evaluating
unknown terms, random, assignments, and unproved redirect conditions before
a false CMD is not equivalent to omitting the phase. No unsupported -4/-3
phase is silently discarded. Both typed role and plan now require the
control proof on that timed branch; stale pre-proof timed output is
deliberately refused. Immediate legacy output does not carry the new tag.

Pinned Ikemen-GO 5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0:
[helper birth control](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/char.go#L7229-L7263),
[pre-body native negative states](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/char.go#L12434-L12469),
[no CMD at birth](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/char.go#L5686-L5698),
[fresh own CMD list initialization](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/char.go#L13034-L13045).

Supported via original-owned archives and ordinary paired gameplay only. The
guard does not implement the native full pre-intro host, controlled helper
movement, arbitrary global controller execution, or actual role linking.
A separate pre-intro state and team-side RoundsExisted are required for the
audited real creator; treating the existing RoundState=1 sample as state 0
would wrongly introduce it in a different native phase.

The competing neutral KO egress remains unlinked. Native Alive observes
the real KO flag, not health, and it is latched only during eligible
actionFinish after hitstop/pause and NoKO gates. Ordinary lethal contact can
already own a get-hit state, and native 5030 is forced only for the matching
idle root cases; it is not an authored 5050 replacement. The audited real
5050 body also has dynamic AIR, authored vertical acceleration/protection,
and a real landing and fall/wakeup/death chain. A false root-to-5050 jump at
zero HP, a forced generic 5050, or treating that entire chain as a standing
adapter is not part of this prerequisite.
