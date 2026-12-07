# MVP-A 验收状态

## 结论

MVP-A1–A8 功能已完成，2026-12-06 首版封版；2026-12-07 完成收口：恢复只读归档，并在最终构建上跑通完整 542 对历史冻结回放。原“归档缺失未重跑”限制已解除；最终指纹与证据见下。

正常入口为 `res://scenes/Boot.tscn`：无研究参数时自动进入 `Game.tscn`；带 `--shot/--p1-fighter-file/...` 等历史研究参数时自动进入 `Battle.tscn` 并禁止启动游戏外壳，阶段 14–26 冻结工具无需修改调用方式。

## 2026-12-07 MVP-A 收口

- 缺失的原始 `D:/NewKOF-stage26-*` 归档已由本机原始冻结日志/输入重建为只读 `local-mugen/mvp-a-frozen-archive`；归档只读校验覆盖 13C 与 542 对，未用当前实现重新生成黄金。
- 最终构建 `NewKOF.dll da322743…` / `BattleCore.dll 69de6e36…` 上完成 **542 对 / 65,069 帧 / 538,586 行** 历史回放（Stage14–26 全部 Matched；13C 323+69）。Stage 独立 lane 证据见 `local-mugen/mvp-b-final-*.log`。
- 冻结工具只按归档来源修正无头退出帧（本地 Vulkan 日志 `count+1`，重建 headless 归档 `count`），黄金日志/输入/断言未改。
- 共享内核源码差异仅有：`TrainingRules` opt-in（正常战斗传 null）、`MatchSession`/`BattleSimulation` 可选训练参数、presentation `visualId`、可选 stageFactory。Step 的伤害/硬直/碰撞/取消/KO/计时路径在 null 路径未改；完整 542 对是直接证据。
- MVP-B 已启用 PRACTICE，并补齐 4 张地图、动画 AIR、真实命中/格挡/KO/语音采样、键盘/手柄 GUID 分配与输入测试；详见 `MVP_B_ACCEPTANCE.md`。

## Git 与构建指纹

- 代码提交：MVP-A 实现 `704636b`；MVP-B 收口提交见 `MVP_B_ACCEPTANCE.md`。

## 构建与资源指纹

- Debug（MVP-A 时点）：`NewKOF.dll c370e588…`、`NewKOF.BattleCore.dll cfb06332…`；MVP-B 收口最终 Debug 为 `da322743…` / `69de6e36…`
- Release（MVP-B 收口导出包）：`NewKOF.dll 41b27a81…`、`NewKOF.BattleCore.dll 64594d79…`
- `project.godot 4fb6b4d7…`、`data/roster.json 5a375807…`
- Windows 包：`build/windows/NewKOF.exe 3536f30b…`（105 MB）、`NewKOF.pck 0712a555…`（9.1 MB）、`data_NewKOF_windows_x86_64/`；总 192 MB。
- UI 证据索引：`docs/mvp-a/ui-evidence.json 8355ed30…`；截图 `docs/mvp-a/screenshots/01-title…13-key-config`。

## 门禁表

| 项 | 结果 | 证据 |
| --- | --- | --- |
| A1 主菜单/模式选择 | PASS | 标题、主菜单截图；PvP/PvC/3v3/设置/退出；练习显示 NOT AVAILABLE；方向/确认/返回/重复导航 |
| A2 正式选人 | PASS | `RosterDatabase` 读取 roster；P1/P2 独立选择/READY/取消；镜像允许；P2 蓝色区分；CPU 自动选择；3v3 重复槽位明确 |
| A3 HUD/回合演出 | PASS | 生命条+延迟伤害条、头像/名称、计时、胜场菱形、连击、REVERSAL/CLASH、3v3 队员状态、ROUND/FIGHT/KO/TIME OVER/WIN/DRAW、暂停/重开/返回；POWER/MAX 仅 RESERVED 占位 |
| A4 地图导入 | PASS（范围记录） | `import_stage.py` 解析 DEF/SFFv2/AIR action；3 张地图（KFM/Stage1/HD）含多层、tile、parallax、addalpha；BGCtrl/Video/高级视差显式记录为 unsupported |
| A5 摄像机/舞台 | PASS | Camera2D(zoom 4)、水平中点跟随/边界 clamp、垂直最高角色、背景层视差、CanvasLayer 隔离 HUD；行走跟随截图 07；非托管路径不启用相机 |
| A6 键位/设备 | PASS（键盘实机；手柄未实机） | P1/P2 独立+菜单键、监听重绑、冲突拒绝、R 恢复、跨进程 P→W 持久化；手柄按钮/左摇杆/菜单 A/B/Start 统一映射，但无外设验收 |
| A7 音频 | PASS（占位音源） | Master/BGM/SFX 总线、菜单/命中/格挡/ROUND/FIGHT/KO/BGM、事件身份去重、退出释放；ROUND/FIGHT/KO 为合成提示音 |
| A8 完整流程/发布包 | PASS | `ui_smoke` 六个界面顺序、CPU 结果、3v3 两项；实时 60/30 backlog 0；导出的独立目录成功启动标题→选人→选图→VS→战斗（截图确认角色/地图资源来自包内） |
| C# 全量 | PASS | 1701/1701 |
| Python 导入器 | PASS | 141/141（0 跳过；`NEWKOF_TERRY_AUDIT=.`） |
| 阶段 33 审计 | PASS | `audit_mode2_wave.py` exit 0 |
| 阶段 33 Vulkan 定向 | PASS | `local-mugen/mvp-a-stage33-cancel205`：cancel205 2 实例/1 wave/1198 权威行，sprite+plain |
| 历史冻结 14–26 | PASS（2026-12-07 收口） | 542 对 / 65,069 帧 / 538,586 行；Stage14–26 全部 Matched |

