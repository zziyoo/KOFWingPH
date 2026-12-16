# 2026-12-16 阶段 R13：首次进战性能与角色配置接口验收

本轮在本地工作区既有基线 `873f09a`（含本地未提交的 recovery-input / Wing246 / continue-ground-guard 改动与已验证的 3523 项 C# 测试）上继续开发，未开启 MVP-F、阶段 34 或其它研究阶段。目标：P0 首次进战性能归因与优化、P2 角色配置统一接口、回归与打包交付。

## 1. 改动摘要

- **P0 性能**：
  - `scripts/MugenSpriteVisual.cs`：binding/manifest 解析缓存（按目录时间/大小校验，按内容哈希跨目录共享同一 manifest）；共享静态 shader 代替每个实例新建 `Shader`。
  - `scripts/Game/ResourceWarmup.cs`（新）：选人/选图/VS 阶段用 `ResourceLoader.LoadThreadedRequest` 后台预热当前角色图集、超杀闪光图集、舞台贴图、战斗音频和 BGM；另在后台线程跑一次 Demo 对局以提前 JIT 首个逻辑 tick。`--no-preload` 可关闭做 A/B。
  - `scripts/Game/GameRoot.cs`：标题、选人、选队、选图、VS 各阶段触发相应预热；`--perf-probe` 阶段计时与首 90 帧/卡顿探针（默认关闭，不影响正常流程）。
  - `scripts/Game/GameAudio.cs`：音频流静态缓存（BGM/SFX）。
  - `scripts/BattleScene.cs`：表现配置目录静态缓存；阶段探针。
  - `scripts/Game/StageVisualLayer.cs`、`scripts/KofXiSuperSparks.cs`、`scripts/PerfProbe.cs`：加载分段计时。只读探针；逻辑帧与判定未改。
- **P2 接口**：
  - `core/BattleCore/Authoring/FighterAuthoringView.cs`（新）：`FighterAuthoring.Load(json, sourceName)` 复用正式 `FighterDataLoader`（schemaVersion 2），返回只读 `FighterAuthoringView`（命令、招式帧数/阶段、资源/MAX/超杀停顿、无敌/免疫窗口、攻击/受击与投技/道具、取消窗、自动后续、`AiMoves[]` 精简表与 `ToJson(bool indented)` 确定性导出）。不是输入格式。
  - `core/BattleCore/Data/FighterDataLoader.cs`：新增 `TryLoadDocument` 不抛异常校验入口。
  - `tests/BattleCore.Tests/FighterAuthoringViewTests.cs`（新）：12 项正/反例（正式配置、超杀取消正反例、MAX 资源门禁、最小文档确定性导出、非法字段/缺指令/非法取消目标/0 起手/非法枚举/非法分数等逐项诊断）。
  - `docs/CHARACTER_AUTHORING.md`：补充上述接口、AI 字段和超杀闪光手动改尺寸位置。
- **脚本/工具**：
  - `tools/Stage31Validation/performance_first_entry.py`（新）：对真实导出包执行首次进战、再次进战（练习模式两次往返，共 3 次进战）、连续对战（移动+超杀）三场景 × 30/60/高刷新率，记录阶段耗时、首 90 帧、FPS、逻辑积压、>阈值卡顿、四文件包指纹及用户设置文件哈希不变检查。
  - `tools/Stage31Validation/performance_ab.py`：自动加 `--perf-probe` 并记录首次进战阶段/首帧统计；支持 `--package-dir` 与 `--expected-fingerprint` 校验 EXE/PCK/两个核心 DLL 四文件一致性。

## 2. P0 实测数据（同一机器，HP OMEN 16 / RTX 3060 Laptop）

### 2.1 编辑器 Debug 构建前后对比（同一命令：320x180? 实际 1280x720 默认窗口，`--ui-auto-start=pvp --ui-auto-stage=wing-cathedral`）

| 环节 | 优化前（ms，`build/perf-baseline-editor.log`） | 优化后（ms，`build/perf-after2-editor.log`） |
| --- | ---: | ---: |
| 进战总计 `battle-entry-total` | 1389.2 | 125.8 |
| 场景加载+实例化 | 51.8 | 16.2 |
| 场景 `AddChild`（含 `_Ready`） | 554.6 | 62.9 |
| 表现配置加载 | 76.9 | 20.5（再次进入 0.001） |
| 角色视觉创建（P1+P2） | 389.3 | 19.7 |
| 其中 sprite binding/manifest 解析 P1+P2 | 255.2 + 126.4 | 16.5 + 1.1（再次进入 0.001） |
| 舞台贴图 / 舞台初始化 | 26.3 / 34.3 | 0.02 / 2.4 |
| 图集预加载（双方各 5 页） | 578.2 | 6.0（每页 0.1–4.7） |
| 超杀闪光预加载 | 36.2 | 1.2 |
| 战斗 BGM 加载 | 14.6 | 0.1 |
| 进战前 90 帧最大帧间隔 | 19.5 ms（第 1 帧） | 6.5 ms |

