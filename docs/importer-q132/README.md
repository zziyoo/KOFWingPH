# Q132 — merge mixed public opening, execute full quiet Config body

Ordered parents Q131 `db9805d1bf5fa3dd5e91b196cfb50709246cb24d` and
Q129-K `c4f602fc6294a6bd8607fff122d39d0d47ec4e9c`, common ancestor
Q127-K `b52affdab55a5822e3d73cf494d8e15c0b555110`. The 18 Q129-K changes
are disjoint from the incoming Q131-only work and are retained byte-for-byte.
Q129-K's actual 24 original-engine Kyo/Kriz mixed opening routes, 8,712 Core
comparisons/restores and four-contact limit are inherited, not newly run.
The remaining 8 original native observations belong to the deliberately
unadmitted fifth-contact routes. No private Kyo archive/native logs were
available in this workspace, so the new mixed comparator was built but not
run against the native receipts.

## Combined Core gates executed

- Q129 MixedCheck Release build succeeds, existing CS8602 warning.
- Q124 BirthCheck core-only: 668 actual Core advances/restores, 4 payments,
  4 AI authority refusal routes, 66 refusals and 4 actual Terry palette IDs.
- Q123: 32 mixed routes / 8,800 restores / 96 original multi-HitDef activations /
  98 refusal checks; inherited Q92 1,280 exact root/event comparisons and 4
  ordinary payments.

## Actual quiet Config 40000 body

Q131 evaluated only the first nine original Config controllers before Reserve.
This change evaluates all 42 ordered source controllers for the explicit
human quiet-intro observation domain: root/peer in 5900/190/191–193,
standing inactive live full-health root, explicit equal local clock observations,
AI flag off and no contact/targets. This is a narrow observation domain,
not a claim about native scheduling or that both actors really progress at
the same clock. Actual source predicates gate unreachable combat/AI effects;
reaching an unsupported controller fails closed. Root-parent and local variable
writes occur in source order. Quiet Config normal display requests on side 1
use animation 7600 and side 2 animation 7650, both with source ID 7600.
Native owner identity remains distinct from the menu helper's identity, even
where an effect number matches a helper source ID. Source removal requests are
applied only to the requesting actor's effects. Explicit root-var37=1
observation proves NoBarDisplay and removal instead of creation; no assertion
that the hidden root actually sets this flag in the original intro.

The Q131 scoped logical scheduler now executes that full body and stores its
local clock plus owner-specific effect state; Reserve remains unavailable
before the first actual source Config write, and can then be admitted once
under local capacity. This is deterministic **logical** allocation, not
native creator/first child dispatch order. The optional quiet Config path does
not change or claim to improve the native-match C# importer. Marker rendering,
the remaining root global sequence and dormant 99999/9900, real physical
command history/RNG and actual full Terry BattleSimulation remain open.

## Gates executed

Eight dual-seat paths (four palettes and both processing orders), 192 full
Config steps and serialized checkpoint comparisons, 8,064 original source
site visits, 16 Config effect births; four refusal checks plus separate
explicit hidden-HUD source branch. Distinct ownership of Config and menu
effects survives restore. The explicit quietConfigFull checkpoint marker distinguishes new full Config clocks from the old first-nine-site format; old scoped snapshots retain their original marker-free layout, and removal of the new marker refuses. The existing Q131 actor-scheduler test is rerun
with its original private product: 24 paths, 5,184 restores, 34,496 source requests and 55 refusals, the private product is byte-identical. No raw source, assets or private products
committed. No whole package generated, closed or linked; final 0/5.

```sh
python tools/Q132/check.py "$PRIVATE_TERRY" "$PINNED_ENGINE" /tmp/q132-config.json
python tools/Q131/check.py "$PRIVATE_TERRY" "$PINNED_ENGINE" /tmp/q131-recheck.json
dotnet build -c Release tools/Q129/MixedCheck -p:NuGetAudit=false -p:RunAnalyzers=false
dotnet run -c Release --project tools/Q124/BirthCheck -- "$ZERO_PRODUCTS" "$Q69_PRODUCTS" "$PRIVATE_NATIVE" "$RUGAL_MOTION" "$TERRY_PRODUCTS" --core-only
dotnet run -c Release --project tools/Q123/WhiffCheck -- "$Q92_PRODUCTS" "$Q123_HOST"
```
