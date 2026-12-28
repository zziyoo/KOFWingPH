# Q97 — twelve original normals, first contact and nonfalling receiver

Q93 authored positive bodies and Q94 native point geometry now share a first-contact observation lane. It is explicitly separate from the actual BattleSimulation carrier and does not pay damage, continue the attacker, or admit an entire character.

- Actual owned normal entry conditions (near/far/crouch), ordered positive body, retained HitDef and authored PosAdd at the original ticks. The displayed AIR tick follows native actionRun's committed frame, before the clock advances. Only an observed quiet standing Krizalid with nonoverlapping roots is admitted.
- Independent source-controller timing and extracted pinned native Go rectangle functions compare first overlap including identity, activation time, collision time, exact displayed element, attack/hurt box and binary32 overlap. 3,888 actual native geometry queries generate 304 distinct state/gap/face observations including two root-push refusals. Core evaluates each against two seeds: 608 comparisons, 604 admitted (300 contact, 304 whiff), four root-push rejections. All twelve original states occur. Q77 115-unit inclusive edge retains time 6 and 31-unit vertical overlap. The point rectangles in 215 are preserved but are not claimed to be first contacts in these near-route samples.
- The first-contact receipt is recomputed before admission. Exact raw HitDef High/Low, Light/Hard, pause, hit time (legacy +1), slide time, and ground velocity bind the existing actual Krizalid Common1 ground hit and AIR. 6,556 receiver steps/restores; light 22 ticks and heavy 31 ticks to return request, compared with source clock rules, not a new native full duel. Trip 430 explicitly refuses nonfalling continuation (56 contacts). 304 total rejects include changed receipt time and overlapping root cases.
- Q94 native rectangle checks 1,864/5, Q93 4,440/578, Q96 actual host 1,584/160 and Q91 32/80 unchanged.

Private source products and observations are not committed. Re-run:

```sh
python3 tools/Q97/first_contact_native.py --normal /private/q93-normal-set.json --geometry /private/q94-geometry.json --engine /private/engine --go /path/to/go --out /private/q97-first-native.json
dotnet run -c Release --project tools/Q97/FirstContactCheck -- /private/q93-normal-set.json /private/q94-geometry.json /private/q77-contact.json /private/q97-first-native.json
```

This is not new native full match evidence, shared-root contact settlement, guard or a complete import. Full role closure remains unproved.
