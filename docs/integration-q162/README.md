# Q162 — restore the frozen O2 replay codec

Parent: Q161 `32a279a91f66633798d1dccd274b8c924c419093`.
This branch changes only the offline compatibility encoder and its tests/reporting; it neither changes BattleSimulation, ordinary checkpoint serialization, importer behavior, role visibility, nor the frozen O2 expectations.

## Root cause and fix

The checked v29 layout traverses every stored field, even when a field's value is null. New opt-in source data had not been registered as unsupported extensions. Before the fix, initialization failed first on `System.Int32[]`. With the first eleven nullable host/diagnostic members identified, traversal revealed 360 instead of 348 fields. Two new BattleEvent cue fields accounted for the remaining 12 (their own two and ten nested fields). Removing only those fields from the traversal yielded exactly 348 entries and the original layout SHA-256 `A41ED508706507F2452690DBE5542CB9D15F27325F133A0C51F3567ECE4B4D72`.

The explicit list now contains 13 additional nullable extensions across BattleState (1), FighterState (4), BattleStepResult (6), and BattleEvent (2). The old layout verifier and default-null guard are unchanged. A nonnull payload, even an empty diagnostic list or a zero-valued nullable cue, must be refused instead of silently dropped in both Trace and Fields. The four new source-only event kinds are also rejected, including malformed events with no cue payload. Existing semantics for previously representable fields/events are unchanged.

The 18 dedicated regression cases were RED on the pre-fix codec and are now 18/18 GREEN. The first K match's pinned step-33/34 hashes and the passive-pair/other legacy rejection checks pass. The two existing standalone D10 tests still require a historical fixture absent from this workspace; no digest was updated to hide that failure.

## Replayed frozen O2 witnesses

The exact original two offline input fixtures were retrieved as repository source text, restored to their recorded CRLF form, and checked against the two original SHA-256 pins. All four original replay lanes, K roster capture, and the multiplier probe were actually executed with .NET SDK 8.0.419 on Linux x64 Release.

| Family | Frames | Result |
| --- | ---: | --- |
| N | 1,466 | Both traces match frozen lengths and SHA-256 exactly. |
| N2 | 7,202 | Both traces and pose file match exactly; 356 events and 6 KO. |
| N2 checkpoint sequence | 7,202 | Raw LF is 122,434 bytes; explicit CRLF projection is 129,636 bytes and matches historical SHA-256 exactly. |
| K | 316,087 | All 162 rounds, 9 fighters and 12,138 events; binary SHA-256 and length match. |
| Total | 324,755 | Six raw files and one CRLF-projected file match frozen digests. |

All 14 multiplier outcomes and 12 invalid configurations match the frozen semantic probe. The original historical binary/trace archives were not mounted, so this is an actual fresh digest/length comparison against the pinned historical records, not a claim that two original files were read and directly byte-compared. The raw Linux checkpoint file is retained. Nothing else is normalized.
See [digest receipt](o2-digest-comparison.json).

## Reproduction

Set `FIXTURE` to a folder with the two exact original source files at their original paths, and `OUT` to a new output directory. Do not alter fixture content besides the recorded original CRLF.

~~~sh
dotnet test tests/BattleCore.Tests -c Release --filter FullyQualifiedName~Q162ReplayLayoutTests
mkdir -p "$OUT"
dotnet build tests/CombatReplay -c Release -m:1
for lane in off on; do
  dotnet tests/CombatReplay/bin/Release/net8.0/CombatReplay.dll "$PWD" "$OUT/legacy-$lane.jsonl" "$lane" > "$OUT/legacy-$lane.log"
done
dotnet build tests/CombatReplayN2 -c Release -m:1 -p:L2Root="$FIXTURE" -p:Confirmations=false
for lane in off on; do
  dotnet tests/CombatReplayN2/bin/Release/net8.0/CombatReplayN2.dll "$PWD" "$PWD" "$OUT/n2-$lane.jsonl" "n2-$lane" "$OUT/n2-off.checkpoints" > "$OUT/n2-$lane.log"
done
dotnet build tools/RosterReplay -c Release -m:1
dotnet tools/RosterReplay/bin/Release/net8.0/RosterReplay.dll "$PWD" "$OUT/roster.bin" > "$OUT/roster.log"
dotnet build tests/BalanceO -c Release -m:1
dotnet tests/BalanceO/bin/Release/net8.0/BalanceO.dll "$PWD" > "$OUT/probe.json"
python tools/Q162/compare_witnesses.py "$OUT" "$FIXTURE"
~~~

On this executor the first multiprocess build of CombatReplayN2 failed in the MSBuild restore graph without a diagnostic error; serial `-m:1` succeeded unmodified. The public receipt does not contain original private game assets or raw replay evidence. These remain in private storage.

## Full Core compatibility gate

The full Release Core suite ran to completion (3m39s): 7,076 cases, 6,935 passed, 115 failed, 26 skipped. Compared to Q161's actual 7,058-case receipt (6,907 passed, 125 failed, 26 skipped), the 18 new cases passed; all ten previous `Non-O2 field type System.Int32[]` cases now pass. All 7,058 historical cases are retained by name, test ID and multiplicity; zero new nonpassing cases, and no changed outcome except those ten repaired cases. The full suite is not green: the remaining 115 failures and 26 skips were already present in Q161, for example missing historical generated profiles and pinned fixture paths. [Exact test identity comparison](core-comparison.json).

Production BattleCore and Python importer are byte-unchanged relative to Q161; no new package import or native gameplay claim is made. Whole-package closure remains 0/5. Godot and network tests were not rerun. The next source-graph phase should extend Q160's first payment into the actual paused rows and receiver reaction/return.