首次非暂停逻辑 tick（`scene-advance`）也单列：修复前 `ms=48.063`（首次 JIT，`build/perf-hitch-debug.log`），加后台 JIT 预热后 `ms=7.924`（`build/perf-hitch-debug2.log`）。
`--no-preload` 仅用于 A/B 复现，不用于交付。

### 2.2 最终正式包 9 场景矩阵（`build/windows`，`build/perf-r13-20261216/summary.json`）

所有场景 `exit=0`、逻辑积压 `backlog=0`、无“丢弃”警告、无探针卡顿行、用户 `settings.json`/`input_bindings.json` 哈希前后一致。

| 场景 | 首次进战耗时 ms | 首 90 帧最大间隔 ms | 进战后最低 FPS | 逻辑积压 | >阈值卡顿次数 |
| --- | ---: | ---: | ---: | ---: | ---: |
| first-30 | 88.7 | 33.5 | 28（首秒，其后全 30） | 0 | 0 |
| first-60 | 84.3 | 16.7 | 56（首秒，其后全 60） | 0 | 0 |
| first-high（165Hz） | 84.2 | 6.5 | 152（其后 165） | 0 | 0 |
| reenter-30（3 次进战） | 105.3 / 7.7 / 6.5 | 34.0 / 33.4 / 33.5 | 28（首秒，其后全 30） | 0 | 0 |
| reenter-60（3 次进战） | 93.0 / 7.4 / 7.9 | 16.7 / 16.8 / 16.7 | 54（首秒，其后全 60） | 0 | 0 |
| reenter-high（3 次进战） | 95.2 / 7.1 / 8.7 | 6.4 / 6.5 / 6.9 | 147（其后 165） | 0 | 0 |
| continuous-30（含首次超杀） | 83.0 | 35.2 | 30 | 0 | 0 |
| continuous-60（含首次超杀） | 87.3 | 16.8 | 56（首秒，其后全 60） | 0 | 0 |
| continuous-high（含首次超杀） | 84.2 | 6.5 | 152（其后 165） | 0 | 0 |

- 连续场景实际施放超杀：`[PowerAudit] logic=142 fighter=0 before=3000 after=2000 delta=-1000 event=MoveStarted`（`continuous-60/game.log`），首次施放未见 > 阈值卡顿。
- 高刷新率平滑与镜头/跑动表现沿用 12-15 既有实现，本轮只验证未回归：高刷新率档进战后 165 FPS，逻辑补帧 0 积压。
- 同包二次复验（`build/perf-final-fingerprint-check/summary.json`）：`fingerprintConsistent=true`、`userProfileUnchanged=true`、`first-60 ok=true`。

### 2.3 模式冒烟（同一正式包，`build/mode-smoke-20261216/summary.json`）

| 模式 | 进战次数 | 推进到逻辑帧 | 进战耗时 ms | 最大积压 | 错误 |
| --- | ---: | ---: | ---: | ---: | --- |
| 单人对战（CPU） | 1 | 147 | 94.6 | 0 | 0 |
| 3v3 组队 | 1 | 449 | 83.7 | 0 | 0 |
| 练习模式（reenter 场景） | 3 | 正常推进 | 首次 93.0，再次 7–8 | 0 | 0 |
| 双人对战（first/continuous） | 1 | 正常推进 | 84–88 | 0 | 0 |

## 3. 包指纹与回退版

- 最终正式包：`build/windows/`（EXE `3536f30b…` 未变、PCK `cbadbad3487106489a7e3cd8843441be4ce43fbc7ecf2c6ff56e72595a639bd8`、`data_NewKOF_windows_x86_64/NewKOF.dll` `49e6979a…`、`NewKOF.BattleCore.dll` `9208d942…`），四文件联合指纹 `eea3882262b37dabc91d6f0624a92a46df7f5b1459519df879a726d47d8c3da0`（`build/perf-r13-20261216/package-fingerprint.json`）。
- 回退版：`build/windows-rollback/`（替换旧回退版为上一轮 01:27 验证包，EXE/PCK 为 `3536f30b…` / `179c46f9…`）。保留一个必要回退版本。
- 用户自定义键位与设置未被修改：`settings.json`、`input_bindings.json` 运行前后哈希一致；重绑接口与 `user://` 存储未改。

## 4. 测试与回归

