# Q96 — explicit far standing normal host in BattleSimulation

Parent Q95 scheduler is now driven from the actual raw owner seat in a separate hidden, digest-bound BattleSimulation mode, through the existing Rugal source host. The checkpoint schema `Q96/C/ActualRugalFarNormalHost` distinguishes it from all previous owner modes. No legacy checkpoint field or discriminator changes when opt-in is absent.

- Four actual original x/y/a/b one-frame command edges and corresponding hold command on entry. Idle updates continue the same contiguous -3/-2/-1, original owner standing state, shared RNG and helper bank. Busy inputs outside the proven release-only scope reject. Each normal uses the original positive body, draw and movement receipts and actual state 0 return.
- The carrier retains the authoritative authored state/AIR and time in its nested source cursor. It does not expose new production animations, rendering, normal attack hit events or a full roster implementation.
- Both seats, two seeds, two palettes. Eight sessions consecutively execute all four original far attacks with neutral intervals: 1,584 BattleSimulation steps, all restored/recomputed byte-identically, 40 HitDef requests and 32 actual neutral returns, 160 input/ownership/schema/cursor/gap/ledger rejects.
- Forty-eight authored advances of 8 source units are preserved across the test attacks. An additional eight 53-tick heavy punches start at exact 234-unit actor gap and end at 210 in 424 direct boundary steps (not counted as restored steps). Starting at 220 rejects before the first attack frame rather than allowing a partially completed out-of-scope route.
- Q90 3,296 opening/continuation steps, 112 rejects; Q91 isolation 32/80; Q95 scheduler 588/48 and scheduled source body 1,480/144 all passed in the updated tree.
- Single integer starting X anchor, stationary observed Krizalid, gap 210..380, no actual contacts. Relative gap and cumulative heavy advances, extra shared draws and positive clock are checked. Mixed ownership, moving peer, directions, simultaneous/busy attack inputs, near/crouch, and unproved contact remain rejected. No native duel rerun here.

Re-run from the private exact inputs generated in Q73/Q75/Q93:

```sh
dotnet run -c Release --project tools/Q96/FarHostCheck -- /private/q73-global.json /private/slice.json /private/identity.json /private/q75-rugal-motion.json /private/q75-horizontal.json /private/q93-normal-set.json
```

No original archive, private generated products or binaries committed. Whole role closure remains unproved.
