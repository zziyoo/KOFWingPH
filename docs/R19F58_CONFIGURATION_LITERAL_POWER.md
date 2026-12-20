# R19-F58: checked source configuration integer power equality

This scope admits one authored, unconditional ordinary local `VarSet` value
of the form `(integer literal ** integer literal) = integer literal` inside
an otherwise proved opening configuration helper. It does not add a source
version boolean, a role-specific value, a new interpreter, or a parent
assignment expression. The source controller still executes power and
equality through BattleCore; the import proof's true/false result serves
only to check the range of the real earlier object write. Signed atoms
are normalized only after their exact lexical range is proved; no source
expression operator is removed and no snapshot format changes.

The opt-in source must prove the existing unambiguous MUGEN 1.0 DEF
domain. The exponent is 0–30 and the exact power must fit a signed
32-bit value. Fractional atoms, negative exponents, computed atoms,
overflows, uncertain dialects, and the ambiguous signed MIN token
boundary remain explicit source diagnostics. The importer and the
typed configuration constructor independently check the same scope.
Existing numeric configuration writes, native owner writes and legacy
roles remain on their prior paths.

Pinned Ikemen GO native evidence:
[compiler constant power lowering](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/compiler.go#L5666-L5695),
[integer power and version path](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/bytecode.go#L1694-L1723),
[comparison](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/bytecode.go#L1894-L1913),
[numeric token typing/clamping](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/compiler.go#L704-L724)
and [negative token lexing](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/compiler.go#L1764-L1787).
The isolated native method receipt distinguishes 1.0/1.1 integer powers
from legacy bit order and native integer wrapping. This adapter
intentionally does not claim those unadmitted cases.

This filter is not complete 40000 object closure. No KO, actual phase-two
handoff, presentation or live character integration is implied.