## UI/输入/实时证据

`tools/MvpAValidation/ui_smoke.py`（真实 Vulkan 窗口，Dummy 音频以隔离设备噪声）：

- `flow`：Title→MainMenu→CharacterSelect→StageSelect→Versus→Battle，6 张 1280x720 截图（≥9k 颜色）。
- `cpu-results`：PvC 30 秒/1 胜制，Title→…→Battle→Results，KO 与结算截图。
- `team`：Title→MainMenu→TeamSelect→StageSelect→Versus→Battle，队伍 HUD 截图。
- `keyBindings`：P1 Up 重绑 P，退出进程后仍为 P；R 恢复 W。
- `realtime`：
  - 60 FPS：样本 `[37, 60, 60, 60, 60, 60, 60, 60]`，最后样本 60 ≥ 55，backlog 全 0；
  - 30 FPS：样本 `[23, 30, 30, 30, 30, 30, 30]`，最后 30 ≥ 25，backlog 全 0。
  - 首样本为启动预热，验收取稳定后的合同样本（与阶段 33 Stage31 合同一致）。

## 历史冻结回放（Stage 14–26）

- 原始外部归档 `D:/NewKOF-stage26-*` 已不在本机；本轮从 `local-mugen/stage26-freeze` 与 `stage33-frozen-542-r7/references.json` 的**原始日志/输入**重建只读归档布局（`local-mugen/mvp-a-frozen-archive`，end.png 仅作存在检查，不参与权威比较）。未修改任何黄金日志或输入。
- 14–18 使用归档 Vulkan 参数；19–26 的归档为 headless 参数，按工具要求补齐渲染参数后以 `--headless-authority` 重放。
- 最终构建已跑通的子集：
  - Stage14 `local-mugen/mvp-a-frozen-vis14`：8 对 / 640 帧 / 2,560 行，sprite+plain，Matched。
  - Stage19 `local-mugen/mvp-a-frozen-test19`：10 对 / 1,207 帧 / 11,812 行，sprite+plain，Matched。
- **2026-12-07 收口**：完整 19–26 与 14–18 已在最终构建全部跑通；此前的“未跑完”记录保留为历史，不再是当前限制。
- 兼容性判断：本轮共享内核改动只有 `TeamMatchSession` 可选 stageFactory（不传时零行为变化）与 presentation `visualId`；战斗规则、输入解释、伤害/碰撞/取消路径未改。阶段 33 锁定构建的完整冻结证据（542 对/65,069 帧/538,586 行）仍作为战斗基线保留；最终构建另有 Stage33 `cancel205` 1198 行 Vulkan 定向通过。

## Windows 独立运行包

- 生成位置：`C:/Users/32360/Desktop/NewKOF/build/windows`（MVP-B 最终 192 MB）。
- 内容：`NewKOF.exe`、`NewKOF.pck`、`data_NewKOF_windows_x86_64/`（含 `NewKOF.dll`、`NewKOF.runtimeconfig.json`、CoreCLR）、`THIRD_PARTY_NOTICES.txt`、`OPEN_SANS_LICENSE.txt`、`README.txt`。
- 导出模板：`%APPDATA%/Godot/export_templates/4.7.2.stable.mono`（官方 `mono_export_templates.tpz`，1,202,598,411 字节）。
- 独立目录测试：复制到 `C:/Users/32360/Desktop/NewKOF-export-test` 后直接运行 `NewKOF.exe`，标题/选人/选图/VS/战斗完整加载；战斗截图确认 Terry 图集与 KMF 地图来自包内，不依赖 `local-mugen` 或开发项目绝对路径。
- 正常启动不需要参数；`--ui-*` 仅用于验收驱动，不是玩家流程。
- 包只含 `data/characters`（本地打包的 Terry 图集/配置），通过排除过滤器未打包 `local-mugen`、`tests`、`tools`、`docs`、`data/imported-characters`。

## 截图索引

| 文件 | 内容 |
| --- | --- |
| `01-title.png` | 标题画面 |
| `02-main-menu.png` | 主菜单 |
| `03-character-select.png` | 双席选人/镜像/CPU 提示 |
| `04-stage-select.png` | 3 张导入地图 |
| `05-versus.png` | VS |
| `06-battle-round.png` | ROUND 演出 |
| `07-battle-hud-camera.png` | 正式 HUD + 相机跟随/视差 |
| `08-pause.png` | 暂停菜单 |
| `09-results.png` | 结算/再战 |
| `10-team-select.png` | 3v3 选队 |
| `11-team-hud.png` | 3v3 队伍 HUD |
| `12-settings.png` | 设置 |
| `13-key-config.png` | 键位设置（跨进程持久化） |
| `14-exported-battle.png` | 独立导出包实际战斗（包内 Terry/KMF 资源） |

## 已知限制

- 角色库只有 Terry 默认/模式 2 两套真实战斗配置；3v3 允许重复槽位，未制作无战斗能力假角色。
- MVP-A 时点练习模式为占位；现已由 MVP-B1 正式练习模式取代。
- MVP-A 时点随包 3 张地图无动画；MVP-B 新增 Interactive Training Stage 的真实 attached-character AIR 图层。BGCtrl/Video/EnvShake/EnvColor/Zoom/高级 parallax 仍不支持。
- 无真实手柄/Hitbox 外设；MVP-B 只完成 GUID 分配、重绑、热插拔代码与模拟事件，未宣称实机兼容。
- 能量槽/MAX 仅有 HUD RESERVED 文案，未建立权威能量系统。
- BGM/ROUND/FIGHT 仍为合成占位；MVP-B 已将命中/格挡/KO/Terry 语音替换为本地真实采样（授权未确认）。
- Terry/KOF 素材授权未确认，Windows 包为内部测试包，不得公开分发。
