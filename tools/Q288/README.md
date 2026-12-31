# Q288 — ordered peer-bound capture and ordinary-hit interruption

A distinct original-source Kyo → Rugal capture now has a bounded source product. The native test drives the physical command from neutral, enters the original entry sequence 1400/1405/1410/1415, and observes the receiver in borrowed state 1420. The follow-up ordinary hit interrupts that borrowed state into receiver-owned 5020 before the authored SelfState 5100 can run. Subsequent native common fall/wake returns to standing. This differs materially from Q287's Zero → Krizalid handoff.

The v2 borrowed body supports a restricted, explicitly authorized Enemy StateNo query and typed ScreenBound requests; the old context-free executor refuses v2, and the old v1 product remains byte-identical. The bound-capture compiler lowers original ordered TargetBind, PosAdd, AIR geometry and terminal HitDef from the two archives, with overlapping writes in authored order. The Core gate starts from observed post-first-contact roots, computes the bound phase, serializes/restores every tick, predicts the second hit and damage and reports receiver ownership interruption. It does not yet execute the physical command entry, the full common wake, power settlement, arbitrary target modifiers or all camera rules. No BattleSimulation/roster admission is implied.

## Reproduction (private inputs only)

```sh
cd tools/MugenImporter
python -m mugen_importer "$KYO" "$PRIVATE/capture" --bound-capture 1410 1415 1420 --receiver-archive "$RUGAL" --engine "$ENGINE"
Q288_ARCHIVES="$ARCHIVES" Q288_ENGINE="$ENGINE" python -m unittest discover -s tests -p test_bound_capture_package.py
cd ../..
Q288_ARCHIVES="$ARCHIVES" Q288_ENGINE="$ENGINE" python -m unittest discover -s tools/Q288 -p 'test_*.py'
dotnet run -c Release --project tools/Q288/PeerCheck -- "$PRIVATE/capture/body.json"
dotnet run -c Release --project tools/Q288/CaptureCheck -- "$PRIVATE/capture/body.json" "$PRIVATE/capture/capture.json" "$PRIVATE/native"
```

See native_capture.py for the fresh native build and physical tape replay. The same freshly compiled native executable ran ten fresh cases (both seats, gaps 40/70/100/130, plus guard at 70) and ten fixed physical tape replays: 13,840 native frames, 16 captures and four guard-only traces. The fresh/frozen output pairs were byte-identical. Core reproduced all 16 actual capture roots, 864 bound ticks/restores and 16 ordinary-hit ownership interruptions. Native full path was observed; Core common wake was not claimed. The separate peer-context gate covers 14 contexts and 404 steps with tampered-history rejection. Five compiler tests and one real CLI integration test pass; the latter asserts static partial diagnosis without claiming a certified runtime route, plus refusal of reversed source order. Eight existing static tests pass, three fixture-only cases skipped. No full-suite or Windows claim.

Pinned body SHA-256: `82a9757a0c9413402898f9f7de08ce9757ac344e00f44f59b1485e35f5098d93`.
Pinned capture SHA-256: `6b5a9f0dd1e4aceb2def515c9569b4d88a97b4de7850ae616418cb6aae02e6cc`.

The compiler emits only a private three-file partial package with `verifiedCapture` for the pinned proof and `battleAdmitted=false`, `wholeRole=false`, `formalRoster=false`. Whole archive static diagnostics expose this separately from admitted routes. No original archives, generated source products, binaries or logs are committed. The next useful integration is physical command and first contact through the same source-owned capture, then owned 5020 fall/common wake, rather than repeating an isolated handoff.
