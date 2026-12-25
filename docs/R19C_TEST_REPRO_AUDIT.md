# R19-C 任务 C：历史测试失败与可复现性审计

本轮只新增独立环境检查脚本/测试/报告；**没有降低任何测试门禁、没有修改既有测试或断言、没有改动共享导入器/战斗核心/正式包**。

- 历史收据：`docs/r19f59c4c1/core-historical-failures.json`（候选 `9812866`，Windows SDK 10.0.403；5201 通过 / 100 失败 / 5301）、`docs/r19f59c4c1/python-historical-outcomes.json`（同候选；Linux 439/47 跳过/1 失败/487，Windows 440/47/0/487；云端 run 51010283595）。
- 当前基线：`a2d30b188dfb6129a4c370941f16bfcca499721c`（比历史收据多 15 个提交，因此 Python 用例总数增加，见下）。
- 新增工具：`tools/R19C_TestRepro/check_environment.py`
- 新增测试：`tools/R19C_TestRepro/test_check_environment.py`
- 本次环境检查输出（元数据）：`docs/r19c/test-reproducibility-report.json`

```sh
python -X utf8 tools/R19C_TestRepro/check_environment.py --root . \
  --out docs/r19c/test-reproducibility-report.json --summary
python -X utf8 -m unittest discover -s tools/R19C_TestRepro -p 'test_*.py' -v
```

## 1. 分类结论（仅针对这 148 项历史异常）

| 历史问题 | 数量 | 私有夹具缺失 | 环境限制 | 本批历史异常中归因为真实缺陷 |
|---|---:|---:|---:|---:|
| 核心测试失败（BattleCore.Tests） | 100 | 100 | 0 | 0 |
| Python 跳过（MugenImporter tests） | 47 | 47（`NEWKOF_TERRY_AUDIT` 门控的私有夹具） | 0 | 0 |
| Python 历史 Linux 失败 | 1 | 0 | 1（OS 路径语义差异） | 0 |
| **合计** | **148** | **147** | **1** | **0** |

**范围限定**：以上计数只分类收据中的这 148 项历史异常（`realDefectInHistoricalSet = 0`），**不是整体代码质量或缺陷率结论**；其它场景仍可能出现真实缺陷，需由各自测试与评审判断。本批中 100 个核心失败均为读取被 `.gitignore` 排除的 `data/characters`、`data/imported-characters` 生成夹具时抛出文件/目录/自定义缺失异常，而不是断言失败。

## 2. 100 项核心失败：全部为私有生成夹具缺失

收据中的异常类型可被统一归类：

- `System.IO.FileNotFoundException` / `System.IO.DirectoryNotFoundException`：路径指向 `WORKSPACE\data\...`（历史日志中的 `WORKSPACE` 是归一化后的仓库根）；
- 自定义 `missing generated profile ...`：测试自行检查 `data/imported-characters/...` 生成 profile 不存在。

按缺失文件聚合（8 个文件目标、6 个目录；`data/characters` 与 `data/imported-characters` 均在 `.gitignore` 中，干净检出不存在）：

| 缺失目标（仓库根相对） | 失败数 | 涉及测试类 |
|---|---:|---|
| `data/characters/terry98-mvp-d-default/manifest.json` | 21 | BusterWhiffAnimationTests 20、PlayerMaxActivationImmunityTests 1 |
| `data/characters/terry98-mvp-d-mode2/manifest.json` | 21 | BusterWhiffAnimationTests 20、PlayerMaxActivationImmunityTests 1 |
| `data/characters/terry98-stage32-default/default.fighter.json` | 8 | PowerTests 8 |
| `data/imported-characters/terry98-mvp-d-throws-r1/default.fighter.json` | 15 | ThrowTimelineTests 15 |
| `data/imported-characters/terry98-stage32-tackle-r1/default.fighter.json` | 21 | Stage32StrongInputTests 16、Stage32StrongTackleTests 5 |
| `data/imported-characters/terry98-stage32-tackle-r1/mode2.fighter.json` | 2 | Stage32StrongInputTests 1、Stage32StrongTackleTests 1 |
| `data/imported-characters/terry98-stage33-wave-r1/default.fighter.json` | 1 | Stage33Mode2WaveTests 1 |
| `data/imported-characters/terry98-stage33-wave-r1/mode2.fighter.json` | 11 | Stage33Mode2WaveTests 11 |
| **合计** | **100** | 7 个测试类（BusterWhiff 40、Stage32StrongInput 17、ThrowTimeline 15、Stage33Mode2Wave 12、Power 8、Stage32StrongTackle 6、PlayerMaxActivationImmunity 2） |

