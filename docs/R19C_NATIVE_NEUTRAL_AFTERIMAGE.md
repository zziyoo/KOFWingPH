# R19C — proved reached-but-nonvisible default native neutral AfterImage

Parent: `2f5a7a437e23d986be01479c3d3df759a77d7998`.
This does not implement a general afterimage renderer, skip unknown visual
controllers, or certify a whole real fighter. It is the exact default
`AfterImage`, `trigger1=Time=0`, `time=1` case in an already proved,
closed ordinary native-root neutral source corpus.

## Fixed original-function evidence

Reference: [Ikemen GO 5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0](https://github.com/ikemen-engine/Ikemen-GO/tree/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0).
The reproducible `tools/R19C_AfterImageAudit/afterimage_reference_probe.py`
checks all 17 fixed public Git blob hashes (listed in its JSON receipt).
The core reference functions are `[char.go 1382–1780]`
([native AfterImage](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/char.go#L1382-L1780)):
actual data type, default constructor, setup, recording, activity test and
cue algorithm are extracted at run time and compiled without replacing
those functions. Synthetic surrounding sprite/palette storage, clock input
and draw queue counter are deliberately stubbed; there is no claim of a
full native engine or pixel render. `AfterImage.Run`, its time writer, local
redirect default and draw/expiry callsites are independently checked as
fixed source anchors ([bytecode.go 8018–8046](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/bytecode.go#L8018-L8046)).

The exact default image buffer length is 20, recording gap 1, history-frame
gap 4, and time 1. This is **not** a controller that simply expires and
records nothing after one tick: the native continuously-recording cases
each record 20 samples in each of two independent roots. At gap 1, the
number of actual saved history samples and time count advance together.
Every candidate cue's history offset is at most the available samples;
for time 1 the right side of the native cue test is zero, so the age
comparison never succeeds. The two source families differ by one history
slot in the ring, but neither produces a draw. Pause/no-record phases make
no extra record or age increment; hitpause records only when the actual
native call permits it. Replacing the history by another fresh time-one
instance starts the same invariant again.

Cloud official Go 1.24.13 linux/amd64, release archive SHA-256 verified
`1fc94b57134d51669c72173ad5d49fd62afb0f1db9bf3f798fd98ee423f8d730`.
The actual fixed functions were executed for both Mugen-style and Ikemen
ring selection, two seats, 120 outer ticks per group, continuous,
alternating, hitpause, delayed resume, no-record, and repeated fresh
history. **12/12 exact-default groups, 24 seats, zero cue requests**;
recording/expiry and repeated reset counters are retained in the receipt.
The 8 duration/gap control groups include seven actual positive-draw groups:
- time=3 and indefinite time=-1 are visible for both families;
- time=1 with explicit timegap=2 is also visible for both families;
- time=2 is visible in the Mugen family (four cues per seat) but not in the
  Ikemen family. The latter is an actual boundary control, not falsely
  labeled a visible result.

These controls prove the actual draw queue can see a trail and the
observed zero is not a stubbed renderer falsely passing every input. Two
consecutive complete reference receipts are byte-identical. All nine
common scripts named in the fixed `defaultConfig.ini` Common.States and
`common1.cns.zss` contain zero AfterImage tokens; the fixed Lua bridge has
no direct AfterImage token or `.aimg` access. The reference compiler also
loads configured common states, and its configuration loader permits user
overlays: **arbitrary modified common-state/screenpack/module hosts are not
proved**. The narrow projection is for the known ordinary NewKOF host and
fixed default reference common domain, not an inference about external
engine installations.

## Admission and actual import

`native_neutral_afterimage.py` checks the exact three authored CNS fields
(no alternate times, gaps, selectors, explicit pause or other properties),
already proved source-owned native 5900→neutral entry, actual integer
provider, no unproved target/borrowed state or winner/opening lifecycle,
all DEF-selected executable CNS members, and the sole history site in the
complete source corpus. There is no AfterImageTime consumer or another
history creator, parameter or dynamic handoff. The raw physical source
members are checked as well as selected IR: an extra AfterImage in a
shadowed StCommon alternate body is conservatively refused. This is needed
because selected positive-state precedence alone is not a whole historical
corpus proof. The mere default time-one controller would clear an existing
trail, which is why the prior-history exclusion cannot be removed. The
loader still refuses any non-default/uncertain afterimage or an unsupported
source lifecycle.

The report records the exact reached source site under
`rootNeutralCoverage.provedPresentationNoOp`, with reference, default
parameters, fixed-common scope and `customCommonHostVerified=false`. It
is **not** put in `unreachableControllers`. The source inventory is retained;
no certificate is published for a source with unresolved gaps, and the common late archive/resource rejection path retracts the certificate if resource export fails. No new
runtime wire, gameplay controller, stage number, source-special-case ID,
or fictional visual is introduced. The lack of all future history
observers in the closed domain makes the unused internal reference trail
buffer observationally irrelevant; this is not a claim of identical
reference-engine internal storage.

## Red/green and actual core

- The original actual native fixture red failed `source neutral: unproved
  controller afterimage`, with no final source plan. The first bounded
  implementation was separately reviewed with a second raw alternate
  StCommon fixture that the normal state selection suppressed. It wrongly
  received a certificate until the complete raw member gate was added.
- Final source tests **4/4**: exact positive generates identical complete
  fighter, binding and object-plan documents to its no-trail control; 12
  parameter/pause/prior-history/retime/additional-history counterexamples
  and the separate raw alternate definition reject and publish no runnable
  partial source data. A further actual missing-sprite resource export red
  exposed a stale proof in the report after the plan was removed; the final
  common archive-gap invalidation removes it and the new late failure
  assertion passes. The exact reached no-draw evidence appears only
  on the successful source. The custom-common host remains unproved.
- Actual BattleCore **50/50** focused native/neutral regression, repeated
  after the raw gate. The new original source runtime test uses two actual
  native actors, two 60-tick rounds, real input/action returns into neutral
  (at least twice per seat), same input and exact checkpoint byte equality
  across all 120 ticks versus the control and 24 independently restored
  checkpoint continuations. Every existing control in this selection
  passed. No BattleCore production file changes.
- Reference receipt utility self-tests **3/3** (forged blob refusal,
  function extraction, exact scope and control evidence). The actual Go
  function probe is the separate measured result above, not inferred from
  these JSON assertions.

No private source or resource uploads, no Windows/Vulkan/full reference
engine execution and no real-character closure count increment. The
remaining real neutral controllers and original 5900→190 intro lifecycle
still require proof. In particular, do not interpret this branch as a
working source AfterImage renderer or a license to omit ordinary effects.

Exact parent versus final candidate on the same existing cloud source
fixture workspace: **46/46 → 50/50**, the same 46 old test IDs/outcomes,
four new source tests, no skips, expected failures, failures or errors. An
intermediate 49/49 run was not used to certify the later resource fix.
The existing CI pinned-public-reference step now reruns the actual probe
from its reference checkout, compares the JSON exactly to the recorded
receipt, and runs the three evidence utility self-tests; only its three
new commands and two receipt/log artifact entries were added. No previous
CI command, budget, dependency or threshold was changed. The checkout
layout itself was reproduced in the cloud and emitted the same receipt.
