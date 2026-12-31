# Q290 — physical neutral command through capture, interruption and living wake

Q290 removes the observed post-first-contact origin from the Q288/Q289 Kyo → Rugal controlled route. The importer follows the actual DEF-bound CMD name, matches the neutral ChangeState branch and obtains the release-down/back/A command and its window from the source. The entry package contains source-pinned ordered 1400/1405/1410 and receiver 5000/5001 controller sequences, AIR contact and hurt rectangles, crouch durations, source movement constants, first-hit damage and two hitpause clocks. Core computes the physical command, crouch and uncrouch, approach, position offsets, friction, body distance, two contact overlaps, actual first-hit payment and receiver slide. It hands the resulting capture root to Q288 and the authenticated interruption to Q289, not positions sampled from either contact.

The neutral root is a centered grounded pair within the scoped starting gap, with original standing receiver animation age, life and fixed facing. Existing SourcePushGeometry is reused. All subsequent inputs are physical issuer levels (receiver stays neutral); the runtime rejects unadmitted movement/guard, malformed history, altered cursor, and attempted continuation after capture. The proof covers only this source-pinned route with original root multipliers and fixed stage. Power settlement, arbitrary state -1 priorities/cancels, non-neutral opponents, guard branch execution, camera/presentation, battle host integration and whole-role admission remain outside this certificate. A player may hold down long enough to reach source crouching state 11; the supported release-to-press interval is bounded by the original uncrouch AIR. The four native blocked traces are explicitly refused, not represented as successful captures.

## Private reproduction

```sh
cd tools/MugenImporter
python -m mugen_importer "$KYO" "$PRIVATE/physical" --bound-capture 1410 1415 1420 --receiver-archive "$RUGAL" --engine "$ENGINE" --include-entry
Q288_ARCHIVES="$ARCHIVES" Q288_ENGINE="$ENGINE" python -m unittest discover -s tests -p test_bound_capture_package.py
cd ../..
LD_LIBRARY_PATH="$LIBS" python tools/Q288/native_capture.py --capture "$NATIVE_HOST" --out "$PRIVATE/fresh"
LD_LIBRARY_PATH="$LIBS" python tools/Q290/native_entry.py --build "$NATIVE_HOST" --source "$PRIVATE/fresh" --out "$PRIVATE/variants"
dotnet run -c Release --project tools/Q290/EntryCheck -- "$PRIVATE/physical/body.json" "$PRIVATE/physical/capture.json" "$PRIVATE/physical/fall.json" "$PRIVATE/physical/entry.json" "$PRIVATE/fresh" "$PRIVATE/variants"
```

The Q288 native executable is reused with exact pinned inputs; no independent engine rebuild is claimed. Ten fresh and ten frozen original cases (13,840 native frames) reproduce Q289 exactly after normalization. Eighteen additional physical tapes (12,500 frames) cover both seats, down duration 1/3/5/6/8, releasing back at A versus holding it, and 1/3/5 neutral frames before A. All 34 actual captures compare from physical origin through both contacts, captured body and wake: 1,352 exact entry ticks, 1,836 joined capture ticks, 5,100 receiver-owned wake ticks. Each stage validates serialized cursor restoration. Four guard traces fail closed at entry. The old v1/v2 products are byte-identical, reversed bank order refused.

Entry product SHA-256: `39c39f9bf3e387e512a90ec93398afb92297731491d291f9c49115a027f82001`. Five-file v3 manifest: `61143b01bd361c906b0d7ba9bfc30d41da4e15d4b010a460db7bbcf2caea7f4a`. All three verified-partial flags are true for the pinned pair; battleAdmitted/wholeRole/formalRoster remain false. Only source is committed. The original archives, generated private products, logs and native executable are not public.

The next integration should widen the shared runtime entry and admission rather than repeat this same chain in isolated fragments.
