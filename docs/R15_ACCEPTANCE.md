# R15 练习模式与通用出招表验收记录（2026-12-16）

基线：`9b9e8623b28d094316e9dd6e0bc9245590956b11`（R14）。本轮直接在现有主工程开发；不新增 EX 机制，不制作独立角色编辑器 UI，不建立第二套角色格式。

## 1. P0 练习模式

- **假人动作**：保留站立、下蹲、跳跃、靠近/远离、投技/压制/奔跑/急退/各类跳跃/近身攻击、手动控制；新增 `DummyStance.Ai`，由 R14 `AiController` 经 `TrainingDummyAiDriver` 走正常 `InputBits` 驱动假人（观察/反应延迟、资源/距离/取消规则与正式 AI 相同，不改写角色状态）。
- **假人防御**：`DummyGuard` 为 `Never` / `Always`（站立防御）/ `Crouch`（蹲下防御）/ `AfterFirstHit`（首次受击后防御）/ `Smart`（智能防御：按对手当前招式/飞行道具的 `Low` 高度选择站防或蹲防，只读已提交状态）。
- **资源与重置**：保留生命回复、P1/P2 能量设定、恢复/重置能量、无限能量、训练项目、位置/状态重置；新增能量回复（每帧 0/1/2/4/8）设置并接入 `TrainingRules.PowerRecoveryPerFrame`。
- **重置直接恢复练习**：暂停菜单与训练设置中的重置位置/重置状态/训练项目改为直接恢复逻辑推进（不重播开场/READY、不停留暂停）；重置时停止录制/回放并回卷播放游标，保留已录片段；重新进入练习/换角色创建新的 `TrainingDirector` 清空录制。
- **练习与正式对战隔离**：所有训练设置仅通过 `TrainingRules`/`TrainingDirector`/`TrainingInputSource` 进入练习场景；正式对战不传 `TrainingRules`，新增 `TrainingRulesAndSettings_DoNotAffectStandardBattlePath` 验证。
- 连续进入练习（`--ui-training-cycles=2`）与暂停重置（`--ui-training-reset`）在导出包中均无残留暂停。

## 2. P1 假人录制与回放

- `core/BattleCore/Training/DummyRecording.cs`：`DummyRecorder` 按逻辑帧记录假人实际生效的 `InputBits`，逐帧保存原始世界方向与相对方向（含按住时长、组合键）。
- **方向口径**：`Relative` 默认按录制时假人朝向归一化，换边后按当前朝向还原（前/后保持相对含义）；`World` 始终重放物理左右。回放结果仍交给现有输入/指令识别/取消/资源体系，不新建战斗判定。
- 支持单次回放、循环回放、停止回放、清除、重新录制；单段上限 3600 逻辑帧（60 秒），满后自动停止并保留片段。
- 入口：训练设置新增“假人录制 / 单次回放 / 循环回放 / 录制方向 / 清除录制”行；练习中 `F7` 开始/停止录制、`F8` 单次回放、`F9` 循环回放/停止（`F6` 仍为训练数据显示）。
- 录制/回放确定性、按住/组合键、换边镜像、世界方向、循环/单次/停止/清空/重录、帧上限由 `R15TrainingTests` 覆盖；导出包中 `record-playback` 用例实测录制 130 帧并循环回放/停止成功。

## 3. P2 动态出招表

- 新增 `core/BattleCore/Authoring/MoveListBuilder.cs`，直接读取 `FighterDefinition`；`GameRoot.Screens.BuildMoveList` 重写并替换旧 `AddMoveLines`。
- **分类**：`普通技`、`特殊技`、`必杀技`、`超必杀技`、`投技`、`派生招式`、`爆气状态相关招式`。按玩家最终口径：**不列基础移动/通用操作**（行走、跳跃、防御、拆投、奔跑、急退）；**保留拳脚与 AB/CD 组合键招式**并显示帧数（如紧急回避、吹飞攻击）；`FollowUp` 只列在派生分类，不重复出现在独立指令中。
- **去重与条件**：同 `commandId` + `allowedFrom` + 分类的近距离/远距离变体合并（如 Terry 站立轻拳 200/205）；普通版与 `requiresMaxMode` 强化版同指令合并，显示“爆气中强化：…”、消耗/结束爆气条件；指令别名合并按钮显示（如 `↓↘→↓↘→A/C`）。
- **名称**：招式 JSON 可选 `displayName`（仅 `schemaVersion: 2`，1..80 字符）→ 本地化 `move.<moveId>` → `FallbackName`（去角色前缀/尾数字、驼峰拆词）；`FighterAuthoringView.AuthoringMove.DisplayName` 暴露。补齐 Terry 防御取消回避等缺失本地化名。
- **术语**：中文界面通用术语 `MAX`→“爆气”、`MAX 状态`→“爆气状态”（含训练 HUD、条件、分类、MAX 条文本）；招式名称如“MAX 能量喷泉”“MAX 狼獾冲击”等保留原 `MAX` 名称。
- **帧数说明**：出招表与训练面板改为逐项显示“起手 X / 有效 Y / 收招 Z 帧”。起手=发动到攻击判定出现前的准备帧；有效=攻击判定存在的帧；收招=判定结束到恢复可行动的帧。
- P1/P2 独立维护分类与滚动位置，Enter/确认切换查看席位，←/→ 切换分类，↑/↓ 翻页；滚动偏移限制在真实条目数内（`max = max(0, 条目数 - 8)`），列表末尾不再产生空白页。界面截图与滚动上限在导出包中验证。

## 4. P3 训练数据与判定显示

