# Q14 — selected public crouch 10/11/12 local program

Parent: `eb09d001eb56dc22fa01d157c20401dd31fde36a`.
The actual public Ikemen StateDefs at lines 40, 54 and 65 are compiled
and executed as an **isolated source product**. No new BattleSimulation
source root is admitted, no new whole-character link is claimed.

## Source semantics and scope

Use the same Q9 pinned public engine source triplet, first-winning
archive library selection and archive/AIR identity checks. A local
40-style surrogate is not created; any local 10, 11 or 12 shadow
rejects the whole selected crouch product. The nested line-anchored
parser now recognizes VelMul and ChangeAnim, preserving all existing
source 40 instructions and receipts.

* State 10: Time=0 multiply x by binary32 .75; compare the absolute
  velocity against the actual explicit owner crouch.friction.threshold;
  clear x only when strictly below; at AnimTime=0 request State 11.
* State 11: return from already selected AIR6 when it ends, then apply
  the velocity threshold. Held AIR11 is required; optional AIR6 must
  be finite and owned. No entry into AIR6 is inferred from this body.
* State 12: on exact AIR end request State 0. Both ChangeState
  instructions omit ctrl; preserve the incoming control flag.
* C-physics post-position friction multiplication is evaluated using
  binary32 owner crouch.friction, separated from the controller pass.
  Zero-velocity State 12 can advance locally; nonzero standing
  friction/origin-scale cutoff are explicitly not admitted. AIR10
  and AIR12 are finite, unique, nonattacking; no default constants,
  hidden asset, position integration, controller scheduling or native
  negative-state inputs are inferred.

The C# local evaluator verifies the exact ordered instruction digest,
source headers, owned durations, control inheritance and binary32
value domains. It rejects illegal clocks, unknown AIR, illegal
advance after a transfer, and nonstationary S-physics clock advance.
Source dependencies 10→11 and 12→0 remain unclosed/unlinked until
a separate actual host is verified.

## Verification (cloud only)

* Red: missing generator, then C# probe failed to compile without
  its evaluator. Green: focused Q8–Q14 Python **28/28** including
  local shadows, malformed friction constants, missing/invalid AIR
  and optional guard AIR inventories.
* Four original synthetic package variants (two roles, with and
  without AIR6), eleven signed/zero velocity values and both incoming
  control choices. **88** source sequences (88 requests for 11 and
  88 for 0), **1,512** actual local controller passes and **1,512**
  serialized local cursor replays. 1,100 binary32 velocity checks,
  four AIR6→11 switches, 12 invalid program/cursor/advance rejects.
  Entry into 12 is supplied as an explicitly separate stationary host
  event; this is not a proven end-to-end native crouch-input sequence.
* Q13 16 generated JSON documents and Q12 two isolated source JSON
  documents are byte-identical. Q13 actual public jump host
  1,400 steps/restores, 20 jumps and returns, unchanged. Q12
  local source 12,288 passes/replays unchanged. Existing CS8602
  warning remains.
* No full Core/O2/Godot/Windows tests, no native engine trace or
  private original packages. Actual original whole-package closure
  remains 0/5, no formal roster changes or main merge.

```sh
export Q8_IKEMEN=/path/to/pinned-ikemen
export PYTHONPATH=tools/MugenImporter:tools/Q8
python3 -B -m unittest discover -s tools/Q8 -p 'test_*.py' -v
python3 -B tools/Q8/common_crouch_archive.py --out /tmp/q14-crouch
dotnet run --project tools/Q8/CommonCrouchCheck/CommonCrouchCheck.csproj -c Release -- /tmp/q14-crouch
```

Next: an explicit controlled stationary crouch-entry/held/release host
using these selected source bodies and exact owner AIR, preserving
source control/clock and old snapshots. A new host must separately
prove input permission, standing return boundary, held animation,
interruption policy and actual step restoration; do not claim a
guard recovery path just from its local AIR branch.
