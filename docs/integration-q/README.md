# Q 集成候选与同机对照

**仍有门禁未通过，保留在独立分支。** O2 默认回放与历史记录不兼容。[首帧、摘要、复现命令](replay.md)列出了 N、N2、K 各自的证据。旧 R19Q 要求禁空防角色也具备空防的断言仍失败，详见[原包复核](reactions.json)。两个 Python 用例仍缺运行条件。D10 和 F7 的同帧成对恢复已验证，恢复器会拒绝两套逻辑同时控制同一对局的双方。

## 择取范围

在 D 盘独立 Git 对象库建立 `eefc11b4` 的基线工作树和 `integration/q-r19-eefc11b`。保留主线 O2，逐段应用按路径筛选的三方差分。候选没有合并提交。仅取运行代码、测试、原生观察工具、必要的文本夹具和审计记录。未带入分支的工作流、发布输出、素材、二进制或全部文档。

[祖先与改动路径](ancestry.json)来自 `python -B tools/Q/audit.py`。`git merge-base --all` 每对只返回一个提交，`git rev-list --left-right --count --cherry-mark` 在以下各对分叉后均报告 0 个补丁等价提交。表中左右列含合并提交。五个头的共同祖先是 `ee001baf`，去掉 main 后为 `4e3d684e`。

| 左右分支 | 共同祖先 | 左独有 | 右独有 | 双方都改的路径数 |
|---|---|---:|---:|---:|
| main / C | ee001baf | 36 | 264 | 16 |
| main / D10 | ee001baf | 36 | 286 | 16 |
| main / F7 | ee001baf | 36 | 338 | 16 |
| main / G2 | ee001baf | 36 | 265 | 16 |
| C / D10 | 5bc102c3 | 0 | 22 | 0 |
| C / F7 | 4e3d684e | 4 | 78 | 0 |
| C / G2 | 5bc102c3 | 0 | 1 | 0 |
| D10 / F7 | 4e3d684e | 26 | 78 | 3 |
| D10 / G2 | 5bc102c3 | 22 | 1 | 0 |
| F7 / G2 | 4e3d684e | 78 | 5 | 1 |

K2 另有两对不同提交号但相同的 `git patch-id --stable`。`26c50dfb` 对应 main 的 `11dbb904`，`583d2b24` 对应 `d346685f`。使用 main 已有的结算与溢出保护，两对都没有再次移植。

1. **C 基础，`254a063d`**。从分叉点至 main 改 625 个文件（+56,784 / −855），至 `5bc102c` 改 1,084 个文件（+210,079 / −282）。16 个共同路径中实际发生九处文件冲突，涉及 `NewKOF.csproj`、FighterAuthoringView、CancelDefinition、FighterDefinition、FighterStateMachine、FighterDataLoader、BattleSimulation、BattleScene 和 MugenSpriteVisual。保留主线输入边沿、取消条件、426 键盘规则、跳跃与碰撞、调色和表现开关。接入 C 的源对象、时钟、输入和显式 AIR 重启。F7 分叉时缺少 C 尾部四个提交，沿用 C 已修正的负动画和保留 Helper 恢复。
2. **D10，`faf8018d` 和 `670dfa16`**。选 `5bc102c..5d3a308` 的执行、导入审计、测试和证据。保留主线的命令优先级，接入字面派发、命中上下文、反转和命令 Helper。限定 F44 测试工厂名，排除主线 Game 命名空间冲突。
3. **F7，`7a05c2b7`**。从 `4e3d684..ae5f12f` 提取根投依赖链。与 D10 相交的三个文件为 `BattleState.cs`、`BattleSimulation.cs` 和 `BattleCheckpoint.cs`。前者并存可选字段，后两者显式分派所有者和快照结构。导入 `--root-throw-1500 --hidden` 仍需主动选择，载入已链接投技必须有匹配的程序。
4. **G2，`dcf732b9`**。取 `5bc102c..6f874f1` 的反应绑定、拒绝条件和测试。F7 与 G2 仅共享导入器 `__main__.py`，保留根投专用入口、原有普通导入和 `--reaction-bindings`。`data/` 只改四个隐藏角色的绑定和表现 JSON。`data/roster.json` 与 main 的 Git 对象均为 `49a5b5ca13d2b3e3937dccc01491139af8d3f1c5`。
5. **回归修复，`180cdf2c`、`25e5ec39` 和 `609ff43e`**。修补历史身份、空中输入权限与快照、缺失的文本证据以及审计工具的双版本核验。Core、Godot 和回放最后一次代码变动为 `25e5ec39`。其后只改 Python 审计、测试、复现工具、说明及本地图片忽略规则。

