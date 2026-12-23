# R19C — DEF-authorized nonnegative CNS state precedence

Baseline: `98dc4585e1ab97a1b82dc3039c24e0fb5e061e66`. Scope: a
single importer-side source-selection dependency, not a new controller runtime
or a completed character. No real character assets are embedded in the tests.

## Reference contract

Pinned reference: Ikemen GO
[`5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0`](https://github.com/ikemen-engine/Ikemen-GO/tree/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0).
The cached public source blobs were independently checked against GitHub:

- `src/compiler.go`: `d83faf938e32869c1da03ee37be7405e14140a58`.
  [DEF state-file discovery](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/compiler.go#L8552-L8569)
  and [compilation order](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/compiler.go#L8734-L8767)
  establish st/stN first, then CMD, then StCommon, then configured common states.
  [CNS installation](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/compiler.go#L7498-L7504)
  keeps the first already-compiled nonnegative state.
- `src/common.go`: `a741eab79603480e04b31b126971a21dcec71e7c`.
  [Natural sorting](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/common.go#L1740-L1780)
  compares numerical suffixes, not the DEF row order, filename, or lexical
  suffix (`st2` precedes `st10`). Equal suffix ranks such as `st`/`st0`
  are not a unique order proof.
- [Same-file duplicate handling](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/compiler.go#L7204-L7224)
  and [negative-state installation](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/compiler.go#L7498-L7504)
  have other rules; they are explicitly outside this change.
- Later cross-file CNS bodies are still compiled before their state is
  discarded. The [controller name map](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/compiler.go#L38-L204)
  and [unknown controller rejection](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/compiler.go#L7269-L7282)
  support the conservative vocabulary gate (163 names). It is not a list of
  implemented NewKOF controllers or a full native compiler validation.

Evidence grade: fixed public native-source semantics plus actual NewKOF
importer/CLI tests of repository-owned fixtures. No new full reference-engine
replay, Windows Vulkan behavior test, or private source corpus run.

## Importer changes

1. `archive_inputs` records a separate `stateCompilerOrder` only with
   unambiguous, resolved executable state-member references. The prior
   `stateCompilerMembers` inventory remains available and unchanged.
2. `select_archive_positive_states` selects nonnegative int32 duplicates
   occurring in distinct, proved CNS files. Only the executable view is
   filtered before **both** the object graph and root move registry.
   It does not mutate the raw IR, its state definitions/controllers, parsed
   diagnostics, or negative-state rows. The selected view recalculates the
   per-state dependency list using the chosen body.
3. `sourceStateSelection` records the exact compiler order, state number,
   selected source file/line, and all suppressed file/line sites; it is not a
   runtime acceptance receipt. `--emit-source-ir` still saves the raw state
   rows including alternatives. No state number, character name, or guessed
   fallback body participates in selection.
4. Same-file duplicates, absent DEF proof, missing state files, ZSS,
   ambiguous member aliases/ranks and malformed triggers stay blocked.
   Unknown header axes and unknown/duplicate controller type declarations in
   later bodies likewise retain the duplicate gate. A failed selected body
   never falls back to a later alternative. Ordinary source dependency,
   object/resource, native-terminal and runtime gates remain in force.
   This bounded selection cannot prove all fields in a discarded controller
   would compile under the native engine; unsupported native source syntax
   still needs independent evidence. No negative/global override behavior,
   implicit animation, native standing, PalFX or identity rule is added.

## Acceptance cases

`tools/MugenImporter/tests/test_def_state_precedence.py` uses an authored
ZIP and the production unified archive CLI (not a direct mocked adapter):

- All four ordering boundaries (st → stN, st2 → st10, stN → CMD,
  CMD → StCommon) pass with deliberately reversed DEF order.
- Generated four-action fighter and binding exactly equal the single/winning
  definition baseline. The later body has different authored attack damage.
- A selected missing-action header reports its actual file and action, with
  no fallback to a valid later definition.
- Same-file repeats, equal sort ranks, missing states, a ZSS file and bare
  source inputs retain their gates. Known trigger parse issues and an
  unknown native controller in a later body cannot be hidden.
- Two negative states and all raw state/controller rows stay intact; the
  selected dependency view uses the actual selected body, not the later one.
- Repository-owned LanternPilot's duplicate object state is resolved before
  Helper graph analysis. Existing states 701/702/703 form the same complete
  object component; resource closure emits the actual object-plan sidecar.

Red results: the original baseline failed the four precedence cases, selected
failure-origin assertion and object closure (six failures). A further distinct
red test exposed acceptance of a later non-native controller in the initial
candidate; the vocabulary gate was then added.

Verification on the same cloud workspace: the exact 98dc458 baseline source
blobs (combat `083ff68f`, IR `51b47800`, registry `d4071891`) passed
85/85 existing regression tests, zero errors/failures/skips. The same test IDs
and outcomes were observed on the initial candidate; the final tightened
candidate passed **93/93** (those 85 plus eight new tests, 114.456 seconds), with zero errors, failures or skips.

This addresses a reported class of duplicate-state blocking diagnostics
(e.g. the two historical cross-file duplicates in the private reference
audit), not an updated real-character coverage count. No private original ZIP
or user computer was accessed; dependency-closed/fully linked real character
counts have not been remeasured. Core, Windows and complete CI are separate
acceptance layers. No formal package, main, roster, or player settings change.
