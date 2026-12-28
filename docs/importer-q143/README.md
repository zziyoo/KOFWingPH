# Q143 — source-owned detector with a native-ordered actor queue

Exact parent Q142 `7660291cbe812b9033932e175aea48b09199d3c9`.
This is an opt-in executable queue and source detector subhost, with a real
native differential oracle. It is not yet the BattleSimulation role host.
Non-detector controller bodies and physical command decoding remain outside
the new subhost. All five whole-package final links remain 0/5, main and
character visibility unchanged.

## Native instrument and actual corrections

The authorized original Terry98 and CloneZero2000 archives and pinned engine
source are identical to Q142. The new instrument reuses Q142's actual
headless engine setup and records priority input, actual actionRun order,
negative pass entry and return, detector body input truth, allocation,
mark, owner-wide NumHelper and physical prune. Only the private engine
copy's observation points are changed. Two independent builds have
identical instrumented char.go SHA-256
`721e610f5ab464820943b687a1f11150151caa0592b9756e1fca73f28151bf21`.
Every original Q142 observation is byte-identical for all eight routes;
179,310 selected Q142+Q143 observation rows repeat exactly, ordered SHA-256
`07f772b7ac28c9e9df784df54161b67d47fb50504169b2d829044c5273469c56`.

Native facts:

* CharList.updateRunOrder sorts runfirst and runlast (when only one
  present), attack first, idle roots, remaining roots, idle helpers, other
  helpers, then ascending real actor ID. It resets both priority flags.
  New actors append to the current sorted list and run in the birth pass.
* State30000 has MoveType A in its source header. **On the new actor's
  first actionRun entry it still has native default MoveType I**; the
  stateChange2 between negative and positive passes commits A. Surviving
  detectors then sort as attackers starting on the next tick.
* Source -1 site86 checks owner-wide NumHelper(30000) and **its caller's**
  local var59, not root var59. Source site95 has a root-only gate, then
  redirects to the live detector bank. Site95 ignores hitpause, site86
  does not. At tick170 an earlier actual State200 change from -1 ends the
  pass before either site. On ticks174–184 the actual root hitpause skips
  site86 but site95 still queries the owner count. Detector body remains
  operative in its own clock.
* The first live detector marks at t5, after root var59 has latched -1 at t4.
  The tick5 new menu detector has slot6, **not slot4 of the just-marked
  original**. Marked actors disappear immediately from NumHelper but keep
  their physical slot until reverse-order prune. The next birth uses
  free slot4 at t6. When menu7600 retires on t7, the mode helper at t8
  takes its lowest available slot. The transient detector parent then
  becomes command99999. At first Ctrl, additional original helpers occupy
  slots and the detector uses the next available slot, never recycling
  its numeric actor ID within the observed round.

## Executable scope and verification

The new importer module compiles the actual site86, site95 and earlier
State200 source anchor from the same original selected source. It binds
Q135's real seven-controller State30000 product, exact engine pins and
archive authority. Product SHA-256
`85adfd537e0ddcaa002fc29ddac20d4ce37cc6384a6ad90c4ca7166356a6c0fe`.
The queue is independent of any trace: owner-specific source authority,
priority/ID order, append, marked-vs-physical slot ownership, immutable
identity cursor, source-only detector allocations, and tick-boundary
copy/restore. A detector birth enters I and commits A in the source body.
Only an explicitly observed earlier State200 transfer may bypass the
detector sites; own and root variable scope are separate.

The **differential test** supplies actual *other* actors' birth/mark
requests and unrelated current MoveType/priority, plus the native named
command truths and hitpause/early-transfer boundary; these are not claimed
as implemented other bodies. It does NOT supply detector allocation IDs,
slots, parent selection, mark or counts to the executable code, and does
not use a stored trace inside the host. It compares all those outputs
and the full dynamic queue/order to native events afterward. The synthetic
dual-owner test additionally drives a schedule without native traces and
exercises exhaustion, owner isolation, both priority flags and the prior
normal/hitpause boundaries.

| Verification | Count |
|---|---:|
| Native matched routes / ticks | 8 / 3,360 |
| Actual actionRun invocations | 32,426 |
| Actual source detector body invocations | 3,364 |
| Owned negative-pass invocations | 12,788 |
| Actual owner detector count queries | 16,096 |
| Detector births / marks | 1,668 / 1,664 |
| Same-tick transient birth/mark (subset) | 1,660 |
| External non-detector allocation requests | 68 |
| Reverse physical prunes (all actors) | 1,672 |
| Complete tick-boundary restores and recomputes | 3,360 |
| Independent synthetic births/marks / capacity denials | 10 / 10 / 4 |
| Synthetic foreign ownership/schema/phase refusals | 12 |

Q135's original 130 dual-owner steps/restores, 11,440 controller visits,
six detector cases and six refusals still pass, product unchanged
`16bd6ada2851c79eb8434b4196d2926f6e91c604de602cab3f96b567cf8385c5`.
No changes to existing Core, host, snapshot serializers, or public role
assets. The next gate is porting the executable actor queue into C#
and linking original opening/command/Reserve/mode bodies with actual
BattleSimulation input/clock, rather than feeding external per-tick requests.
No large private binaries, archives, or raw traces in Git.

## Reproduction

With the original authorized archives and Q142 pinned engine source plus
native toolchain/dev sysroot available, run from a checkout of this branch:

```sh
python tools/Q143/native_queue.py --engine /private/pinned-engine --archives /private/archives --out /private/native-a
python tools/Q143/native_queue.py --engine /private/pinned-engine --archives /private/archives --out /private/native-b
python tools/Q143/check_queue.py /private/archives/terry.zip /private/pinned-engine /private/native-a /private/q142-observed /private/native-b
python tools/Q135/check.py /private/archives/terry.zip /private/pinned-engine /private/q135-command.json
```

All outputs remain private. Use the Q142 documented native setup; no
native replay is substituted for Core development.
