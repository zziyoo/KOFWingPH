# Q77 — real Rugal/Krizalid normal contact boundary and bound receiver

Base Q76 7c3a6b70. Separate opt-in contact product, Q77/C/ActualRugalContact tagged checkpoint, same actual raw input and Rugal State 200 body as Q76. This is a single active root and fixed quiet Krizalid anchor. Rugal mirror contact (custom receiver), guard, moving/trading receiver and other attack routes remain rejected.

The compiler binds the exact Q76 normal product to actual Krizalid neutral AIR (all 15 hurtbox elements, fixed unit scale), original data/defence/friction, pinned native character/collision source fingerprints and actual public 5000/5001 receiver bodies/animations. Authored hit payload supplies ground type low, anim type light, ground velocity expression -5/0.85, shake 11, slide 9, hit time 9+1 and explicit 59/15 power receipts. Original attacker base and receiver defense are both 100. Runtime evaluates the source float velocity expression, current committed AIR frame and mirrored rectangle intersections, including touching edges. At the actual HitDef activation, frame 6 from a zero-frame input, ground contact exists at center gaps 90, 114.75 and 115, and does not exist at 115.25, 116 or 200. In the exact boundary case the middle standing hurt rectangle intersects the attack with zero horizontal overlap, 31 vertical units. This is a source-derived Core boundary, not a newly sampled native engine trace.

The actual BattleSimulation now commits the pending source contact on that tick: receiver 5000/shake 11 in the nested receipt, ground Hitstun projection and attacker freeze 10. HP and both power totals remain unpaid in the host. The host then **refuses further frames**, rather than skip any source hitpause/global activity. The separate source receiver continuation opens only from the exact acquired snapshot, binds the actual public body/clock and contact payment to the original source latch and RNG, pays once on its first receiver tick, integrates the public source velocity/friction and slide-end velmul, then returns to 0. All receiver checkpoints retain and revalidate their origin; every subsequent step reconstructs the expected continuation, rejects altered receipts or duplicate terminal steps, and never reuses a hit as another payment. This is not the full two-root scheduler; receiver ticks below are separate from host ticks. No audio/visual playback.

## Results

* 24 actual BattleSimulation sessions, 444 steps and byte-identical checkpoint restores; 12 source contacts and 12 whiffs. Both seats and two seeds, six gaps including fractional/edge.
* 264 standalone actual source receiver steps/restores (22 per contact), 12 once-only payments and 12 returns, 60 rejected cases. Independent receiver position oracle includes native slide-end multiplier .6, standing friction .85, shaking phase and terminal return; exact source payment and attacker freeze projection checked.
* Q76 1,280 actual steps/restores, 32 starts/returns/HitDefs, 48 sound requests, 96 walk ticks, 603,520 visits, 112 rejects.
* Q75 1,616 actual BattleSimulation checkpoints, 762,752 visits, 912 motion ticks, 16 births, 96 rejects.
* Private contact product identical across default/11/29 Python hash seeds: SHA256 182a2e644d9f7bf3fad2e528ba05c538a80ce55d7c1ec9e69ba36454b539eeeb. Existing CS8602 compile warning remains.

Reproduce from authorized private archives, Q75/Q76 inputs and pinned engine:

```sh
export PYTHONPATH=tools/MugenImporter:tools/Q8
python3 tools/Q77/contact.py --archives "$ARCHIVES" --engine "$ENGINE" --out contact.json
dotnet run -c Release --project tools/Q77/ContactCheck -- global.json slice.json ids.json motion/Rugal2002.json horizontal.json normal.json contact.json
```

No native live engine, Godot, full Core or O2 historical suite run. No source ZIP, generated private products, audio, assets or binaries committed. Five-package whole-role closure remains 0/5. Next: full host post-contact tick, root negative/HitPause and actual peer state/clock/paid packet in single source scheduler; only then allow complete actual contact/recovery in BattleSimulation.
