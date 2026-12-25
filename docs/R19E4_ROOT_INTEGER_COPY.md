# R19E4 — isolated source -2 integer copies and five-case replay of the coverage matrix

Compiler parent: `0e168f5d53e429839440f801f9c2ef1399eac098` (E3).
Reference matrix: `2c7fe75091d15c65c2b991f2fad07c35586ed7b7`.
Root scheduler evidence: `fd902324d49f0dffdced7578800fca804f4efe2c`, including the original F-order fixture.
This is a narrow source importer extension, not a new universal negative-state
scheduler, a new playable character, or a main/roster/package update.

## Independently refreshed matrix

The owner-authorized five local ZIPs were privately recovered and verified by
SHA-256; the pinned prepare script independently checked all 231 archive members
and the five DEF fingerprints. The archive contents were not extracted,
published or committed. Same case IDs, exact archive, DEF, policy and
source-domain digests as the reference for **14/14** case-mode pairs.
The exact E3 compiler fingerprint was
`1358f11610b8bd0716e5d7216e05fcd4e42c49ba57703dece109948a2eca249d`.
The old matrix's recorded compiler hash differs; we compare semantic case rows
and explicitly verified the per-case input digests rather than relying on hash
equality of the nonportable manifest paths or compiler.

| Matrix | Reference measured | E3 measured | E4 measured | Fully linked / runtime-verified / release-accepted |
| --- | ---: | ---: | ---: | --- |
| Standard | 5/5 | 5/5 | 5/5 | 0 / 0 / 0 |
| Ordered | 4/5 | 5/5 | 5/5 | 0 / 0 / 0 |
| Neutral | 4/4 | 4/4 | 4/4 | 0 / 0 / 0 |

All 13 previously measured rows are identical after E3. Ordered Krizalid no
longer throws during diagnostic construction: it measures 142 root and 8 object
states (6 object graphs), 594 explicit gaps (411 unsupported, 174 global, 9
object). It is incomplete, not linked. Kyo lacks a unique authored state zero
and is not part of the neutral run; no stand-in was invented. Standard totals
remain 794 root + 70 object states, 59 object graphs, one local object product,
and 3109 explicit gaps. No whole character, root, or object graph has gained
final-link credit. All E4 case rows are identical to the E3 rerun. The E4
compiler fingerprint is
`ae8684857256206a3b5c0bba1e59468ffa9d64dced09a82d1fbc9b6bf1bf57cb`.
The attached JSON receipts retain safe labels, digests, and numeric counts
only; no original package content or filesystem paths.

## Actual source obligation

The independent original F-order probe observes a same-seat `-2` VarSet
copy reading a preceding source writer. We additionally scanned the five
verified archives: three literal integer VarSet-to-var copy sites occur in
Rugal2002 State -2 (controller anchors 2533, 2539, 2546). All write slot 17
from 15 or 16; the source providers (anchors 2516 and 2524) read a rival's
animation clock and the copy conditions use rival-count/position expressions.
Those providers and predicates are **not** implemented here, so this extension
must not claim those real character controllers are now executable.

The previous importer rejected a native copy even on a fully owned isolated
CNS fixture because explicit_value accepted only constant arithmetic; the
runtime already supports the typed rootvar expression and consumes the bank
committed in lexical -2 order before CMD. The new narrow proof admits:

- An exact var(n) RHS of VarSet, both source and destination explicitly declared
  native integer root cells, independently initialized by the existing bank.
- A source has an independently proved constant VarSet, with any bounded
  VarAdd handled by the existing range proof. All possible source values and
  destination birth values bound the destination; multiple independent copy
  sites can write the same destination, in source order.
- Destinations cannot themselves be providers, have a non-copy global writer,
  or overlap an external opening provider. Conservatively reject possible
  aliases outside State -2, ambiguous writer fields, inline assignment and
  random/range writers in the corpus rather than guessing scope.
- Serialize the actual rootvar AST and its verified interval; the proof never
  substitutes its bound for a runtime number. Maintain original condition,
  source order, ignoreHitPause, source anchors, and reads-root-variable edge.
  Failed validation closes the entire product as before.

Does not enable copying floats, cross-actor reads, self-copy, dependency chains
or cycles, dynamic arithmetic on variables, unbounded adds, independent
root-only hosting without a real creator, arbitrary -3 scheduling, or full
per-actor global Pause/SuperPause movable-owner semantics.

## Evidence

An original LanternPilot control archive is regenerated from the existing
owned fixture, never patched at the output-plan level. The new positive test
failed on E3 with "global write needs an interval-proved integral expression,
not var". E4 sends the compiler output directly through the unmodified typed
loader and simulation. Both seats verify pre- and post-write values at the
same frame, later CMD recognition from the committed copy (early negative
control), independent hitpause flags, fully frozen SuperPause, and checkpoint
byte-for-byte replays. Python additionally exercises bounded VarAdd and
alternate provider ranges, unowned cells, self/chain/cycle/float/arithmetic
rejection, unbounded source write, another-state alias and inline writes.

- 35/35 focused/broad Python tests, including 4 new test methods (positive and
  negative subcases).
- 86/86 targeted BattleCore tests across root-copy, root integer, root neutral
  dispatch, and actual object hitstate coverage; 6 new runtime cases. Ran
  against exact E3 core source (all changed blobs verified, no production C#
  edited). Initial expanded harness lacked an existing shared test-helper;
  restored it and reran successfully. Existing compiler/analyzer warnings
  remain; full repository CI is the remaining complete gate.
- 14/14 real-source compile-only receipts; input fingerprints exactly match
  reference, no materialized product or runtime/Windows claim.

Reproduce with the original fixture using
`python -B -m unittest discover -s tools/MugenImporter/tests -p test_r19e4_root_copy.py`
with `PYTHONPATH=tools/MugenImporter`, and run the existing BattleCore test
project filtered to `R19E4RootCopyTests`. For authorized original archives,
repeat the pinned R19 five-case prepare and batch audit commands with a new
private output folder under build. Do not copy physical resources or upload
archive bytes into the repository.
