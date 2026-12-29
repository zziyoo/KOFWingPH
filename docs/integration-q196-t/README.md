# Q196-T — native crouching-normal AIR geometry

Parent Q194-T `a7538aac6f9eca78bd923677d9bee25091d89087`. Source-only collision geometry queries for four authored attack actions and the seventeen receiver actions actually displayed in the native crouch-normal routes. Private compiler uses the authorized source AIR, original ordered Clsn defaults and frame declarations, and verifies source unit scale and local coordinate 320. The attack display frame is computed internally from Q194's evolving positive body AIR clock before the finish tick, including hitpause. Receiver display element, both actors' post-motion world origins and facings are explicit external facts until their own hosts are linked.

The query returns copied source local attack/hurt boxes and receiver hurt boxes, and the first inclusive binary32 geometric overlap using source-facing placement. Native raw local rectangles are only the oracle, not geometry input to C#. This is not contact eligibility or damage/payment: native geometry can overlap during pause, after prior contact, or without a valid active HitDef, and the query does not fabricate a new contact from overlap.

## Validation and boundaries

- Two independent Q192 native runs previously captured and authenticated by exact observation digest `2a8db25523aee4b7ee8008b3ebe0e7aee92f2ddae67f97511ee12b5fbb6528d1`, plus Q194 chronological epoch projection `601891100ec7d3b901294c8bfe8c93f78c02199deb16ff47316f837c6625a9ca`. New geometry projection independently reads both original on-disk raw logs and rejects mismatched streams, phase, count or digest. Projection SHA-256 `9572c93f6d7b0d6a5936dce6763b059eaad9b8bd7f25b5c03b9a5b60a637e0f5`.
- 1,016 real attack geometry ticks, 32 source terminal posture handoffs excluded from attack geometry. 11,978 comparisons including 3,742 source rectangles and precise native-rectangle overlap comparisons. There are 376 geometric overlaps, only 12 actual native hit events, 12 native guard events and 352 overlapping observations without a new native contact. These are deliberately different counts. Source product SHA-256 `73972eb1dc420a2e7b45e6427dcf429f938826bfeef5881b6ad2b9c1000cc215`.
- Initial build failed on the missing geometry type. Intentional incorrect fixed-right receiver facing failed the real first contact's binary32 horizontal overlap at 0-x-near, tick 369. Original code restored byte-exact. Unknown clock/action/element, nonfinite origin, invalid facing and altered source product refuse.
- Prior Q194 actual attack clock gate reran unchanged: 32 epochs / 1,048 body ticks / 129,206 assertions / 104,800 bank comparisons / 28 clears. No full repository Core or Godot rerun is claimed.

## Private reproduction

```sh
python tools/Q196/crouch_geometry_product.py "$AUTHORIZED_TERRY_ZIP" "$PRIVATE/geometry-product.json"
python tools/Q196/native_geometry_cases.py "$Q192_NATIVE_PROOF" "$PRIVATE/attack-epochs.json" "$PRIVATE/geometry-cases.json"
dotnet run --project tools/Q196/GeometryCheck -c Release -- "$PRIVATE/geometry-product.json" "$PRIVATE/selector.json" "$PRIVATE/crouch-body.json" "$PRIVATE/posture.json" "$PRIVATE/geometry-cases.json"
```

No full character, collision eligibility, damage/power, original data distribution, production BattleSession, or roster linkage claimed. Full-role closure remains 0/5. Do not publish the private source products, original archives, or raw observations.
