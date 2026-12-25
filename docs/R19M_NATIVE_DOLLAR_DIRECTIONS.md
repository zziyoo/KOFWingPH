# R19 M2b3 — dollar-cardinal commands as independent logical input clock

Base `d9cb2cb03eb7fa05c0837bddca1c791a6675c3d6`; N audit
`9934d495b3ac5a331b6f9bdf3ce09099f7c94f16` records single-step
`$U/$D/$B/$F` and held forms in the source mode helper's referenced set.
This stage uses public pinned reference only, no private archive.

## Exact bounded reference

Ikemen GO `5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0` input.go Git blob
`68f7f0bed4d277ee790f0c017d225ee7e3309f39`. The unmodified
`InputBuffer.updateInputTime/State`, `Command.Step`, and
`CommandList.Add/Step/ClearName/GetState` bodies run in the public Go probe.
Dollar cardinals return zero when their intended physical **relative**
direction is not held. When held, the native expression is the minimum
absolute age across all four U/D/B/F counters. Thus pressing OR releasing
another axis can make a still-held cardinal match a new press; an ordinary
rising-edge model is wrong. A slash-held dollar direction requires only the
intended level. Native logical conflicting levels and diagonals are
preserved at the primitive boundary; the caller must supply post-device
relative levels, and no claim about the source device SOCD/face update
scheduler is made.

The 10 interleaved fixture definitions include all four individual press
and hold cardinals, independent timing/flags, plus same-name dollar-forward
and attack-button variants. 136 samples include conflicts, simultaneous
directions, axis releases, independently oriented logical input changes,
ordinary samples and combinations of pause-buffer flags. The receipt
contains 1,360 native exact per-variant timer/name-query pairs plus 136
direction age-state observations. Repeated probe output is byte-identical.
No source release/charge/diagonal-specific command, mixed chord or AI
semantics are generalized.

## Core

Explicit dollar-cardinal constructor admits exactly one cardinal and one
press/hold predicate. The mixed raw sample API requires explicit known
logical relative levels only for profiles that contain dollar commands.
Old profiles retain their canonical hashes/signatures and absent direction
field; directional checkpoints include a separate immutable age bank,
bound to the exact profile fingerprint, validated with the attack bank
and timers. Snapshot deserialization preserves old and new definitions;
mixed/unknown direction or button operands are rejected. The same-name
variant timer layout is unchanged.

Red cases: no directional API; then intended-key-only edge gate failed both
the native receipt and the F-conflict transition test. Self-review also
found the direct definition JSON constructor ambiguity; red legacy
roundtrip corrected with explicit checked JSON constructor.

## Scope and next phase

Still no actual Helper input binding, authoritative source-facing/input
device sampling, source c/z/s mapping, AI helper admission, finite budget
exhaustion, native -1 creation/same-frame sync or real character runtime.
The next **authored neutral helper** fixture should bind this clock into
actual SourceObjectInputState and controllers, test signed ordered writes
and round/battle rollback; use the existing declared NewKOF SOCD/facing
boundary and admit only proved pause behavior. Native-object creation
during real opening and attacking logic actor ordering remain separate.
Do not change main, hidden roster, installed package or settings.

## Regression receipt

- Core focused: **137/137**. Complete same-host stable-JIT suite:
  baseline **5383/5483** → candidate **5387/5487**, exactly four added
  passing rows, zero removals or skips; 100 historical private-fixture
  failures have identical test identity, error message and project stack.
  They are not claimed as successful tests.
- Python evidence tests: **4/4** across the new and existing button probes.
  Public native new output repeated byte-for-byte. CI adds only new
  pinned generation, byte comparison, and artifact; existing gates retained.
- No private archive or Windows execution was performed. No real-character
  dependency closure is inferred from this authored capability.
