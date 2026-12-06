# 阶段 33：模式 2 Power Wave（State 1050／1070）

基线：阶段 32 正式 PASS，父配置 `data/imported-characters/terry98-stage32-tackle-r2`（提交 `005a8a24…`）。本阶段生成独立候选 `data/imported-characters/terry98-stage33-wave-r1`，默认模式逐字节继承父级，只有模式 2 增加真实 1050 根动作与 1070 实体。

## 原版事实（固定 Terry 包 / IKEMEN GO `5dac5caf…`）

- `Terry.cmd:1174–1186`：弱 Power Wave（模式 2）入口 `value = 1050`，条件包含 `var(10)=1||var(10)=2`、`statetype != A`、`!NumProj`，以及根命令或 Helper 99999 的 `var(10)>0`。`Terry.cmd:1188–1202` 的 1060 为强版，使用 `var(11)>0` 与相同 `!NumProj`。
- `Terry-S.cns:471–522`：State 1050 为根动作，`type=S, movetype=A, physics=N, anim=1050, ctrl=0, facep2=1`；`AnimElem=7` 创建 Helper `stateno=1070, id=1000, pos=64,0`；`AnimElem=8` 后 `MoveType=I`；`AnimTime=0` 回 0 并 `ctrl=1`。Action 1050 元素时长 `2,2,4,2,2,2,3,22,6,7 = 52`。
- `Terry-S.cns:582–727`：State 1070 是 Helper，不是原生 Projectile。它在 `Time=0` 设置 `var(1)=1`（弱，x=4）或 `2`（强，x=7），并执行标准 `Projectile` 控制器：`projID=1000`、`projanim=1071`、`velocity=Vel X,Vel Y`、`projremove=1`、`projremovetime=1`、`projmisstime=1`、`projpriority=10`、`attr=S,SP`、`guardflag=MA`、`hitflag=MAF`、`ground.type=Low`、`ground.velocity=-10.5`、`air.velocity=-4.5,-6.5`、`air.fall=1`、`fall.recovertime=600`、`pausetime=0,13`、`guard.pausetime=0,11`。伤害 `floor(((ifelse(root,var(6),13,11)-root,var(21))*root,fvar(7))*root,fvar(0))`，削血 `floor(1*root,fvar(7))`；强版基数为 15/13。
- `Terry-S.cns:718–762`：Helper 在 `time>=300` 或 `frontedgedist<=-80` 销毁；根 `NumProjID(1000)=0` 且 `time>0` 时进入 1075，播放 Explod 1075 两帧后销毁。
- `Terry.air`：Action 1071 是单帧 `-1,0` 的**不可见** projectile 判定（Clsn1 `-12,-56,11,-1`，Clsn2 `-20,-64,19,-1`）；可见的飞行体是 Helper 1070 的循环 Action（6 帧 `1020,0..5`），销毁时 Action 1075（`1021,0..7`）。
- `Terry-2-3.cns:52–78`：State −1 的 `var(1)=1` 覆盖 200/205/215/235/245/400/410/440/250；`var(1)=2` 覆盖 300（第六元素内接触/反制）与 310（任意接触/反制）。CMD 1050 接受这两类许可，因此模式 2 的取消来源与默认 1000 相同。
- IKEMEN `char.go`：Helper 默认 `ownProjectile=false`，其 Projectile 的 `ownerId` 回落到根角色，因此 `!NumProj`/`Root,NumProjID(1000)` 看到的是 1070 生成的实体；Helper 本身不占 `numproj`。

## 原版动态探针（本次生成，固定引擎 `cc101cd8…`）

探针位于 `local-mugen/stage33-native-probe-r1`，使用 `mode2-standing-heavy-kick-*` 物理输入与调色板 7 的 Grant 开场。

| 场景 | 原版行为 |
| --- | --- |
| 空挥 120 | 1050 于 F5 进入，Helper 于 F19 生成（根 time 15），实体 x = 根 +68，速度 4；越过角色后于 x≈203 仍存在，下一 tick 在 x≈207 时 `numproj` 归零，F69 进入 1075 |
| 命中 150 / 160 | 实体在生成后 13 tick 命中；命中 76、目标 Shake 13、地面滑退 -10.5 |
| 站防 / 蹲防 100 | 生成帧接触（接触即 gen 当期），削血 9、Shake 11、站/蹲防硬直；无全局 Pause |
| 空挥 100 | 生成位置越过近身目标，近距离反而打空 |
| 打断 36k | 根被 235 命中后 1050 中断，已生成实体继续飞行，直到自然销毁 |
| 重复输入 120 | 实体的 `!NumProj` 期间第二次 1050 不发动；实体消失后的第二次 QCF 重新发动 |
| 命中后的 Pause | 实体命中触发根 var(31) 的脚本全局 Pause；格挡不触发 |
| 双发 / 镜像 | 需要双方 Grant；本阶段额外引擎副本用于取证（见下） |

关键映射：原版 `end` 帧 `F` 对应 NewKOF 逻辑帧 `F+14`；实体在 1050 根动作 elapsed 14 生成（原版根 time 15 的同一行）。因此候选 `startupFrames = 14`，Entity 在 `move start + 14` 生成。

