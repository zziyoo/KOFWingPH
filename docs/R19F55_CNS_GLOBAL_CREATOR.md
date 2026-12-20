# R19-F55A: explicit CNS -2 persistence is not a one-shot Helper

Pinned Ikemen GO `5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0`:
`compiler.go:7127–7170` chooses the CNS/ZSS compiler. Exact archive DEF
references select the existing member, not a discovered alternate.
At `compiler.go:8736–8765` the native state compile loop uses
`st/stN`, CMD and stcommon, then configured common states.
`[Files] cns` alone supplies constants and is not a state member; an
unresolved state dependency, duplicate executable aliases or mixed ZSS
prevents this certificate. In a selected F55 role, every parsed StateDef
must come from an actually compiled state member, not a constants-only
file. Data sections themselves are unaffected. Unified CLI rejects
constants-only creators, helper bodies and mixed ordinary actions as
well as duplicate state aliases; independently authored `st0` and
`stcommon` bindings admit the identical certified creator.
In CNS
`compiler.go:7280–7292` sets authored persistence only for state numbers
>= 0. The default block in `bytecode.go:5055–5057` uses persistence 1
and no counter index; `5059–5100` decrements a counter only with a
valid compiled index. ZSS has its own validation, rejects persistence
in a negative state, and is not admitted by this proof.

The unified CNS `-2` Helper path now recognizes explicit `persistent=0`
for a DEF-referenced proven CNS site. The source row and dependency node
show authored 0/effective 1. The executable rule is byte-for-byte the
same as an omitted persistence field in the otherwise identical source.
It visits existing GlobalTick eligibility in source order and never adds
a controller latch, save field, or per-round flag. An actual count gate
suppresses duplicates while the helper exists; after its real death is
committed, the gate is evaluated again. The ordinary positive-state
controller remains scoped to its existing once-per-entry runtime. The
explicit extension is conservative: 0 only, no ambiguous DEF, raw source
maps without DEF evidence, duplicate parameters or ZSS.

A native failing helper allocation does not make a negative CNS controller
one-shot (native allocation and controller advancement are separate).
This does **not** change NewKOF's own opt-in object-capacity/execution-budget
fault boundaries or claim a general native capacity retry model.

The owned archive exercises the real unified CLI both with and without the
authored 0. Before this fix, the default linked but the explicit 0 refused.
On the new sidecar, two real seats independently create, retire at their
authored Time=3 and recreate for 12 ticks, with identical intermediate
checkpoint replays. The existing global freeze and unrelated F54 coverage
are included in scoped Core tests. Original Terry, Windows/Vulkan and
interactive intro are not accepted by this stage.
