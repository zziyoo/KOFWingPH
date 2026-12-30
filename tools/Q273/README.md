# Q273 bounded shared borrowed-body executor

This source-only candidate is a step toward the generic importer, not a roster admission. One interpreter compiles an issuer's borrowed state chain, executes it on the receiver, and preserves the separate AIR and receiver sprite namespaces. An explicit SelfState request ends the detached body; execution of that receiver's common state remains the host's responsibility. The old Q271 receiver is unchanged.

The compiler accepts a narrow checked set of authored headers, trigger trees, ordered effects and non-explicit-loop AIR clocks. It refuses ambiguous/unavailable states and resources, unknown controllers/expressions, missing velocity headers, unsupported persistence or hitpause settings, and unresolved return destinations. Native binary32 position/velocity arithmetic and bounded same-tick transitions are used; current motion scope is the fixed -160..160 stage and isolated no-collision body. The old input entry/common wake/payment host has not been replaced. MakeDust is recognized but no presentation event is emitted. HitShakeOver is a controlled input clock, not a proof of real Terry hitstop.

`generate.py` requires explicit original archive hashes, independently checks the pinned engine, and writes private output outside the checkout. The resulting digest must be authenticated by a trusted importer/registry, not supplied by an arbitrary player as proof of authority. Cursor restore proves deterministic consistency from the recorded entry; it does not independently authenticate the originating hit or input. No raw archives, source products or native observations are published.

## Verification

- `Q273_ARCHIVES=<private archive dir> Q273_ENGINE=<pinned engine dir> python -m unittest discover -s tools/Q273 -p test_compile.py`
- `dotnet build tools/Q273/ReceiverCheck`
- Generate separate Zero 231 -> 232, Terry 5620 -> 5621 -> 5622, Krizalid 3506 and 3507 products with `generate.py`. For Krizalid use Zero's own prior AIR 5000 (`--prior 5000`). Zero/Terry set receiver Krizalid. Keep generated SHA-256 separate from runtime packets.
- `ReceiverCheck <Zero product> <trusted digest> <combined Q271A paired+extra native logs for one build>` (repeat for observer and plain). Actual physical-input Zero receipts are compared through the SelfState boundary; common-state body not claimed.
- `ReceiverCheck controlled <product> <trusted digest> <entry state> <prior animation>` for Terry and both Krizalid bodies. These are controlled source executions including both facings, three initial X values, alive/dead return and exact restore; not native observations.
- `native_entry.py` builds a separate native isolated receiver-entry harness for Krizalid's 3506/3507 executing on Zero. This is explicitly not physical input or actual attack/contact evidence. The harness uses the original source files, and does not copy native traces into the runtime.

No main merge or whole-role certification. Remaining integration: authenticated caller entry, global clocks, hitpause, common recipient-state execution, physical contact and once-only settlement, full stage and rollback.

The native controlled-entry test runs with `Q92GAP=100 Q273STATE=3506` (then 3507), each `SWAP=0/1`, `NOEXTRA=0 Q92ACTOR=kriz GOMAXPROCS=1`, and clean working directories containing symlinks to the private build's data and chars. Use `ReceiverCheck native-entry <product> <trusted digest> <directory of two native logs>`. First verify the native harness actually completed. This cannot stand in for the original 3505 attack route.

## Recorded bounded results

- Compiler: 4/4 original-source tests (three issuer banks, wrong-state and source mutation rejection). Zero/Kriz/Terry products remain private.
- Actual existing Zero physical attack receipts, each independent observer/plain build: 10 hits, 640 borrowed-body steps/restores through SelfState. Legacy Q271 whole receiver regression also passes 810 steps/restores per build.
- Krizalid 3506 and 3507 on Zero: separately rebuilt pinned native engine, 2 controlled entries per state (both seats), 72 steps/restores per state, 144 total. State, local timing, AIR element/owner, binary32 motion and receiver return/control match. These are direct state-entry probes, not real hits.
- Terry and both Krizalid source-only controlled checks: 36 paths, 1,512 ticks/restores, including alive/dead, both faces, stage-bound X, wrong-source/payload and modified-cursor checks.
- Historical full importer Q272 follow-up with the prior synthetic atlas restored: 751 candidate vs 734 baseline tests, both have the identical 17 named failure/error instances (1 failure, 16 errors, 54 skips). No new failure names from that comparison. Historical full BattleCore fixture-dependent suite is separate from this narrow admission and is not claimed green.
