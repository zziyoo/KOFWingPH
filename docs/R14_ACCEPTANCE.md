# R14 验收记录 — 通用战斗 AI 优化

日期：2026-12-16  
基线提交：`dbfcbd500688b089e46e9409e790d6f2dd0d654f`  
路线调整：取消 EX 技/EX 机制开发计划；独立角色编辑器由其他开发者负责，本工程只维护角色数据接口、正式加载器与接口文档；不另建 MVP 工程或重复游戏副本。

## 1. 代码改动

| 区域 | 文件 | 内容 |
| --- | --- | --- |
| 数据驱动招式目录 | `core/BattleCore/AI/AiMoveCatalog.cs` | 从 `FighterDefinition` 派生：指令计划（支持/姿态/空中/主按帧）、能量与 MAX 资格、同类型道具上限、起手/总帧数、伤害估计、硬直/击飞/倒地、无敌、投技范围、取消目标；按定义缓存，不构造第二套角色模型 |
| 通用决策/合法性 | `core/BattleCore/AI/AiController.cs` | 输入型策略重写：终局/暂停/抓取/受击保护；观测延迟与反应延迟；资源/距离/身体距离/MAX/道具门禁；几何命中与道具到达估计；风险评分与两槽重复阻尼；取消连段预测窗口与确认判定；防御（站/蹲按高度、飞行道具 ETA）、走/跑/急退/无敌闪避/跳入空中攻击；不修改任何战斗状态或规则 |
| 难度/战术 | `core/BattleCore/AI/AiDifficultyProfile.cs` | 新增 `ResourceDiscipline`（Easy 150 / Normal 400 / Hard 650 / Expert 850）与 `ComboSkill`（180/420/680/880）；只影响评分/失误/连招执行，不改角色数值 |
| 快照记忆 | `core/BattleCore/AI/AiPolicyState.cs` | 格式版本 2；增加 `RecentMoveId`、`GuardLow`、`NextCancelFrame`、`ComboDepth`、`RetreatStreak` 并纳入 `ContentEquals`，同状态同种子可确定性重演 |
| 角色接口 | `core/BattleCore/Combat/AiHints.cs`、`FighterDefinition.cs`、`Data/FighterDataDtos.cs`、`Data/FighterDataLoader.cs`、`Authoring/FighterAuthoringView.cs` | `schemaVersion: 2` 根级可选 `ai` 提示严格校验（未知字段/moveId/情境/越界值/v1 使用均拒绝）；`FighterAuthoringView.AiHints` 暴露归一化结果；缺省自动推导 |
| 测试 | `tests/BattleCore.Tests/AiGeneralTests.cs` | 新增 15 项：AI 提示正反例与 FieldPath、只读视图、气量不足超杀不缓冲、满气超杀正例、MAX 门禁正反例、左右朝向相对指令、空挥不取消/命中确认取消、暂停清空行动、提示权重/禁用主动使用 |
| 审计工具 | `tools/AiAudit/` | 无 Godot 依赖的 Release 审计器：60 场匹配（Kai/Terry 镜像×4 难度×3 战术×2 种子、交叉、模式 2）+ 29 场满气/合成角色场景；输出命中、空挥、无效指令、资源、连招与性能分配 |

## 2. P0 合法性与公平性

- **资源不足超杀**：旧控制器只比较伤害/帧数，不检查 `PowerCost`/`PowerCostInMaxMode`/`RequiresMaxMode`；超杀指令被正常识别并缓冲但无法发动，造成烧输入。新策略先按当前气量与 MAX 状态计算实际消耗，不足则不产生该候选；`MaxMode` 激活另需足够气且未处于 MAX。审计：合成/满气场景不足气超杀尝试 **957 → 0**；新增正反例单测通过。
- **当前状态/距离/道具/MAX**：`AllowedFrom` 以 press 帧姿态匹配（蹲姿-only 无方向指令自动补 `Down` 保持）；`CanStartAtDistance` 使用观测中心距与按权威公式计算的对方身体距离；检查 `RequiresNoActiveProjectiles` 和每种 `ProjectileTypeId` 的 `MaxAlive`；`RequiresMaxMode`/`RequiresNoMaxMode`/`MaxMode` 全部前置过滤。
- **无效指令/空挥/发呆/持续后退**：攻击仅在几何（攻击框×对方 Hurtbox，含位移/空中运动前冲估计）或道具射程/寿命可达时入选；按命中/防风险评分；重复同招两次以上递进惩罚；撤退受 `RetreatStreak < 2` 与后墙位置约束，前/后墙检查；远距离按概率强制接近，跑步只按有界 10 帧以上窗口执行后停下决策。审计：匹配套件无效指令 **126.5 → 14.1‰**（782→67 次/6180→4744 次决策），空挥率 **47.7% → 26.0%**。
- **换边**：所有指令计划保存相对方向，每帧由 `AiCommandPlanner.ToInput(step, 当前 Facing)` 换算；新增左右朝向运动指令测试。
- **终局/硬直/暂停**：检查 `Round.Phase`、双方血量、`RoundOutro.IsActive`；`ScriptedPause.IsActive` 与 `SuperPause.Frozen(seat)` 清空计划并返回 `None`；受击硬直/击倒/起身/落地不启动动作，取消仅在 `Active/Recovery` 且非 Hitstop；抓取分支保留原拆投时序。
- **公平性**：对手状态/位置/飞行道具威胁全部取自 `ObservationDelayFrames` 之前的已提交快照（至少 1 帧延迟）+ `ReactionDelayFrames`；不读取真人输入缓冲；不预知未来命中结果（取消确认只读取已结算的 `HitConfirmFrame`/`BlockConfirmFrame`）。

