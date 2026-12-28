# Q161: preserve ordered-route competition when linking authored neutral

Parent: Q160 `a9519872ee24ac92d3111465195e4e88ed64cc19`. The registered compiler assigned the ordered neutral route dictionary and the six-part authored neutral result to the same local variable. When both features were enabled and the authored neutral lowered successfully, the later competition guard tried to call `.values()` on a tuple. It was not a Q160 regression.

Separate the two values as `neutral_routes` and `neutral_result`. The competition guard, upstream closure, route ordering, missing-target diagnostics, global ownership and resource checks remain unchanged.

## Regressions

The real archive compiler on the project-owned LanternPilot fixture demonstrated four errors before the change. Afterward, all four cases pass:

- E3 narrow/fallback shared physical command with authored neutral produces both moves in original source order; the first has the exact strict distance threshold.
- A missing fallback AIR action leaves even the locally generated narrow route unclosed (never steals the physical command).
- Competing unconditional routes stay rejected and are not reordered.
- A missing numeric target remains a missing-source diagnostic and cannot enter the roster.

Existing F51 automatic-entry tests reproduced ten errors on the old compiler; all four tests and their subcases pass the fixed compiler. Separate non-E3, ordered-only, native proof and full gate results are listed below.

## Actual five-package matrix

The exact five previously authorized archives and historically pinned live reaction/visual policies were measured in both the exact parent and candidate. All 18 rows (standard/ordered/neutral plus four combined ordered-neutral rows), now including exact phase-ID and compiler-product fingerprints, are byte-identical, SHA-256 `53a76a68f6eabe34e167a2153aae6b31faeb8850fa82a78fa48df2ce1502710e`. Kyo has no unique State 0, so the two neutral modes are inapplicable. [Sanitized matrix](matrix.json).

| Package | Parsed root/object | Locally generated root/object | Closed | Final linked | Gaps in combined ordered-neutral |
| --- | ---: | ---: | ---: | ---: | ---: |
| Terry98 | 228/30 | 0/1 | 0/0 | 0/0 | 1378 |
| CloneZero2000 | 121/7 | 0/0 | 0/0 | 0/0 | 633 |
| KyoOrochiType | 107/9 | 0/0 | 0/0 | 0/0 | n/a |
| Rugal2002 | 196/16 | 0/0 | 0/0 | 0/0 | 1172 |
| Krizalid | 142/8 | 0/0 | 0/0 | 0/0 | 537 |

These original packages still reject at upstream gaps, and do not reach the tuple-overwrite failure path. The fix restores the generic combination where source neutral is provable, not a claim of completed original-character import. No original file, private generated source, native trace, character asset, or binary is committed.

```sh
PYTHONPATH=tools/MugenImporter python -m unittest discover -s tools/MugenImporter/tests -p 'test_q161_ordered_neutral.py'
PYTHONPATH=tools/MugenImporter python -m unittest discover -s tools/MugenImporter/tests -p 'test_r19f51_automatic.py'
PYTHONPATH=tools/MugenImporter python tools/Q161/real_matrix.py --archives /private/authorized-five/*.zip --output /private/q161-measure.json
```

## Core compatibility

Actual full Release Core gate (identical materialized test inputs as Q160): **6,907 passed, 125 failed, 26 skipped, total 7,058** versus Q160's 6,885/147/26. Exactly 22 previously failing cases now pass (6 F50/F52 plus 16 F51), no new failures and no missing test names. [Per-name outcome changes](core-comparison.json). Remaining historical failures/absent optional data are still present; this is not a fully green release gate. Godot and networking were not run.

The project-owned focused suite passed 55 tests across Q161, F50/F51/F52/F53, E3 and whole-registry checks. The original Q160 reserve compilation regenerated the exact private product bytes, and all eleven successive Q160→Q144 final receipts were rerun byte-for-byte, including the 1,920-step actual first-payment graph.

Full importer Python discovery ran all **738 tests** on both versions, including the four new tests in the parent RED run. Candidate: **683 passed, 1 historical failure, 54 skipped, zero errors**. Parent had the same one failure and 54 skips, plus 14 errors across eight test methods (the four new regression cases and four F51 test methods with multiple subcases). All 738 test identities and skip identities match. The retained failure is the preview URI assertion expecting Windows `file:///C:/assets/` when run on Linux; no new failure. No real-resource test was silently marked passed. [Python comparison](python-comparison.json).
