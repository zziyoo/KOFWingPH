# Q107 — owned wide-normal whiff return boundary

Parent Q106. This expands the Q104 opt-in wide host only at its proved quiet-peer whiff boundary; contact continuation stays closed. The scheduled authored positive controller actually issues ChangeState 0 (standing far) or 11 (crouching). State 0 executes its bound owner motion body, and state 11 uses the original crouching source header and positive body, including the first clock advancement. The returned source cursor, original state, original physical command, shared random ledger, displacement and terminal state/animation clocks are checked. No extra hit or payment event is produced. The next action after return remains explicitly unsupported; standing near return is not admitted under this proof.

Red: the new real BattleSimulation whiff test failed on the pre-existing `Wide return continuation not yet linked.` boundary. Green first execution: 192 whiff routes / 12,396 actual steps and byte-equivalent restored steps; 84 standing and 108 crouching. Eight actual source states (200/210/220/230/400/410/420/430), two seats/seeds and eleven distance candidates. Quiet contact oracle identifies whiffs before each run; the actual wide host must generate no pending contact, hitstop, damage or event. Existing near routes in this matrix are contacts, not credited as whiffs.

The terminal receipt is not a fabricated neutral session: it records the full elapsed positive path and its source return. The one-action lane deliberately rejects the next tick. Final tamper and old regression gates are listed after execution.

```sh
dotnet run -c Release --project tools/Q107/WhiffCheck -- /private/q73-global.json /private/slice.json /private/identity.json /private/q75-rugal-motion.json /private/q75-horizontal.json /private/q93-normal-set.json /private/q94-geometry.json /private/q77-contact.json /private/q89-crouch.json
```

Core-only verification; no new original-engine match, full Core suite, Godot or rendering/audio run. Main and roster unchanged, whole-package final links still 0/5.

## Final merged-tree gates

- Final wide whiff: 192 scenarios, 12,396 actual steps/restores; 84 standing and 108 crouching. 768 tamper rejects (previous state, cursor clock, displacement and unproved next step on each terminal). Each terminal checkpoint round-tripped byte-identically.
- Q104 unchanged: 160 scenarios, 6,904 steps/restores, 160 contacts (24 Trip boundaries), 800 rejects.
- Q90: 2,256 host and 1,040 configured opening steps/restores, 432 crouch steps, 32 starts/returns, 203,904 negative sites, 32 contacts/payments and 112 rejects.
- Q103: 60 cases, 2,888 steps/restores, 60 payments, 60+60 state-0 returns, 240 rejects, 876 Q79 comparison ticks.
- Release compilation passed with existing CS8602 warning. No full-suite or native re-run claimed.
