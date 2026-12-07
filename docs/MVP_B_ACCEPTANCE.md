# MVP-B 验收状态

## 结论

MVP-B1–B5 功能已完成并通过真实窗口专项验收；MVP-A 收口的历史 542 对冻结回放已在最终构建上完整通过，详见“历史回归”节与 `MVP_A_ACCEPTANCE.md`。本轮不开启阶段 34。

最终交付物是**内部体验版**，不是公开发行版：Terry 与 Ikemen/MUGEN 素材授权未确认。

## Git 与构建指纹

- 功能提交：本次 MVP-B 收口提交（HEAD）；推送状态见最终报告。
- Debug（历史/冻结/UI）：`NewKOF.dll da322743…`、`NewKOF.BattleCore.dll 69de6e36…`
- Release（导出包）：`NewKOF.dll 41b27a81…`、`NewKOF.BattleCore.dll 64594d79…`；`NewKOF.exe 3536f30b…`、`NewKOF.pck 0712a555…`
- `project.godot 4fb6b4d7…`、`data/roster.json 5a375807…`
- 动画舞台：`data/stages/interactive-training.json cbe91926…`
- 真实采样：`hit.wav 8587d460…`、`guard.wav 883e57cb…`、`ko.wav e357376d…`、`terry-attack.wav d464f451…`
- UI 证据：`docs/mvp-b/ui-evidence.json 6d3be736…`
- 综合证据索引：`docs/mvp-b/frozen-evidence.json`
- 截图：`docs/mvp-b/screenshots/01..15`

## 功能验收

| 项 | 结果 | 证据 |
| --- | --- | --- |
| B1 练习流程 | PASS | 主菜单启用 PRACTICE；P1/DUMMY/舞台选择；无限时间；REAL HUD 显示 `TRAINING` |
| B1 假人动作 | PASS | Stand/Crouch/Jump/WalkToward/WalkAway/Manual；`TrainingAudit` 验证 WalkToward 实际产生方向输入 |
| B1 防御模式 | PASS | Never/Always/AfterFirstHit；截图 04 显示首次受击后 HP 910 并开始防御 |
| B1 回血/不结束 | PASS | `TrainingRules.PreventKnockout` + `HealthRecoveryPerFrame`；C# 测试覆盖 |
| B1 重置 | PASS | Reset State / Left-Center-Right；`[MvpTraining] reset-position=RIGHT` 截图确认 P1 68 / DUMMY 128 |
| B2 训练数据 | PASS | 方向、历史、招式、S/A/R、tick、硬直、连段、伤害；截图 01/03/05 |
| B2 碰撞框 | PASS | 训练菜单开关调用 `DebugBoxDrawer`，默认关闭 |
| B2 出招表 | PASS | 由 `FighterDefinition.Commands/Moves` 生成；截图 03 的 MOVE LIST |
| B3 设备分配/重绑 | PASS（模拟手柄） | GUID 分配、PadConfig 重绑、schema2 持久化、同步键盘 P1 + 模拟手柄 P2 |
| B3 混合对战 | PASS（模拟） | 截图 05：P1 键盘、P2 模拟手柄 Heavy Kick 命中 92 伤害 |
| B3 输入测试 | PASS | 设置 → INPUT TEST；显示设备、GUID、按钮/轴、键位 |
| B3 热插拔/断开 | 代码完成，实机未测 | GUID 重新查找、断开清空、不跨设备回退；无真实手柄 |
| B4 动画舞台 | PASS（范围记录） | Interactive Training Stage 的 attached-character AIR 1006 猫动画；首帧缩略图；AIR 循环截图 |
| B4 摄像机 | PASS | 左右边界保持角色可见；跳跃时垂直跟随；边界 clamp |
| B4 分辨率 | PASS | 960×540、1280×720、1600×900、1920×1080 预设；视口截图 960/1600 |
| B4 音频 | PASS（素材来源见限制） | 真实命中/格挡/KO/Terry 语音；ROUND/FIGHT/BGM 仍合成 |
| B4 暂停/重战/返回 | PASS | 训练菜单、RESET STATE、角色选择、主菜单；普通模式结果/再战未回归 |
| B5 内部包 | PASS（内部） | 独立目录运行；包内练习与 PvC 结算实测；源构建 PvP、3v3 均完整打到 Results；返回/退出正常 |
| C# 全量 | PASS | 1705/1705 |
| Python | PASS | 141/141（41 skipped by fixture availability） |
| 阶段 33 审计 | PASS | `audit_mode2_wave.py` exit 0 |
| 阶段 33 cancel205 | PASS | `local-mugen/mvp-b-stage33-cancel205`：2 实例/1 wave/1198 权威行 |

