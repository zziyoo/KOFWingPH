# MVP-D-Patch2 验收记录

日期：2026-12-10
基线：`f768ac8`（origin/main）
范围：奔跑、急退、四种跳跃、移动数据/出招表、实机 Vulkan、历史回归、Windows 导出。

## 1. 基线保护

- `git rev-parse HEAD` = `git rev-parse origin/main` = `f768ac8`。
- 开发检查点：分支 `checkpoint/mvp-d-patch2-f768ac8`。
- 完整 bundle：`build/NewKOF-mvp-d-patch2-checkpoint.bundle`，
  SHA-256 `AC6CBE0B4CC6B8C28B48A68AF40055800ECFD59E1699BA535A8E8272CA8729E4`。
- 玩家键位文件为既有 schema 4（Patch1 写入），本版读取兼容、保存写出 schema 5；
  U/J/I/K/O/P、Space、P2 小键盘组合均未重置（包内启动打印
  `[Bindings] schema=4 p1.AB=O p1.CD=Space p2.AB=Kp3 p2.CD=Kp0`）。

## 2. 共享内核变更

| 项 | 内容 |
| --- | --- |
| 新状态 | `Running=16`、`RunStop=17`、`BackDash=18`、`BackDashLanding=19` |
| 跳跃类型 | `JumpKind.HyperHop=3`、`SuperJump=4` |
| 新权威字段 | `MovementInputState MovementInput`、`MovementTicks`、`JumpHyper` |
| 新数据 | `movement.advancedMovement`（可选；缺失 = Patch1 合同） |
| 版本 | `BattleState.CurrentStateVersion` 20→21；`BattleCoreInfo.CoreVersion` 20→21 |
| 跳跃选择 | 起跳窗口末帧：↑ 按住 → 普通/大影跳；松开 → 小/小影跳；影跳 = ↓ 预输入（12 帧）或奔跑衔接 |
| 急退资格 | `PositionY > 0` 时 `FighterState.IsAirborne` 为 true；贴地 3 帧仍为地面 |
| 审计 | `[MoveAudit]` 历史字段不变；Patch2 字段单独输出 `[MovementAudit]` |

## 3. 真实 Vulkan 物理按键验收（24/24 PASS）

> 关机前的全量复跑被中断，恢复后已重新执行完整 24 场景并全部通过；
> `docs/mvp-d/patch2/evidence.json` 的 `result` 为 `PASS`、`failed` 为空。
> 物理按键在负载下会与逻辑帧边沿合并，工具以 `--retries 4` 重跑个别场景，
> 断言本身未放宽。24 场景共 32 次尝试：`run`、`jump-hop`、`run-attack`、
> `run-special`、`run-ab` 各 2 次，`run-cd` 4 次，其余 1 次；
> `attempts` 逐场景记录在 evidence.json。

命令：

```powershell
python tools/MvpDPatchValidation/patch2_movement_evidence.py `
  --godot C:\Users\32360\Desktop\Godot_v4.7.2-stable_mono_win64\Godot_v4.7.2-stable_mono_win64_console.exe
