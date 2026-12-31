# Q293 — shared ordered authored state -1 selection

The Q292 physical command clock is now linked to a reusable, digest-bound -1 dispatch program. All five DEF-selected legacy command owners compile their authored source controller order, for a total of 486 rows. The importer does not flatten all trigger expressions to one unstructured predicate or delete unproved competition. The optional ordinary importer switch produces a private `source-ordered-selection.json` alongside the command bank; its report explicitly sets `stateExecutionLinked=false` and `battleAdmitted=false`.

`SourceOrderedSelection.Select` binds the exact Q292 bank digest, source member digest, archive identity and cursor. It evaluates triggerall lines in source order, then the numbered alternatives and same-number lines in source order. In the pinned legacy CNS compiler, boolean operators **within a single controller expression are eager**; the numbered/triggerall line boundaries short-circuit separately. Unsupported reached expressions, absent live facts, unsupported effects, invalid source shape, dynamic unproved redirects and arithmetic gaps fail closed. Integer VarSet/VarAdd effects are carried forward in order and returned transactionally; an earlier write is visible to a later qualifying route. A qualifying own ChangeState stops the walk and returns state/optional animation/control overrides. Foreign state ownership, absent key control and global pause suppress authored dispatch; hitpause follows controller ignorehitpause and the actual last state-change controller index, when known. Positive state installation remains a separate host contract.

The typed facts include actual root variables, control, state/posture, contact clocks, source distances (native local coordinate with legacy truncation), life/power, projectiles and statically or dynamically resolved pure helper/enemy facts. A missing subject is not manufactured as a zero-valued actor. The observer can query two seats for enemynear reads with a dynamic index in this specific test; the Core API itself does not infer target ordering. RNG draws, arbitrary effects, state -2/-3 execution, full common state scheduling, auxiliary object mutation and whole-roster admission are not covered. Unknown conditions can be preserved without implying support.

## Reproduction

Use the user's five private authorized original archives only. Original assets, generated banks, original native logs and the binary are not tracked:

```sh
cd tools/MugenImporter
python -m mugen_importer.combat --archive "$ARCHIVE" --policy "$POLICY" --source-domain "$DOMAIN" --fighter-id Role --visual-id role --output "$PRIVATE/ordinary" --command-bank-engine "$ENGINE" --command-bank-common --ordered-selection
Q292_ARCHIVES="$ARCHIVES" Q292_ENGINE="$ENGINE" python -m unittest discover -s tests -p test_ordered_selection.py
cd ../..
python tools/Q293/fixtures.py "$PRIVATE/synthetic"
python tools/Q293/fixtures.py "$ARCHIVES" "$ENGINE" "$PRIVATE/products"
dotnet run --project tools/Q293/RouteCheck -- "$PRIVATE/synthetic/bank.json" "$PRIVATE/synthetic/selection.json" "$PRIVATE/synthetic/eager.json" "$PRIVATE/synthetic/redirect.json"
# With the prior Q288 verified native binary and libxmp extracted privately:
# use observe_native.install() to provision a fresh private native work root
python tools/Q293/matrix.py "$PRIVATE/native" "$PRIVATE/products"
dotnet run --project tools/Q293/RouteCheck -- --native "$PRIVATE/products/ROLE.zip.bank.json" "$PRIVATE/products/ROLE.zip.selection.json" "$PRIVATE/native/CASE.comparison.json" strict
python tools/Q293/borrowed.py "$PRIVATE/native" "$PRIVATE/products" "$Q288_RESUME_ZIP"
```

Native comparison reuses the exact already verified Q288 native executable from the pinned engine rather than claiming a fresh complete engine build. Original archive pairs first run with an unchanged source and physical tape; then a private copy receives only PrintToConsole observers at the beginning and end of -1. Original and observed complete Q80 traces must match byte-for-byte (including state, life, timing, geometry and RNG). Observed live source facts are differential-test inputs, not production-generated action targets. The independent NewKOF command cursor consumes each physical input level; native command names, -1 termination and selected destination are comparison outputs. For observed non-transition Terry frames, the native post--1 integer root bank is additionally compared against the projected transactional writes. This is evidence for selection and live-value semantics, **not** a snapshot-fed battle runtime. The borrowed-state trace uses a physical receiver button after a real foreign state transfer and observes that its own -1 does not run until ownership returns.

## Verified scope

- 72/72 mirrored physical first-dispatch cases: 14 each for Kyo, Rugal, Zero and Krizalid; 16 for Terry. Each role has real near/far light and heavy, crouch, motion and simultaneous-input priority scenarios; Terry also has a no-extra-forward-frame direct special selecting 1000 on both seats. Terry's first selection on the separate motion tape legitimately enters walk state 20.
- 58,518 native trace frames per plain/observed matrix, byte-for-byte equal. The Core selector independently matches 3,796 observed pre-dispatch contexts, including 72 actual selections, no unexpected refusal or command-alias discrepancy, and 514 serialized command-clock restores. Terry's 828 non-transition post--1 root snapshots match all 49,680 integer slots. A real borrowed receiver accepted a physical button at tick 425 with foreign state ownership; own-state dispatch remained suppressed until ownership returned.
- 6/6 ordered-selection Python tests including the ordinary importer from an actual archive, 4/4 Q292 command tests, 17/17 historical whole-registry tests, 1/1 actual bound-capture package test, plus the executable synthetic route controls. The full pure Core build succeeds with the pre-existing nullable diagnostic. A broad Core suite run in this fresh source-only checkout had 6,301 pass, 731 fail, 26 skip out of 7,058; many historical generated evidence/data fixtures were absent, and this is not a whole-suite green receipt. Initial broad Python runs failed on the same exact named historical cases on the baseline and candidate (742 errors, 1 failure, 58 skips, including missing generated artwork). The bounded selection and earlier package tests independently pass; do not interpret the broad incomplete environment as a clean game release.
- Original source products, full native traces and executable remain private. Whole-character admission, actual NewKOF positive-state execution and host integration remain outstanding.
