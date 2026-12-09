# MVP-D-Patch2 验收记录

日期：2026-12-10
基线：`f768ac8`（origin/main）
范围：奔跑、急退、四种跳跃、移动数据/出招表、实机 Vulkan、历史回归、Windows 导出。

## 1. 基线保护

- `git rev-parse HEAD` = `git rev-parse origin/main` = `f768ac8`。
- 开发检查点：分支 `checkpoint/mvp-d-patch2-f768ac8`。
- 完整 bundle：`build/NewKOF-mvp-d-patch2-checkpoint.bundle`，
  SHA-256 `AC6CBE0B4CC6B8C28B48A68AF40055800ECFD59E1699BA535A8E8272CA8729E4`。
- 玩家键位文件保持 schema 4（U/J/I/K/O/P、Space、P2 小键盘组合），未重置。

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

## 3. 真实 Vulkan 物理按键验收（WIP，最终全量复跑待执行）

> 关机前最终全量复跑被中断，`docs/mvp-d/patch2/evidence.json` 标记为 `INCOMPLETE`。
> 各场景单独运行均已通过；恢复工作后先执行下方命令重新生成完整证据。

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

（待导出后回填）

## 8. 未完成/差异

- Stage18–26 的 542 冻结回放未在本机执行（归档缺失）；Stage14–17 已通过。
- Stage31/32 已在本轮当前 Debug 构建重跑并通过；未使用旧构建结果冒充。
- 固定原版的大影跳与普通跳垂直初速相同，仅水平 ×1.5；与部分拳皇作品的“影跳更高”
  手感不同，本轮忠于固定原版。
- 真实手柄未连接；所有验收使用键盘事件与真实 Vulkan 窗口。
