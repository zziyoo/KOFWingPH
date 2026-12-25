# R19 M2c8 — exact own Invisible assertion and R19S scheduler boundary

Parent: `ebac1d3ceca4dbd2d60bf2a5c817670d1f7f1aac` (M2c7);
its push CI 51703521574 completed successfully.

## Source evidence, not a second flag

The independent R19M redacted metadata (0e1558e,
docs/r19m/helper30000-corpus-evidence.json) records State 30000's
second controller, line 2722, as AssertSpecial with exact constant
trigger 1 and one Invisible flag. No NoShadow flag was recorded.
In pinned public Ikemen source 5dac5caf:

- char.go blob 82c17cfd35a9a404979b97f0aa708b10a441e837:
  Invisible and NoShadow are distinct bits (lines 51–57);
  setASF/asf/unsetASF (5184–5194) operate on the receiver alone.
- bytecode.go blob f8e6981c11a59f191220192473ba185c3e5bb9f1:
  assertSpecial.Run (5555ff) sets or clears the selected actor's
  supplied flag, not a global or additional flag.
- char.go 13560ff: cueDraw puts the ordinary sprite and the nested
  shadow/reflection gate inside !Invisible. That does *not* imply
  the separate NoShadow bit is set. The earlier afterimage enqueue
  is not part of this ordinary body gate.
- char.go 12371 resets nonretained flags under its version/hitpause
  condition. The current noncontact input actor has no own hitstop;
  no general paused visible-body or afterimage semantics are inferred.

The probe executes the unchanged pinned asf/setASF/unsetASF bodies
on three independent synthetic actors, checking four flag isolation
and clearing observations. Draw/reset checks are static source
anchors, not pixels or full engine observations.

```sh
GOCACHE=/tmp/r19m-go-cache python -B tools/R19M_NativeTailBankProbe/invisible_probe.py --source <pinned-src> --go <go>
```

## Admitted runtime subdomain

Accept precisely one ordinary repeating Invisible-only controller with
constant true condition on the already nonpresentation, noncontact,
direct native-command A actor, using its own exact typed -1 sync
creator. No extra field is fabricated. This runtime already never
projects a body for this input actor; the ordinary ordered controller
now records its own execution without mutating the root or another
helper. Its local firing tick is validated against the surviving
actor's completed clock at checkpoint restoration; the existing
Invisible/NoShadow pair for ordinary visible inert actors retains
its original rules. Conditional, duplicate, one-shot, hitpause
override, shadow-only, paired-on-native, visible, inert, untyped and
other phase variants remain rejected. No generic IsAsserted expression,
redirection, spatial actor, native opening, HitBy or AttackDist
admission is added.

## R19R and R19S: requirements for the next scheduler stage

Re-read R19R 0051e536's report and reduced evidence, and R19S
4f7216a34d2015050c1fb7a8ee8ca87a441ad98f's report, corpus and
reduced live evidence. These are independent instrumented native
measurements, not our own rerun or a NewKOF live verification.
The following check of the pinned reduced R19S JSON verifies
aggregates plus root creation and ownership records:

```sh
python -B tools/R19M_NativeTailBankProbe/r19s_contract.py <parent-helper-live-evidence.json>
```

- 8 scenarios / 2046 frames, 13 recorded primary births (8 primary
  writes and 8 root writes), 1258 ghost births and same-frame
  destroy/removal, no ghost cmd initialization or writes. Report
  header's 1216 ghosts/8 primary instances is inconsistent with its
  final reduced JSON; use the latter counts.
- Per recorded seat at frame 0, slots 1–4 are 40000, 7600, 99999,
  30000, keyctrl masks 8,9,9,9; first shares the root's command
  table, latter three own command buffers. R19S static corpus proves
  the first three creation blocks are effective State -2, not their
  printed bracket label; 30000 creation is in State -1.
- In both mirrored long prehold cases, 7600 generates 302 ghosts
  across f2–303 before its own destruction, then 99999 generates
  41 across f304–344. Command initialization happens after the
  action pass, and ghosts leave before that phase. In R19R the
  reduced scenarios already total 478 births/removals. Neither
  result proves +1 is universally unreachable.
- Existing `PrepareNativePriority` previews only already-live A
  actors; `Advance.Create` queues independently clocked newborns
  but the plan rejects mixed -2/-1 birth populations and child
  native input creators. `StepNativeOpening` rejects accepted
  object births. Merely relaxing any one rejection would not
  implement the observed order. Next: separate ordered root -2
  creation and shared -1/body phases with a seat-local temporary
  transaction; distinguish actual creator-local variables from
  root bank reads, destroyed-but-not-collected actors from live
  selectors, and command init after surviving births. First use
  original two-creator regression, with actual local state and
  native priority order, not a direct root birth when root latch
  is nonzero or a synthetic phase constant.
- Preserve the 7600 threshold/timer controller ordering, its
  dependency on 40000 and actual root state/animation exit.
  99999's persistent input latch and root -1 early ChangeState
  stop are separate proof obligations. The native source's
  actual opening, multi-round, SuperPause, full archive importer
  and whole character remain unclosed.

## Verification

Original BattleSimulation fixtures cover both seats, birth firing,
root sync and retirement, independent scripted Pause, checkpoint
round-trip, forged missing assertion, and 11 rejected domains.
Red: 3 positive cases rejected at the missing visibility support,
11 negative cases passed. Green: 14/14. Native flag probe 4/4;
R19S reduced evidence contract passed.

Focused runtime suite: 197/197 (includes existing ordinary own-projection
coverage); targeted Python bank/clock/round-host suite 31/31.
Same-host Release BattleCore baseline 5460/5560 passed, candidate
5474/5574 passed. Exactly 14 new passed test identities; no removed
or skipped cases. All 100 historical missing-private-fixture failures
matched test identity, exception message and stack with only source
line numbers normalized. No new failures or changed historical failures.
No shared importer, CI workflow or existing tests changed.
