# Q270 mixed source sweep candidate

Q270 extends the hidden mixed battle from Q269 with the remaining two
ordinary crouching sweeps (Zero 430 and Krizalid 440). It is independently
opted in with a digest-pinned attack body and receiver product and a
distinct `Q270/C/MixedSweep` checkpoint authority. Q269's original entry
and its serialized authority continue unchanged. This is not a full
character import or a release.

The source compiler derives the command owner, ordered HitDef and Width,
dynamic parameters and AIR from the two original archives. A genuine
zero-area source hurtbox is retained only under the exact pinned native
inclusive AABB contract; the earlier importer remains strict by default.
Guard velocity is separate from the ground launch. The living Trip path
depends on the receiver's common library, including first-flight gravity,
fall/knockdown/landing friction, authored wake clocks and wake protection.
A directed active receipt and completed receipt history bind the
reaction to its actual source contact; the original attack hitpause,
once-only damage and power settlement, and next neutral action are run by
the mixed BattleSession. The target fall flag alone is not proof of
ground recovery input handling.

## Scope

The tested domain is human stationary down+B, hit/high-guard failure,
low guard, miss, passive landing/getup, then physical X, in either seat.
The separate native wake probe exposes both actual immunity slots.
Competing airborne action, early pressed recovery/mash and its random
draw, lethal sweep, wall correction, simultaneous strike priority,
arbitrary rematches and protected throw interactions are not in this
acceptance domain. The original source rule can differentiate authored
and native common state; new domains need independent real input probes.
Graphics, complete character assets and playable production roster are
outside this branch.

## Private reproducible gates

Use the same original archives, pinned engine checkout and private Q269
products as Q269. The source payloads and original native traces contain
private source material and stay outside the repository. Do not use any
native observation to drive runtime state; the native input vector is
used only by the test harness.

```sh
export PYTHONPATH="$PWD/tools/MugenImporter"
python3 -m unittest discover -s tools/Q270 -p test_trip.py
for s in 0 123; do
  PYTHONHASHSEED=$s python3 tools/Q270/trip.py --archives "$ARCHIVES" \
    --engine "$ENGINE" --products "$PRODUCTS" --exchange "$EXCHANGE" \
    --out "$P/trip-$s.json"
  PYTHONHASHSEED=$s python3 tools/Q270/attack.py --archives "$ARCHIVES" \
    --engine "$ENGINE" --products "$PRODUCTS" --trip "$P/trip-$s.json" --out "$P/attack-$s.json"
  PYTHONHASHSEED=$s python3 tools/Q270/receiver.py --archives "$ARCHIVES" \
    --engine "$ENGINE" --trip "$P/trip-$s.json" --out "$P/receiver-$s.json"
done
cmp "$P/trip-0.json" "$P/trip-123.json"
cmp "$P/attack-0.json" "$P/attack-123.json"
cmp "$P/receiver-0.json" "$P/receiver-123.json"
python3 tools/Q270/native.py --engine "$ENGINE" --archives "$ARCHIVES" --out "$P/observe"
python3 tools/Q270/native.py --engine "$ENGINE" --archives "$ARCHIVES" --out "$P/plain" --plain
python3 - "$P" <<'PY'
from pathlib import Path
import sys,runpy
p=Path(sys.argv[1]).resolve()
f=runpy.run_path("tools/Q270/native.py")["paired_capture"]
print(f(p/"observe",p/"plain",p/"paired"))
print(f(p/"observe",p/"plain",p/"wake",wake=True))
PY
dotnet run -c Release --project tools/Q270/ReceiverCheck -- "$P/receiver-0.json" "$P/paired/observer"
dotnet run -c Release --project tools/Q270/HostCheck -- "$PRODUCTS" "$EXCHANGE" "$P/paired/observer" "$P/attack-0.json" "$P/receiver-0.json"
dotnet run -c Release --project tools/Q270/HostCheck -- "$PRODUCTS" "$EXCHANGE" "$P/paired/plain" "$P/attack-123.json" "$P/receiver-123.json"
dotnet run -c Release --project tools/Q270/HostCheck -- "$PRODUCTS" "$EXCHANGE" "$P/wake/observer" "$P/attack-0.json" "$P/receiver-0.json"
```

Private digests (trip, body, receiver respectively):
`f2fc076c21ec1154e01bededb51c49ce3ca4c11ed60c2eeccb6b074ed352deac`,
`9d5a7927281f16cbb2df8bd000f91519b7b38fa2289f3ca296609e3982a2dc2d`,
`cadffd4312d9a1a551e9bf923c40019ce838c05a678f0e4086abf904e702cf6b`.
The older Q92 normals and Q269 exchange products remain byte-identical.
Two independent native builds each execute 24 cases, 9,112 logical frames;
normalized rows match at
`6588ad1076feb8a09f1adbb9d9906f251d1d8b6659c3d27fab66cbd0075786dd`.
Four separate paired wake cases, 1,524 ticks, match at
`a44394482f22da0581828a91a672ba0d02ae7ade805a17d99a5df837b6214152`.
The receiver-only clock verifies 16 actual contacts and 1,508 native
differential steps with cursor restores and wrong-profile refusals.

Final host gates (Release, two independent native configurations):
- Observer: 24/24, 9,112 ticks, 16 landing cues, 74 authority rejections.
- Plain: 24/24, 9,112 ticks, 74 authority rejections.
- Separate wake probe: 4/4, 1,524 ticks, 296 mask observations, 4 landing cues,
  22 authority rejections. Receiver-only: six invalid cursor/profile refusals.
- Python: Q270 7/7, Q269 5/5, Q8 82/82.
- Sparse historical Core suite: 3,727 passed, 2,442 failed, 26 skipped
  (6,195 total). Baseline on the same sparse checkout: 3,718 passed,
  2,451 failed, 26 skipped. Failure-name multiset: zero new, nine removed.
  This is not a full green Core gate; missing historical private fixtures
  prevent release-level sign-off.

The Q269/Q270 mixed ordinary move count is now 23/24 for these two roles,
not an independently completed character. Zero 230 requires its own
borrowed receiver 231/232 chain and is deliberately not treated as Trip.