## 逐阶段实测

| 阶段 | 可复现的失败 | 修复后同机对照 |
|---|---|---|
| C | 在 `4e3d684` 上执行 C 的 `test_r19*animation*.py`，17 项中出现 4 个失败和 37 个错误，含负编号仍可命中同号 AIR | 首次移植还缺三份矩阵回执，补齐后这 17 项全部通过 |
| D | `R19_DISPATCH_RED=1` 用原测试的仅登记模式运行 `SimultaneousSourceHasTwoExecutableChoices`，期望 17、18，得到空序列 | 正常执行取得两条选择，D 组 96 项通过 |
| F | 在 D 阶段用下文的隐藏根投 CLI 导入，原解析器要求 `--character` | 同包生成程序 SHA-256 为 `71f42b8f73b2fb64f542b816ae0b2f75dae926597bdc69bfc8794b65106f605e`，与已存 F7 一致 |
| G | F 阶段加载 `R19BindingRecheckTests` 时四个角色的旧蹲防键均失败 | 四项通过，Godot 检查 5,998 个样本，旧 R19Q 的冲突单列 |
| 快照 | D 历史程序身份漂移，LiteralRoot 第 8 帧后继字节不同，去标记的根数据可能误读为普通格式 | [旧写入器 52 个样本](legacy-steps.json)和 240 次成对恢复均通过 |
| Core | `dcf732b9` 共 6,743 项，27 失败，含 4 个输入、1 个格式、22 个缺少回执。`180cdf2c` 仍有 15 个 E6 至 E20 摘要差异 | 修复空中输入来源后 174 项聚焦测试通过，最终 Release 6,747 项全通过 |
| Python | `test_root_throw_bind_schedule.py` 缺 `receipt.json`。旧 D10 审计在 `references()` 报 `compiler differs from integrated A2`，额外五项在建夹具时受阻 | 补原文本回执后 3 项通过。历史 D10 环境矩阵 4 项、指令 9 项通过，候选双版本审计与 R19E 全套 51 项通过 |

## 接口和快照边界

主线 `FightRoster.SettleAttackDamage` 保持原样。近战、防御削血、投技、飞行道具、源对象命中和 F 根投在各自原生计算后按发起席与受击席结算一次。D 命中观察沿用实扣回执。导入投技禁杀时只预留最后一点生命，倍率前不把原始伤害截到可扣上限。双席测试中原伤害 80、生命 30，双方倍率各 0.5，实扣 20。K2 原探针通过 28 次结算、2 条时间线和 10 条拒绝条件，另有 O2 的 14 组命中与 12 组拒载。

`eefc11b` 常规状态版本 29。C 的本地检查点普通状态为 30，对象等格式使用原有版本配对和扩展位。保留 C 基础格式 1 至 13 及其校验。下表为历史偏移量，嵌套扩展会叠加，不可单看数值判别。

| 旧偏移量 | D10 | F7 |
|---:|---|---|
| 335544320000 | LiteralRoot | LiveThrow |
| 671088640000 | HitContext | RootContract |
| 1342177280000 | RootReversal | ImportedThrow |
| 2684354560000 | RootCommandHelper | LinkedThrow |

