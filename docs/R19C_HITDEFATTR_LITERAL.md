# R19-C HitDefAttr literal conditions (parser and offline execution)

Supersedes the baseline findings in [the five-site audit](R19C_PARSER_ANOMALY_REVIEW.md).
The original evidence commit is unchanged. The six unconditional shared-parser
tests now test an actual parsed expression and the shared offline evaluator,
not just a second implementation in the verifier.

## Native contract and corrected oracle

The pinned [native bits](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/bytecode.go#L17-L64)
assign nine attack bits in NA, NT, NP, SA, ST, SP, HA, HT, HP order. AA, AT and
AP are unions across strengths, **not** three independent bits. The initial B
oracle transposed several base bits and made two full-mask rows return the wrong
answer for AA/AP. Expectations were corrected against the fixed reference, not
against the new implementation. The independently enumerated nine-bit x
sixteen-spelling table in the importer tests checks each constituent separately.
The [literal reader](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/compiler.go)
and [subject evaluation](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/char.go)
are separate: a true comparison requires attacking MoveType, at least one
matching state bit **in the live HitDef**, and at least one matching attack bit.
The sign bit is not an attack class; negation applies to the comparison result.

## Scope

Only literal state/attack masks are supported, with explicit comma boundaries,
comparison, negation and retained redirect subject. A function argument or
interval delimiter after the mask remains a delimiter. Additional native attack
tokens continue a quoted prefix as they do an unquoted one. Dynamic strings and
malformed literals are not approximated. A grouped redirect or attribute
comparison is no longer mistaken for an interval due to its internal comma;
existing token/depth budgets are retained.

Offline evaluation accepts the caller's explicit per-subject (MoveType,
signed int32 HitDef mask) observations. The caller supplies native-ordered
enemynear selections; missing or unsupported targets/values are not zero
and are not substituted by the self subject. An explicitly observed zero
mask does compare as false. Bare EnemyNear has an implicit zero index; the
parenthesized form requires one actual index. A bare HitDefAttr string read
has no implemented native string provider and cannot be supplied by scalar
configuration, even inside a redirect or parenthesized reverse comparison.
This is **not** a live BattleCore provider.
Combat lowering cannot turn this dependency into a constant or a linked move.
No frames, snapshots or Windows/Vulkan gameplay are claimed for it.

## Evidence and reproduction

Before this patch, with expectedFailure disabled, the six strict B cases had
five syntax errors and one silently wrong redirect. The grouped-mask regression
also failed by consuming the mask comma as an interval delimiter.
Independent review found additional live-string substitution, quote-continuation
and empty-target arity defects; their red tests now pass. A 756-case differential
of unrelated equality/group/range/redirect syntax against the B baseline retained
every previously accepted AST (742 identical outcomes; 14 previously rejected
grouped redirects now keep the redirect operand). The strict B suite is 12/12
with no expected failures; new native-mask/IR boundary tests are 8/8 and the
existing expression suite is 16/16.
The full importer run exposed two old F57 negative fixtures that still rejected
publication but lost their original field-specific capture/retirement diagnostic
when the expression became parseable. Both production gates now distinguish a
parsed live dependency from a parse error, without changing their assertions.

Run from the checkout (set PYTHONPATH to tools/MugenImporter for importer discovery):

    python -m unittest discover -s tools/R19C_ParserAnomalies
    python -m unittest discover -s tools/MugenImporter/tests -p test_hitdefattr.py
    python -m unittest discover -s tools/MugenImporter/tests

A read-only source IR pass on the authorized, unchanged Terry archive
(SHA-256 299203338248952735fd33b4951aba84b39580123290abd8ac70387580ff4698,
DEF Terry-KOF98.def) gives zero parse issues, down from five controller sites.
260 nonnegative headers, 258 distinct IDs, 256 unique fully condition-parsed
IDs; the duplicate definitions still do not count as unique. No original file,
source snippet or derived asset is included. The IR remains runtimeComplete=false.