环境检查脚本逐个失败项解析消息、归一化目标路径，并动态报告这些路径在当前 checkout 是否存在（干净检出全部 `exists=false`）。分类条件基于异常消息本身而非猜测：只要异常是缺失 `data/` 下的生成夹具就记为 `private-fixture-missing`；无法识别的异常保留为 `unclassified`，不会被误标为“真实缺陷”。

这些夹具是私有生成产物（由原包导入/构建流水线生成），**不应为了消掉失败而伪造或提交到仓库**；这 100 项在缺少私有夹具的环境中是预期失败。历史同机对照已证明其名称/消息/归一化栈与基线一致。

## 3. 47 项 Python 跳过：全部由 `NEWKOF_TERRY_AUDIT` 门控的私有夹具缺失

- 47 项全部由 `@unittest.skipUnless(os.environ.get('NEWKOF_TERRY_AUDIT'), ...)` 控制（`tools/MugenImporter/tests` 内 11 个模块），环境变量未设置时即跳过；设置后仍需 `NEWKOF_TERRY_AUDIT` 指向的**存在目录**内存在授权原包及私有生成清单/候选目录。
- 环境检查脚本静态确认每个跳过用例所在模块仍包含该门控（47/47），并逐个列出每个模块所需的输入文件/目录及其**真实读取根**（`MODULE_INPUTS`，每项为 `{root, path}`，`root` 取 `gate-dir` 或 `checkout`）：
  - `test_action_assets` 混合读取：`local-mugen/terry.zip` 取自 `NEWKOF_TERRY_AUDIT`（`gate-dir`）；`tests/fixtures/real-action/generated` 与 `data/characters/terry98-mvp-d-mode2` 取自检出根（`checkout`，测试内 `Path(__file__).resolve().parents[3]`）。
  - `test_action_combat`、`test_action_profile` 与 8 个 `test_state_*` 模块的输入全部取自 `NEWKOF_TERRY_AUDIT`（原包、`data/imported-characters/terry98/manifest.json`、对应 `terry98-stage2x-final` 目录）。
- **路径校验修正**：`runnableNow` 要求门控变量已设置且指向**实际存在的目录**，并按每个输入的真实读取根逐项判断——`gate-dir` 输入检查 `NEWKOF_TERRY_AUDIT/<path>`，`checkout` 输入检查检出根 `<path>`；任一输入在真实读取位置缺失时返回 `false`，并列在 `missingInputs`（`[{root, path}]`）；每行的 `resolvedInputs` 分别记录 `presentAtCheckout`/`presentInGateDir`/`existsAtReadLocation`。因此“环境目录拥有全部路径、但检出缺少 `generated` 或 `data/characters`”不会再被误判为可运行。测试覆盖“指向不存在目录 → false”“输入在各自读取位置就绪 → true”“混合根缺 checkout 资源 → false”“缺 gate-dir 原包 → false”。
- 按原因分组：`requires the local Terry ZIP and Manifest` 33、`requires the local original Terry archive and manifest` 8、`requires authorized real resources` 4、`authorized archive required` 1、`requires authorized real archive` 1；按模块：standing_heavy_kicks 8、crouch_light_kick 7、rising_upper 7、ground_blowback 6、forward_light_punch 5、action_assets 4、standing_light_kicks 4、rising_tackle 3、action_combat 1、action_profile 1、sweep_wave 1。
- 设置 `NEWKOF_TERRY_AUDIT=<checkout 根>` 并放入授权原包/私有夹具后可解除跳过（脚本 `runnableNow` 要求门控变量指向**存在的目录**、且每个输入在其真实读取根下存在）；未放入或目录不存在时保持跳过，**不能通过删除 skip 或伪造夹具来降低跳过数**。

