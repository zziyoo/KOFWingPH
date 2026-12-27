# F7 native wake-up audit on Windows

This run extends candidate `72e805954c3f191e3f993a789a40ca347614f2e4`.
It accepts the receiver's 5120 clock and a bounded walking 1500 recast
in the hidden mirror. Character visibility, the F6 checkpoint format and
the 1500 image are unchanged. The original cloud results are preserved
below as historical context. [Windows counts](windows.json) contain no
raw inputs, character files, executable or replay.

## When protection expires

Ticks are zero-based. In the standard chase, 1500 captures at 94 and
debits at 196. SelfState returns the receiver to its own library at 292.
Both target links clear at 345 on entry to 5120. Control returns at 372.

* At 371 (5120 body time 26) slot 0 gets one all-state tick, then 13
  NT/ST/HT ticks. Slot 1 gets four all-state ticks.
* At 372 preparation decrements the slots to 12 and 3. The **next 5120
  body overwrites slot 0** with one all-state tick before the request
  for state 0, its initialization and the attribute check. The committed
  pair is 1 and 3.
* At 373 and 374 only slot 1 survives, with two ticks and one tick
  respectively. At 375 both are empty. Close NT and ST attempts can
  acquire at 375. HT was observed in the mask only.

The observer was built locally from Ikemen GO
`5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0`. It records the existing
slots before decrement, around controller execution, at the attribute
gate, on commit and after load. Ikemen checks attributes before collision.
For the supported root pair the observer independently measures depth
and box overlap on scratch copies. It does not re-evaluate a trigger or
apply a second hit. Two normal-speed controls (NT 373 and ST 383 on
seat 0) matched the shared observations of the accelerated runs.

## Native results and classification

The 56 original plans and 80 controls ran on both seats in total, giving
136 ordinary/load pairs (272 runs, 77,630 ticks per stream). Each load
run saved and restored every tick. All events and both loaded roots
matched, normalizing only null versus empty target lists. Counts below
use one stream. Short and extended controls can repeat an opening.

* 30 active ticks never reached the attribute gate. Of 236 active
  checks, 150 missed geometrically, 24 overlapped and were rejected,
  and 62 acquired. The 150 misses include 54 with an immunity event.
  A rejection alone cannot establish contact. Twelve fallback 215
  strikes are tracked separately.
* NT entered 800 at 369–371 without reaching the gate, was rejected
  in range at 372–374 (six checks), and acquired at 375–387. The 26
  acquisitions supplied 910 new 810/820 bind positions across both
  seats. All seven source windows matched. At the wall the issuer
  shifted back 30 units on the first bind in each run, so committed
  positions must use the issuer at end of tick. The original 70 F3
  positions still match. The full 800 move remains unregistered.
* Dash ST supplied the other 18 overlapping rejections. For starts at
  373 or 374, the same HitDef acquired at 375 on active tick three or
  two (four cases). Neither the dash nor this late acquisition is
  enabled in the runtime.
* With straight walking, first-active ticks 370–381 produced no grab,
  including out-of-reach checks at 380–381. Ticks 382–388 acquired on
  both seats. **No straight-walk check proved an overlapping rejection.**
  The delayed openings and the dash are independent controls.

## Runtime boundary and regression checks

The new crossing is limited to the short standard full-life mirror,
first contact at 94, an uninterrupted forward walk from SelfState,
a stationary receiver and first-active ticks 370–388. The receiver's
two slots are derived from the validated contact and recovery timeline.
The contact solver uses the existing first-active receipt. Restore
rechecks the ledger and action position, with no new mutable timer.
This does not model arbitrary HitBy filters or all issuer states.

The walking replay checked 38 matches and 25,232 ticks against native
observations, including 52 throws, 14 repeat captures and 1,612 receiver
slot samples. Continuous and independently restored Core checkpoints and
events agreed at every tick. The classifier initially failed four of
five tests. Both walking tests initially failed, as did the two later
receiver-motion counterexamples. All eight classifier tests and all 80
focused Core tests now pass. In-range solver tests use a controlled
position and are separate from the physical walking replay.

