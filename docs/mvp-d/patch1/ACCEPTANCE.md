# MVP-D-Patch 1 验收记录

日期：2026-12-09
范围：玩家实机反馈的键位设置/菜单操作问题、JCD 击倒动画。
未新增战斗机制，BattleCore 未改动，未开启 MVP-E，未恢复阶段 34。

## 1. 缺陷与修复

### 1.1 键位冲突只能拒绝（P1）

- 根因：`InputBindings.TryRebind*` 发现目标键被占用时直接返回错误，玩家必须先把占用者改成别的键。
- 修复：新增 `InputBindings.RebindKey/RebindMenuKey/RebindPad/RebindMenuPad`，冲突时**交换**两个动作
  的键位；`Commit/CommitPad` 采用“工作副本 → 写盘 → 失败回滚”的原子流程，`Save()` 改为返回成功与否。
- 冲突域：战斗键只在 P1/P2 战斗键之间判定；菜单键只在菜单键之间判定；键盘与手柄各自独立。
  菜单键与战斗键允许复用（`Enter` 可同时是菜单确认和轻拳），不会触发交换。
- 界面：`BindCapturedKey/BindCapturedPad` 直接使用交换结果显示中文提示并立即 `Rebuild()`，
  不需要退出设置界面。
- 自检：`--bindings-selftest` 覆盖未占用、拳脚互换、方向↔拳脚、AB/CD↔拳脚、自身重复、
  P1↔P2 跨席位、手柄互换、菜单复用、当前动作未绑定、持久化 schema 5、恢复默认，共 12 项。

### 1.2 各界面方向键规则不一致（P2）

- 根因：`GameRoot` 在 `_Input` 里逐界面硬编码 `IsUp/IsDown/...`，暂停菜单与训练菜单又各自
  判断固定键；P2 方向键在部分界面不可用，自定义方向键也无法全部生效。
- 修复：新增 `scripts/Game/MenuInputRouter.cs` 统一适配层：
  - 双方当前配置的方向键（键盘 + 手柄 D-Pad/左摇杆）都映射为 `MenuUp/Down/Left/Right`
    （`MenuCommand`），界面不再出现任何物理键常量；
  - 双席独立界面（角色选择、3v3 选队）按席位解析（`MenuInputScope.PerSeat`），
    其余界面合并双方输入（`Merged`）；
  - 同帧同向合并为一次移动；上下/左右同按按 SOCD 抵消；长按 0.30s 后每 0.09s 连续导航；
  - 界面切换时 `ResetLatches()` 清空排队边沿，上一界面的残留按键不会再次生效。

### 1.3 只有轻拳能确认（P3）

- 修复：`MenuInputRouter` 把 P1/P2 各自的 A/B/C/D（当前绑定的键盘键与手柄键）都登记为确认边沿；
  同一帧多个确认键只产生一次；确认是按下边沿，按住不会重复；`Enter/Space/手柄确认` 保留。
- 双席隔离：席位确认只交给 `ConfirmSeat(seat)` / `ConfirmTeamSlot(seat)`；
  公共确认（`Enter`）走 `ConfirmCharacter()` / `ConfirmTeamInput(-1)`。
  双席界面里同帧的席位确认不会吞掉公共确认，双方就绪后仍可用 Enter 进入下一步。
- 返回仍只使用菜单返回键 / Esc / Backspace，暂停仍只使用菜单暂停键 / Esc / F1。

### 1.4 重绑、菜单与战斗输入隔离（P4）

- `GameRoot._Input` 顺序：手柄重绑监听 → 键盘重绑监听 → 战斗 → 菜单；重绑监听优先消费，
  并 `SetInputAsHandled()`，不会同时移动光标或确认。
- 战斗中只有暂停/返回能打开菜单；暂停打开时 `BattleScene.SetInputLocked(true)` 会
  `_inputMap.ReleaseAll()`，关闭后残留按键不会发动攻击。
- 菜单输入统一在 `_Process` 的 `Poll` 里消费，同一帧最多派发一次界面切换后的命令。

### 1.5 JCD 击倒没有倒地动作（P7）

- 根因：JCD（State 650）只带 `knockdownFrames/wakeupFrames/launchVelocity`，没有脚本化
  `LaunchReaction`；表现层 `FighterVisual.SpriteClip` 只在 `LaunchReaction` 存在时使用
  `launch_*` 动作，否则回落到 `AnimationSet` 的状态映射——而绑定里没有 `Knockdown/Wakeup/AirHitstun`
  映射，于是回落到 `idle`（站姿）。