- [新编码](../../core/BattleCore/State/BattleCheckpoint.RootSchemas.cs)按完整结构写 `RootSchema`，以 `Q1/D/` 或 `Q1/F/` 区分九种形状，`Format` 仅为取负的 C 基础编码。普通 C 快照没有新标记。缺标记的负值、未知版本、字段和标记不符、多个所有者、缺少必要嵌套状态、错误程序或时间都拒绝。
- 无标记旧数据仅在结构指向唯一所有者、嵌套关系合法且逐字段重新捕获与输入一致时接受。`1342177280001` 既可能是 D 的反转，也可能是 F 的导入投技。两个主体并存或均缺失都失败。`WriteHistorical` 只供测试验证原始字节，D 的 `6710886400001` 断言和变异样本继续执行。
- D 操作双方根状态，F 接管双方的投技时间线。[成对恢复](../../core/BattleCore/State/BattleCheckpoint.Pair.cs)使用内部 `Q1/Pair` 同步两个独立会话，双方分别推进，拒绝错帧、交换位置及同一对局混载。若需同一局同时执行 D 和 F，尚缺同帧裁决、受击与投技互斥、死亡和停顿顺序的原生证据，未开放。
- 指令身份仅对与旧版等价的默认值恢复原指纹，非默认倍率等继续纳入身份。空中权限能从保留的唯一物理按键还原时省略冗余字段。物理边沿已淘汰时保留有效授权，过期的拒绝值按原延迟输入规则拒绝。[权限测试](../../tests/BattleCore.Tests/QAirCheckpointTests.cs)覆盖锁定、解锁与两种容差。该规范化仍会改变 O2 私有字段摘要，见[首差记录](replay.md)。

## 同机覆盖与证据边界

本机 Windows x64，.NET SDK 10.0.403、运行时 8.0.18、Python 3.11.9、Godot .NET 4.7.2。原始 TRX、引擎、ZIP、载入程序、贴图、原生轨迹和录制仅在本地。各组数字不重复累加，历史外部断言单列。

| 项目 | main 同机基线 | 集成结果 |
|---|---|---|
| Release Core | 纯检出缺 Terry 生成的 JSON，92 项失败。供应同一套本地夹具后 4,584 项通过 | 6,747 项通过，0 失败，0 跳过。按 TRX 测试名和结果的多重集对照，基线缺失 0，增加 2,163 |
| Python 导入器 | 143 项，102 通过、41 跳过 | 164 个模块共 730 项，含同版夹具单独补测的 47 项，全部通过 |
| Python 其他工具 | 14 个目录共 130 项，115 通过、15 跳过 | 27 个目录共 307 项，305 通过、2 跳过，含 Q 新增 3 个指纹反例及 D10 原包组 |
| Godot C# | Debug 构建 0 错误 | 默认构建通过，五组验收开关一起编译通过。完整构建有一项 CS8602，`BattleSimulation.SourceObjects.cs` 第 152 行，原 F7 同样出现 |
| 默认回放 | 原 O2 全部匹配，共 324,755 帧 | **未通过**。N 的 1,466 帧输入和事件一致，版本和新增字段不同。N2 首步报 UInt64，后续 7,202 帧未验证。K 独立重录 162 局共 316,087 帧，输入、局长、结束原因和事件分类总数一致，全部步骤摘要不同 |

[分组结果](suites.json)中的 Python 两列为用例数和补测前跳过数。按模块隔离执行，用最终复跑替换同模块早期结果。导入器 47 项补测使用与 C 回执匹配的三份适配输入、Terry 原包及相应 Godot 私有导入缓存。普通主线输入会触发来源指纹校验，缺少本地 `ctex` 时也会被拒绝。其余工具补跑 29 项中的 27 项，含 Stage32 的 13 项、原包及 Go 参考探针。

两项跳过保留原条件。`tools/R19F/test_output_scope.py` 的 `test_symlinked_cache_ancestor_rejected` 在本机创建目录符号链接时遇到 WinError 1314。`tools/R19C_DependencyAudit/test_dependency_audit.py` 的 `test_compile_report_analysis_matches_committed_evidence` 需要干净的 `aa8792b` 及原有 `R19C_DEPENDENCY_POLICY`、`R19C_DEPENDENCY_DOMAIN`。未取得两份对应指纹的输入，指纹见分组结果。