## 3. P1–P4 实现摘要

- **招式评价**：伤害估计优先固定伤害，否则按角色 `damageRules` 还原 `DynamicAttackDamage`（多段按首段+其余分数的保守估计）；评分包含距离/实际范围、起手、总帧与收招风险、实际伤害、命中硬直/击飞/倒地、格挡后风险、位移与无敌、飞行道具（timeline 局部框或速度×寿命）、投技范围与目标状态、能量/MAX/残血/时间、可取消后续及连段优先级。未针对任何现有角色写死决策路径；新增合成 `SynthRush` / `SynthZoner` 验证通用性。
- **移动/防御/立回**：优先距离按角色提示覆盖或四档难度默认再叠加战术；走位/双击奔跑/双击急退/无敌闪避招/远中距离跳入接空中攻击；站防/蹲防按攻击高度（Low→蹲防，High/Mid→站防，空中仅背防）；飞行道具按位置/速度/ETA≤70 帧才视为威胁；对空由几何与空中招式加权；对手 `Recovery` 时按剩余帧要求可及时命中的惩罚招并优先 `Punish`；近身拆投与投技威胁沿用原逻辑；禁止无意义远程互射（远距离强制接近 + 道具同类型上限）。
- **连招/取消**：`TryPlanCancel` 枚举来源招式的 `CancelDefinition`，按计划按钮帧和招式阶段时间线预测 `(阶段, 有效经过帧)`，调用正式 `ConfirmSatisfied`；仅 `RequiresHitConfirm` 在命中确认后才继续，空挥不会触发依赖命中的取消；`AllowWhiff` 分支限制自取消与 6 层深度；目标再走资源/距离/MAX/道具门禁；按 `ComboSkill` 概率执行，超必杀只在命中确认（或非超杀）时作为连段目标；全程只输出普通指令，由状态机结算取消，不直接改角色状态。
- **难度/战术**：四档难度体现在观察延迟、反应延迟、决策间隔、防御/攻击/投技/拆投/惩罚概率、失误率、冷却，以及新增资源纪律与连招能力；均衡/进攻/防御只改倾向参数与评分偏好，不改伤害、速度、能量收益或无敌时间。

## 4. 优化前后数据（Release 审计，同种子同场景）

审计文件：`docs/r14/ai-audit-baseline.json`、`docs/r14/ai-audit-new.json`；指标口径：有效命中=`Hit/ProjectileHit/ThrowHit`；空挥=已发动攻击动作中未产生命中/防住联系的比例；无效指令=新攻击指令在计划窗口+4 帧内未发动且不是被受击/回合结束打断；连招完成率=进入 `Combo` 的取消计划中随后 90 帧内产生命中的比例；多段连段占比=权威 `Combo.Count` 从 1 进入 ≥2 的命中序列/全部命中序列。

### 4.1 匹配套件（60 场 × 15 秒，Kai/Terry 镜像 + 交叉 + 模式 2，4 难度 × 3 战术 × 2 种子）

| 指标 | 优化前 | 优化后 |
| --- | ---: | ---: |
| 统计帧数 | 268,884 | 244,092 |
| KO 结束场景比例 | 26.7% | 38.3% |
| 有效命中 / 千帧 | 9.76 | 14.67 |
| 空挥率 | 47.7% | 26.0% |
| 无效指令（次） | 782 | 67 |
| 无效指令 / 千次决策 | 126.5‰ | 14.1‰ |
| 连招取消尝试（落地） | 0 | 316（291） |
| 连招完成率 | — | 92.1% |
| 多段连段占比 | 6.8% | 30.3% |
| 总伤害 | 135,699 | 174,165 |
| 运行耗时（ms/千帧，双 AI） | 16.44 | 18.87 |
| 分配（KB/千帧） | 9.315 | 9.316 |