## 候选配置

`tools/Stage33Validation/build_mode2_wave.py`：

- 默认三份 JSON 从父级逐字节复制，SHA-256 与 r2 完全一致。
- 模式 2 新增 `TerryPowerWave1050`（52 tick，hurtbox 来自 AIR Action 1050）与命令 `TerryPowerWave1050`，替换占位命令 `ReservedMode2Wave`；所有既有 reserved 取消同步改指真实命令。
- 实体 `TerryPowerWave1070`：标准 Projectile 语义，`offsetForward=64`、`speedX=4`、`lifetimeFrames=301`、`edgeBound=40`；timeline `contactOnSpawnFrame=true`、`removeAfterFirstContact=true`、`projectileClash=true`、`requestPauseOnHit=true`；命中窗口 1–300，LocalHitbox = Action 1071 的 Clsn1；伤害 11/13（普通/反击）、削血 9；地面 Mid（原版 Low + guardflag MA 的等价高度）、空中限定击飞。
- 取消：200/205/215/400/410/440/300 克隆默认 1000 的规则；235/245/250/310 沿用模式 2 既有 reserved 规则并接入真实目标。
- 表现：`state1050` 绑定 Action 1050；`projectile_TerryPowerWave1070` 绑定 Action 1070（原版可见 Helper 动画），1080 图集别名 `terry98-stage33-mode2` 从阶段 32 模式 2 资源复制，只替换 binding。

## 共享内核扩展（全部 opt-in）

- `MoveDefinition.RequiresNoActiveProjectiles`：CMD `!NumProj` 的通用表达。在待机消费、普通取消与保留取消三处按帧开始实体数求值；失败时保留缓冲，不吞掉其他候选（例如同输入仍可回落 300）。
- `ProjectileDefinition.EdgeBound`：时间线实体在原版 stage/camera 边界 + edgebound 销毁；在移动前判定，越界那一 tick 仍保留审计行，下一 tick 消失。
- `ProjectileTimeline.ContactOnSpawnFrame`：1070 在生成 tick 即做 HitDef 检测（原版生成帧可命中）。
- `ProjectileTimeline.RemoveAfterFirstContact`：命中后下一 tick 消失（`projremovetime=1`）。
- `ProjectileTimeline.ProjectileClash`：标准 Projectile 参与投射物相杀；State 1020（Helper）保持不参与。
- `BattleSimulation` 在状态机前把该席位的活实体数传入；不新增快照字段，CoreVersion 仍为 18。
- `MatchSession`/`BattleScene` 新增可选 `--stage-bounds=minX,maxX`，只改变证据场景的 `StageDefinition`（默认仍为 ±640）；Stage 14–26 黄金记录不变。

## 验证入口

```powershell
py -3.11 tools/Stage33Validation/build_mode2_wave.py --output data/imported-characters/terry98-stage33-wave-r1
$env:NEWKOF_TERRY_AUDIT = (Get-Location).Path
py -3.11 tools/Stage33Validation/audit_mode2_wave.py
py -3.11 tools/Stage33Validation/mode2_wave_duel.py `
  --godot $godot --profile-dir data/imported-characters/terry98-stage33-wave-r1 `
  --reference local-mugen/stage33-native-probe-r1 --output local-mugen/stage33-vulkan-final `
  --fixed-resolution 320x180 --compare-plain `
  --scene hit-100 --scene guard-100 --scene crouch-guard-100 `
  --scene hit-150 --scene hit-160 --scene jump-120 --scene interrupt36k