## 训练数据与假人证据

- `--training-audit` 输出示例：
  - `p1pos=-30 p2pos=30 p2bits=Left`（WalkToward，朝玩家）
  - `p2pos=130 p2bits=Right`（Always guard，向墙后退）
- Hit 截图：DUMMY HP 970，`COMBO 1`，`STUN 12F`，`LAST HIT 30`。
- Simulated gamepad 截图：P1 HP 908，DUMMY 使用 `STAND HEAVY KICK 245`，`TICK 12`，`COMBO 1`。
- Guard-after-first-hit 截图：DUMMY HP 910，状态显示 `GUARD AFTER FIRST HIT`。
- 训练信息只读取 `BattleState`、`FighterDefinition` 和已提交 `FrameInput`；UI 不计算伤害、连段或胜负。

## 动画舞台证据

- 舞台选择缩略图包含动画图层首帧（猫）。
- 同一静止战斗状态截取渲染帧 900 与 1000，猫区域裁剪像素差非空；完整帧差异见 `14-cat-animation-a/b.png`。
- 图层顺序：动画猫位于 stage layer 0 末尾、ZIndex -10，在背景之上、角色之下。
- 未实现：BGCtrl、Video、attached-char 逻辑/碰撞、复杂 xscale/width；不使用伪造 AIR。

## 输入设备证据

- 键盘重绑：P1 Up `W → P`，schema 2 文件持久化；重启后读回；R 恢复 `W`。
- 手柄重绑：模拟 `LeftShoulder` 写入 `p1Pad.Up`；R 恢复 `DpadUp`。
- 设备分配：设置界面按 GUID 查找；无真实设备时不回退到其他控制器。
- 模拟手柄使用 `--sim-pad --sim-pad-p2 --ui-pad/--ui-axis`；明确不是硬件兼容验收。

## 音频

- 真实采样：`common.snd 5,0` 命中、`6,0` 格挡、`20,0` KO、`Terry.snd 9,0` 语音。
- 事件身份去重仍为 `(round/bout, EventId, Type)`；真实音频不改变战斗。
- 真实采样授权未确认，仅内部体验。

## 实时与性能

- 60 FPS：`[46,47,54,60,58,60,59,58,60,60]`，末样本 60；`backlog` 全 0。
- 30 FPS：`[9,30,21,30,30,30,30,30,30,30,30,30]`，末样本 30；`backlog` 全 0。
- 首样本为启动预热；稳定段满足 60/30 合同且无逻辑帧丢弃。
- 管理路径 catch-up 上限为 10，仅影响渲染追赶；legacy 仍为 5。
- 截图抓帧可能造成一次性掉帧，实时合同使用无截图运行。

## 历史回归