- C# 全量：`3535/3535` 通过（原 3523 + 新增 12，0 失败 0 跳过），`tests/BattleCore.Tests/TestResults/full-after-p2.trx`；Debug/Release 构建 0 警告 0 错误（测试工程保留既有 `ThrowTests.cs:284` CS8600 与 `CombatEventTests.cs:207` xUnit2029 两条警告）。
- Python 导入器全量：设置 `NEWKOF_TERRY_AUDIT=<repo>` 后 141/141、0 跳过（未设置时 41 项按既有条件跳过；完全不改测试逻辑）。
- 镜子/换边/资源不足/预输入/取消/重复发动：既有 `E5R8CancelContractTests`、`MaxSuperCancelTests`、`MaxSuperTests`、`RecoveryInputBufferTests`、`Wing246CancelTests` 等全量通过；新 `FighterAuthoringViewTests` 覆盖配置层正/反例与超杀资源字段。
- 历史回放日志字段差异说明（不改历史记录）：
  - Stage 24–26 归档早于 E4a 的 `[CommandAudit] dirs=` 诊断字段，冻结比对使用显式 `--strip-command-audit-dirs` 只剥离该字段后逐字节一致，归档未改写。
  - 新增移动/输入诊断分别输出到独立 `[MovementAudit]` 等行，未改历史 `[MoveAudit]` / `[CommandAudit]` 格式；早期空 `ProjectileId` 改变旧事件文本的问题当时按缺陷修复而非忽略。
  - 阶段 14–26 权威行总计为 538,586（逐阶段求和：2,560+10,840+22,704+25,482+39,776+11,812+43,202+56,315+48,260+73,151+79,058+56,271+69,155），r9/r10 报告的 528,586 是汇总笔误，不是少覆盖 10,000 行。
  - v1 研究配置缺省不启用新增正式字段，快照版本递增，历史输入重演按原配置；没有把旧记录改标为新构建结果。

## 5. Stage 29 / Stage 31 发布构建补齐（Debug 与 Release 明确区分）

- 历史归档状态：原 Stage 29 / Stage 31 封存包与候选 DLL 原始归档已不存在（用户此前确认无备份）；Doc 中先前的 Stage 29（Debug `94a31158…/cab11a29…`，44 对固定帧）与 Stage 31（Debug `5e6cebb7…/76198dd2…`，69/69 固定 Vulkan、542 对冻结回放）结论保留为**历史 Debug 构建**记录，不重标指纹。
- 本轮补齐 **Release 编译程序集**验证：`dotnet build NewKOF.csproj -c Release` 得到 `NewKOF.dll` `5db30382…`、`NewKOF.BattleCore.dll` `38a6dedd…`，临时替换到编辑器加载路径（运行后已恢复 Debug DLL `97cefff3…/3e8c34b3…`）并运行既有 Vulkan 对局校验器：
  - Stage 29 配置 `terry98-stage29-final`：`250-hit`（1,538 权威行）、`250-guard`（1,039 行）均 exit 0（`build/stage29-release-r13.log`、`build/stage29-release-r13/`）。
  - Stage 31 配置 `terry98-stage31-recovery-r2`：`1200-whiff`（2,215 行）、`1200-hit`（2,355 行）、`1200-guard`（2,215 行）均 exit 0（`build/stage31-release-r13.log`、`build/stage31-release-r13/`）。
  - 汇总：`build/stage29-stage31-release-verification-20261216.json`。
- 边界：`data/imported-characters/` 按导出预设不进入正式 PCK，因此上述研究配置验证是 **Release 程序集 + 编辑器加载路径**，不是研究配置打包进 EXE 的验证；正式包层面以第 2.2/2.3 节的 `build/windows` 9 场景与模式冒烟作为 Release 包验证。未伪造旧归档或旧指纹。

## 7. 提交与推送

- 提交 `33eee4a`（`perf: warm battle assets off-thread and expose authoring view`），已推送 `github.com:zziyoo/KOFWingPH` `main` 分支（`873f09a..33eee4a main -> main`）；`git ls-remote` 远端 `refs/heads/main` = `33eee4a`。HTTPS 代理对 git push 返回 502，改用本机既有 SSH 密钥推送成功。
- 正式包与回退包在 `build/` 下（已 gitignore，仅本地磁盘保留）。`docs/mvp-e/e5/r11` 中 1.1 GB 回放截图帧不入库，文本/JSON 报告与 csv 记录已提交。

## 6. 遗留与说明

- 首次进入战斗仍存在约 84–105 ms 的一次性同步初始化（其中约 50 ms 为场景节点/`_Ready`、约 16 ms 表现配置与角色视觉构建），已从原 1.39 s 降到约 0.08–0.10 s；首次 FPS 采样为 28/56/152（各档首个 1 秒窗口），随后稳定 30/60/165，逻辑帧 0 积压。若需完全消除首秒 fps 采样差，可继续把 `Battle.tscn` 预实例化与 HUD 首次绘制迁移到 VS 阶段，本轮未做以控制风险。
- 后续 `scene-drain-presentation` 仍偶有 ~10 ms（伴随 Gen2 GC、计数 7/6/4）但未超过卡顿阈值、不丢逻辑帧；进一步零分配优化留给下一阶段。
- 超杀闪光手动改尺寸见 `docs/CHARACTER_AUTHORING.md` 与本轮答复（`KofXiSuperSparks.Start` 的 `Scale=0.85f`；格子 288×144、6×3 布局、18 帧）。
- 本地未提交的旧证据目录 `docs/mvp-e/e5/r11/` 中大量回放截图帧（约 1.1 GB）不入库，仅保留文本/JSON 记录。
- 未执行：Wing 当前窗口完整动态实测、Buster 原版完整轨迹重评、OS 物理键盘全时序矩阵、人工听感；历史 Stage 29/31 原始包归档不可恢复。
