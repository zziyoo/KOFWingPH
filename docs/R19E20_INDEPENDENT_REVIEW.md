# R19 E20 independent review

Reviewed `4e3d684e58e17c00830f6599ea54c7892ab9f1e8` on `audit/r19-e20-review`.
The runtime checks below use the repository's authored fixtures. No new native capture, Godot run, or whole-character runtime certification is claimed.

## Counterexamples

| Input | Unmodified E20 | Corrected behavior |
| --- | --- | --- |
| An explicit negative source animation with a same-numbered AIR action, followed by a genuine omitted destination animation | The importer emitted a plan with no gaps for both −1 and −2. The loader accepted two matching −1 programs. | The compiler reports a gap and emits no plan. The loader independently rejects the invalid inherited ID. |
| At the first completed tick, change the Helper's remaining Pause and SuperPause balances from (2, 1) to (1, 0) | Each balance passed its individual range check. Restoration accepted two grants in one tick on either seat. | The sum spent cannot exceed the lifetime clock. SuperPause takes precedence, so at most one balance can be spent per tick. The check uses wide arithmetic and survives a state-time reset. |
| After the edge, remove either live Helper and keep the allocator unchanged | The next simulation step accepted the lost actor. | Plans consisting entirely of retained single-transition actors must preserve every allocated ID until round reset. The ordered, unique ID checks already bound IDs to [1, next ID). |

All five added Core cases failed with a missing expected exception on the unmodified production code. Both Python subcases failed on an empty gap list. The four checkpoint cases serialize and read the altered state before checking both simulation and presentation. The shared snapshot rules apply to E19 and E20 single transitions. Plans that can retire actors keep their existing allocator rules.

## Controls

- E18–E20 Core subset passed 55/55. The E20 Python module passed 4/4. The E19 checkpoint lock and the E20 KO, outro, and next-round cases passed.
- The source write at Time 4 precedes ChangeState. The later same-time write is skipped, and destination Time 0 writes in the same frame. The bank holds 5 and 17 at entry, then the later destination store writes 11.
- A separate mixed-seat check used the E19 and E20 fixture emitters with each seat assignment. It applied SuperPause at zero-based steps 5 and 9 and scripted pause at steps 6–8. Both actors consumed their finite allowances and froze on the exhausted ticks. At the edge E19 displayed Action 2202 at tick 0 and E20 displayed Action 2201 at tick 4. Across two 64-step runs, 128 checkpoint replays matched byte for byte and 240 actor pose, clock and bank checks passed.
- The mixed-seat probe was repeated with three extra fixture writes. A source Time 2 write placed after the edge in file order was visible as 41 before the transfer. A destination Time 2 write placed first in the file was visible as 43 even after restore. An extra destination Time 0 write of 42 was superseded by the original 17 on the same tick. The same 128 replay and 240 actor checks passed with the revised expectations.

## Registered archive matrix

Both runs used the preparation logic at `2c7fe75091d15c65c2b991f2fad07c35586ed7b7` with its normal policy layout, the E20 profiles and the respective checkout's `tools/R19E/batch_import_audit.py`. All five pinned archive and DEF hashes matched. The preparation step checked Terry's member CRCs and the four R17 inventories. Only the registered neutral rows were measured.

| Case | Members | Standard gaps | Ordered gaps | Neutral gaps |
| --- | ---: | ---: | ---: | ---: |
| Terry98 | 41 | 1084 | 1455 | 1082 |
| CloneZero2000 | 45 | 451 | 671 | 451 |
| KyoOrochiType | 43 | 379 | 535 | — |
| Rugal2002 | 61 | 861 | 1238 | 861 |
| Krizalid | 41 | 334 | 594 | 334 |

All 14 rows compiled as incomplete. Every case field, total and common gap layer matched the [E20 receipts](r19-e20-five-case/) in both runs. Fully linked, runtime verified and release accepted counts stayed at zero. Workspace-dependent manifest hashes and compiler hashes were excluded from this equality check.

| Receipt | SHA-256 of comparable JSON |
| --- | --- |
| Standard | `6fcfac8cfc9f13eca4b4ec7d4dc088b5ea2e260af6becf8ec693aa7c3857acf9` |
| Ordered | `6fd3e5a6b85e455542c7fd11d2a1068d40a5a97d04fac8d713a2c52b4ac9a0cd` |
| Neutral | `a2349e0dd1ab4a2079eaa60f0782d4cbbf70224d106e2fdec39c81ba458a9bd2` |

Hash the UTF-8 bytes of Python `json.dumps(receipt, sort_keys=True, separators=(',', ':'))` after removing only `manifestSha256` and `compilerSha256`. Windows working-tree compiler fingerprints were `12094c249ff0046b83b180ef801f847b7545969f5c2f0994ba65c44d8a7a5100` before and `5e8371a5a874e673cfd2406c246e1a5c9576623c055f9e452d6c0e2cfbdfd0ea` after. Normalizing CRLF to LF reproduced the published E20 compiler fingerprint.

## Same-host full comparison

Both Core runs used `dotnet test tests/BattleCore.Tests -c Release` with tiered compilation disabled and TRX output. The Python runs used `tools/R19F/capture_python_tests.py` for full importer discovery. The comparison uses the workspace and line-number normalization and project stack filter from `tools/R19F/acceptance_suite.py`.

| Suite | Revision | Passed | Failed | Skipped | Total |
| --- | --- | ---: | ---: | ---: | ---: |
| BattleCore | E20 | 6001 | 100 | 0 | 6101 |
| BattleCore | Review | 6006 | 100 | 0 | 6106 |
| MugenImporter | E20 rerun | 650 | 0 | 47 | 697 |
| MugenImporter | Review | 651 | 0 | 47 | 698 |

Every pre-existing Core test retained its outcome. All 100 failures matched by name, normalized message and project stack. They comprised 42 missing files, 23 missing directories and 35 missing generated profiles. All Python skips matched by test ID and reason. The only added Python ID covers the negative source animation subcases.

The first E20 Python run hit a disk-full error while writing a temporary ZIP in the opening-host module. Both tests in that module passed on retry. The baseline row above comes from a fresh detached checkout of E20 with temporary storage on a different volume. The rerun executed the same unittest discovery by module in eight workers, then checked the 158 modules' combined test ID multiset against full discovery. The candidate used the original full-suite runner. During the first runs, local disk pressure prompted temporary sparse checkout of unrelated historical reports and audio in the two isolated worktrees. Both directories were restored. No skip or failure was counted as a pass.

The test and matrix counts above are local results. The branch contains no original archives, private manifests, raw logs, generated fighters, or roster changes.
