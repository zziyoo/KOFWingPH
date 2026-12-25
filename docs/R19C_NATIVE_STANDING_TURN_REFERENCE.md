# R19-C — source State 0 Turn: authoritative geometry and control evidence

The earlier H audit identified a real root-neutral Turn controlled by own mode, source control, team mode and the relative X distance to P2. This is a reference prerequisite for that transition, **not** a runtime enablement, whole-character link or screen test.

## Reproduce in the cloud

Use Ikemen GO at `5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0`, then run:

```
python -B tools/R19F/reference_native_standing_turn.py --source <checkout>/src --go <go>
python -B -m unittest discover -s tools/R19F -p test_reference_native_standing_turn.py -v
```

Three public Git blobs are verified before extraction, including under Python -O. Nine unmodified native functions run in a generated original Go fixture: Char.setCtrl, Char.ctrl, Char.autoTurn, Char.shouldFaceP2, Char.changeStateEx, Char.setFacing, Char.distX, Char.rdDistX and turn.Run. The compiler and bytecode dispatch are checked against fixed anchors, not executed. The fixture supplies the selected target/flag store, bound-parent lookup, bytecode value carrier and controller parameter callback. It does not simulate or test a full match, player-selection search, timing, CNS parser, trigger grouping or AI.

**101 native-result assertions**: 16 control-flag combinations; 18 explicit Turn assertions on two facings and three velocities; 8 relative-distance and 8 missing-target checks; 3 bound-position and 2 owner/target checks; 6 automatic pose/AIR checks, 6 eligibility cases, 3 live-versus-saved P2 cases, 2 near-zero/equal-X checks, 6 state-entry control-order checks, 4 explicit Turn cases without effective ctrl and 3 raw-control cases; additionally 8 unprojected actor-X epsilon cases and 8 legacy integer-boundary cases. The four independent Python receipt and pin-refusal checks are separate, not additional native cases. The fixed Go 1.24.13 cloud run and Python 4/4 passed; no full reference engine, BattleCore integration, Godot or Windows run is claimed for this evidence-only change.

- Raw control is insufficient: standby, dizzy or guardbreak suppress the native ctrl trigger even with the raw control flag set. Do not infer it from standing visuals. The explicit Turn controller itself does not test ctrl; the authored trigger must do so. Conversely, the legacy `changeStateEx` auto-facing branch checks the raw flag even when effective ctrl is false, and runs before the explicit requested animation/control change. The probe checks both behaviours without pretending that its selected P2 or state-entry callback is a full engine.
- MUGEN 1.0 relative X includes both world positions, local coordinate scales and owner facing. Very small magnitudes normalize to zero; missing P2 is Undefined, not a coincident rival. Legacy truncation and target bindings have different results and need explicit admission.
- Explicit Turn negates facing **and local X velocity**. Their product (world X velocity) is preserved; Y/Z are unchanged. Already-proved two-seat stationary roots do not authorize applying this blindly to moving targets, bound objects or helpers.
- Explicit Turn is distinct from automatic facing: the fixed `autoTurn` path also selects animation 5/6 in standing/crouching and requires a root, stage eligibility and an eligible opponent. Native input preprocessing may auto-turn before input-direction evaluation; a source controller must not be substituted with the last phase of NewKOF's global facing update.

CI re-executes the public pinned reference and byte-compares the receipt `tools/R19F/native_standing_turn_reference_evidence.json`; the receipt contains assertion counts only. The Go probe is not a runtime proof for the original character.

## Next integration gate

Use the existing native pre-FIGHT / FIGHT control grant, not a fabricated ctrl constant derived from pose. Separately prove control provenance for every admitted live return to State 0, the actual selected P2 (missing and multi-target cases must not alias the opposing seat), scale/epsilon, evaluation time and existing automatic facing. Test swapped seats, already correct direction, equal X, disabled guard, relative velocity preservation, same-tick subsequent controller reads, and mid-turn snapshot/restore. Keep unsupported transitions closed. Previous real-corpus counts and Windows status remain unchanged.

[Native facing](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/char.go#L8506-L8513) · [relative distance](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/char.go#L9338-L9350) · [Turn dispatch](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/bytecode.go#L10339-L10360).
