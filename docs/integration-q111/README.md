# Q111 — Q109 wide recovery + Q105 source pause/knockdown integration

Two exact parents: Q109 `9ba124c070bbaad0cf78e100b3b59b86b96e1765`, Q105 `1ed9a83366309163db6b5f2cff6b43fbdfb87071`; common Q98 `752a19493459e413e0d4439d9690224030281e4a`. The three overlapping state/source changes preserve both independent runtime authorities. The one checkpoint discriminator conflict preserves Rugal wide/settlement/recovery and the new Q105 capture marker before Q98 special, with the existing mixed-root ambiguity refusal. Q98's explicit optional core-only rehearsal and Q105 with-pause option are both retained.

The original Q105's private throw/flight/landing products regenerate byte-identically under two hash seeds; exact original published hashes. Private products, logs, archives and generated binaries are not committed.

For this integration, Q105's strict native comparison remains the default. An explicit Core-only rehearsal runs both of its physical-input matrices with deterministic full checkpoint and event restoration, bound receipt timing, expected payment/whiff and pause counters, shared pause/event parity, original unsupported/tampered session checks and subsequent movement/normal actions. It does not read native or projectile log comparisons, and cannot stand in for repeating those independent native runs.

```sh
dotnet run -c Release --project tools/Q105/PauseCheck -- /private/products --core-only --core-only
dotnet run -c Release --project tools/Q105/PauseCheck -- /private/products --core-only --core-only --boundary
dotnet run -c Release --project tools/Q98/SpecialCheck -- /private/products --core-only
dotnet run -c Release --project tools/Q98/SpecialCheck -- /private/products --core-only --follow
dotnet run -c Release --project tools/Q98/SpecialCheck -- /private/products --core-only --with-pause
dotnet run -c Release --project tools/Q98/SpecialCheck -- /private/products --core-only --follow --with-pause
```

Q105 independently has 34 actual native scenes and 15,496 Core replay steps with 2,023,068 comparisons; Q111 reuses source products, not native logs, and reports its own execution counts below. No new Godot/full suite/original match evidence or full-character closure is claimed. Main/roster remain unchanged, complete original-package final linking remains 0/5.

## Executed integrated Core gates

- Q105 main: 26 scenes, 11,892 steps/restores, 232 negative checks, 96 pause requests and 192 frozen ticks. Boundary: 8 scenes, 3,604 steps/restores, 10 negatives, 24 requests and 48 frozen ticks. All accepted explicit source outcomes and subsequent actions passed; 0 new native or projectile-log comparisons.
- Q98 old and with-pause: each 20 accepted, 4 expected source rejections, 9,368 replays and 244 negatives; each follow-up 4 scenes and 1,844 replays. The explicit Core-only route preserves the strict native default; no audio/native comparison repeated.
- Q109: 84 scenes, 2,840 post-contact restores, 84 once-only payments and both source returns, 336 rejects, 2,192 exact Q103 comparison ticks.
- Q111 new cross-authority: 4 independent host roundtrip/steps and 16 cross-owner/schema/hybrid rejects; Q105/C/MixedPause and Q109/C/ActualRugalWideRecovery retain separate ownership.
- Release build passed with the existing CS8602 warning.
