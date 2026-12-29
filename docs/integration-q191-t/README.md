# Q191-T — Authored crouching normal body differential

Base Q189-T `a33e1bebe0549fef745555a68da2b93ce8995902`. This isolated source-body candidate adds separately authenticated crouch product admission to the existing ordered normal interpreter. It does not link command selection, attack animation clocks, source-object/receiver geometry, collision, damage settlement, a live BattleSession, the roster, or complete characters.

The authenticated private source product is compiled from the original archive using source ASTs and effect operands. The standing parser, standing fingerprint, standing guarded/reversal restrictions and prior serialized receipt shapes are preserved. The new crouch product admits the actual four authored normal states including low/high/trip, M/L guard flags, MA/MAF hit flags, source guard counters, persistence, source bank writes, and source return to posture 11. The previously observed empty-attribute HitDef is emitted as an explicit zero-attribute clearing definition with ordered reset/attribute/parsed phases, not skipped or treated as a paid hit. The body output includes fall designation; other native reaction and payment behaviors remain the next host boundary.

## Validation

- The separately extended Q182 native observer records raw reversal and round state and both pre- and post-body banks. It does not alter any source controller, input route, RNG or character. Two independent original-engine runs (42 routes / 24,696 steps each) match byte-for-byte; every original Q182 field is unchanged after removing only the added observation keys. New normalized digest `226711ee69b2223dd4531de43e22acea2cad2ce3a549b20505ecd675644227af`.
- 1,048 real crouching body input snapshots per run, 118,183 exact comparisons and eight domain/source rejection controls; the source body is driven by the independent observed clock/bank/contact boundary, with true peer move and actual reversal/round state, not inferred from damage. Comparisons cover order, RNG, 100 integer/float bank slots, body destination, persistent sites, HitDef final fields and emitted attribute phases. Real native 66 paid-capable definitions and 28 zero-attribute resets; 32 source return requests; 1,048 serialized replays; 104,800 bank comparisons. Guarded-body controls occur in 342 observations. No audio rendering or attack-contact settlement is claimed.
- The pre-existing real standing Q167 body gate was rerun with the exact historical source product and native fixture hashes, not synthesized inputs. It retains 664 real bodies / 66,400 bank comparisons, 20 HitDefs, 27 sound requests, 18 returns, 664 replays, 192 synthetic whiff bodies and 43 definitions, 2 synthetic alternate animations, and 10 refusals.
- Prior native posture gates Q189 (1,204 ticks / 11,996 checks), Q188 (5,506 bodies / 27,530 comparisons) and Q178 (7,492 assertions / 13 refusals) reran successfully. The fresh sparse-cloud full Core candidate reports 5,607 passed, 1,434 failed, 26 skipped among 7,067 results, the exact same complete test-name/outcome multiset as the Q189 candidate in this workspace. Missing historical private/source fixtures are not recovered by this change; this is no-new-failure evidence, not a full green-suite claim.
- The source-only crouch product digest is `96d84c8e0a45488b7dd5175edac0d20b4a444b88179193f9d0f0faf0800ca002`; the new authenticated body projection SHA-256 is `6336a2625333e9bc9feb962f5228bff5f17485a96e12910491e7d3b036465e10`.

## Private reproduction

Use an authorized original and the previously verified Q182 native directory. Create a **private separate copy** of the Q182 collector checkout; never alter the frozen original tool tree. Extend only its `tools/Q182/observe.go.in`, using `extend_observer.py` with the original path and a fresh output file. The extension is read-only observation instrumentation. Run its normal `collect.py` twice-native command using the pinned Ikemen engine, and use `native_crouch_body_cases.py` to authenticate and compare both the frozen and extended runs before projecting private test cases.

```sh
python tools/Q191/crouch_body_product.py "$AUTHORIZED_TERRY_ZIP" "$PRIVATE/crouch-body.json"
python tools/Q191/extend_observer.py "$FROZEN_Q182/tools/Q182/observe.go.in" "$PRIVATE/observe.go.in"
# In the private copy of Q182 tools, install this observer in place of observe.go.in.
python "$PRIVATE_Q182_COPY/tools/Q182/collect.py" --engine "$PINNED_ENGINE" --archives "$AUTHORIZED_DIR" --out "$PRIVATE/extended"
python tools/Q191/native_crouch_body_cases.py "$FROZEN_Q182_PROOF" "$PRIVATE/extended" "$PRIVATE/cases.json"
dotnet run --project tools/Q191/BodyCheck -c Release -- "$PRIVATE/crouch-body.json" "$PRIVATE/cases.json"
dotnet run --project tools/Q167/BodyCheck -c Release -- "$PRIVATE/standing-product.json" "$PRIVATE/standing-fixture.json"
```

The original archive, source-derived private products, native traces, numeric per-body expectations and any engine binaries remain outside the repository. The explicit reset output must be consumed in source order by the future active HitDef host; it is not itself evidence of collision eligibility or a life/power payment. Full role linkage is still 0/5.
