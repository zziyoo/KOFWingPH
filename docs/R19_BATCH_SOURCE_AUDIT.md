# R19 — repeatable multi-character source coverage audit

Base: experimental `03fcd1d4cd26400b3f57cc2362a98795a154a5ad` (R19T-G).

The product goal is one importer for many characters, not a collection of manually
translated characters. The existing `compare_whole_coverage.py` examines one corpus;
this tool applies the **same registered compiler** to every explicitly pinned local
archive and aggregates its actual coverage receipts. It never loads the original
engine, starts a game, exports an atlas, writes a fighter file, changes a roster,
or copies an archive. It does not implement a new controller or claim release
compatibility. Every case needs an explicitly chosen policy and source domain;
automatically deriving them from an arbitrary DEF/CMD remains part of the importer work.

## Source inventory versus current compilation

These are counts derived from the existing R17 source inventory manifests,
not new source parsing, not new compilation, and not execution. Manifest
identities are Git blobs at the base above. Source headings can include duplicates;
unique nonnegative IDs are counted separately. Command definitions may include
aliases/AI, and controllers include the supplied complete collected scripts.

| Character | Source headings | Unique nonnegative IDs | CMD definitions | Controller occurrences | Types |
| --- | ---: | ---: | ---: | ---: | ---: |
| Clone Zero | 132 | 128 | 98 | 1274 | 60 |
| Kyo | 119 | 116 | 98 | 1070 | 49 |
| Rugal | 215 | 212 | 105 | 1900 | 65 |
| Krizalid | 153 | 150 | 84 | 1325 | 52 |
| Four-character total (distinct IDs per character) | 619 | 606 | 385 | 5569 | 72 distinct |

Sources: `docs/r17/sources/clone-zero-2000.json` (blob `69bf821735368540da5bd2a302ca03b63a00bc69`),
`kyo-orochi.json` (`53ca4367e0a6c94ae9532c754de2af51eb821d94`),
`rugal-2002.json` (`0ae3b4b25c164fd52e465fad3b65d48e8f1f747e`),
`krizalid.json` (`299eee91bbcce8039b67a7e2a64ec5482647bdfe`).
The separate Terry historical inventory has 258 distinct nonnegative IDs,
23 object graphs and zero whole-character links in its older audit; see
`docs/R19C_DEPENDENCY_ROADMAP.md`. Those historical diagnostics are not current
compiler coverage. No real private ZIP was present in this cloud working copy;
all five current archive compilation/link/runtime counts remain **unmeasured**.

All four R17 corpora contain ChangeState (875 occurrences), VarSet (408),
VarAdd (89), Explod (379), HitDef (333), NotHitBy (200), TargetBind (137),
Width (107), SelfState (70), TargetState (68), Projectile (57), Helper (40),
TargetLifeAdd (39), Pause (32) and PalFX (38). Prioritize shared scheduling,
state routing, target/object ownership, Width/screen scope and multi-contact
combat ahead of specialized individual mode/UI effects. Frequency is merely
an exposure measure: a single blocking global or unclosed object can prevent
all states from linking. The current importer already supports narrow forms
of many of these operations; those occurrences are not claimed all supported
or all blocked. Use actual batch results to choose the next shared blocker.

## Command (authorized source holder)

Create a local manifest, not tracked in Git. Use simple labels safe to disclose,
relative paths to this manifest or absolute local paths, and the actual SHA-256
of each archive. Include each source character's explicit existing policy and
registered source-domain configuration, not a Terry-specific binding blindly
applied to another character. For diagnostic-only experimental policies, label
the report accordingly at handoff; do not treat their data as game tuning.
For example (fill in real local paths and 64-digit archive fingerprint):

```json
{
  "schemaVersion": 1,
  "cases": [
    {
      "caseId": "Terry98",
      "archive": "authorized/terry.zip",
      "defFile": "Terry-KOF98.def",
      "archiveSha256": "299203338248952735fd33b4951aba84b39580123290abd8ac70387580ff4698",
      "policy": "private-policies/terry.json",
      "sourceDomain": "private-domains/terry.json"
    }
  ]
}
```

Append four separate cases for the Clone Zero, Kyo, Rugal and Krizalid archives
and their own explicit domains. The source archive/DEF hashes are in the
cited R17 manifests; use the actual local archive and never substitute generated
character JSON as its source. If an archive differs, retain the mismatch,
check the intended source, and repin only the validated archive. Do not upload
original archives or manifest paths. Run from the repository:

```sh
python -B tools/R19E/batch_import_audit.py --manifest build/local-corpus.json --output build/batch-coverage-new.json
python -B tools/MugenImporter/tests/test_batch_import_audit.py -v
```

Output is an aggregate ASCII JSON receipt with per-case archive and DEF hash,
policy/domain hashes, compiler-code fingerprint and distinct-state counts by
root/object and parsed/local semantics/generated/dependency-closed/final-linked/
core-verified/windows-verified/upstream blocked. It includes common fixed-category
gap counts and affected case labels, no archive filenames, source expressions,
commands, private paths, output fighter data, or assets. Missing inputs, wrong
archive fingerprints and failed compilation have **null** counts and distinct
statuses; `missingInputs` and `failureStage` indicate the safe next diagnostic.
An ordinary audit can finish with unmeasured and incomplete cases; its exit code
is not a release gate. An existing output is never overwritten. Source-domain
status, all parsed root/object identities being final-linked, and complete graph
linkage are required for the conservative `wholeSourceLinked` count; even that
is only a compile/link receipt. Core and Windows verified are explicitly zero
for compiled cases and never promoted by a generated file. No runtime release
is claimed. The source-only audit deliberately does not decode sprites, index
actual rendering, or play music/sounds; use the existing resource and runtime
acceptance entries separately after actual source closure.

## Regression

Six original tests execute the real registered compiler on owned multi-action
ZIP archives (4 root states), a missing DEF dependency (4 locally generated,
0 final linked), a source with an unsupported controller, and the existing
owned object-archive fixture (2 root and 3 object states; one linked object
graph). Also cover unavailable/mismatched/corrupt archives, duplicate labels,
output preservation, malformed manifests, privacy, and a partial-link receipt
that must not count as complete. The prior missing tool failed positive tests;
explicit partial-link negative test failed the initial aggregator and now
passes. There is no production C# or importer behavior change.

Targeted cloud test run: 54/54 passed (batch, whole registry, source-object
coverage, static priority/AttackDist, constant defense and NoAirGuard).
Existing single-character owned baseline still generates 4/4 linked states.
