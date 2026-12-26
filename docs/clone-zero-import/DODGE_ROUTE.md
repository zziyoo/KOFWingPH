# 第九阶段 · 紧急回避 State 700/705/750/755 原生证据（44 例复审补证）

- 固定运行时/授权源哈希与 `docs/clone-zero-import/native-probe.json` 的 `gate` 一致（`engineHash=35fc84a0…`、`probeSourceHash=2b669bc4…`、`rawSourceHash=5d65c915…`）。
- 采集：`python tools/CloneZero/dodge_probe.py`（`--resume` 复用同 scenario 原始 trace；`--only` 单例；`--repack` 复用旧 manifest）。输出 `docs/clone-zero-import/dodge-native.json` 仅含脱敏逐帧投影（P1/P2 双方 `st/tm/an/x/y/f/lf/pw/ctrl/sh/hp/spt/pm/sm` 与 `hitby`、scenario、trace SHA-256），不包含原包/引擎二进制/私有素材。
- 本地回放：`CloneZeroDodgeTests`（45 项）对每例逐帧比较：P1/P2 位置（容差 0.005，原生 x 取整到 0.001）、朝向、dodge 身份/拍数、`hitby`→免疫、气量/生命（含 trace 晚 1 行；首拍入口按 `BlockShakeEntryPower` 未奖励前值严格校验）、拒绝进入、真实投技事件与 CtrlSet 末拍行为。`dodge_from_run` 自 rel13 起按既有 `-1621/256` 常量偏移比较，其余全部直接逐帧。
- Godot：`python tools/CloneZero/godot_launch_audit.py --godot <Godot 4.7.2 Mono> --mode dodge`（真实 `J+U` 键入；`idle→move_700→idle`、action700 tick 0..32、`frameSchedule` 33 项逐拍一致、`MoveAudit` 见 `CloneZero2000Special700`；输出 `godot-dodge-audit.json`）。

## 用例分组与关键原生事实

| 分组 | 用例 | 原生事实 / 验收 |
| --- | --- | --- |
| 基线 | dodge_fwd / mirror / back / from_run / crouch_reject / vs_strike / after_window_hit | 700/750 时长 33、入场 rel6/11、HitBy 9351 窗口 24 拍（普通版）；下+和弦进 400/2A；窗口内 230 不伤、窗口后 1382；from_run 相对位移精确（本地常量偏移见阻塞） |
| P2 双席 | dodge_p2_fwd / dodge_p2_back | P2 `seat=1` 进入 700/750；P2 前回避穿越 P1 后退出（rel39）下一拍（rel40）双方分离为 30：P1=-64.088、P2=-94.088 |
| 150 窗口 | guard_back755 / fwd705 / mirror / last(k22) / early_reject(k12) / late_reject(k23) | k13..k22 首末拍接受（入口 rel14/23，755 总 34、705 总 35）；k12/k23 拒绝，block 转 151 |
| 152 窗口 | 152_holddown_reject / release_first(k13) / release_last(k22) / early_reject(k12) / late_reject(k23) | 持续按住 Down 时源 `!holddown` 拒绝；在和弦拍松开 Down 首末窗口接受、k12/k23 拒绝 |
| 气量边界 | pw980_k13_reject / k14_accept / k22_accept；pw999_k13_reject / k22_accept；pw1000_k13_accept / k22_accept | 首拍 k13 按奖励前原气量（980/999 拒、1000 收）；k14+ 按奖励后当前气量（980→1000 收余 0、999 余 19、1000 余 20） |
| 预按/重复 | prehold_before_block / prehold_reject / repeat / hold_through | 第 10 拍首次按 Back+和弦触发普通 750 免费；第 11 拍防御起始后按住不取消；755 后重复按不二次扣气（2600→1620）；退出后新按触发普通 750；按住跨退出不重触发 |
| 真实投技 | throw_700_mid / throw_700_recover / p2_throw | 普通 700 活跃段/收招段均可被真实 Throw800 抓取（`ThrowHit` 时目标仍在 700；中段伤害 187；P2 作为被投方同验） |
| 真实免投 | guard_705_throw_immune / guard_755_throw_immune | 5A 防御转 705 与左墙角 755 面对实际 Throw800 尝试：无 ThrowHit/ThrowDamage、目标 1500 血且持续 dodge；P2 确实入 Throw800 招 |
| 推挤/墙角 | fwd（静止 P2）/ push_opp_left / wall_corner_right(900,980) / pinned(900,1000) / left_mirror(-900,-980) | dodge 全程 `PlayerPush=0` 不推静止 P2；对手左移穿身；退出下一拍恢复推挤：部分触墙 gap31.825（1000/968.175）、钉墙 30（970/1000）、左墙镜像（-1000/-968.175） |
| CtrlSet | ctrl_last_attack / ctrl_before_last_noop / guard_ctrl_last_attack | 末拍 ctrl=true（700 rel38、755 rel47）输入同拍退出执行（Normal205/200）；提前一拍（rel37）输入不执行 |
| Godot | godot-dodge-audit.json | 真实壳 Special700 move_700 action700 ticks0..32、帧表逐拍一致 |

## 仍阻塞 / 差异

见 `ACCEPTANCE.md` §15.4 与 `BLOCKED_CAPABILITIES.md` §17：6 键别名 z/c、死分支 var(2)=13/14/15、模式变量 var(12)/var(13)、AfterImage/EnvColor/Explod、奔跑相位差 1621/256、气量 3000 上限同帧奖励/扣除顺序、P2 防御取消无原生气量注入通道、本地 Throw800 1 拍 Startup 近似、Godot 仅普通 700 采样。下一条必杀路由（900/950/1000/1100/1200/1300/1400/1500/2000/2100）所需 Helper/模式/TargetState/多段动态缩放等运行时能力均未具备，已逐条列阻塞，未实现/未伪造。
