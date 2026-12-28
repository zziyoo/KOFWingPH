# Q126 — original Terry opening source product, ordered positive-body proof

Exact parent Q125 `dc47623fd192697c58c0c459ef9fa968bac4f0b8`. The actual authorized Terry98 archive (same pinned SHA-256 `299203338248952735fd33b4951aba84b39580123290abd8ac70387580ff4698`) is the sole original character source. This builds a bounded, generic CNS opening-body product, **not a BattleSimulation opening or an installed fighter**.

## Source selection and inventory

The existing `select_archive_positive_states` is reused. Pinned native compiler source compiles ST members first, then CMD, then STCommon; nonnegative states retain the first declaration. Both later common definitions remain in the provenance receipt, not silently treated as the character behavior:

| State | Selected source | Later common definition |
|---|---|---|
| 190 | authored ST, line 881 | STCommon, line 1355 |
| 191 | authored ST, line 930 | STCommon, line 1372 |

Source state 5900 has 8 controllers; 190 has 6; 191–193 have 5 each. All 444 negative controller sites (-3: 15, -2: 193, -1: 236) and their 3,530 trigger expressions parse into the product preserving order, including branches not yet executable. This inventory is **not negative-state execution**. Unknown reached positive effects are refused; unsupported special opponents, later rounds, existing opening helper and Explod observations refuse instead of using the ordinary path.

Private product digest `1102cdeafaa905b679f0d5cbd1b0cd7fe703e4a80c40c847a326b037b2d0fc14`, two hash seeds byte-identical. No private raw archive, AST document, source script, AIR, assets or product committed.

## Isolated ordered positive requests

The first round starts a positive body independently of the actual negative scheduler. LifeSet readbacks are explicitly supplied per request; 0/1/protected (unchanged full life) observations are separate test **inputs**, not evidence of which occurs in an actual match. The source var39 predicate reads the immediate observation before LifeMax, so the value 1 produces the original variable write while 0 and unchanged full life do not. Variable bank reset, initial var10-dependent ChangeAnim, ordered transfers, stationary header, actual original VarRandom and source AIR clocks are evaluated from the AST.

190's random runs at both admitted isolated body times 0 and 1. The ordered second value selects 191/192/193 for the ordinary opponent. The 191–193 first-round ChangeAnim reset is applied before the sound and terminal guard on that body step, through source time 48. Actual source AIR durations, including the indefinite terminal element, are preserved. The isolated body ends with a ChangeState request for the original state 0; this is not host execution of state 0 or proof of control.

### Executed gates

- 42 isolated source paths (7 seeds, initial var10 0/2, three explicitly supplied LifeSet0 observations); 7,350 deterministic serialized-cursor restore comparisons. 24 reached 191, 12 reached 192, 6 reached 193. 9,737 ordered positive requests, 42 original voice requests, 91 refusal tests including special-opponent and helper scope, missing/wrong LifeSet observations, cursor tampering and terminal continuation.
- Real pinned Go functions `Random`, `Rand`, `RandI`, `Animation.Action`, `AnimElemTime` and timing prefix of `UpdateSprite` independently verify 1,204 isolated RNG/AIR observations, 20,384 exact element clock values, 7 matching voice-condition and 7 matching return-condition points. Not a native actor, audio playback, or original full-match run.
- Existing expression (16), source IR (4) and State200 (14) tests: 34 total passed. No Core runtime code changed.

The actual negative sequence/objects, especially the early -2 Explod ID 78412 and possible source helper/var effects, life/win-state effects, other peers and author predicates, real shared global random draws, same-tick host continuation and first Ctrl are **still open**. The direct cloud environment lacks the full native engine dependencies; the separate native task could not materialize the authorized archive (HTTP 401 in that environment), while this cloud copy is verified. Full native replay, Core opening, whole character generation/dependency closure/final link are not claimed. Main and role visibility unchanged; 0/5.

## Reproduction

```sh
python tools/Q126/check.py "$PRIVATE_TERRY" "$PINNED_ENGINE" /tmp/q126-opening.json
python tools/Q126/native_clock.py /tmp/q126-opening.json "$PINNED_ENGINE" "$PINNED_GO"
cd tools/MugenImporter
for t in test_expressions.py test_source_ir.py test_state200.py; do
  python -m unittest discover -s tests -p "$t" || exit
done
```