* The retained F6 38-match checkpoint set verified for 24,068 ticks
  (15,734 execution ticks). Fresh records agreed byte for byte. The
  report counted 58 each of binds, payments, transfers and returns.
* Full Core passed 6,260 of 6,260. The importer sweep across 162 modules
  passed 670 of 717 with 47 skips and no failures. Compared by identity
  and multiplicity against stored same-machine F6 results, all 6,249
  Core cases and all 714 importer outcomes were retained, including
  skip reasons. F6 was not rebuilt for this comparison. The eight
  standalone observer tests are outside the importer count.
* All 14 rows across five packages compiled (5 standard, 5 ordered,
  4 neutral). Their gap lists and E20 facts still match F6. All 14
  remain incomplete, with zero full links, runtime or release approvals.
* Local Godot Mono Debug and Release builds passed with the existing
  CS8602 warning. The headless title → menus → selection → versus →
  active PvP round ran with 12 atlas fallback warnings in the isolated
  checkout. A temporary import of regenerated pages reached the same
  round without warnings or errors. Both profiles matched all 2,276
  sprite regions, but only five of eight page fingerprints matched
  the historical package (002–004 differed). No release art, visible
  rendering, export or interactive controller acceptance is claimed.

The smallest remaining runtime gap is the physical 100/101 dash into
1500 and its second/third-active capture receipt, including restoration
on both seats. This audit leaves that path rejected.

## Reproduce privately

Use a fresh directory on the same private volume as the pristine F6
match template, the pinned offline Go/MSYS2 toolchain and the existing
private images. Keep all caches, temporary paths and output on that
volume. Run the following from the repository root in the prepared
PowerShell environment. The probe hard-links static inputs and gives
each run its own writable configuration and trace. Use strict audit
mode for acceptance.

```powershell
$native = 'tools/R19RootThrowReal/Native'
python -B "$native/build_wakeup.py" $engineGit "$work/engine" $bash
python -B "$native/wakeup_probe.py" $work --match $match --slot-observer --speedtest --extended
python -B "$native/audit_wakeup.py" $work --normal-image $env:R19_NORMAL_BIND_IMAGE
python -B "$native/test_wakeup_probe.py"
dotnet run --project tools/R19RootThrowContracts/Replay -c Release --no-restore -- --image $env:R19_REAL_PROGRAM wakeup $work
```

---

## Historical cloud increment at 72e8059

The following text and the original receipts describe the earlier
cloud run only. The Windows results above supersede its pending checks.

### F7 cloud increment finite repeated TargetBind schedules and recovery audit

Parent `2ca84bedf4792659008fa76d1b9d6707202db70c` (F6). Candidate
does not expose another playable character, a complete 800 throw, or the
unproved wake-up overlap. New native runs require the Windows observer.

### Verified source schedule

The actual 800 S,NT entry links to 810/820, distinct from the earlier
1500 S,ST. From the intact authorized ZIP, the compiler lowers all seven
810 TargetBind controllers into finite, non-overlapping issuer AIR
element windows, with ordinary one-tick lifetime, local signed X/Y and
stable controller order. It refuses selector, duration, clock and
ambiguous-window changes. The pinned F3 `nt0` / `nt1` captures contain
35 binds per seat (70 total). Every source-derived tick, relation,
offset, mirror and committed target coordinate agrees. Both captures
contact at 51, payment at 101 and return to own library at 133.
They stop before the full wake-up sequence. No new native run is
claimed.

The runtime `RootBindSchedule` is used by the existing F6 source-linked
1500 execution path. The new 800 sub-image is separately fingerprinted
and loadable only into the internal finite binding operator; its 70
coordinate results match the stored native records. It cannot be
registered as a full move. Arbitrary image bytes, unsupported state
pairs, overlapping windows and out-of-window ticks are refused, or
produce no operation. The old 1500 image is unchanged byte-for-byte.

### 5120 recovery boundary

The real State 5120 has three NotHitBy commands:

* A one-tick all-state mask in slot zero refreshed on each body call.
* On the final animation tick, slot zero is replaced with a 13-tick
  all-throw mask (NT, ST, HT).
* The same final-tick call sets slot one to a four-tick all-state mask.

Do not simply use 13 post-wake-up immunity frames. The next 5120 body
may overwrite slot zero before ChangeState 0. Ikemen decrements
positive HitBy timers in its action preparation, before controller
execution when not in HitPause; it combines non-stack slots
independently at the attribute check. The source traversal and native
contact ordering still need to be verified at this exact boundary.
The F6 wake-up overlap rejection remains in force.

Prepared `Native/wakeup_probe.py` (under tools/R19RootThrowReal) for
56 dual-seat physical-input scenarios across the expected recovery
boundary. The probe uses the already witnessed chase, then tries
800 or 1500. It retains a separate unclassified-miss outcome when
no immunity event is observed, never treats a distance whiff as a
proven immunity rejection, and requires plain/restore equality.
These plans were statically checked, **not live-executed**. The native
observer must additionally capture the two active HitBy slots and
the timing of reads/writes to certify the precise remaining timer;
the existing observer only records a rejection, not the slots.

### Reproduction

Use a fresh private directory, the authorized ZIP, and no public
archive or image upload:

```sh
PYTHONPATH=tools/MugenImporter python -B -m mugen_importer.root_throw_bind_schedule PRIVATE_ZIP PRIVATE_IMAGE --hidden --receipt PRIVATE_RECEIPT
PYTHONPATH=tools/MugenImporter R19_ROOT_THROW_ARCHIVE=PRIVATE_ZIP python -B -m unittest discover -s tools/MugenImporter/tests -p 'test_root_throw_bind_schedule.py'
R19_NORMAL_BIND_IMAGE=PRIVATE_IMAGE R19_REAL_PROGRAM=F6_PRIVATE_IMAGE dotnet test tests/BattleCore.Tests -c Release --filter 'FullyQualifiedName~R19RootBindScheduleTests|FullyQualifiedName~R19RootThrowTests|FullyQualifiedName~R19RealThrowTests|FullyQualifiedName~R19ImportedThrowTests'
```

72 focused Core tests, 20 focused root-throw Python tests (including 3 new source-specific tests), deterministic
image regeneration and 70 observed binding positions passed on Linux.
The original 1500 full replay is separately verified against the
retained private F6 inputs and checkpoints. See [source receipt](receipt.json).

Full F6 checkpoint replay: all 38 matches, 24,068 completed ticks,
15,734 execution ticks, and every native comparison/digest retained.
The first Linux verification completed all per-frame checks and all 38
session hashes but failed the last summary-byte comparison solely
because the archived Windows summary is CRLF. The archived JSON was
preserved, a private copy normalized to LF (only line endings), and the
complete verification reran successfully. No frame or event bytes were
changed, and no save data was uploaded.

The separate `build_wakeup.py` extends the fixed F3 observer with
read-only snapshots of existing HitBy slots before/after NotHitBy and
before the exact attribute gate, also on end/loaded records. All
three hooks were matched against the fixed native source files in
cloud. No executable was built. On the user's Windows PC, build into a
fresh D-drive directory, copy the resulting executable and
`wakeup-observer.json` into the isolated match workspace's
`engine/`, and run `wakeup_probe.py D:/PRIVATE_F7 --slot-observer`.
Keep each raw trial private, compare ordinary and restored streams.

Full cloud Core: 6,152 passed, 100 failed due to missing generated local
Terry profiles (same failure-name fingerprint as the D8/D9 same-host
runs). 6,252 total; F6 published 6,249 with the private data supplied.
This is not a clean full-suite pass or a separate same-host F6 baseline
run. See [acceptance.json](acceptance.json). No native executable,
source character package, or private replay was committed.

The full Python sweep was interrupted on the cloud before its final
summary; no full Python pass count is claimed. All 20 focused
root-throw Python tests completed, including the three new cases.