## 4. 1 项 Linux 历史失败：环境/OS 路径语义限制，不是逻辑缺陷

- 用例：`test_action_audit.AuditTests.test_preview_contains_frames_and_uses_manifest_atlas`
- 断言内容：`render_preview(manifest, Path('C:/assets'))` 后要求 HTML 含 `file:///C:/assets/`。在 Windows 上 `Path('C:/assets')` 是绝对 Windows 路径，转为 `file:///C:/assets/`，断言通过；在 Linux（POSIX）上 `C:/assets` 是含冒号的相对路径，生成的 URI 不同，于是产生同一断言失败。
- 历史收据记录为 Linux 上唯一失败；本次基线在 Windows 实测该模块通过（见下），environment check 确认断言仍原样存在于 `test_action_audit.py`，未做任何修改或放宽。
- 归类：**环境限制（OS 路径序列化差异）**；不应为了让 Linux 全绿而改掉这条在 Windows 语义下正确的断言。

### 报告脱敏

输出 JSON 不再包含本机绝对路径：删除了 `cwd`、绝对 `root` 与 `NEWKOF_TERRY_AUDIT` 原始值；checkout 固定写 `<checkout>`，仅记录环境变量是否存在/目录是否存在/是否指向当前 checkout，文件目标全部为仓库相对路径（如 `local-mugen/terry.zip`、`data/...`）。测试断言序列化结果不含 `ROOT` 或环境变量传入的临时绝对路径。

## 5. 本机真实执行结果（Windows，基线 a2d30b1 工作区）

- 环境：Windows；Python 3.14.3；Pillow 12.1.1；dotnet SDK 10.0.403（历史收据同为 10.0.403）。
- **Python 全量**（`PYTHONPATH=tools/MugenImporter python -m unittest discover -s tools/MugenImporter/tests -p 'test_*.py'`）：`Ran 509 tests in 510.113s`，`OK (skipped=47)` —— 即 **462 通过 / 47 跳过 / 0 失败**。总数 509 比历史收据 487 多 22，是候选 `9812866` 之后基线新增用例；47 项跳过与历史完全一致，Windows 上没有 Linux URI 失败。
- **环境检查测试**：`Ran 8 tests in 1.971s`，**8/8 通过**（覆盖真实收据 100/47/1 分类、合成 checkout 缺夹具检测、环境变量指向不存在目录不可运行/输入齐备才可运行、混合根 `test_action_assets` 的 gate-dir/checkout 分别校验、报告脱敏、未知异常不误判、CLI 输出确定性等）。
- **BattleCore 全量**（`dotnet test tests/BattleCore.Tests/BattleCore.Tests.csproj -c Release`）：**总计 5354，通过 5254，失败 100，跳过 0，耗时 2 m 27 s**。TRX 中失败的 100 个用例名与历史 100 项收据**完全一致**（交集 100，新失败 0，未复现 0），且 100 条失败消息全部是缺失私有生成夹具的 `Could not find ...` 或 `missing generated profile ...`，没有断言失败。历史收据总数 5301 与当前 5354 相差 53 个用例，是候选 `9812866` 之后基线新增的测试；100 项历史失败集合本身没有变化。

## 6. 复现注意事项

- Python 完整套件约 8.5 分钟（其中含大量生成/导入用例），请用无缓冲输出或重定向到日志文件查看末尾。
- BattleCore 测试需要 .NET 8 目标运行环境/引用包；本机 SDK 10.0.403 可构建并运行 net8 测试。
- 环境检查脚本不修改仓库内容，只读取收据、测试源码与文件是否存在，并可选写出 JSON；`--root` 可指向任意 checkout/工作副本以复核私有夹具状态。