```

场景与检查（全部通过）：

| 场景 | 检查 |
| --- | --- |
| run | 双击进入 Running、3 帧起跑、6.14453125/帧、RunStop→Standing |
| run-stop | 最短 14 帧后松前才停止；停止期间 X 不变 |
| run-jump | 奔跑中按住 ↑ → SuperJump；水平 5.25 |
| backdash | 贴地 3 帧、Y 上升、X 后移、BackDashLanding→Standing |
| edge-backdash | 左版边钳制、纵向轨迹完整 |
| jump-normal | HighJump、vy 10、apex 94.32、AIR 41 |
| jump-hop | ShortHop、vy 8、apex 61.20、AIR 49 |
| jump-hyperhop | HyperHop、vx 5.25、AIR 49 |
| jump-super | SuperJump、vx 5.25、AIR 42 |
| air-normal-ja / air-hop-jb / air-hyper-jc / air-super-jd / air-normal-jcd | AirAttack 状态、攻击框、AIR 600/610/630/640/650、落地 |
| run-hit | Running 中被地面重拳命中，切换到 Hitstun 并清移动时钟 |
| run-attack | 奔跑中裸 A → 站立轻拳 |
| run-special | 奔跑中前+A → 后旋拳 |
| run-ab | 奔跑中 AB → 前方紧急回避 |
| run-cd | 奔跑中 CD → 地面吹飞攻击 |
| run-throw | 奔跑中重拳不进入投技、对手不被抓 |
| crossup-super | 大影跳越身，落地后面向对手 |
| dummy-run / dummy-backdash / dummy-superjump | 训练假人通过正式输入系统进入 Running/BackDash/SuperJump |

证据：`docs/mvp-d/patch2/evidence.json`、`docs/mvp-d/screenshots/patch2/`。

## 4. 原版轨迹对照

| 类型 | 观测初速（世界向上） | 观测顶点 | 原版模型顶点 | AIR |
| --- | --- | --- | --- | --- |
| 普通跳 | 9.44（起跳帧已减重力） | 94.32 | 94.32 | 41 |
| 小跳 | 7.44 | 61.20 | 61.20 | 49 |
| 小影跳 | 7.44 / vx 5.25 | 61.20 | 61.20 | 49 |
| 大影跳 | 9.44 / vx 5.25 | 94.32 | 94.32 | 42 |
| 奔跑衔接大影跳 | 9.44 / vx 5.25 | 94.32 | 94.32 | 42 |

空中帧数观测值比原版公式少 1，原因是 NewKOF 在触地同帧已把状态改为 Standing，
原版模型把触地 tick 计入空中；顶点与初速逐值一致。

## 5. 回归

| 项 | 结果 |
| --- | --- |
| C# 全量 | 1775/1775 PASS |
| Python 导入器 | 141/141 PASS（0 skipped，`NEWKOF_TERRY_AUDIT=<repo root>`） |
| 13C Vulkan 门禁 | 323 角色/实体帧 + 69 取消帧 PASS |
| 542 冻结回放 | Stage14–17 当前构建复跑 Matched（139 对 / 13,273 帧 / 51,586 行）；Stage18–26 归档缺失，未执行 |
| Stage29 地面 CD | PASS：5 场（hit/crouch-hit/whiff/mirror/trade），1538/1112/1039/1112/1189 权威行 |
| Stage31 Rising Tackle | PASS：本体 4 场 + 反制 3 场，2215/2355/2215/2215、2359/2220/2434 权威行 |
| Stage32 强 Rising Tackle | PASS 13/13：whiff/hit/guard/crouch-guard/latched-late-contact/reversal-310/air-held-back/competition×5/side-switch |
| Stage33 审计 | `audit_mode2_wave.py` exit 0 |
| Stage33 cancel205 | PASS：2 实例 / 1 波 / 1198 权威行 |
| Patch1 键位自检 | 12/12 PASS |
| Patch1 JCD/CD 倒地 | 20/20 PASS |
| D0 空中攻击 | 20/20 PASS |
| D0 持续跳跃 | 全部 PASS |

## 6. 542 冻结回放阻塞

- 官方夹具路径 `D:/NewKOF-stage26-*` 在本机不存在。
- `local-mugen/stage26-freeze` 只含 Stage14–17 的完整 `duel.args.txt`/`end.png`；
  Stage18 只有 27/53 个完整用例。
- `local-mugen/d9-frozen-542c/d` 只有日志，没有可重放的 `duel.args.txt`/`end.png`。
- 已用 Stage14–17 复跑当前构建（无头固定输入）：
  Stage14 8 对 / 640 帧 / 2,560 行；Stage15 28 对 / 2,710 帧 / 10,840 行；
  Stage16 58 对 / 5,676 帧 / 22,704 行；Stage17 45 对 / 4,247 帧 / 25,482 行；
  合计 139 对 / 13,273 帧 / 51,586 行全部 Matched。
- Stage18–26 未执行；不以旧构建结果冒充当前构建通过。

## 7. 导出与提交

导出目录 `build/windows-mvp-d-patch2`（`build/` 不进 Git，旧包 `windows-mvp-d-patch1`
保留）：

| 文件 | 大小（字节） | SHA-256 |
| --- | --- | --- |
| `NewKOF.exe` | 109,386,752 | `3536F30BD2C88886202BBC2D5B487D808D97B9F3D2C05434F357709C18EC234B` |
| `NewKOF.pck` | 151,058,220 | `A99561D45F02281D93157456040EAB374C8288D8650ACD34627A5B7D14EA4B32` |
| `data_NewKOF_windows_x86_64/NewKOF.dll` | 385,536 | `73083B9A101F82649F630A4826497E01B2EC04418A649DF2F3FA1D683B0C854E` |

包内验证（真实 Vulkan 窗口，非 headless）：

| 项 | 结果 |
| --- | --- |
| `--bindings-selftest` | 12/12 PASS（`failures=0`，含跨席交换/手柄/持久化/默认值） |
| 1v1 流程 `--ui-auto-start=duel` | 进入 Battle，逻辑帧推进，`errors=0` |
| PvC 流程 `--ui-auto-start=cpu` | 进入 Battle，`errors=0` |
| 3v3 流程 `--ui-auto-start=team` | TeamSelect 双方确认后进入 Battle，`errors=0` |
| 奔跑实机（duel + 真实按键 D 双击） | `state=Running mt=0..15`，起跑 3 帧后每帧 `402688 raw = 6.14453125` |

> `data/characters/**` 一直被 `.gitignore` 忽略（第三方素材与本地角色配置），
> 因此 `movement.advancedMovement` 与新增 animation binding 只存在于本机配置并随
> 导出 PCK 打包；Git 中保存的是代码、可选数据契约、测试、文档与证据。
> 历史配置缺少该可选对象时保持 Patch1 合同，这是刻意的兼容边界。

提交与 bundle：

- 代码与证据提交 `3fdf080`（`MVP-D-Patch2: complete movement kernel, Vulkan
  evidence and Windows export`），基于 `f768ac8`。
- Git bundle：`build/NewKOF-mvp-d-patch2.bundle`，complete history（至 `3fdf080`），
  229,962,977 B，SHA-256
  `09E933E63C2ACC6FC9EBD67F0CC3672E9100F8C9C5BF776B1D2C57CE7970FC3B`，
  `git bundle verify` = okay。
- `git push origin main` 成功：`f768ac8..3fdf080  main -> main`；未 force push、
  未改写历史、未输出任何凭据。
- 本文件与 `MVP_D_REPORT.md` §5、`PROGRESS.md` 的交付记录随后单独提交。

## 8. 未完成/差异

- Stage18–26 的 542 冻结回放未在本机执行（归档缺失）；Stage14–17 已通过。
- Stage31/32 已在本轮当前 Debug 构建重跑并通过；未使用旧构建结果冒充。
- 固定原版的大影跳与普通跳垂直初速相同，仅水平 ×1.5；与部分拳皇作品的“影跳更高”
  手感不同，本轮忠于固定原版。
- 真实手柄未连接；所有验收使用键盘事件与真实 Vulkan 窗口。

## 9. MVP-E E0 后续修复（2026-12-10）

Patch2 试玩反馈的 E0-4 至 E0-11 已在 MVP-E 前置阶段修复，详见
`docs/MVP_E_ACCEPTANCE.md`：

- 键位/手柄界面改为 P1/P2 双列 + MENU + 底部按钮，并按屏幕位置导航（E0-4）。
- 输入测试不再被拳脚键退出（E0-5）；选人底部提示删除，双方确认后自动选图（E0-6/7）。
- 暂停提示中文化（E0-8）；重复进入练习不再自动暂停（E0-9）；训练重置跳过开场（E0-10）。
- 快速 268/248 影跳通过 `jumpDirectionBufferFrames=10` 保留水平意图；固定原版研究配置
  缺省 0 保持原行为（E0-11）。