- 新增 `TrainingStatsTracker` 消费每帧 `PresentationFrame`：累计/单次/连段伤害、能量消耗与获得、命中/被防/空挥/取消/被打断结果。
- **实际帧优势**：命中帧优势与防御帧优势由接触后双方实际恢复到可行动（Standing/Crouching）的逻辑帧差计算（`defenderReadyFrame - attackerReadyFrame`，正数=攻击方先恢复），不使用静态起手/收招相减；被取消/超时/新动作会放弃旧接触。
- 训练面板显示当前动作/阶段/有效经过帧/起手-有效-收招/阶段剩余、移动与跳跃信息、硬直、连击、输入与历史、结果、命中/防御帧优势、伤害与伤害修正（攻×防倍率）、能量与爆气剩余时间、位置与体力。
- `F6` 或训练菜单开关训练数据；关闭时不构建面板文本/不更新；关闭碰撞框时 `DebugBoxDrawer.Refresh` 直接跳过重绘。

## 5. P4 菜单与体验

- 练习模式选人：P1 确认自己后方向/确认自动转到假人席位，双方确认后进入选图；选人界面新增一行提示。`training-cycles` 导出包用例仅用 P1 拳脚确认双方并成功重复进入。
- 输入测试：设备标题改用实际键位/手柄标签；仅 Esc/未与战斗键冲突的菜单返回可退出；导出包 `input-test-exit` 用例验证按 `J` 不退出、Esc 返回设置。
- 中文界面清理残留英文：训练 HUD 标签、READY/FIGHT、REVERSAL/CLASH、标题副标与角色名、出招表缺失名称等均本地化。
- 训练设置 23 行采用 14 行可视窗口自动滚动（含行号与上下滚动标记）；出招表固定 8 行两列布局；960×540、1280×720、1600×900 导出包截图与冒烟通过。

## 6. 测试与验收

- **C# 全量**：3566/3566 通过（原 3550 + 新增 `R15TrainingTests` 16 项，0 跳过；`dotnet test tests/BattleCore.Tests/BattleCore.Tests.csproj -c Debug`）。
- **Python**：141/141 通过（0 跳过，`NEWKOF_TERRY_AUDIT` 全量语料）。
- **R14 AI 回归**：`tools/AiAudit --suite core` 与 R14 存档 `docs/r14/ai-audit-new.json` 除耗时/分配外逐项一致（60 场景、244,092 帧、KO 23、无效指令 67、不足气超杀 0、连招 316/291 等）。
- **导出包练习验收**：`tools/Stage31Validation/r15_practice_check.py` 在最终 `build/windows` 上 16/16 `verified`（training-basic、training-menu、reset-position、reset-state、training-reset-auto、training-cycles、record-playback、dummy-ai、guard-smart/crouch/never/always、move-list、input-test-exit、resolution-960x540/1600x900），用户 `settings.json`/`input_bindings.json` 前后哈希不变；`--bindings-selftest` failures=0。截图与 `summary.json` 位于 `build/r15-final-package-check/`。
- **守卫实测**（导出包，P1 蹲重脚 Low 攻击、假人角落）：`Smart`/`Crouch` 触发 `outcome0=Block` 且假人满血；`Never`/`Always`（站防）被低攻击命中；`Always` 命中时记录 `hitAdv0=56`，格挡时记录 `blockAdv0=-12`，来自实际恢复帧。
- **R13 性能回归**（同一包指纹 `5c3504d9…`）：staging 三场景 `first-60` 85.6 ms / `reenter-60` 99.4 ms / `first-high` 90.5 ms，首 90 帧最大 18.1 / 16.9 / 7.0 ms，逻辑积压 0、超阈值卡顿 0、用户设置不变。提升到 `build/windows` 后冷启动若干次受磁盘/安全扫描影响出现 197–308 ms 的首进波动，热缓存复测 `first-60` 86.2 ms、首 90 帧最大 16.7 ms、FPS 56→60、积压 0、卡顿 0、`fingerprintConsistent=true`。
- 修正 R14 验收文档笔误：超杀被防/挥空比例由“约 3%”改为 **31.3%**（99 次中 31 次）。

## 7. 正式包与回退

- 正式包 `build/windows`：
  - `NewKOF.exe` `3536f30bd2c88886202bbc2d5b487d808d97b9f3d2c05434f357709c18ec234b`
  - `NewKOF.pck` `2abd1addf2758b2f36a15c152a1fbacf306f9fcefa473c800b05991a8ccd5342`
  - `NewKOF.dll` `882073b62db35fd52b60f1846af71a417a7e6107a53033dfb377fdb2466fb054`
  - `NewKOF.BattleCore.dll` `fe317e106ca5c665a07361d30eb64b5d88f4820816adbe4b0efe7d6f2afe20bc`
  - 联合指纹 `5c3504d93ce616a7ea35ba851f752c414a4e6499618537f1dde8b698e416f23e`
- 回退包 `build/windows-rollback`：上一轮 R14 正式包（PCK `44f5a847…`）。

## 8. 提交与推送

- 代码/测试/文档首提交 `ca066b4`；本文件补记提交随后推送到 `origin/main`。远端以推送后 `git ls-remote` 为准；`build/windows` 与本轮源码一致（本文件补记不改二进制）。

## 9. 遗留与说明

- `first-60` 在移动包后首次运行存在冷启动波动（197–308 ms、首秒 FPS 40–48），随后热运行稳定在 86 ms / 56→60 FPS；逻辑积压始终为 0。
- 录制上限 3600 逻辑帧（60 秒）；超出自动停止。
- 出招表条件详情最多显示两行，极端多的同时条件可能被截断；当前全部角色均完整显示。
- 训练模式默认假人 AI 使用 Normal/Balanced，可在训练设置中调整难度与倾向。
