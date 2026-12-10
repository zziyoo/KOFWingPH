# NewKOF MVP-D 最终报告

日期：2026-12-09
范围：D0 收口、D5 投技、D6 防御取消、D7 练习模式、D8 MAX/超必杀研究、D9 全量回归、D10 导出。
未开启 MVP-E，未恢复阶段 34。

## 1. 结论

| 阶段 | 结果 |
| --- | --- |
| D0 收口 | PASS（空中 20/20、AB 7/7、跳跃 9/9、快捷键 7/7、地图 20/20） |
| D5 Terry 普通投技 | PASS（800/805 动态契约、时间线、拆投、KO/快照、Vulkan 实机） |
| D6 防御取消 AB/CD | PASS（700/710/255、1000 气原子消费、不足拒绝） |
| D7 练习模式 | PASS（双方能量/无限/恢复/重置、投技/拆投/防御取消训练） |
| D8 MAX/超必杀研究 | 完成（只写入 `docs/MVP_E_DEPENDENCIES.md`，未实现） |
| D9 全量回归 | PASS（锁 Debug 构建，见 §3） |
| D10 导出/备份 | 包与独立运行 PASS；Git bundle 完整；Patch2 最终提交已推送 `origin/main` |

## 2. 关键实现

- D5：数据驱动 `ThrowTimeline`（捕获 tick、逐段 Bind、定时伤害、`time < 9` 拆投、
  击飞/倒地/起身、`ThrowLock` 一次性伤害与快照）。800/805 独立命令、距离 `<=11`、
  失败回落 5B/5D；原版动态伤害表达式固定在单元测试。
- D6：独立 700/710/255 防御取消状态；仅 Blockstun + HitShakeOver 可进入；
  1000 气在状态转换原子扣除，不足拒绝。
- D7：暂停菜单第 2 项进入 15 行训练设置；`TrainingRules` 负责能量/无限/恢复/重置；
  训练项目（投技/拆投/防御取消）通过位置、假人动作与能量预设组合。
- 兼容：WC 原版、黄金日志、输入序列均未修改；旧投技/普通招式路径保留。

## 3. D9 锁定构建与门禁

- Debug 构建指纹：
  `NewKOF.dll 7ab4cfa0128d7c629d233fde8f316f654a155a7b089a0a96fa245bcde4977b6d`
  `NewKOF.BattleCore.dll e1c61dd90a79d9663ee524da052b5ee7d8b11aa9181bc62d2c40b12b7f3ac0b5`
- C#：1760/1760 PASS（0 失败/0 跳过）。
- Python 导入器：141/141 PASS。
- 13C：323 角色/实体帧 + 69 取消帧 Matched。
- 冻结回放：14–26 共 542 对 / 65,069 逻辑帧 / 538,586 权威行全部 Matched
  （`local-mugen/d9-frozen-542d.log`，SHA-256 `b6d104b8…`）。
- Vulkan：GPU 像素 PASS；D5 4 场景、D6 6 场景、D7 7 场景 PASS；
  MVP-B（含 3v3、30/60 FPS/backlog 0）与 MVP-C 流程 PASS。
- Stage29 CD（C#）、Stage31 保留参考（542/65,069/538,586 + 1,084 变体）、
  Stage33 模式 2 波数据审计 PASS。
- 汇总：`docs/mvp-d/d9_regression.json`。

## 4. D10 包

- 位置：`build/windows-mvp-d`（327 MB）。
- `NewKOF.exe` 109,386,752 B，
  SHA-256 `3536f30bd2c88886202bbc2d5b487d808d97b9f3d2c05434f357709c18ec234b`。
- `NewKOF.pck` 151,052,492 B，
  SHA-256 `e61dd60029456217ad634e33666d3e9b112bdd93bf90cae83012af06fa106c50`。
- 独立目录 `build/mvp-d-package-run` 实测：正常选人/对战到 Battle 无 ERROR；
  训练菜单无限能量开启后双方持续 3000。
