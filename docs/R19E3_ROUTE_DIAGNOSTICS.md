# E3 ordered-route diagnostic closure

Baseline: `4b58c8fc3105006289fe743c54b32a7008195f52` (batch corpus audit).
Independent evidence: [five-character audit 2c7fe75](https://github.com/zziyoo/KOFWingPH/blob/2c7fe75091d15c65c2b991f2fad07c35586ed7b7/docs/r19-five-case/REPRO.md).

The original batch audit measured 864 nonnegative states (794 root, 70
object), 59 object graphs, one local object product, zero final links. These
were compile-only results under its specific inspection domain, not release
or gameplay coverage. In the E3 comparison Krizalid returned an unmeasured
`compile-error / compilation` receipt, not zero states; four other cases
returned incomplete receipts. The independent investigator observed
`None` in the blocked state set during the global-gap diagnostic pass.

## Failure and boundary

- A neutral CMD route has `source=None`. It is still a real route, but None
  is NOT a state identity. The unresolved literal CMD and incompatible
  command-footprint paths both incorrectly inserted this marker into the
  set of states vetoed by route diagnostics.
- Preserve target IDs, real integer predecessors, original route rows and
  source-located diagnostics. Never infer a neutral predecessor of state 0.
- In addition, an unresolved route may reference an absent integer source
  or target. These references still veto routes, but the global diagnostic
  pass must only index actual authored state definitions. Otherwise the
  defaultdict creates an empty state and indexing its first definition
  raises IndexError. The original route-specific diagnostics are preserved;
  missing targets remain reported by the existing missing-state check.
- The patch changes only the planner's state-identity set and the
  diagnostic iteration over authored states. It does not accept additional
  commands, waive global or archive gates, change source routing priority,
  or claim an unavailable state as parsed/generated. No core, character
  data, assets, runtime behavior, or release files changed.

## Original regression

The tests extend the existing project-owned E3 fixture (not a private source
extract). The exact baseline importer fingerprint (LF) was verified against
the audit: `2f7786382c9b1882b6992d0b27a348cbd72c81713da2cbe2a608792006ec9893`.
The candidate fingerprint is
`1358f11610b8bd0716e5d7216e05fcd4e42c49ba57703dece109948a2eca249d`.

1. Missing/invalid literal neutral CMD + a global blocker: before TypeError;
   after incomplete receipt with source-located route and global diagnostics.
2. Competing neutral commands + a global blocker: same red/green outcome.
3. Nonneutral invalid CMD: retains the actual integer predecessor and
   target veto, including competing fallback. Existing behavior preserved.
4. Absent integer target and predecessor variants: after removing None,
   both initially raised IndexError. After the diagnostic fix, no phantom
   parsed state, original unresolved CMD and missing-target diagnostics
   remain, no final links.
5. Actual batch CLI through an original ZIP/DEF with missing stcommon:
   before compile-error/null; after measured incomplete, six parsed roots,
   zero final links, one additional archive dependency gap, no runtime or
   release verification.

Run:

```sh
PYTHONPATH=tools/MugenImporter:tools/MugenImporter/tests python -B -m unittest \
  test_r19e3_routes test_whole_registry test_batch_import_audit -v
```

Result: 35/35 passed (five new tests, including two missing-state subcases).
A broader same-host comparison across E2/E3, registry, batch, phase
coverage, source IR/text, object linkage, negative-state gates and wave
routes passed 75/75 on the exact baseline and 80/80 on the candidate.
The production core is byte-unchanged; comprehensive repository CI is
the remaining full-suite gate.
The two TypeErrors, batch null receipt, and two IndexErrors were observed
before the respective fixes. Existing E3 route goldens and batch/object
graph fixture remain unchanged. CI should re-run the repository's full
acceptance gates. The private five-character corpus itself was not
re-run here: a holder of the same authorized files should re-use the exact
audit policy/domain, regenerate fresh receipts, and compare all five
rows. No extra final-link or runtime credit is justified by this fix.
