# F7 cloud increment: finite repeated TargetBind schedules and recovery audit

Parent `2ca84bedf4792659008fa76d1b9d6707202db70c` (F6). Candidate
does not expose another playable character, a complete 800 throw, or the
unproved wake-up overlap. New native runs require the Windows observer.

## Verified source schedule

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

## 5120 recovery boundary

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

## Reproduction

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