- Git bundle：`build/NewKOF-mvp-d.bundle`（complete history），
  SHA-256 `812ab8d8575e2f5052a939e10bdbfcb982425a3534980f2a53e95fd7b90f039c`。

## 4b. MVP-D-Patch 1（2026-12-09）

玩家实机反馈的三个操作问题 + 击倒动画修复。**未新增战斗机制**，BattleCore 未改动。

| 项 | 结果 | 证据 |
| --- | --- | --- |
| P1 键位冲突自动交换 | PASS 12/12 | `--bindings-selftest`（开发树与导出包各一次） |
| P2 统一 P1/P2 菜单方向 | PASS | 主菜单/选人/选图/设置/键位/暂停/训练菜单，真实 Vulkan 窗口 |
| P3 四种拳脚确认 | PASS | 选人 P1=U、P2=;，选图 P2=/，主菜单 P2=小键盘2 |
| P4 重绑/菜单/战斗隔离 | PASS | 重绑监听期间方向键不移动光标；暂停打开即锁战斗输入 |
| P7 JCD/地面 CD 倒地动画 | PASS 20/20 | `docs/mvp-d/patch1/knockdown_evidence.json` + 16 张 Vulkan 截图 |

- 键位交换实机截图：`docs/mvp-d/screenshots/patch1-keys/`（交换后 P1 轻拳=K、重拳=J，
  界面立即刷新并提示“已交换 P1 C · 重拳 与 P1 A · 轻拳 的键位。”）。
- 角色选择界面截图：`docs/mvp-d/screenshots/patch1-menu/`（底部提示“任意攻击键确认”）。
- 倒地/起身截图：`docs/mvp-d/screenshots/patch1-jcd/`（躺地姿态）。
- 玩家现有 U/J/I/K/O/P 自定义键位在验收后原样恢复，未重置。
- 新包：`build/windows-mvp-d-patch1`（旧 `build/windows-mvp-d` 保持不变）。
  `NewKOF.exe` 109,386,752 B，SHA-256 `3536f30b…ec234b`（Godot 模板未变）；
  `NewKOF.pck` 151,053,020 B，SHA-256
  `10e47d4d2cd2c2e1068e12f2bf78da918f31e37e0a5486eecbdb85ba9bc65c89`。
  包内 `--bindings-selftest` 12/12，包内真实 Vulkan 菜单/暂停流程 PASS。
- **未完成**：P8 奔跑/急退、P9 四种跳跃（小影跳/大影跳）未实现，
  需要新增 `Running`/`BackDash` 等共享移动状态并重做原版轨迹对照，
  本轮按范围限制未动共享战斗内核，详见 `docs/mvp-d/patch1/ACCEPTANCE.md`。

## 4c. MVP-D-Patch 2（2026-12-10）

在 Patch1 之上完成共享移动内核，不再以“需要新增 BattleCore 状态”延期。