### 历史快照与原生双席

- E20 双席各 32 帧摘要 `05316d8ff6bc6c4aaf80a4b78443ddd7beb62f35defa82b385b0db111e5673dc`，A2/C2 三组各 37 帧摘要 `93511bff5ea520fa94d9bb1075bab97c65b6c196baebaee1b9104ce0891887dd`，均与旧断言匹配。
- 使用两份原始 Git 对象分别编译旧 Core。D10 32 组、F7 20 组，输入、推进前和推进后的 156 份文件摘要与独立首次采集相同。候选分别加载原始与新编码，推进同一输入，再核对两代字节。第 1 帧交叉 10 个 D 变体、6 个 F 变体和 4 种新旧组合，240 次均同时核对两个原写入器的下一帧。
- D10 新采 `parent1`、`parent2` 各 441 拍，Core 每席对照 437 拍至 t51。另复核原有 16 份、9,584 拍，历史 13 项及新采 2 项通过。指令切片 SHA-256 为 `9bf2410e30694b1958efe1b666bc7529983a7a36bcb7c9249f83e9a0149f4922`。
- F7 新采 `walk-st-370` 两席普通与逐拍恢复共四条，各 655 拍，与历史轨迹一致。该点第二次尝试未产生几何命中。原有 136 对、77,630 拍复核，重叠拒绝 24 次。F7 的 38 局对照含 2 条新普通轨迹和 36 条历史对照，25,232 拍，52 次投技，14 次重复捕获，1,612 个槽位采样。其余历史点未全量新采。
- [历史比对](native-summary.json)的 `baseline` 为同机旧 F7，`deny` 为最终候选的旧格式投影。F3 与 legacy 各 14 局 / 5,584 拍，F4 与 F6 各 38 局 / 24,068 拍，F5 为 10 局 / 392 拍，F7 如上。六组日志逐字节匹配旧版。原样使用 Q 新写入器时，旧字节断言仍会报错，例如 `Checkpoint repeat0/0`、`continuous replay authored0/0`。首差在帧 1 的字节偏移 10，F3 从 `336855040001` 变为 `-1310720001`，F5 从 `1342177280001` 变为 `-1`。新旧输出不可互当基准。旧格式比对只在私有临时副本把写出调用指向 `WriteHistorical`，另对 F4/F6 加验原始载入字节。生产写入保持新标记。

### 14 行矩阵和空防

[原 CSV](../r19-batch-blocker-matrix/matrix.csv)与 `5d3a308` 同一 Git 对象 `b8905dcc1f7a00683f1143580ffe023a6351fbd1`。[五包结果](matrix.json)的 standard 5 行共 3,109 个缺口，ordered 5 行共 4,493 个缺口，neutral 4 行共 2,728 个缺口。每行 `incomplete`，完整链接、运行验证、发布通过均为 0。C、F 与原基线的测量一致。G 与 C 的逐项比较除清单和编译器来源外仅非 Terry 绑定策略指纹变化。

Q7 同时要求历史编译器 `c58717ff…` 和当前完整目录 `3e3558e1…`，逐文件对照旧代码，两个已改文件为 CLI 和组件导出。旧策略继续核对发布回执，当前策略单独校验固定指纹。两套策略在同批五包上各编译 14 行，要求所有测量、逐行阻塞和 CSV 均相同。对新增模块、原编译器、策略注入错误的三组回归通过。

四个原包复核 6,224 个精灵、1,852 个 AIR 块、12,256 帧、22 页。只在有证据的 Kyo 和 Krizalid 使用 AIR 152。Rugal2002 与 CloneZero2000 均有 `NoAirGuard`，前者缺精灵，后者为空白动作。两者都不注册 `air_guard` 或 `AirBlockstun`，AIR 151 限蹲防。历史 `42c8afd` 的 `R19QCharacterBindingTests` 原样外接，main 为 0/8，候选为 4/8，另四项要求这两名角色具备空防。历史 `tools/R19Q/test_r19q.py` 在 11 项中的本地审计子断言从四处失败减至两处。保留失败，不发布角色。

