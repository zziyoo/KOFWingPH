# Q171-T — source-selected near light kick and true low receiver AIR

Parent Q170-T `0b136bb61d5db42b8305185b2a1664bc7f9281a9`. This explicit
candidate extends the existing original-source standing light body from
200/205 to near kick 235. The ordered original -1 site 70 selects the
real 235 only when its authored near guard is true (P2BodyDist X <= 28
and the physical a command). The unproved far kick 230 remains fenced.

The original Q167 product supplies the body, active rectangle, and
five AIR elements [1,3,5,3,4]. Its active third element and fourth-element
recovery derive the contact clock and return age from actual authored
durations, not from a test tick. Reversed coordinates in the source
hurt rectangle normalize to min/max as in the original engine. The actual
source HitDef has ground type Low (2), which selects 5010, not 5000.
The small new compiler [low_receiver_product.py](../../tools/Q171/low_receiver_product.py)
extracts 5010/5015 timings from the same pinned original archive,
verifies the unchanged source state 5001 body against the old approved
recovery product, and proves both high/low finite AIR lengths agree.
Runtime requires the separately pinned low AIR product, common body
and kick geometry as one binding; a distinct checkpoint discriminator
prevents old hosts from interpreting the extra route.

## Differential validation

The original dual-seat near kick routes were RED against Q170 on the
physical LightKick at tick 323 (unsupported input). The new host executes
and compares the original source selection, each actual source body,
HitDef, box geometry, shared RNG, payment, freeze, thaw, both roots'
recovery and return at every observed tick, including 5010 and 5015.
The accepted native contact occurs at frame 327. The defender returns
through authored State 5000/5001 and the attacker actually returns from
235. Neither source-body inputs nor fixture labels/ticks are encoded
into gameplay. The probe reads native traces only as test expectations
and applies the independently sampled physical inputs.

New-marker 200 and 205 routes remain tested, and old-marker receipts
remain separate. The full Q169 legacy gate (4,968 frames) has exactly the
same two final JSON receipts as its frozen parent. Core has 6,935 passes,
115 known fixture failures and 26 skips; the complete name/outcome
multiset equals Q170. No public role, data asset, proprietary product, trace
or original package is committed. Whole package closure remains 0/5.

Reproduce the Q170 verifier with the Q167 pinned original private fixture
and product and environment `Q171_LOW_RECEIVER=/path/private-product.json`
plus `Q170_NEAR=1`; to generate the product, run the new compiler on the
original private archive and pinned Q164 receiver product, writing
outside the repository. The original near kick logs are 0-a-near and
1-a-near. See [receipt.json](receipt.json).

Not claimed: far kick 230. Its actual attacker returns after the receiver,
requiring an independently verified asymmetric tail before extending the
current continuation archive. Heavy/crouching normals and full fighter
AI/KO/membership remain outside this new gate. This candidate does not
merge main or change formal role visibility.