```

驱动复用阶段 19 的 `run_case`、sprite/plain 权威、FramePostDraw 截图与阶段 31 的选项；只替换 1050/1070 的实体、接触与渲染谓词。

## 双席原版取证（2026-12-06）

固定 Stage31 引擎无需重建即可让双方进入模式 2：`-p1.pal 7 -p2.pal 7`，研究 harness 在 intro 帧 1/3/5/7/9/11 向两席注入 Grant 动作（U,U,D,D,U,D）。两端 `palNo=7`，`var10` 在 introFrame 11 由 1 变为 2；随后双方用真实 `弱パワーウェイブ`（`~D,DF,F,x`）进入 State 1050。

独立审计副本 `local-mugen/stage33-dual-engine`（exe `e90a5f60…`）只给 `combat_research.go` 的 mode trace 增加 `RESEARCH_MODE_ALL_SEATS=1`，逐席记录 `pn/palNo/var10/grantBuffer`；战斗规则未改。构建时在 MSYS2 shell 内导出 `GOPROXY=off`、`GOMODCACHE=C:/Users/32360/go/pkg/mod`、`GOTOOLCHAIN=local`，复用缓存模块离线完成。固定引擎 `cc101cd8…` 未覆盖。

新增探针（`tools/Stage33Validation/native_dual_probe.py`，输出 `local-mugen/stage33-native-dual-r1`）：

| 场景 | 结果 |
| --- | --- |
| `dual-1050-300` | 双方同帧 1050；1070 Helper 在 frame 20 生成；frame 35 双双转入 1075，标准 Projectile 相杀并释放 `numproj` |
| `mirror-dual-1050-300` | P1 +150 面向左、P2 -150 面向右；双方朝内生成（±73.8）并在 frame 35 相杀 |
| `seq-1050-300` | P1 frame 6、P2 frame 36；双方实体在 frame 50 共存，frame 51 相杀释放 |
| `refire-dual-1050-300` | frame 35 相杀释放后，双方 frame 71 重新 1050，第二发 frame 85 生成、frame 99 再次相杀 |
| `c300-cancel2-60` | State 300 接触后 `var1=2`；button 在 frame 45、frame 46 取消入 1050；1070 在 60 生成、66 命中 |
| `c300-reject-60` / `c300-reject2-60` | 接触前 frame 28 / 接触窗口后 frame 60 的波动命令均不进入 1050 |
| `c310-cancel-60` | State 310 接触后 frame 21 取消入 1050；1070 在 35 生成、43 命中 |
| `c310-reject-60` | 窗口后 frame 30 的命令不进入 1050 |
| `r1210-wave-160` | P2 在 frame 34 进入 1210，但 1070 标准 Projectile 不被反制；P2 被命中（1000→916），P1 未受反制 |

## 双席 5 单位与 300 格挡 3 tick 的首因（2026-12-06）

原版 probe 在首个 fight tick 会把双方从 ±150 钳制到 ±145：KFM 舞台 `screenleft/screenright=15`，320px 视口下摄像机屏幕边界为 ±145，位置直接钳制而速度仍为 0。Vulkan 夹具用 `--stage-bounds=-160,160` 不模拟这层屏幕边缘，因此实体 X 差 5。验证器改用原版 `after-globalTick[0]` 的有效起点（该场景 ±145），物理输入帧、请求距离与后续黄金轨迹均不变，也未增加位置容差。

300 格挡链同理：原版相机跟随 P2 滑退到 168.689（随后继续到 232.575），Vulkan 固定 ±160 边界把 P2 截在 160，导致 1070 提前 3 tick 接触。验证器按参考场景根位置的最大范围给出静态边界（该场 ±233），并新增格挡接触位置断言（固定点 0.01 口径）。修复后接触 tick 89、格挡位置 168.684 对原生 168.689。

## 1070 标准 Projectile 的生成时伤害锁存

原版 1070 的 Projectile 控制器在生成时求值 `damage = floor(((ifelse(root,var(6),13,11)-root,var(21))*root,fvar(7))*root,fvar(0))`，此后只应用攻击/防御/受击倍率。NewKOF 之前用命中帧的 DamageScript 重算，导致 c300-cancel2 用命中帧 variance=1 得到 74；原版生成帧 variance=2 锁存 raw 86，防御 97/100 后实扣 67。

新增 opt-in `latchesDynamicDamageAtSpawn`（仅 Stage33 1070 设置）：生成 tick 用 `EvaluatePayload` 锁存 raw 与反击标记，接触时用 `ApplyPayload` 只应用 4/5 攻击与 97/100 受击倍率。阶段 14–26 的 1020 Helper 不设置该标志，继续命中帧求值，历史冻结结果不变。验证器的期望同样改为生成 tick 操作数 + 整数 payload 取整顺序。

## 1210 与标准 Projectile

`Terry-S.cns` 的 1210 ReversalDef 为 `reversal.attr = SCA,AA,AP`；1070 生成的标准 Projectile HitDef 为 `attr = S,SP`。`SP` 不属于 `AA/AP`，原版反制只覆盖空中攻击/空中投射物，不匹配地面特殊投射物。原版 probe 也确认 1210 期间 P2 仍被 1070 命中，P1 没有进入受反制状态。不能因为外层是 Helper 1070 就推断其标准 Projectile 可被 1210 反制。candidate mode2 profile 与 Stage32 父级一样不含 1210 move，因此不存在 1070 被 1210 反制的 Vulkan 场景；默认模式 reversal 合约由阶段 14–26 冻结回放覆盖。

## GPU 像素与实时合同

```powershell
$godot --path . --rendering-method forward_plus --rendering-driver vulkan `
  res://tests/fixtures/mugen/SpriteSmoke.tscn -- --gpu-pixels
```

2026-12-06 该命令在最终构建上 exit 0、无 ERROR、输出 `MUGEN_GPU_PIXELS_PASS`（`local-mugen/stage33-vulkan-pixels-r7.log`，SHA-256 `4ac18355…`）。此前超时来自错误的启动参数/隐藏窗口路径，不是夹具断言问题。

实时 60 FPS 采用阶段 31 合同：采集前最后一个样本与采集后最后一个样本均 ≥ 请求 FPS−5，禁止采样窗口内逻辑丢帧。隔离 whiff 场景（warmup 240、windowing 300）在最终构建上得到合同样本 `[60,48,60]`（最后采集前/后均为 60）、backlog `[]`、captures 1、entities 221（`local-mugen/stage33-realtime60-r17`）；30 FPS 为 `[25,31,30]`（≥25，`stage33-realtime30-r14`）。
