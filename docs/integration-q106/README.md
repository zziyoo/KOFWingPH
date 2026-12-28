# Q106 — Q104 + Q98 source integration candidate

Two parents: Q104 `498931f130f61262cc222463fca86293245943f5` and Q98 `752a19493459e413e0d4439d9690224030281e4a`. Common Q92 `327db7ea0c838377319fdf20f70c8a549cd5552e`. All 34 exclusive Q98 source changes are retained byte-identically; two overlapping source files preserve both branches' checkpoint authority and fighter validation. Native comparison remains the strict default in Q98 SpecialCheck. Explicit `--core-only` reproduces the same physical inputs without reading observations, preserving ordinary rejection, payment and restored-frame tests; known terminal health from the frozen Q98 receipts is independently checked.

Q98 private special/grapple/recovery products regenerated under two hash seeds and matched published exact SHA-256. No private products or assets committed. New merged-tree Core gates to be recorded after tests. Q98's separately frozen native evidence remains unchanged; no new full native test in this merge.

```sh
dotnet run -c Release --project tools/Q98/SpecialCheck -- /private/products --core-only
dotnet run -c Release --project tools/Q98/SpecialCheck -- /private/products --core-only --follow
```

No production main or roster change; whole role closure remains 0/5.

## Executed merged-tree gates

- Q98: 20 accepted main scenes, 4 intentional boundary rejections, 9,368 deterministic replay steps and 244 negative checks. Four follow-up scenes and 1,844 replay steps passed. Native comparison and audio comparison were not rerun here.
- Q104: 160 wide-normal first-contact scenes, 6,904 deterministic steps/restores and 800 rejects, passed.
- Q103: 60 full far-hit routes, 2,888 steps/restores, 60 once-only payments, 60+60 real state-0 returns, 240 rejects and 876 frozen Q79 comparison ticks passed.
- Q92 merged Core-only: 170 sessions, 18,870 continuation steps, 1,360 restores, 97 hit/43 guard/30 whiff/24 source-reject outcomes, 14 moves. Native comparator not rerun.
- Q99 cross-authority: 6 round-trip/step checks and 20 rejects passed.
- Release Core project build succeeded with pre-existing CS8602 warning. Full solution/whole test suite and new native runs are not claimed.