- 修复：`FighterVisual` 新增公共 `KnockdownClip`：
  `AirHitstun → launch_Fall(5050)`；`Knockdown → launch_Impact(5100)` 前 4 帧、
  之后 `launch_Lying(5110)`；`Wakeup → launch_Wakeup(5120)`。全部按权威
  `LogicState` + `LogicStateTicks` 选择，不写任何招式特判，地面 CD/扫倒/投技/升龙/能量波共用。

## 2. 实机验收（真实 Vulkan 窗口）

| 场景 | 输入 | 结果 |
| --- | --- | --- |
| 键位交换 | P1 重拳行 → 按 J（占用者轻拳） | PASS：轻拳=K、重拳=J，底部提示已交换，离开界面后仍生效 |
| P2 方向 | 主菜单 / 设置 / 选图 使用 ↑↓←→ | PASS |
| 自定义方向 | P2 方向改为 T/G/F/H 后菜单仍可操作 | PASS（使用玩家真实配置验证） |
| 四键确认 | P1 U（轻脚）、P2 ;（重脚）、P2 小键盘2（重拳）、P2 /（轻脚） | PASS，且互不串位 |
| 同帧同向去重 | P1 S + P2 ↓ 同帧 | PASS：只移动一格 |
| 相反方向 | P1 W + P2 ↓ 同帧 | PASS：不移动 |
| 长按重复 | 按住 ↓ 70 帧 | PASS：1 次边沿 + 9 次重复 |
| 暂停 / 训练菜单 | F1 → ↓ → 确认 → Esc → Esc | PASS：打开/关闭可重复 |
| JCD 击倒 | 垂直跳 + CD 命中 | PASS：AirHitstun→Knockdown→Wakeup→Standing |
| 地面 CD 击倒 | 站立 CD 命中 | PASS：含原版落地反弹 |

> 玩家真实键位文件（`user://input_bindings.json`，schema 4、U/J/I/K/O/P）在验收前备份、
> 验收后原样还原；导出包启动日志确认读取到的是玩家原配置。

## 3. 静态与单元验证

- `dotnet build`（表现层）：0 警告 0 错误。
- `dotnet test`（BattleCore）：1760/1760 通过，0 跳过。
- `--bindings-selftest`：开发树 12/12、导出包 12/12。
- JCD 证据脚本：`tools/MvpDPatchValidation/jcd_knockdown_evidence.py`，20/20 PASS。

## 4. 未完成项（明确标记）

| 项 | 状态 | 原因 |
| --- | --- | --- |
| P8 奔跑（→→）/ 急退（←←） | 未实现 | 需要新增 `Running`/`BackDash` 共享逻辑状态、移动积分与取消规则，属于新的移动内核阶段，不能在只改输入层的前提下安全完成 |
| P9 四种跳跃（小影跳/大影跳） | 部分 | 现有内核只有 `JumpKind.ShortHop/HighJump`；影跳需要与奔跑衔接的新入口与轨迹合同 |
| 完整 542 对冻结回放复跑 | 未执行 | 本轮未改动 BattleCore / 角色战斗配置，按 P11 的判定条件不需要重跑 |

以上两项不影响本轮三个操作问题与击倒动画的交付；下一轮若继续，应按
`MovementDefinition` + `FighterStateMachine` + `BattleSimulation` 的数据驱动路线补全，
并重新执行完整冻结回放。

## 5. 本轮导出包

- 位置：uild/windows-mvp-d-patch1
- NewKOF.exe 109,386,752 B，SHA-256 3536f30bd2c88886202bbc2d5b487d808d97b9f3d2c05434f357709c18ec234b
- NewKOF.pck 151,053,020 B，SHA-256 10e47d4d2cd2c2e1068e12f2bf78da918f31e37e0a5486eecbdb85ba9bc65c89
- 包内自检：NewKOF.exe --headless --bindings-selftest → 12/12 PASS（exit 0）
- 包内实机：主菜单 → 练习 → 选人（P1 U / P2 ;）→ 选图（P2 /）→ 战斗 → 暂停 → 继续，全部 PASS
- 旧包 uild/windows-mvp-d 未覆盖。

## 6. 提交与备份

- 提交：c084478（MVP-D-Patch1），本地 main 已推送到 origin/main（无 Connection reset）。
- Git bundle：uild/NewKOF-mvp-d-patch1.bundle（complete history，215,393,119 B），
  SHA-256 c2cbdc7d988f6b851cea1014c8f10e5cb0df34745b88b5530cf8c793871ec8be。
- 旧 bundle uild/NewKOF-mvp-d.bundle 与旧包 uild/windows-mvp-d 均保留未动。
