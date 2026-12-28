# Q142 — native Terry98 opening and first attack reference

Exact parent Q141 `2f3ac35243a29e76fed2446d754f3927314c303a`.
This is a **real native headless observer**, not a new BattleCore
implementation or an installed character. Five whole-package final links
remain 0/5; no main, roster or visibility change.

## Setup and authority

Recovered the two originally authorized private ZIPs at their exact
frozen fingerprints: Terry
`299203338248952735fd33b4951aba84b39580123290abd8ac70387580ff4698`,
CloneZero `1fa306b8cf7d74721b6ce294f4696a2e25b0fd5ad743d8c479b333b010bfa4e4`.
Fetched only Q74's 98 specified upstream source/text/shader files at
Ikemen GO `5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0`; the exact
inventory SHA-256 is
`a4ed2ebff78a307f5a332e70e27aa45a73494499920ec4007f97838eedcc05bb`.
Built the genuine Q124 native package with verified Go 1.27.0.
Initial attempts failed on unavailable development headers (GL, GTK,
SDL2, FFmpeg, then xmp); resolved by locally extracting the official
Debian dev packages and libxmp into a private temporary sysroot. No
system packages or public/private repository assets changed.

First ran **unmodified** Q124 observer: eight CloneZero control
matches (2,104 ticks) with the exact old control digest
`638d714f3097527350b96639c3b4367ad359f8b2e60b459c929d17d9cfcece51`.
Eight Terry slot 1/2/4/12 idle matches, each seat, 2,880 ticks,
digest `05054cda88612d695c66e38121b8a08b8b5f61a137168f981f67bc997a04bb1b`.
No target sound/graphical rendering is initialized; the previous Q124
palette texture sink is retained.

## Native opening and real attack

New private observer inherits actual Q124/Q74 round, input, action
queue, collision and global tick order. The only instrumentation in
an isolated engine *copy* reports actual LifeSet return values and
var59 writes from the original methods. It does not write game state,
alter controllers, alter the random stream, or replace native actors.
Root/helper queue and lifecycle are observed before action, after
actionFinish, and after global tick. No raw logs are committed.

| Original slot | Policy | Native state 190 | 193 | State 0 | First Ctrl | First actual normal |
|---|---|---:|---:|---:|---:|---:|
| 1/4, both seats | idle | 0 | 1 | 303 | 307 | not input |
| 1/4, both seats | A at 4, Start at 7; X after both control | 0 | 1 | 164 | 168 | 170 → 200 |

Four physical start routes hit the ordinary opponent on tick 174,
46 damage (1500→1454), attacker returns to 0 at tick 193. Defender
power 15; Terry slot 4/ADV power 46, slot 1/EX power 0, no fabricated
power. No KO. Actual root at tick0 LifeSet writes 1000→0 and
0→1000 while alive is true, redLife follows 1000→0→1000.
Opponent WinType becomes actual WT_Suicide (6) and remains through
both calls; after actionFinish Terry is alive at full life, no KO.
This is direct native evidence, not the Q140 isolated hypothetical
LifeSet readback.

Reserve 9900 appears at tick1. On the real normal hit it changes to
9901 at 174 and returns to 9900 at 225. Menu last alive at 6 on early
Start, mode 7500/7510 appears at 8. In idle menu last alive 301,
mode appears at 303. Marker78412 remains counted despite absent sprite.
Slot4 ADV creates helper7530 at first Ctrl; both modes create 8100.
The full positive state0 and these continuing bodies are not yet
linked into BattleCore.

## Critical native correction: detector scheduling

The actual StateDef 30000 is MoveType A, not idle. In the native
action list its attacking-helper priority runs before idle roots when
already alive, even though new children append after the current sorted
queue. On tick4 the actual detector writes local var59=-1 (minus0),
then the root writes var59=-1 in its own -1 **on that same tick**.
At tick5 the original detector is marked for destruction first.
The root itself does not re-create the detector once var59=-1, but
the actual -1 creator site86 is not restricted to root actors.
Both original menu7600 and command99999 have keyctrl[0]=true and
their own local var59=0. At tick5–7 menu7600 is the parent of three
new transient 30000s; after menu retirement, command99999 is the parent
of one per tick 8–419. Each is marked DestroySelf in the birth pass
because the root is already -1. Native NumHelper excludes the marked
actor, and physical slot release to -1 happens only after actionFinish.

Each early-Start route sees 416 unique detector actors: one root
original plus 415 same-tick transients (3 menu, 412 command).
All four routes total **1,660 transient allocation/retirement pairs**.
The queue, parent tokens, exact same-tick var59 writes and physical
slot states are verified; not a claim that Q140 already reproduces
that ordering. The prior root-only source condition remains correct
for the root; it is insufficient to describe the actual child
negative-state scheduler. Next gate must model the true queue
priority and caller-local var59 and owner-wide NumHelper, monotonic
identities, marked vs released slots, while keeping actual root
clock and shared RNG. Continuing Reserve state9901 and 7530/8100
are separately evidenced boundaries.

## Verification

- 8 native instrumented matches × 420 ticks = 3,360 actual ticks,
  both physical seats and both mode selections. 10,080 three-phase
  snapshots. 1,440 overlapping idle uninstrumented Q124 ticks match
  the common root/state/time/animation/ctrl/life/power/position/
  velocity/var59/palette/facing/RNG/input projection.
- Independent first instrumented build (LifeSet only) and second build
  (LifeSet + var59/queue): all 10,080 common snapshots and LifeSet logs
  match. Re-executing the second binary in a fresh process for each
  case matches all selected trace rows exactly, aggregate digest
  `fa5e897b7a8a8c775796c37b6e2c46b73a9cce3e32c3085efbec9f1093240dd7`.
- Assertions cover both modes and seats, first Ctrl, actual attack
  transitions/damage/power, LifeSet/winType/alive, same-tick detector
  ordering, all transient actors, creator parent identities and the
  mark-before-release boundary.
- No Core importer/runtime source changed; no claim of native rollback,
  graphics/physical audio, full Core regression or whole-role linking.

Repro (private directory; use the exact original Q74 engine inventory
and authorized ZIPs, Go 1.27.0, native GL/GTK/SDL/FFmpeg/xmp dev headers):
```sh
python tools/Q124/native.py --engine "$ENGINE" --archives "$PRIVATE_ARCHIVES" --out "$BASE" --terry
python tools/Q142/native_opening.py --engine "$ENGINE" --archives "$PRIVATE_ARCHIVES" --out "$FIRST" --life-only
python tools/Q142/native_opening.py --engine "$ENGINE" --archives "$PRIVATE_ARCHIVES" --out "$OBS"
# Re-run exact instrumented binary per slot/seat/route in a fresh process,
# or re-run the same observer build to a separate private directory.
python tools/Q142/native_opening.py --engine "$ENGINE" --archives "$PRIVATE_ARCHIVES" --out "$REPEAT"
python tools/Q142/check_native.py "$BASE" "$FIRST" "$OBS" "$REPEAT"
```

Raw evidence is private. The source-only probe, checker and summary
are committed. Next direct phase models the actual ordered child
negative-state dispatch using the validated evidence, then opens the
source-driven human state0 on a real BattleSimulation host.
