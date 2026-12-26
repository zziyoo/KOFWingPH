# 第九阶段 · 紧急回避 State 700/705/750/755 原生证据

- 固定运行时/授权源哈希与 `docs/clone-zero-import/native-probe.json` 的 `gate` 一致（`engineHash=35fc84a0…`、`probeSourceHash=2b669bc4…`、`rawSourceHash=5d65c915…`）。
- 采集：`python tools/CloneZero/dodge_probe.py`（`--repack` 可复用已采集 raw trace 并校验 SHA-256）。输出仅含脱敏逐帧字段与 trace 摘要，不包含原包/引擎二进制/私有素材；raw trace 保存于忽略目录 `build/clone-zero-dodge-native/`。
- 证据文件：`docs/clone-zero-import/dodge-native.json`（11 例：普通 700/750、镜像、奔跑入 700、蹲姿拒绝、150 防御取消 705/755/镜像/低气拒绝、普通 700 对 230 无敌、窗口后 31→33 帧受击 118）。

## 帧证据摘要

| 用例 | 关键原生事实 |
| --- | --- |
| dodge_fwd / mirror | 700 入口 rel6（tm1，an700），末帧 rel38 tm33，rel39 回 0；x 在 rel14 起 5.5/帧，rel31 摩擦尾步 4.675（镜像符号相反且朝向 -1）；`hitby` flag 9351 非 Not 覆盖 elapsed0..23（rel6..29），rel30 起消失；生命 1500、气量 0 |
| dodge_back | 750 入口 rel11，末帧 rel43，rel44 回 0；x 17×-7.5 后摩擦 -6.375，终点 -219.285；HitBy 覆盖 rel11..34，rel35 消失 |
| dodge_from_run | 奔跑入 700 入口 rel21（tm1），末帧 rel53，rel54 回 0；x 相对位移 17×5.5+4.675，终点 -145.005（本地入 700 前奔跑差一个 1621/256 步长） |
| dodge_crouch_reject | 按住下 + LP+LK 不进入 700/750（原生进 400/2A 分支） |
| dodge_guard_back755 / mirror | 150 命中后 rel14 进 750 an755（tm1，an755），rel48 回 0；spt 10→0（rel14..24），Power 1020（+20 奖励-1000），NotHitBy SCA（Not flag 7）全程；移动 rel19..40 22×-9 + rel41 摩擦 -7.65，终点 ∓275.65；镜像符号与 x 对称 |
| dodge_guard_fwd705 | rel14 进 700 an705 tm1..35，rel49 回 0；spt 10→0，Power 1020，NotHitBy SCA 全程；移动 rel19..39 21×6 + rel40 摩擦 5.1，终点 61.1 |
| dodge_guard_low_power_reject | Power=900 时 rel13 进 150/151，未进入 700/750/705/755，气量保持 920（含 +20 奖励未达 1000），无扣气 |
| dodge_fwd_vs_strike | P2 230 在闪避窗口内出招，P1 生命保持 1500（HitBy 仅允许 Throw） |
| dodge_fwd_after_window_hit | P1 rel30 HitBy 结束；rel32 进 5000，rel33 生命 1500→1382（窗口后恢复可被打击） |

## 本地回放与阻塞

`CloneZeroDodgeTests` 用 `BattleState` 逐帧回放全部 11 例：校验 move 身份/档期（`MoveElapsedFrames+1==原生 tm`）、位置（含摩擦尾步）、朝向、原生 `hitby` → 本地免疫语义、SuperPause spt/pm、气量与窗口后受击。未实现/未采样项见 `ACCEPTANCE.md` §15.2 与 `BLOCKED_CAPABILITIES.md` §17（6 键别名 z/c、死分支 var(2)=13/14/15、模式门控 var12/var13、AfterImage/EnvColor/Explod、AnimTime=-1 提前 Ctrl、既有奔跑相位差、蹲防 152 取消/投技命中/Godot 动画审计）。
