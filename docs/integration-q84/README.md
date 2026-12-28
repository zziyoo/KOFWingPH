# Q84 — continuous hidden Rugal opening inside BattleSimulation

Base Q83 `cab1776a063ae7944293a5c2ed6180980c96ecdc`.

Q83 replayed the original opening in a factory, then started BattleSimulation at frame 134. Q84 adds an explicitly selected factory `CreateRugalOpeningStart` at frame zero. The stored authoritative cursor starts at 5900; every BattleSimulation.Step invokes the actual Q82 source negative/controller/helper and positive opening scheduler. The source cursor is stored alongside the motion and parent banks, not reconstructed from a pre-recorded output timeline. Active opening and post-control checkpoints have separate schema tags; malformed source clocks, RNG, helper ledger, foreign input, position or mode are refused. At the first control boundary the independently replayed Q83 snapshot must match exactly; thereafter the same match executes the original walk/attack/recovery logic.

The captured phase schedule (phase 0 until 29/34; phase 1 until 133; phase 2 at 133) remains the bounded fixture input, not a native screenpack. Only neutral input before that and a physical seat-relative forward input at 133 are supported; the paired root/child fwd observation is the verified fixture contract, not a rewritten full raw CMD engine. There are no fake generic standing controller invocations before the source allows control. The public FighterState projection is still a neutral carrier; the authoritative opening state and clock are the explicit SourceRugalOpeningCursor. The quiet opponent is not a separately executing intro actor.

## Verification

Two seats, two seeds, two ordinary palettes and two observed wait lengths (16 sessions). The independent Q82 scheduler is advanced beside each actual host step, comparing the full source opening receipt/bank, exact checkpoint restore, zero opening damage, and unchanged source lives. At frame 134 full checkpoint bytes match the Q83 handoff; continuation uses physical walking then two actual source attacks, checking cumulative life/power, contact/payment tick and return. Input and RNG/cursor tamper probes are performed at frame 0/29/126/133. The source pool epoch is the last identity mutation, not the child clock; validates the actual first/second helper births and AI companion, preserving separate ages.

```sh
dotnet run -c Release --project tools/Q84/OpeningHostCheck -- opening.json global.json slice.json identity.json motion.json horizontal.json normal.json contact.json peer-idle.json
```

No new native engine run, no new visual or audio acceptance. Intro 192 Pause, independent peer opening, unrestricted inputs, actual full match/KO and round transition, walls and complete-character authoring remain unlinked. Formal five-package closure 0/5. Only code and sanitized report are pushed.

Actual result: 2,144 opening host steps/restores followed by 1,840 continuation host steps/restores, 32 contacts and payments, 800 walk ticks, 304 rejected unsupported/tampered entries. Q83 re-run: 2,144 independent opening ticks + 1,840 live continuation ticks and 48 rejects. Q81: 2,400 host steps, 48 contacts/payments/returns, 96 rejects. Q82: 2,144 opening steps/restores, 49 rejects. The new entry point was absent on the baseline build; the new tests now build and pass. Existing CS8602 warning retained. No full Core/Godot suite rerun.
