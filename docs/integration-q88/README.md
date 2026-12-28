# Q88 · Continuous special Rugal opening host

Frozen base Q87 `1d7fa5236ca5f99f6221db65b528aad4ce0f7b84`. The explicitly selected special opening host now advances from frame 0 through source 5900 → 190 → 192 → 0 inside BattleSimulation.Step, followed by the existing source-owned physical-walk and two-contact sequence. The ordinary host and its checkpoint bytes remain separate; active special and post-control special checkpoints use distinct Q88 tags. The source Pause request and owner allowance are retained in an optional immutable ledger across the exact independently re-executed transition at frame 386. The authoritative previous state 192, GameTime stamp origin+385, RNG, actual two command helpers and retired companion ID remain unchanged. The previous-state admission is now explicitly tied to the special-opening marker. No new generic Pause privilege or peer runtime is admitted.

The phase observations 149/154 and first Ctrl at frame 385 are explicit source test fixtures, not measured native screenpack timing. Early/raw unsupported input is rejected; the admitted forward observation on 385 is seat-relative. Pause is the sole owner's proved 120/120 allowance, not a general match or peer freeze. There is no claim of rendered/audio output or a new native-engine comparison.

## Focused results

16 sessions: both seats, two seeds and GameTime origins, palettes 1/8, both observed waits. Compare the entire opening receipt/banks with separately executing Q87, the exact serializer restore per actual host frame, full checkpoint at transfer, attack/return/payment after movement, health/power and immutable input. 6,176 continuous opening steps/restores followed by 1,840 actual contact-host steps/restores, 32 contacts/payments, 800 walk ticks, 448 rejected inputs and forged source/ledger/cursor snapshots. At first control the entire Q88 factory replay and current live BattleCheckpoint bytes match. Q84 ordinary rerun 2,144 live opening + 1,840 continuation steps/restores, 32 contacts/payments, 304 rejections; Q85 host isolation 8 normal roundtrips/steps, 16 rejects. Build retains one CS8602 warning.

```sh
dotnet run -c Release --project tools/Q88/SpecialHostCheck -- opening.json global.json slice.json identity.json motion.json horizontal.json normal.json contact.json peer-idle.json
```

No new native capture, full Core/O2/Godot or Q80 full-match rerun. Q87 already independently verified source motion/pause and Q85 merged both host families. Whole package final linking remains 0/5. Only hidden source and sanitized report are committed; main/visibility remain untouched.