- `local-mugen/mvp-a-frozen-archive` 从本机原始冻结日志/输入恢复，未用当前实现生成黄金。
- 只读归档校验：542 对 / 65,069 逻辑帧 / 538,586 权威行，Stage14–26 逐 Stage Matched。
- 最终构建完整回放：13C 323+69；Stage14–26 全部 Matched，合计 **542 对 / 65,069 逻辑帧 / 538,586 权威行**。按 Stage 独立 lane 并行执行：`local-mugen/mvp-b-final-13C.log`、`mvp-b-final-14.log` … `mvp-b-final-26.log`。
- 工具修正：`frozen_replay.py` 按归档来源选择无头退出帧：本地 `stage26-freeze` Vulkan 日志使用 `count+1` 以完成最后 MoveAudit，重建无头归档使用原始 `count`；未修改任何黄金日志/输入/断言。
- Stage33 `audit_mode2_wave.py`：exit 0（`local-mugen/mvp-b-stage33-audit-final2.log`）。
- Stage33 `cancel205` Vulkan：`local-mugen/mvp-b-stage33-cancel205-final2`，2 实例/1 wave/1198 权威行。

## 独立包验证

- 导出位置：`C:/Users/32360/Desktop/NewKOF/build/windows`（192 MB）。
- 包内资源：`NewKOF.exe`、`NewKOF.pck`、`data_NewKOF_windows_x86_64/`（含 Release DLL/CoreCLR）、第三方声明、Open Sans 许可。导出日志确认含 Terry 图集/配置、4 张地图、动画舞台 PNG/import、真实音频采样。
- 独立目录启动：复制到 `C:/Users/32360/Desktop/NewKOF-mvp-b-export-test` 后运行；练习入口加载 P1 Terry Default / DUMMY Mode 2 / Interactive Training Stage，截图 16。
- 完整流程：包内 PvC 1 回合/5 秒/HP50 → Battle → Results 正常；无导出包音频空引用。

## 未完成/明确限制

1. 无真实手柄/街机摇杆/Hitbox；只完成模拟事件和代码路径验证，不宣称实机兼容通过。
2. 动画舞台使用舞台包 attached-character AIR，不是原始 BG 多帧 AIR；BGCtrl/Video 不支持。
3. 能量/MAX/超必杀未实现；POWER 仍为 RESERVED。
4. 真实采样授权未确认，包仅内部体验；BGM/ROUND/FIGHT 仍为合成占位。
5. 练习不包含录像/回放、帧步进、伤害显示细节配置等 Ikemen 高级训练项。

## 截图索引

| 文件 | 内容 |
| --- | --- |
| `01-practice-hud.png` | 练习 HUD、无限时间、训练数据 |
| `02-training-menu.png` | 训练设置菜单（动作/防御/回血/重置/数据/碰撞框/出招表） |
| `03-training-hit.png` | 假人 WalkToward + P1 命中、伤害/连段/硬直信息 |
| `04-guard-after-first-hit.png` | AfterFirstHit：掉血后进入防御 |
| `05-sim-gamepad-hit.png` | 键盘 P1 + 模拟手柄 P2 Heavy Kick 命中 |
| `06-camera-edge.png` | 左边界相机 clamp |
| `07-camera-jump.png` | 跳跃时垂直跟随 |
| `08-cpu-results.png` | PvC 结算/再战 |
| `09-team-hud.png` | 3v3 队伍 HUD（修复名字/状态重叠） |
| `10-settings.png` | 设备/死区/窗口/键位设置 |
| `11-input-test.png` | 输入测试界面 |
| `12-resolution-960x540.png` | 960×540 视口缩放 |
| `13-resolution-1600x900.png` | 1600×900 视口缩放 |
| `14-cat-animation-a/b.png` | 同一静止战斗的动画图层两帧 |
| `15-move-list.png` | 当前角色/模式真实出招表 |
| `16-exported-practice.png` | 独立导出包中的练习战斗 |
| `17-pvp-results.png` | PvP 完整比赛结算 |
| `18-team-results.png` | 3v3 完整比赛结算 |

## 推送状态

- 本轮门禁全部通过；本地 main 在功能/证据提交 `a6acffb`（其后仅追加本说明），领先 `origin/main` 5 个提交。
- 2026-12-07 两次 `git push origin main` 均因本机 Git credential helper/网络未返回而中止；未 force push、未改写历史。候选保持本地，阻塞原因为推送认证/网络环境，不是门禁失败。