## 最小复跑

用单独的 D 盘对象库和工作树，保留上述原提交、`4e3d684`、`42c8afd` 和两份 K2 提交。所有路径变量及临时、SDK、Godot、Python、NuGet、Go 缓存指向 D 盘。`$scratch` 为工作树外的私有目录，`$packs` 仅含五份已校验 ZIP。`$archive` 为其中 F7 对应原包。准备本机 Terry 生成夹具和正常绑定镜像。`R19_REAL_PROGRAM`、`R19_NORMAL_BIND_IMAGE`、`R19_ROOT_THROW_ARCHIVE` 与 `NEWKOF_D10_SLICE` 在本次完整 Core 运行时均已提供。

~~~powershell
$env:PYTHONPATH = "$PWD/tools/MugenImporter"
$env:R19_ROOT_THROW_ARCHIVE = $archive
$env:R19_REAL_PROGRAM = "$scratch/real.json"
$env:R19_NORMAL_BIND_IMAGE = "$scratch/normal.json"
$env:NEWKOF_D10_ARCHIVES = $packs
$env:NEWKOF_D10_SLICE = "$scratch/slice.json"
$zips = (Get-ChildItem -LiteralPath $packs -Filter *.zip).FullName
python -B tools/Q/audit.py
python -B -m mugen_importer $archive $env:R19_REAL_PROGRAM --root-throw-1500 --hidden
python -B tools/R19E/batch_blocker_matrix.py --archives @zips
python -B tools/R19E/literal_dispatch/command_helper_birth.py --archives @zips --out $env:NEWKOF_D10_SLICE
python -B -m unittest discover -s tools/R19E -p "test_*.py" -v
dotnet test tests/BattleCore.Tests -c Release --filter "FullyQualifiedName~QCheckpointTests|FullyQualifiedName~QAirCheckpointTests"
dotnet test tests/BattleCore.Tests -c Release
python -B tools/R19E/literal_dispatch/snapshots.py . --a2
$core = "$PWD/core/BattleCore/bin/Release/net8.0/NewKOF.BattleCore.dll"
python -B tools/Q/compare.py --work "$scratch/new-wire" --reader $core --program $env:R19_REAL_PROGRAM
dotnet build NewKOF.csproj -c Debug
dotnet build NewKOF.csproj -c Debug -p:NewKofPaletteAcceptance=true -p:NewKofHudAcceptance=true -p:NewKofNoAirGuardAcceptance=true -p:NewKofDebugBoxAcceptance=true -p:NewKofStage3DAcceptance=true
~~~

C 的两个本地测试图只取自已有 `5bc102c:tools/R19F/art/` Git 对象，`LanternPilot.svg` 和 `atlas-000.png` 按原相对路径放入已忽略目录。缺少对应对象时保留缺证据结论。完整 Python 在 `tools/MugenImporter/tests` 以每个 `test_*.py` 文件为 `-p` 逐个执行 `python -B -m unittest discover -s tools/MugenImporter/tests -v`。其余按含测试的工具目录分别发现，避免同名模块互相覆盖。

`tools/Q/Verify-ThrowHistory.ps1` 使用私有 JSON 清单，`F3`、`F4`、`F5`、`F6` 指向各代原检查点目录，`Image` 为匹配的程序文件，`Wake` 为 38 局的原生证据目录。分别用全新输出目录运行两种模式，保留 Current 的失败。O2 的夹具与命令另见[默认回放复现](replay.md)。

~~~powershell
./tools/Q/Verify-ThrowHistory.ps1 -CandidateCore $core -F7Checkout $f7 -PrivateInputs $inputs -OutputDirectory "$scratch/current" -EncodingMode Current
./tools/Q/Verify-ThrowHistory.ps1 -CandidateCore $core -F7Checkout $f7 -PrivateInputs $inputs -OutputDirectory "$scratch/historical" -EncodingMode Historical
~~~
