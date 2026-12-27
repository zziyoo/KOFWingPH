# Q51 — second actual original controlled forward/back walk

Independent hidden candidate after Q50. The second authorized source,
Kyo-OrochiType, now supports real horizontal input and public standing/
walk state transitions through its actual ordered -3/-2/-1 source globals
in the same BattleSimulation host. This is not a synthetic fighter,
precomputed trajectory, native render, or full-role import.

Generate the private product using
`python tools/Q50/product.py --walk --archives <private-archives> --engine
<pinned-engine> --out <private-product>`. SHA256
f044ffc41f7cb13e862a2ee1904e86069a85f53f996fafe516743d37a87e3a14.
Q50 empty-input product regenerates byte-identically and retains its
30-tick boundary. Q51 uses Q51/C/ActualQuietWalkSource checkpoint schema
and a separate 112-tick bounded controlled domain, with the first two
idle steps retained for source bank initialization. No original archive,
private source/AIR, private product, asset or binary is committed.

## Source input, motion and globals

Actual source command inventory distinguishes forward/back hold,
double-tap FF/BB, repeated-direction AI commands requiring many edges
with time zero, and commands requiring buttons or vertical directions.
Only immediate held forward/back observation from fresh physical
horizontal input is admitted. A second same-direction edge inside the
source double-tap window is rejected; no run, backdash, AI or attack
commands are guessed. The original identity remap and default buffering
are checked.

Source public State20 selects AIR20/21 and native authored walk velocity.
On release the selected public State0 body executes; original
stand-friction threshold 2 is applied before motion, producing one
residual movement step in each tested braking sequence. Binary32 motion
and .85 friction follow the established pinned public-state host
contract. AIR clock and loop, source Time and per-seat world position
are checked independently. Native source globals execute in order
including actual conditional debug, short visual effect/no-shadow and
channel-stop requests. Debug enemy observation is tested with source
seat order (earlier actor has already advanced). Variable22 preserves
the actual source life value across state-clock resets. All other
admitted integer variables remain zero. Random gates consume the
actual source draws even when AI is disabled; verified per actor and
per state-entry clock with the independent source RNG.

The Q50 auxiliary request scope remains: no actual Explod allocation,
visual or sound playback; no gameplay consumers of the admitted ID6000
in this bounded path. Native source was used as semantic reference,
but no native engine binary was executed.

## Verification

`dotnet run --project tools/Q51/WalkCheck -c Release -- <private-product>`:
four seeds, 448 actual dual-seat steps and 448 exact state/event
checkpoint replays; 248 walking actor steps, 648 idle actor steps
(including 52 residual-motion braking steps), 104 state transitions.
24,304 actual shared RNG draws, 5,824 actual auxiliary source requests.
20 negatives across early input, non-horizontal input, double-tap,
forged host marker and end of admitted scope. Source motion, AIR clocks,
life/power, variable bank, per-step request operands/order and prior
snapshot immutability checked.

Previous Q50 owner remains distinct. Full package closure 0/5.
Next: actual source Kyo normal input and attack body (State200),
then contact and full source reaction; still no formal exposure or main
change.