| 项 | 结果 | 证据 |
| --- | --- | --- |
| P3 奔跑 66 | PASS | `Running/RunStop`；真实 Vulkan `run`、`run-stop`、`run-ab`、`run-cd`、`run-attack`、`run-special`、`run-throw` |
| P4 急退 44 | PASS | `BackDash/BackDashLanding`；贴地/离地、版边钳制、落地恢复；真实 Vulkan `backdash`、`edge-backdash` |
| P5 四种跳跃 | PASS | `JumpKind.HighJump/ShortHop/HyperHop/SuperJump`；真实 Vulkan 四类 + 奔跑衔接 + 越身 |
| P6 空中攻击交互 | PASS | 四类跳跃分别驱动 JA/JB/JC/JD/JCD，命中/空挥/格挡/越身由 D0 20 项覆盖 |
| P7 出招表/训练数据 | PASS | 66/44/四种跳跃条目；训练面板新增移动/跳跃/速度/预备/空中/落地字段；假人新增 7 种移动/攻击选项 |
| P8 实机验收 | PASS 24/24 | `tools/MvpDPatchValidation/patch2_movement_evidence.py` → `docs/mvp-d/patch2/evidence.json` |
| Patch1 回归 | PASS | 键位自检 12/12；JCD/CD 倒地 20/20 |
| D0 回归 | PASS | 持续跳跃全场景；空中攻击 20/20 |
| C# | PASS | 1775/1775 |
| Python 导入器 | PASS | 141/141（0 skipped） |
| 13C | PASS | 323 角色/实体帧 + 69 取消帧 |
| 542 冻结回放 | 部分完成 | Stage14–17 当前构建 Matched（139 对 / 13,273 帧 / 51,586 行）；Stage18–26 归档缺失，未执行 |
| Stage29 地面 CD | PASS | 5 场 Vulkan（hit/crouch-hit/whiff/mirror/trade） |
| Stage31/32 Rising Tackle | PASS | Stage31 本体 4 + 反制 3；Stage32 强版 13/13 |
| Stage33 审计/cancel205 | PASS | `audit_mode2_wave.py` exit 0；cancel205 1198 行 |
| 导出/包内流程 | PASS | `build/windows-mvp-d-patch2`；`--bindings-selftest` 12/12；duel/PvC/3v3 进入 Battle 且 `errors=0`；奔跑每帧 `6.14453125` |
| 提交/推送 | PASS | `3fdf080` → `origin/main`（`f768ac8..3fdf080`）；bundle `build/NewKOF-mvp-d-patch2.bundle` verify okay |

- 原版合同：`run.fwd=6.14453125`、`run.back=-10,-4.2`、`yaccel=.56`、
  `jump.neu=-10`、`jump.fwd=3.5`、小跳 `-8`、影跳水平 ×1.5、`FF/BB time=10`、
  `jump D,$U time=12`。详见 `docs/MVP_D_PATCH2_REFERENCE.md`。
- 权威状态与快照：新增 `Running(16)/RunStop(17)/BackDash(18)/BackDashLanding(19)`、
  `MovementInputState`、`MovementTicks`、`JumpHyper`；`CurrentStateVersion/CoreVersion`
  20→21。`movement.advancedMovement` 为可选对象，历史配置不启用。
- 历史审计合同：`[MoveAudit]` 保持原字段顺序；Patch2 字段单独输出 `[MovementAudit]`，
  避免改写 Stage13C–26 冻结权威行。
- **未完成/阻塞**：Stage18–26 的 542 冻结归档缺失（本机仅有日志树，缺少
  `duel.args.txt`/`end.png`），未执行；未以旧构建结果冒充当前构建通过。
  Stage31/32 已用当前 Debug 构建重跑通过。

## 5. 推送状态

- MVP-D 主体曾因网络失败（`Recv failure: Connection was reset`），本轮已恢复。
- MVP-D-Patch2 最终提交 `3fdf080` 已正常推送：`git push origin main` 输出
  `f768ac8..3fdf080  main -> main`。
- Git bundle：`build/NewKOF-mvp-d-patch2.bundle`（complete history 至 `3fdf080`，
  229,962,977 B，SHA-256
  `09E933E63C2ACC6FC9EBD67F0CC3672E9100F8C9C5BF776B1D2C57CE7970FC3B`，
  `git bundle verify` okay）。
- 未 force push、未改写历史、未改动/输出凭据。旧包 `build/windows-mvp-d`、
  `build/windows-mvp-d-patch1` 与旧 bundle 均保留。

## 6. 已知限制

- 未连接真实手柄，手柄为模拟事件；Wing 素材仍为 SWF 位图提取。
- Stage31 `mirror_regressions` 当前构建重跑固定依赖旧 Stage30 候选 DLL 指纹，
  本机仅有保留参考；已核验参考未改写。
- Stage31/32 的 Python 夹具依赖已删除的 `D:/NewKOF-stage30-delivery-r3-stage29`
  （21 项中 13 跳过、2 缺文件），不属于 141 导入器套件。
- MAX/超必杀只完成取证与拆分建议，未实现。
