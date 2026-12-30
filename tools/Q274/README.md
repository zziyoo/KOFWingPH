# Q274: generic borrowed body in the real contact host

The existing bounded Q271 mixed-host route can opt into the Q273 compiled borrowed-state body. The legacy endpoint and its checkpoint schema remain available; the new endpoint explicitly admits a separate, registry-pinned private body digest and a distinct match/checkpoint owner. It checks the issuer/recipient archive IDs and the entry from the admitted HitDef. The directed outgoing contact now records the actual recipient entry position, facing and previous animation; the incoming live/retired receipt must independently reconstruct the body and match that origin. Guarded or unconnected actions do not create a borrowed origin. No caller-supplied digest or detached cursor alone is admitted.

Once genuinely hit, the receiver executes the shared authored-order body, using the existing generic AIR ownership, binary32 motion and mask evaluation. A checked SelfState request ends that body, and the **existing bounded living 5120 common wake** executes on the receiver, including its original masks, global-controller order, and payment once-only behavior. The host does not implement arbitrary SelfState destinations, lethal transfers, unbounded stage movement or arbitrary new roles. Entry is restricted to the previously authenticated Zero far normal on Krizalid; this is not whole-role import. Previous animation time is not needed for this specific product because it unconditionally installs its borrowed AIR before any element trigger on the first active tick. Other entry-clock requirements are not thereby proven.

Live/retired receipts are replayed once from their entry origin, not recursively replayed through every prior prefix. This keeps exact full-cursor record equality (including body, masks, owner, terminal and origin). Generic-only fields are omitted from old checkpoints. The directed receipt is an integrity/consistency check within this local deterministic simulation, not a cryptographic authentication of arbitrary externally fabricated histories.

## Reproduction

Use the exact private products and Q271 original physical-input traces described in the previous gates. Do not commit them.

```sh
dotnet build tools/Q271/HostCheck -c Release
Q274_BODY="$PRIVATE/q273/zero.json" Q274_WRONG_BODY="$PRIVATE/q273/terry.json" \
  dotnet run --no-build -c Release --project tools/Q271/HostCheck -- \
  "$PRODUCTS" "$P/exchange.json" "$P/combined/plain" "$P/attack.json" \
  "$P/receiver.json" "$P/borrow-0.json" "$P/borrow-globals.json"
```

Repeat for observer. Combined directory contains the original 12 base traces and the 8 gap-62/70/76/80 extra traces, for each build. Only physical inputs and scenario start parameters establish the actual host; native state/payment observations are assertions. Leave Q274_BODY unset for the original Q271 legacy route. Set Q274_TWIN=1, and filter 0-62-none 1-80-none 0-68-high 1-68-low for a whole-checkpoint/event differential with legacy. The test removes only the explicit additional authorization/receipt metadata and the derived pair checksum from its comparison; both real checkpoints still preserve and validate their original integrity digests.

## Results

- Final generic endpoint: **20/20 physical-input host scenarios, 7,520 ticks** per observer and plain native build, with exact replay checkpoint and event equality, native state/timing/control, health/power payments, RNG and original masks. Each build includes 640 foreign-body samples, 10 explicit living common return boundaries, 800 wake masks, 156 authority rejections. Observer: 290 matching source slide requests. No native observation was fed back as simulation authority.
- Legacy/new whole-checkpoint projection (apart from the versioned authorization fields and derived pair checksum) and **exact full events** match for four representative native scenarios, 1,504 ticks including both seats, hit, guard, and low avoidance.
- Q273 detached regression on final core: Zero 10 hits/640 ticks per build; Terry/Kriz controlled source checks 36 paths/1,512 ticks; Kriz native controlled receiver entries 4/144. The Kriz entries are NOT actual physical attacks.
- Final original Q271 legacy endpoint: 20/20, 7,520 ticks, 800 masks, 64 authority rejections per build, observer 290 matching cues; preceding same-stage Q270 24/24, 9,112 ticks per build. Full historical fixture-equipped BattleCore release was not rerun; Q273 sparse suite was not green. No claim of full release or full role.