### 4.2 满气与合成角色套件（29 场；Terry 满气 1000/3000、SynthRush/SynthZoner 全 12 配置、交叉）

| 指标 | 优化前 | 优化后 |
| --- | ---: | ---: |
| 统计帧数 | 37,200 | 29,317 |
| KO 场景 | 0 / 29 | 17 / 29 |
| 不足气超杀尝试 | 957 | 0 |
| 超杀发动（命中/被防） | 102（71/2） | 99（68/11） |
| 超杀未命中/被防比例 | 30.4% | 31.3% |
| MAX 激活 | 0 | 4 |
| 无效指令（次 / 千次决策） | 1012 / 660.6‰ | 10 / 7.5‰ |
| 空挥率 | 52.8% | 30.8% |
| 连招取消尝试（落地） | 0 | 99（85） |
| 连招完成率 | — | 85.9% |
| 有效命中 / 千帧 | 6.45 | 28.72 |

- 重跑同一套件（相同种子/配置）所有计数、帧数与结果逐项一致（仅耗时/分配字节不参与比较），验证确定性。
- 说明：匹配套件 15 秒回合内双方通常达不到 1000 气，故超杀/MAX 的合法性与资源浪费由满气/合成套件与新增单测覆盖；其中超杀被防/挥空比例为 31.3%（99 次发动中 31 次），属于正常对战风险，未出现资源不足强发。

## 5. 性能与回归

- 优化后全量 C#：**3550/3550 通过**（原 3535 + 新增 `AiGeneralTests` 15，0 跳过）；Python：**141/141 通过**（0 跳过，`NEWKOF_TERRY_AUDIT` 全量语料）。
- 正式包 `build/windows`（由 `build/windows-r14-staging` 提升，回退包 `build/windows-rollback`）：
  - 四文件指纹：EXE `3536f30b…`、PCK `44f5a847…`、`NewKOF.dll` `430d74f1…`、`NewKOF.BattleCore.dll` `4115e03a…`，联合指纹 `11109605e8c497090bf07a992231c68d47f8d8d079e50d592dc11161d5419b38`。
  - R13 性能检查（PvP，不启用 AI）：`first-60` 首次进战 101.7 ms（复验 85.3 ms）、`first-high` 88.0 ms、`reenter-60` 110.2 ms；首 90 帧最大帧间隔 16.9 / 6.7 ms，全部 `exit=0`、逻辑积压 0、无探针卡顿、用户设置哈希不变；`fingerprintConsistent=true`、`userProfileUnchanged=true`。
  - 包内模式冒烟：CPU（`--ui-auto-start=cpu`）进战 85.5 ms、推进 logic 268，3v3（`--ui-auto-start=team`）进战 85.8 ms、推进 logic 810；两者 0 积压、0 脚本错误。记录 `docs/r14/mode-smoke.json`。
- AI 决策自身开销（审计，Release）：新增约 0.0024 ms/逻辑帧（16.44→18.87 ms/千帧），内存分配 9.315→9.316 KB/千帧，无显著回退；索引按 `FighterDefinition` 缓存，未出现逐帧解析/GC 峰值异常。
- 本轮未修改 `BattleSimulation`、`BattleState`、`FighterState` 或正式角色数据；StateVersion 保持 27，角色 `schemaVersion` 保持 2。

## 6. 交付与遗留

- 文档：`docs/CHARACTER_AUTHORING.md`（新增 2.2 可选 AI 提示字段/校验/视图说明；明确外部编辑器按 schemaVersion 2 对接，本工程不做编辑器 UI）、`docs/PROGRESS.md`、`docs/AGENT_HANDOFF.md`、`docs/ARCHITECTURE.md` 顶部横幅与 R14 记录。
- 正式包：`build/windows`；回退：`build/windows-rollback`（R13 正式包）。
- 数据与审计：`docs/r14/ai-audit-baseline.json`、`docs/r14/ai-audit-new.json`、`docs/r14/mode-smoke.json`、`docs/r14/perf-first-entry.json`；审计工具 `tools/AiAudit/`。
- 遗留：匹配套件中仍有 1.4% 新决策因观测延迟期间对手移动/距离变化未在预期帧发动（非非法状态或资源违规）；15 秒回合通常无足够气量自然施放超杀，超杀/MAX 验证以满气审计与专项单测为准；可选 `ai` 提示暂无正式角色启用（全部走自动推导）。
- 提交与推送：代码/测试/文档首提交 `73580ea`；本文件补记提交随后推送到 `origin/main`。远端 `main` 以推送后 `git ls-remote` 结果为准；正式包 `build/windows` 与首提交源码一致（本文件补记不改二进制）。
