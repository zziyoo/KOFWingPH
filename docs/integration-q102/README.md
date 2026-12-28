# Q102 — actual post-hit root and receiver clock continuation

Parent Q101. Explicit `farRecovery:true` (only with settlement) selects `Q102/C/ActualRugalFarRecoveryHost`. Prior modes are unchanged by default.

After the ten owner freeze ticks, the original positive attack body resumes in the actual BattleSimulation scheduler with current source globals and shared RNG. The same source receiver 5000/5001 program advances its real hit clock and binary32 knockback displacement with native seat order. The source HitDef payment remains immutable. Later HitDef activation or an attacker terminating before the receiver's proved return is rejected before post-freeze continuation. No new attack or other source body is fabricated.

Receiver clock, motion, owner positive clock, origin and historical once-only payment are checkpoint-validated. The first complete receiver return is a genuine source ChangeState request. The receiver's actual state0 body and remaining attacker return are not yet linked in this opt-in; a subsequent Step rejects.

- 16 actual scenarios, four original far buttons, two seats/seeds at gap104; 424 contact/recovery steps restored and recomputed, 16 payments and 16 actual receiver return requests. Light routes 22 receiver ticks, heavy 31. Independent exact Q97 source clock/position comparison and exact Q78 light host on identical inputs (236 ticks global/motion/clock/life/power). 64 rejects include foreign mode, wrong root tag, forged displacement and unsupported extra continuation. No new full native duel.
- Prior mode regressions: Q101 160/80 plus 188 old-lane comparison ticks, Q100 3,724/272, Q90 3,296/112, Q99 cross authority 6/20 passed.

```sh
dotnet run -c Release --project tools/Q102/RecoveryCheck -- /private/q73-global.json /private/slice.json /private/identity.json /private/q75-rugal-motion.json /private/q75-horizontal.json /private/q93-normal-set.json /private/q94-geometry.json /private/q77-contact.json /private/q76-normal.json
```

Full character and production roster remain disabled, no main or original asset changes.
