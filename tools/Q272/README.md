# Q272 — reusable owner-qualified import dependency inventory

Parent: Q271B `ad625cb8aa0e1b030378c308d31595a85b6d74f5`. The
actual Q271B mixed host covers the bounded 24 ground normals; this step
deliberately moves back to a *shared importer capability*, not another
hand-authored character route. Existing runtime loaders and old
`source_transfer_graph.inventory` remain unchanged.

## What is implemented

- `contact_ownership_graph` indexes selected source definitions separately
  from actor, executing library, AIR library and sprite bank identity.
  It inventories HitDef/ReversalDef/Projectile P1/P2 requests and
  TargetState, with literal and finite conditional destination alternatives.
  A receiver-own P2 request does not enter the issuer's borrowed state.
  Borrowed ChangeState follows the state library; SelfState reaches the
  receiver's return boundary; StateDef anim/ChangeAnim use the recipient's
  AIR and sprites, whereas ChangeAnim2 uses the state library's AIR and
  recipient sprites. Same-numbered states and mirror matches are not
  conflated. The native common file is an external declaration inventory,
  not a compiled or executed body.
- `finite_guard_domain` computes conservative finite possible animation
  references from conjunctive positive equality/range guards, bounded
  integer addition/subtraction/remainder, boolean results and conditional
  alternatives. Every disjunct must be bounded. The exact
  `SelfAnimExist` presence guard is retained per possible destination,
  and missing conditional art is reported separately; it is never hidden
  or treated as a runtime success. Arithmetic overflow, unresolved bank
  and dynamic owner remain unproved.
- `corpus.py` compares all ordered bank pairs, including mirrors,
  validates exact engine-source digests, and creates deterministic private
  source/asset-frontier reports whose contents are verified by recomputing
  from the original banks. Mutated source identities, state/AIR ownership,
  reports and pinned compiler inputs fail closed. Generated data and the
  original ZIPs are not included in this branch.

## Actual five-source corpus result

| Original role | Selected state definitions (including globals) | Controllers | Contact transfer sites | Pair reference candidates resolved / unresolved |
| --- | ---: | ---: | ---: | ---: |
| Terry98 | 261 | 2821 | 21 | 17 / 88 |
| Clone Zero 2000 | 133 | 1391 | 28 | 89 / 51 |
| Kyo Orochi Type | 119 | 1070 | 9 | 36 / 9 |
| Rugal 2002 | 216 | 2066 | 62 | 82 / 228 |
| Krizalid | 153 | 1325 | 48 | 164 / 76 |
| **Total** | **882** | **8673** | **168** | **388 / 452** |

25 ordered role pairs (five mirrors included), 840 potential
contact-transfer references, 1,429 global-controller occurrences and
12 original source parser diagnostics. The finite guarded animation
extension reduced the unbounded-animation diagnostic count from 450
repeated route/pair occurrences (30 distinct original source sites) to
145 (8 distinct sites). This makes 22 previously opaque source animation
sites inspectable. Conditional missing AIR references, native common
returns, other body controllers and dynamic execution remain separately
reported. The 388 resolved rows mean *the in-scope state/AIR/sprite
references* resolve, not that the body/controllers can execute or the
route has passed real contact. **No new playable roles or runtime routes
are credited.** Previously verified runtime receipts remain separate.

The actual Zero -> Krizalid far B contact is independently recovered by
the universal pair graph: issuer-owned two-state borrowed chain and
issuer AIR / receiver sprite requirements match the authenticated Q271A
private product exactly. The living and dead receiver common state
requirements are retained separately, not guessed from the issuer.
The same graph resolves the real finite throw destination alternatives
in Krizalid and Kyo, and can produce different return/asset requirements
when the receiving role changes. The real tests recompute the graph from
the original archives. Legacy Q271B remains the actual bounded runtime
proof; this milestone is source analysis and reference binding, not a
new gameplay scheduler.

## Reproduce (private files only)

```sh
export PYTHONPATH=tools/MugenImporter
PYTHONHASHSEED=0 python3 tools/Q272/corpus.py \
  --archives "$P/archives" --engine "$ENGINE" --output "$P/report"
PYTHONHASHSEED=123 python3 tools/Q272/corpus.py \
  --archives "$P/archives" --engine "$ENGINE" --output "$P/report" --verify
Q272_PRIVATE="$P" Q272_ENGINE="$ENGINE" \
  python3 -m unittest discover -s tools/Q272 -p test_corpus.py
python3 -m unittest discover -s tools/MugenImporter/tests -p test_contact_ownership_graph.py
python3 -m unittest discover -s tools/MugenImporter/tests -p test_finite_guard_domain.py
```

`$P/evidence/borrow-0.json` is the prior authenticated Q271A product
(not generated from a trace). Run source tests with the exact private
archives and pinned Ikemen source; never commit reports or material.

## Next shared runtime gate

Use the resolved contact graph to drive a data-based receiver-state
executor, rather than introducing per-character state-number switches.
A compact real chain in Kyo and Krizalid can exercise ChangeAnim2,
ScreenBound/VelSet and receiver SelfState; Terry exposes a longer
resolved chain including VelMul and returned common wake states. The
same source-derived controller/owner primitives should serve both
cases, first in isolated receiver clocks with explicit frame/owner
receipts, then in actual mixed-contact payment and replay. Do not count
a graph link or a successful isolated receiver as complete character
import; source assets and real host acceptance are separate.

## Validation receipt

- New source unit gates: 12 contact-ownership tests and 6 finite guard
  domain tests pass. Four private real-corpus tests pass, including
  matching the Q271A source body's original AIR sprite references,
  contrasting real conditional throw sites across two other source
  banks, and rejection of a changed pinned compiler file.
- Canonical private graph SHA-256:
  `987f994d183a20fa9d26c4d3f2222f9309d2e6eeaeb367af8449efee820cd658`.
  Summary SHA-256:
  `f4343fda183502c4638a56b724bf31e48d5e597dd64aada889b0e48f865740fc`.
  Source recomputation with hash seeds 0 and 123 is byte-identical;
  a forged state-library field fails verification.
- Existing source IR 4/4, whole registry 17/17 and TargetState transfer
  graph 3/3 with its existing synthetic atlas restored locally. The
  initial full sparse importer comparison (without that generated test
  atlas) had the same 742 named errors and one named failure on both
  candidate and exact parent, 54 skipped, zero candidate-only failures.
  These failures are not credited as fixes or a green suite. Only new
  source/test/documentation files are committed; no existing importer
  execution path or BattleCore runtime source is modified.

The five-source inventory includes 306 missing original own-sprite uses
and one non-equivalent/ambiguous AIR declaration diagnostic; this is a
separate resource frontier, not a count of absent moves. The 168
source transfer requests include 80 TargetState, 43 HitDef P2, 22
HitDef P1, 19 Projectile P2 and 4 ReversalDef P1 sites. A request can
appear in more than one candidate pair; no union count is used as a
runtime acceptance metric.
