# Q113: original receiver displayed reaction geometry

Independent candidate based on exact Q112 `db6c7c9fe7b38b4884461d9614bd06fff590c6b7`. It does not alter any previous host, registry, checkpoint, public fighter, or gameplay rules. This is a geometry prerequisite for the unimplemented later HitDef / Trip contact paths, **not** a second attack runtime or character import.

## Source and scope

`reaction_geometry.py` reads only the two authorized private ZIPs by SHA-256 and follows their DEF/AIR references. It verifies the pinned native animation, collision, and transform source files; examines unit-scale, zero element offset/flip actions; retains the authored Clsn1/Clsn2 order. Twelve existing Rugal normals (106 elements), and 47 Krizalid standing/reaction actions (126 elements) are covered. Finite and final indefinite displayed elements are retained. The exact five attack point boxes in action 215 and the exact single hurt point in action 5040/element 1 are not discarded or converted to a larger square. Other degenerate rectangles are still rejected.

`SourceReactionGeometry` accepts an explicitly pinned original source product, actual displayed element and independent facing for each root, and already-resolved world collision origins. It uses the native inclusive first-rectangle-pair overlap and binary32 result semantics, including point cases. It does not infer reaction clock from state number, use sprite offsets as collision position, assume the receiver is standing, or grant a new HitDef. Other scales, transformed/rotated boxes, missing/unsupported actions (including 5161/5162 with sprite offset), and unknown inputs are not certified. The runtime host must establish actual animation, active frame, modifiers, position, and hit eligibility before using this geometry.

## Reproduction

From the repository root, with authorized originals in `ARCHIVES`, pinned Ikemen source files `anim.go`, `common.go`, `system.go`, `char.go` in `REF`, and Go 1.24.13 plus .NET 8 available:

```sh
export PYTHONPATH=tools/MugenImporter
python3 tools/Q113/reaction_geometry.py --archives "$ARCHIVES" --engine "$REF" --out /tmp/q113-geometry.json
python3 tools/Q113/native_reaction_geometry.py --product /tmp/q113-geometry.json --engine "$REF" --go "$GO" --out /tmp/q113-native.json
dotnet run -c Release --project tools/Q113/ReactionGeometryCheck -- /tmp/q113-geometry.json /tmp/q113-native.json
```

Product SHA-256 `12b9da572e583e445e30f618dc7566d2e38cf682602682e99062d19d92f6a67f`. Private products, ZIPs, original scripts and native probe data are not committed. The native comparator extracts and runs `System.clsnOverlap` and its exact rectangle functions from the pinned Go source with actual source-derived source rectangles, not a rewritten C# oracle. It is not a whole native duel.

## Observed results

- Red: Q112 had no actual reaction geometry query (test failed at missing type).
- Green: 73,212 native comparisons, both independent facings, exact hit and overlap binary32 bits; 47,684 hits. Compared with using the old standing AIR for all cases, 20,392 hit/no-hit decisions differ. 556 separate native control queries omit only the actual 5040 hurt point; 248 contacts exclusively depend on that point. Nine invalid product/action/element/facing/coordinate samples reject.
- Legacy Q94 geometry product independently regenerated from the original source projection, exactly matching prior digest `569f739191413d1ea28bbfb3b383102fce2988bd42e307c9b5cd84344ca025b1`; 1,864 native comparisons, 442 contacts, 130 point samples (60 hits), five rejects.
- Core builds for both probes; existing CS8602 warning in SourceObjects unchanged. Targeted existing State200 Python tests 14/14 pass. Full Python suite attempted in reconstructed sparse environment: missing untracked R19F art atlas and omitted historic native inputs, plus the existing Windows-path HTML assertion under Linux; full regression not claimed. No full Core suite nor fresh native duel performed; no new production registration, final whole-character link, or role availability. Full-source cumulative combat, later HitDef, Trip and original reaction-clock runtime integration remain separate acceptance gates.
