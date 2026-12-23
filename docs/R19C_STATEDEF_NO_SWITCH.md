# R19C — native StateDef no-animation-switch sentinel

Baseline: `4987970f06f95bb50c4f4177a05e8873e1ba853d`.
This is a bounded source-root-neutral correction, not a general root action
state-transition/animation inheritance implementation.

## Reference and defect

The fixed Ikemen GO reference
[`5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0`](https://github.com/ikemen-engine/Ikemen-GO/tree/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0)
compiles StateDef `anim` as an optional operation
([compiler.go 7069–7071](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/compiler.go#L7069-L7071)).
Its [StateDef runner 5438–5444](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/bytecode.go#L5438-L5444)
explicitly does not call the animation change operation when the evaluated
number is -1. The G evidence records the distinction from explicit same-ID
restart, other negative values and the independent animation clock.

NewKOF's existing authored-neutral lowering handles omission with
`standing_birth` and `inheritAnimation=true`. A literal `anim=-1` used to go
through the nonnegative AIR number validator instead, incorrectly preventing
the same proved source program from linking.

The correction recognizes only the explicit canonical no-switch sentinel.
It uses the exact omitted-animation path, including its existing mandatory
owned Standing/idle birth binding, source AIR clock, source mode and authored
animation assignment gates. The report additionally records
`standingBirth.headerAnimation=explicit-minus-one` for provenance. Other
negative headers (including -2), dynamic headers, unsupported source
controllers, absent birth resources, and arbitrary move animation inheritance
are *not* admitted.

## Acceptance

The original repository-owned F53 source clock fixture is generated as an
archive and converted through the actual unified importer/resource CLI.
The same-ID restart and ordered native clock case is compiled with an omitted
neutral header and a literal -1 header. The initial candidate red receipt
showed four blocking gaps and no generated moves for -1 while the omitted
variant linked.

The corrected -1 variant yields the exact same fighter and binding documents,
source clock/controller program, and ordered object plan global controllers
as the omitted variant. The inherited clock is still enabled. Its neutral
coverage is actually linked; the -2 control still produces no playable
action/object plan. Nothing is patched into a generated configuration.

This stage does not change BattleCore or presentation runtime; equality of
the generated runtime data specifically preserves the behavior of the
previously accepted clock fixture. No fresh private source archive or Windows
run is claimed, and no real character coverage number is remeasured.

Same-host comparison: exact baseline root-neutral Git blob
`fe40a5d14a383c5a32995dea9fa37637b3f415d3`, 16/16 existing tests
passed; candidate 16/16, identical test identities/results and no skips or
failures; 2/2 new production CLI tests. Combined local verification **18/18**.
