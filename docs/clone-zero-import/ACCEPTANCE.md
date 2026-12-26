# 假零（Clone Zero / CloneZero2000）导入 · 第一/第二/第三/第四/第五/第六/第七/第八/第九阶段验收

- 工作树：`build/isolated/clone-zero`
- 分支：`codex/clone-zero-import`（第五阶段 `4a3b920`、第六阶段 `1ad2c26` 已推送；第七阶段基于 `1ad2c2611138bc5d16c8f8db3eaf4dc1a23ae77d` 完成并普通推送；第八阶段基于 `e17dcddcb0e84f0ec73fb1402092c348ca3ad66e` 完成并普通推送；独立复审 `6897663` 已于 `3335eba`/`a7d597b` 择取并普通推送；第九阶段紧急回避基于 `a7d597b`）
- 基线：第一阶段 `8923bbe`；第二阶段合并 `origin/main` 的 RB2 修复 `28363a1`；第三阶段基线 `b3e7226`；第四阶段基线 `f5d9d7a`；第五阶段基线 `8e10425`；第六阶段基线 `4a3b920`；第七阶段基线 `1ad2c2611138bc5d16c8f8db3eaf4dc1a23ae77d`；第八阶段基线 `e17dcddcb0e84f0ec73fb1402092c348ca3ad66e`
- 复用：R19Q 假零素材、绑定审计、提交 `a29be06`（未重复解包）
- 可见性：`data/roster.json` 中 `CloneZero2000.hidden` 保持 `true`
- 正式包：未改动；第一阶段独立候选包 `build/clone-zero-candidate-20261225` 保持原样，第三/四/五/六/七/八阶段未重新导出
- 全量回归：`dotnet test tests/BattleCore.Tests/BattleCore.Tests.csproj -c Release` → **4805 通过 / 0 失败 / 0 跳过**（第七阶段 4703 基础上第八阶段净增 31 项，第八阶段独立复审 22 项，复审快照版本补验 7 项，第九阶段紧急回避与双席/边界/投技/墙角补证共 45 项）
- 原生对照：`docs/clone-zero-import/native-probe.json` 共 **116** 个用例；探针 `v9` 逐帧时间线、116 例严格观测契约全部通过门禁（P1 非零 **31** 例、P2 全 0，`test_native_gate.py` 12 项 OK）；第九阶段复审扩为 `dodge-native.json` **44** 例（`tools/CloneZero/dodge_probe.py`，同一固定运行时/授权源哈希核验）
- 第九阶段 Godot 逐帧动画验收：`docs/clone-zero-import/godot-dodge-audit.json`（真实 `J+U` 键入触发 Special700；`idle→move_700→idle`，action 700 tick 0..32 与 `move_700` 帧表 33 项逐拍一致）
- 第八阶段 Godot 逐帧动画验收：`docs/clone-zero-import/godot-air-combo-audit.json`（真实 `K+I` 键入触发地面 250，P2 渲染 `air_combo_231(231)→air_combo_232(232)→air_combo_5120(5120)` 序列与 tick 集合精确匹配；原 GroundSlam Godot 审计复跑结果不变）
- 实际 Godot 逐帧动画验收：`docs/clone-zero-import/godot-launch-audit.json`（真实 Godot Game 壳 Vulkan + 真实逻辑帧按键；P2 被 260 命中高空目标并逐帧验证 `launch_Shake→Lift→Rise→Fall→Impact→Bounce→LyingImpact→Lying→Wakeup`）

## 1. 原包核对与绑定修复（第一阶段保留）

原包：`local-mugen/r17/raw/clone-zero-2000/V1.3克隆Zero（2000版）`
（`Zero2k0Boss.def` / `Zero2k0.cmd` / `Zero2k0.cns` / `Zero2k0_common.cns` / `Zero2k0_-2.cns` / `Zero2k0.air` / `Zero2k0.sff`）。

- 素材审计复用 R19Q：`visual.pixelMismatch = 0`、`dimensionMismatch = 0`、`rawFileMismatches = []`、`binding.issueCount = 0`，证据 `asset-audit.json`。
- 蹲姿 `crouch` 绑定 action 11（源 AIR 11 复用 group 0 帧，去掉紫色剪影）；站防待机 `guard=130`；新增站防受击 `block_hit=150`；蹲防受击 `guard_crouch=151`；`presentation.states.Blockstun = block_hit`。

## 2. 已实装招式（18 普通技（含 250 地面 CD）+ 防御取消 CD 255 + 投技 C/D + 移动/防御/受击/倒地/起身；250/255/230/640 受击反应见第 14 节）

| 源 State | 招式 | 指令 | 起手/生效/收招 | 伤害（普通/反击，源 Ceil 公式） | 硬直 | 防御硬直 | 停顿（命中/防御） | 击退 | 回气（攻/受） | 防御高度 | 原生普通伤害 |
| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |
| 200 | 5A 远 | 5A | 3/4/7 | 56 / 69 | 11 | 9 | 0,1 / 0,1 | 5.75 | 62 / 20 | Mid | 56 |
| 205 | 5A 近 | 5A | 3/4/7 | 56 / 69 | 11 | 9 | 0,1 / 0,1 | 5.75 | 62 / 20 | Mid | 56 |
| 210 | 5C 远 | 5C | 13/5/16 | 125 / 145 | 19 | 18 | 44,44 / 32,30 | 10.35 | 125 / 20 | Mid | 125 |
| 215 | 5C 近 | 5C | 6/5/16 | 125 / 145 | 19 | 18 | 44,44 / 32,30 | 10.35 | 125 / 20 | Mid | 125 |
| 220 | 5B 远 | 5B | 3/4/14 | 56 / 69 | 11 | 9 | 0,1 / 0,1 | 5.75 | 62 / 20 | Mid | 56 |
| 225 | 5B 近 | 5B | 3/3/13 | 56 / 69 | 11 | 9 | 0,1 / 0,1 | 5.75 | 62 / 20 | Mid | 56 |
| 230 | 5D 远 | 5D | 7/11/30 | 118 / 132 | `p2stateno` 231 | 18 | 本地 10,0 / 10,9（源 11,11 / 11,9） | AirCombo 231→232→5120（空中水平 8、232 滑行、5120 起身 27） | 125 / 20 | Mid | 118 |
| 235 | 5D 近 | 5D | 5/10/24 | 118 / 132 | 19 | 18 | 11,11 / 11,9 | 10.35 | 125 / 20 | Mid | 118 |
| 400 | 2A | 2A | 3/4/25 | 56 / 69 | 11 | 10 | 11,11 / 11,9 | 5.75 | 62 / 20 | Low | 56 |
| 410 | 2C | 2C | 13/5/16 | 125 / 145 | 19 | 18 | 44,44 / 32,30 | 10.35 | 125 / 20 | Mid | 125 |
| 420 | 2B | 2B | 3/4/25 | 49 / 63 | 11 | 10 | 11,11 / 11,9 | 5.75 | 62 / 20 | Low | 49 |
| 430 | 2D | 2D | 9/5/27 | 118 / 132 | 击飞 | 18 | 11,11 / 11,9 | 击飞 2/8.5/0.55 → 倒地31/起身27；防御击退 10.35 | 125 / 20 | Low | 118 |
| 600 | jA | jA | 3/12/1 | 69 / 83 | 11 | 10 | 11,11 / 11,9 | 5.75 | 62 / 20 | High | 69 |
| 610 | jC | jC | 3/12/1 | 118 / 132 | 19 | 10 | 11,11 / 11,9 | 5.75 | 125 / 20 | High | 118 |
| 620 | jB | jB | 3/12/1 | 69 / 83 | 11 | 10 | 11,11 / 11,9 | 5.75 | 62 / 20 | High | 69 |
| 630 | jD | jD | 3/12/1 | 125 / 125 | 19 | 10 | 11,11 / 11,9 | 5.75 | 125 / 20 | High | 125 |
| 640 | jCD | C+D（空中） | 3/12/1 | 132 / 132 | `p2stateno` 231 | 22 | 本地 10,0 / 10,9（源 11,11 / 11,9） | AirCombo 231→232→5120（本地与 trace `hp`/`sh` 对齐）；防御击退 4 | 166 / 20 | Mid | 132 |
| 250 | 地面 CD | C+D（地面/蹲姿 `jCD`） | 9/7/36 | 145 / 166（反击静态源式*） | `p2stateno` 231 | 21（源滑硬 21） | 本地 10,0 / 10,9；`guard.ctrltime` 21→blockstun 22 | AirCombo 231→232→5120；源 `guard.velocity` -13.75 | 166 / 20 | Mid（`guardflag=M`） | 145 |
| 255 | 防御取消 CD | `gcCD`（150/152 shake 中 C+D，`Power>=1000`） | 8/6/30 | 0 / 0 | `p2stateno` 231 | 21 | 本地 10,0 / 10,9 | `Pause(10,10)`；`NotHitBy SCA`（本地 tick 0..12）；扣气 1000 仅一次；AirCombo 231→232→5120 | 166 / 20 | Mid | 0 |
| 800 | 投技 C | 前/后 + C | 1/1/52（总 54） | 187（第 49 tick） | 捕获 53 tick | — | 0 | 释放 (4,6)/重力0.4，朝投技者身后 | 0 / 0 | 不可防御 | 187 |
| 800 | 投技 D | 前/后 + D | 1/1/52（总 54） | 187（第 49 tick） | 捕获 53 tick | — | 0 | 同上 | 0 / 0 | 不可防御 | 187 |

*250 `counter=24` 对应源公式 `Ceil(24*1000/145)=166` 的静态推导；原生从待机入 250 在 `Time=0` 锁存伤害时 `var(5)` 尚未写入 3（实测普通伤害 145，`counterUsesPreviousState` 与全普通技一致）；255 `damage=0` 故反击也为 0。

说明：反击列是源公式 `Ceil((base+var(5))*fvar(1)*1000/145)` 的精确结果（第二阶段已用 `hitDefRounding=ceil` 替换第一阶段 7×125/126 近似，5C/2C 反击由 146 修正为 145）。**原生 Ikemen 实测**中，普通技 HitDef 在 `Time=0` 锁存伤害时 `var(5)` 尚未由 State -2 写入（见第 3 节），因此原生 5A/5C/2C 反击实际伤害为 56/125/125。**第三阶段已通过 `counterUsesPreviousState` 锁存对齐这三条原生值**（见 8.2 节）；`HitDefDamageRoundingTests` 仍保留源公式 145/69 的 Ceil 数学回归，用于后续非入口帧 HitDef 执行。未逐项实测的反击值（如 5D/2D/空中技）在表中按源公式静态推导，已明确标注。

### 取消（第二阶段更新）

- 5A/5B（200/205）→ 5A/5B（近/远按距离优先）与 2A/2B：
  - 空挥：`requiresWhiff=true`，窗口 7..13（`AnimElem=5,>=0` 到招式结束）。
  - 接触：`requiresHitConfirm/requiresBlockConfirm=true`、`minimumContactAge=5`、`maximumContactAge=8`（精确 `MoveContact=[5,8]`），窗口 8..13。
- 2A/2B（400/420）→ 2A/2B：源 `!MoveContact && AnimElem=7,>=0 && AnimElem=15,<0`，即 `requiresWhiff=true` 窗口 11..26（含自身重入 `allowSameMove=true`）。
- 5C/5D/2C/2D/全部空中技仍无普通技取消（与 CMD 一致）。
- 260/265 取消路由仍阻塞（见第 4 节）；未伪造 6A 指令或占位招式。

### 移动 / 防御 / 受击 / 倒地 / 起身

- 移动参数与第一阶段一致；`shortHopCanGuard=false`，普通大跳空中防御仍为已知阻塞（NoAirGuard）。
- 防御高度 Low/Mid/High 按源 `guardflag`；原生验证 2A 破站防、jA 破蹲防、其余对应姿态可防；镜像与墙角防御均通过原生对照。
- 受击/倒地/起身通用状态时长与原生一致；已知差异见第 3 节与 `BLOCKED_CAPABILITIES.md`。

## 3. 第二阶段：原生证据门禁修正与新增原生对照

工具：`tools/CloneZero/native_probe.py`、`native_compare.py`、`analyze_native.py`，复用 R19T 隔离插桩 Ikemen 运行时；P1/P2 均为原版假零，P2 无输入或仅防御，临时 stage 控制 `p1startx/p2startx/p2starty` 与镜头/边界。

### 3.1 证据门禁（`native_compare.py`）

- 缓存清单 `build/clone-zero-native/manifest.json` 记录并核对：引擎 `Ikemen_GO.exe` SHA-256、插桩源码 `src/r19t_probe.go` SHA-256、原包全部文件 SHA-256、临时 stage SHA-256、完整 scenario 载荷（`name/maxFrames/seed/inputs/suppressAi/p2Life`）。
- 复用旧 trace 前必须同时通过：scenario 文件逐字段一致、trace 仅含 1 条 `start` 与 1 条 `done`（`frame=maxFrames-1`、`rs2FirstFrame>=0`）、stderr 含 `R19T_PROBE_DONE <name>` 且无 `R19T_PROBE_ERROR`、以及每个用例的实际状态契约：
  - `hit_*`：P1 进入预期 State、P2 进入 5000..5199、伤害等于预期、P1 完整恢复 State 0；
  - `whiff_*`：P1 进入预期 State、P2 从未进入命中/防御受击态且生命不变、P1 完整恢复；
  - `block_*`：P2 进入 150..153、未进入命中态、伤害 0、P1 完整恢复；
  - 投技：P1 进入 810、P2 进入 820/822、伤害 187、P2 恢复；
  - 反击：记录并断言 `var(5)` 在命中帧 >0、`fvar(1)=1`、`HitDef.hitdamage` 与真实伤害一致；
  - 镜像/墙角：P1 面向、P2 位移方向与 ±1000 钳制。
- 任一字段不匹配即重跑；重跑仍失败则退出并打印原因，不再出现“文件非空即复用”。
- 插桩新增只读字段：`an/ae/at`（动作与元素）、`v5/fv1/fd/cd`（var5/fvar1/最终防御/自定义防御）、`ghd/gvx/gvy`、`hd/hgd`（HitDef 伤害）；新增 `p2Life` 初始血量覆盖与 `suppressAi`（跳过 State -3 BossAI，避免原版假零 BossAI 在防御解除后自动出招污染 P2 假人数据）。引擎/插桩/原包哈希均记录在 `native-probe.json.gate`。

### 3.2 空挥近身纵向不相交（修正 whiff_205/215/225/235）

- 旧问题：这 4 个用例实际以远距离触发 200/210/220/230，未测到近身版本。
- 修正：`p2startx=-30`（水平近身，`P2BodyDist X` 命中近身分支）且 `p2starty=-200`（P2 在真实 stage 坐标上高于 P1 攻击框，纵向完全不相交），P2 保持 State 0/生命 1500。断言 P1 确实进入 205/215/225/235、P2 无命中/防御状态、无伤害且 P1 完整回到 State 0。4 例均通过。

### 3.3 反击、目标防御修正、投技、左右席与边界

- **5C/2C 反击**（`counter_5c_near`、`counter_2c`，P2 先出招且攻击挥空，P1 的 `Time=0` HitDef 在 P2 攻击中锁存）：
  - 命中帧 P1 `var(5)=3`（入口帧为 0）、`fvar(1)=1`、`HitDef.hitdamage=125`、真实伤害 **125**（不是 145）。原因：Ikemen 执行顺序为 State -2 → `stateChange2()` → 当前 State，进入招式的首帧 State -2 仍看到旧 StateNo，`var(5)` 到第 2 帧才写入，而 `Time=0` HitDef 已在首帧锁存 125。
  - 目标防御修正：`p2Life=1050` 时第一击用 `finalDefense=1.0`（未进受击态，DefenceMulSet 的 onHit 延迟）造成 125，生命 925 进入 [888,999] 档后、受击态中 `finalDefense=1.042`（0.96 档）；`defense_5a_chain` 进一步实测第二击在受击态按 1.042 结算：56 → **54**（1050→994→940）。
- **5A 反击**（`counter_5a_far`）：命中帧 `var(5)=2`、`fvar(1)=1`、`HitDef.hitdamage=56`、真实伤害 **56**（同样锁存原因）。
- **C/D 投技**：`throw_C_hit`、`throw_D_hit` 均实测 810/820/822 状态、第 49 tick 伤害 187、第 53 tick 释放、抓取→站立 162 帧。
- **左右换边**：`mirror_hit_200`（P1 在右朝左，命中/击退方向镜像）与 `mirror_block_200`（P2 镜像防御）通过。
- **边界**：`corner_right_hit_210` / `corner_right_block_210`（P2 钳制 +1000）与 `corner_left_hit_210` / `corner_left_block_210`（P2 钳制 -1000）通过；命中伤害 125、防御伤害 0。
- **State 260/265 逐帧对照**：`special260_hit`（125）、`special260_whiff`、`special265_from_2a_hit`（2A 56 + 265 90 = 146）、`special265_from_5c_hit`（125+90=215）、`special265_from_5c_block`（0）见第 4 节。

### 3.4 原生时序核对（第二阶段新增）

- 5A 链：1050→994（56）→940（54），受击态防御倍率 1.042。
- 5C 命中 63 帧 / 防御 48 帧；5D 230 命中→站立 91；2D 430 101；jCD 640 91；投技 49/53/162（均保持第一阶段结果）。
- 265 命中：2A 取消路径 P1 400 命中后经 hitstop 在 rel20 进入 265，Active 在 rel33 命中；P2 命中→站立 30 帧（含 11 帧命中停顿）；265 自身总 34 tick（13/3/18）。265 防御：P2 在 5C 防御 hitstop 后仍持防御输入，265 被防御（State 150→151→140），伤害 0。
- 260 命中：P1 260 总 40 tick（19/3/18）；P2 5000→5030(y=20)→5050(y=41.1)→5100→5101→5110→5120→0，从命中到站立 94 帧。

### 3.5 仍存在的原生差异（已登记，未伪造为一致）

- 反击伤害：第三阶段已通过 `retainedHitDef` + `counterUsesPreviousState` 对齐原生 5C/2C=125、5A=56（`var(5)` 在命中帧已为 3/3/2 但未进入已锁存 HitDef）；见 8.2 节。
- 5D/jCD 的 `p2stateno 231/232` 自定义受击动画仍以通用击飞/倒地近似；232 滑行位移与 AIR 动画未播放。
- 2D 的 5070/5071→5110 仍用通用击飞/倒地近似。
- 投技 810 tick 54..77 尾部动画未在锁定后播放；800 空挥转 215/235 少 1 tick 状态 800。
- 蹲防待机 131 与防御进出 120/140 未单独呈现；受击 animtype 未区分。
- 260/265 第二阶段未实装；第三阶段已解锁取消专用路由与可表达部分，260 弹地/var(9)/Width/AttackDist/priority 仍阻塞（第 9 节）。

## 4. 第二阶段：State 260/265 幻魔刻翔审计（第三阶段已解锁取消专用路由，见第 9 节）

- 入口（不按名字猜键）：`Zero2k0.cmd` L768–L820 的真实 Command 定义是 `Command = "x" && Command = "holdfwd" && Command != "holddown"`（`x` 为物理键 LightPunch，`holdfwd` 为按住前，`!holddown` 排除下方向；逻辑组合键为“前 + A”，非方向指令）。260 入口为 `Ctrl || StateNo=[100,101]`，或从 200..430 空挥取消（各状态有精确 `AnimElem` 窗口）；265 仅能从 200/205/220/225（`MoveContact=[1,3]`）或 210/215/230/235/400/410/420/430（`MoveContact=[1,5]`）取消，另有 265 自身 `MoveContact=[1,5]` 重入与 265 空挥 `AnimElem=8..9` 转 260。
- 源码关键行（`Zero2k0.cns`）：
  - 260：Statedef L1323；全局 -2 `VelSet x=0 if !(PrevStateNo=[200,700))` L1334–L1337、`VelSet y=0` L1340–L1342、`AttackDist 0 @ AnimElem=9` L1345–L1348、`Turn @ Time=0 && P2Dist X<0` L1350–L1353；`Width edge=20,0 @ AnimElem=3..4` L1355–L1357；`PosAdd x=8 @ AnimElem=6,=1 / 7,=1` L1406–L1410；HitDef L1370–L1404（`!var(9) && AnimElem=8`、`damage=Ceil((18+var(5))*fvar(1)*1000/145)`、`animtype=Up`、`ground.type=Low`、`guardflag=H`、`priority=6,Hit`、`pausetime=11,11`、`guard.pausetime=11,9`、`ground.hittime/slidetime/guard.ctrltime=17`、`air.hittime=60`、`air.fall=1/fall=1/fall.recover=0`、`ground.velocity=-1/0.85,20`、`guard.velocity=-10.35-(var(12)||var(13))`、`air.velocity=2,20`、`yaccel=.55`、`getpower 285,285`、`givepower 20,20`、`ID=260`）；`End ChangeState 0 @ AnimTime=0` L1418–L1421。
  - 265：Statedef L1426；全局 -2 `VelSet y=0` L1436–L1438、`AttackDist 0 @ AnimElem=9` L1441–L1444、`Turn` L1446–L1449；`Width edge=20,0 @ AnimElem=3..4` L1451–L1453；`PosAdd x=8 @ AnimElem=6,=1 / 7,=1` L1499–L1503；HitDef L1466–L1498（`!var(9) && AnimElem=8`、`damage=Ceil((13+var(5))*fvar(1)*1000/145)`、`animtype=Hard`、`ground.type=Low`、`guardflag=M`、`priority=5,Hit`、`pausetime=11,11`、`guard.pausetime=11,9`、`ground.hittime/slidetime/guard.ctrltime=17`、`air.hittime=60`、`air.fall=1/fall.recover=0`、`ground.velocity=-10.35-(var(12)||var(13))`（无 y 分量，未设 fall=1）、`air.velocity=-4-(var(12)||var(13)),-7.5`）；`End` L1511–L1514。
  - AIR：Action 260（40 tick，Clsn1 在 tick 19..21）、Action 265（34 tick，Clsn1 在 tick 13..15）；`PosAdd` 对应 260 tick15/17、265 tick9/11；`Width(edge)` 对应 260 tick3..6、265 tick3..4；`AttackDist(0)` 对应 260 tick22、265 tick16。
- 原生逐帧实测（`native-probe.json` 与 `build/clone-zero-native/special260_*` / `s265_*` trace）：
  - 260 命中：P1 于 rel6 进入 260，x 在 tm17/tm19 从 -70→-62→-57（含推挤修正），Active 命中于 rel25；`HitDef.hitdamage=125`，P2 生命 1500→1375；P2 `5000(0..11)→5030(y=20)→5050(y=41.1)→5100→5101(y=20→0)→5110→5120→0`，命中→站立 94 帧，P1 260 总 40 tick 后回到 0。
  - 265 命中（2A 取消）：P1 400 命中 rel9，hitstop 后 rel20 进入 265，x 在 tm12/tm14 从 -70→-62→-54，Active 命中 rel33（`HitDef.hitdamage=90`，P2 1444→1354）；P2 5000(0..11)→5001(滑行 18 帧)→0，命中→站立 30 帧，P1 265 总 34 tick。
  - 265 命中（5C 取消）：P1 215 命中 rel12，hitstop 后 rel56 进入 265，rel69 命中（90），P2 1375→1285；P1 265 于 rel100 回到 0。
  - 265 防御（5C 防御后取消）：P2 在 rel12 防住 215，rel44 取消 265，rel57 防住 265（State 150→151→140，伤害 0）；P2 因无 guard.velocity，按 Ikemen `char.go:946` 默认取 `ground.velocity.x`（-10.35，摩擦 0.85），故防御滑行速度 10.35（与 5C 初速相同，不是保留已衰减的旧速度）。
- 第二阶段审计时仍缺共享运行时能力（第三阶段已落地取消专用路由 `cancelOnly` 与 265 防御滑行默认；260 地面弹地、`var(9)`、`Width(edge)`、`AttackDist`、priority 仍阻塞，见第 9 节）：
  1. **向下地面速度与地面弹地反应**：260 `ground.velocity y=+20`（向下砸地）及 `5030→5050→5100→5101→5110→5120` 弹地序列；`AttackDefinition` 的击飞只接受非负大小且语义为向上，`DiveSlam` 又要求 `launchOnAirborneOnly`（仅空中目标），无法表达地面目标向下速度与弹地。
  2. **取消专用招式路由**：第二阶段时缺少“不可中立选招但可被取消匹配”的通用上下文招式路由；**第三阶段已通过 `MoveDefinition.CancelOnly`（JSON `cancelOnly`）实现**，265 只在合法接触取消时由 6A 匹配，中立/行走/跑步 6A 走 260，不再借用 `IsFollowUp`（见 9.1 节）。
  3. **`var(9)` 精确语义**：`!var(9)` 不是简单“目标处于空中受击”，而是“本次/特定招式命中过空中或 250/255/260/430/640/1005 等目标状态”的跨帧角色级锁存，并在目标 Ctrl / 离开受击 / 5120 等条件下复位；现有 `rejectsFallingTargets/rejectsLyingTargets` 只是近似。
  4. **`Width(edge=20,0)`**：引擎无 widthEdge/舞台边缘宽度字段，260/265 在 tick3..6 / 3..4 的边缘宽度改写无法表达（非墙角时对命中框/受击框无影响）。
  5. **`HitDef priority`（6,Hit / 5,Hit）与模式变量 `var(12)/var(13)`**：同第 2/6 条阻塞。
  6. **265 防御滑行保持语义**：源 265 无 `guard.velocity`，防御时不重置目标既有滑行速度；NewKOF 每次进入 Blockstun 都会重设速度，无法表达“无 guard.velocity 时保持原速度”。
  7. **265 空中分支**：`air.velocity -4,-7.5`、`air.hittime=60`、`air.fall=1`、`fall.recover=0` 因 `var(9)` 阻止接触取消后命中空中目标，正常 1v1 路径不可达；按源静态推导登记，未实测。
- 第三阶段已翻转/替换的回归：`CloneZeroSpecialBlockersTests.State260And265RoutingIsImplementedWithoutFakingBlockedPieces`、`NeutralSixAEntersState260`、`AuthoringAndMoveListExposeCancelOnlyAndGuardVelocityDefault`；仍保留的阻塞断言：`State260NeedsDownwardGroundVelocityAndGroundBounceReaction`；路由功能回归见 `CloneZeroSpecialRoutingTests`、`CancelOnlyRoutingTests`、`GuardVelocityDefaultsTests`。
- 其余 14 路由依赖图已补全（`specials-audit.json`，evidence 不再截断）：逐路由记录可达状态图、边、控制器计数、HitDef 全量次数/参数（如 2000 有 30 个 HitDef）、HitBy/NotHitBy、Pause/SuperPause、TargetState/TargetBind/TargetLifeAdd/TargetDrop、Helper 状态机、Projectile、触发器中 StateNo 引用与全局 State -2 控制器统计。

## 5. 第二阶段新增的两类通用可选配置（已在本分支实现并全量回归）

### 5.1 精确 HitDef 伤害 Ceil 取整

- 数据：`damageRules.hitDefRounding` 可选 `"legacy"`（缺省，旧角色行为不变）或 `"ceil"`；Clone Zero 配置 `baseScale=1000/145`、`attackMultiplier=1/1`、`hitDefRounding="ceil"`。
- 运算位置：近战 HitDef 载荷走 `EvaluateMeleePayload/ApplyMeleePayload/ComputeMelee`；Ceil 模式在原表达式位置 `ceil(quotient * BaseScale * AttackMultiplier)` 取整（模式倍率 `fvar(1)` 以 `attackMultiplier` 进入 Ceil 内），之后才应用受击方防御/受击修正（保持 `RoundAppliedDamage` 最近舍入与最小 1）；零伤害保持 0。**第三阶段将投技取整拆为独立显式配置 `damageRules.throwRounding`（缺省 `"legacy"`，可选 `"ceil"`）**：`hitDefRounding` 只影响近战 HitDef；Clone Zero 同时配置 `hitDefRounding="ceil"` 与 `throwRounding="ceil"`（投技 27→187）；只开 HitDef Ceil 时投技仍为 186；飞行道具仍走 `EvaluatePayload/ComputeEntity/ApplyEntityChip` 旧顺序，不受两个开关影响。
- 贯通：`DamageRulesDto` JSON、`FighterDataLoader` 解析与非法值校验（字段路径 `damageRules.hitDefRounding`）、`FighterAuthoringView.DamageRules`（`AuthoringDamageRules`）、`MoveListRow.HitDefRounding`；AI 估算同步 Ceil。
- 回归：`HitDefDamageRoundingTests`（5 项）覆盖正常/反击不同基数（8/10、18/21、17/19、13）、零伤害、模式倍率 5/4（Ceil 156/182 vs Legacy 155）、受击方防御 1/2 与受击修正 3/4（63/47/73）、投技/飞行道具旧顺序与 `throwRounding` 独立性、JSON/校验/编辑器/出招表贯通；`CloneZeroImportTests.CounterHitDynamicDamageMatchesSourceCeilFormula` 在第三阶段改为断言原生入口锁存 5C=125、5A=56（见 8.2 节）。

### 5.2 取消条件 `minimumContactAge` / `requiresWhiff`

- JSON/加载/校验：`CancelDto` 与 `ReservedCancelDto` 新增可选 `minimumContactAge`（≥1）与 `requiresWhiff`（默认 false）；构造函数校验区间下界≤上界、接触年龄必须配合命中/防御/反击确认且不能与 `allowWhiff/requiresWhiff` 混用、`requiresWhiff` 不能与确认条件混用；未知/非法组合抛错。
- 运行时：沿用现有 `MoveElapsedFrames`（HitPause 冻结）作为有效逻辑帧接触时钟；`minimumContactAge` 与 `maximumContactAge` 组成闭区间 [min,max]（默认 min=1）；`requiresWhiff` 仅当当前招式实例无命中/防御/反击确认时可取消；`MoveDefinition.TracksContactAge` 纳入最小年龄；AI 取消评估支持 requiresWhiff 与同招重入。
- 贯通：`AuthoringCancel/AuthoringReservedCancel` 暴露字段（默认 false 不改变旧 JSON 形状）；`MoveCancelSummary` 将 requiresWhiff 规则计入空挥窗口；Clone Zero 取消数据已按源 CMD 改为精确区间与空挥规则。
- 回归：`CancelContactConditionTests`（第三阶段 10 项）覆盖命中/防御/空挥、下界/上界、HitPause 冻结与解冻后缓冲执行、同招重入重置确认与接触时钟、实际注册 6A 后的失效/残留/重入、旧反击确认语义与 min/max、非法配置校验、`ConfirmSatisfied` 闭区间、编辑器字段贯通；`AiGeneralTests.SameMoveWhiffCancel_OnlyRequiresWhiffChangesLegacyAiBehavior` 固定旧角色同招空挥行为不变；Clone Zero 相关测试更新为精确窗口并全量通过。

## 6. 复现步骤

在 `build/isolated/clone-zero` 下执行：

```powershell
# 1) 生成角色配置/绑定/表现
python tools\CloneZero\build_clone_zero.py

# 2) 素材/绑定审计（复用 R19Q）
python -c "import sys,json; sys.path.insert(0,r'tools\R19Q'); sys.path.insert(0,r'tools\R17'); sys.path.insert(0,r'tools\MugenImporter'); import audit_characters as a; from pathlib import Path; r=a.audit_character('clone-zero-2000','CloneZero2000','克隆零',Path('.').resolve()); Path('docs/clone-zero-import/asset-audit.json').write_text(json.dumps(r,ensure_ascii=False,indent=1)+'\n',encoding='utf-8'); print(r['visual']['pixelMismatch'], r['binding']['issueCount'])"

# 3) 必杀/超必杀/MAX 路由完整依赖图审计
python tools\CloneZero\audit_specials.py

# 4) 原生证据门禁原创负例（无需启动引擎；9 项：空移动 trace/265 单次聚合 146/投技错误帧或未恢复/帧断裂/旧指纹/260 逐帧状态动画与 HitPause/260 防御双时钟/反击取消入口 var(5)）
python tools\CloneZero\test_native_gate.py

# 5) 原生对照（需 R19T 隔离探针运行时；86 例，带 trace SHA-256/逐帧连续性/根完整性/逐事件门禁）
python tools\CloneZero\native_compare.py
python tools\CloneZero\analyze_native.py

# 6) 全量回归（4617 项）
dotnet test tests\BattleCore.Tests\BattleCore.Tests.csproj -c Release --nologo
```

## 7. 提交记录（第二/第三阶段）

第二阶段：

- 合并 `origin/main` 的 `28363a1`（RB2 Double Kong 修复），保留本分支角色成果。
- 原生证据门禁与新增对照（`native_compare.py`/`native_probe.py`/`analyze_native.py`/`native-probe.json`）。
- 精确 HitDef Ceil 取整配置（核心、JSON/加载/校验/编辑器/出招表、回归）。
- 取消条件 `minimumContactAge`/`requiresWhiff`（核心、JSON/加载/校验/编辑器/出招表、回归、Clone Zero 取消数据）。
- 260/265 审计、阻塞回归与依赖图补全、文档更新。

第三阶段（基线 `b3e7226`）：

- `4e19454` 修复旧反击确认兼容性、AI 同招空挥回归、实际注册 6A 的失效/残留/重入测试与编辑器字段测试。
- `ac8ae4d` 假零 17 普通技入口帧 HitDef 反击锁存（`counterUsesPreviousState`）与独立 `throwRounding` 配置。
- `45eb2b8` 加强原生证据门禁（逐事件校验、帧连续性/根完整性、trace 摘要哈希、负例与脱敏报告）。
- `65e6791` 通用 `cancelOnly` 路由、260/265 数据与 265 防御滑行默认（`guardVelocityDefaultsToGround`）及回归。
- 文档更新（本文件与 `BLOCKED_CAPABILITIES.md`）。

## 8. 第三阶段：取消兼容、反击锁存与证据门禁

### 8.1 取消兼容性修复

- `ContactConfirmation.Allows` 恢复旧规则语义：未配置 `minimumContactAge`/`maximumContactAge` 时，反击确认只需 `frame > reversal.Frame`，不再附加“有效接触年龄 ≥ 1”条件（复现 `frame=4,startFrame=1,elapsed=2,reversal=(3,2,1)` 原版 true、当前修复后 true）；只配置 `maximumContactAge` 时保留历史 `age >= 1` 下界；显式 `minimumContactAge`/`maximumContactAge` 使用闭区间。命中/防御旧规则、HitPause 冻结、编辑器字段回归全部保留。
- AI 同招空挥条件仅在显式 `requiresWhiff` 时启用；旧角色同招命中确认规则在空挥时仍不触发（`AiGeneralTests.SameMoveWhiffCancel_OnlyRequiresWhiffChangesLegacyAiBehavior`）。
- `CancelContactConditionTests.SixAInputIsConsumedAndDoesNotLeakAfterMoveOrFailedCancel` 现在真实注册 6A：测试中立 6A、无取消路线时不残留、已注册但条件失败的取消不泄漏、显式 `allowSameMove` 重入；另增 `LegacyReversalConfirmationDoesNotRequirePositiveContactAge` 与 `AuthoringViewExposesCancelContactConditions`。

### 8.2 普通技反击锁存与投技独立取整

- 逐招核对：17 个普通技的源 HitDef 均为 `!var(9) && Time = 0`（Zero2k0.cns L342/L431/L518/L609/L701/L790/L878/L1053/L1559/L1646/L1734/L1821/L1894/L2013/L2132/L2251/L2370）；Ikemen 顺序为 State -2 → stateChange2 → 当前 State，进入招式首帧 State -2 仍见旧 StateNo，`var(5)` 到第 2 帧才写入，而 `Time=0` HitDef 已在首帧锁存伤害。
- 通用 opt-in：`HitDefExecution.CounterUsesPreviousState`（JSON `retainedHitDef.counterUsesPreviousState`，缺省 false）。仅在执行 tick 为招式首 tick 时启用：若上一状态是带 `DynamicDamage` 的招式（源 var(5) 列表状态）则使用上一帧伤害脚本，否则将反击标记置 0；后续 tick 重新执行 HitDef 仍使用当前 State -2 已见新状态的 CounterAge。该字段已贯通 DTO/加载器/`FighterAuthoringView.AuthoringAttack.RetainedHitDef`。
- 假零 17 普通技全部配置 `retainedHitDef`：`identity=normal{state}`、`ticks=[0]`、`counterUsesPreviousState=true`。原生 5C/2C 反击=125、5A 反击=56 已对齐；同时回归：普通伤害（17 招逐招命中/防御/空挥）、连招 5A→5B 非反击 56、取消入口（旧状态 200 已有 var(5) 资格时新 5B 锁存 69）、同步起手双方均锁存普通伤害、后续 tick 重新执行 HitDef 使用当前反击基数（`PersistentHitDefTests.EntryCounterUsesPreviousStateButLaterHitDefExecutionUsesCurrentCounter`）。
- Ceil 数学回归保留：`HitDefDamageRoundingTests` 仍验证源公式 145/69 及模式倍率、零伤害、受击修正、投技/飞行道具顺序。
- 投技 `TargetLifeAdd` 取整改为独立显式配置 `damageRules.throwRounding`（`"legacy"` 缺省 / `"ceil"`）；`hitDefRounding` 不再隐式影响投技。假零显式配置 `hitDefRounding="ceil"` + `throwRounding="ceil"`（投技 187）；只开 HitDef Ceil 投技仍 186；飞行道具与旧角色行为不变。贯通 JSON/加载校验/Authoring/MoveListRow/AI 估算。

### 8.3 证据门禁（`native_compare.py` / `test_native_gate.py`）

- 逐帧结构校验：`before-command` trace 必须包含 `0..maxFrames-1` 的连续唯一帧；每帧必须恰有 `p=1,2` 两个 root 且含 `st/tm/x/y/lf/mt`；`start/done` 记录、`rs2FirstFrame`、stderr `R19T_PROBE_DONE` 与无 `R19T_PROBE_ERROR` 同时核对。
- 缓存：manifest 每用例记录 `traceSha256`；复用前重算 trace 摘要并与 manifest 比对；每个用例报告含 `traceSha256` 与 `evidenceFingerprint`（引擎/插桩/原包/舞台/场景/kind/trace 摘要的 SHA-256）。部分重跑只合并当前指纹与当前 manifest/摘要均匹配的旧用例，旧指纹证据不会混入新报告。
- 逐事件契约：
  - 移动：真实状态时长/顺序/位移/纵向轨迹（walk 状态 20 30 帧 dx≈92.46；short_hop 40/50/52=5/24/5 帧 yMin≈-42.9；high_jump 5/32/5 yMin≈-74.8；run 20/100/101=2/20/3 dx≈111.9；back_dash 20/105/106=2/16/5 dx≈-89.36 yMin≈-12.6）并恢复 0；空 trace 或未移动拒绝。
  - 2A→265：必须两条伤害事件 `56`（源 400、P1 time 4、HitDef 56、sourceFrame 9）与 `90`（源 265、P1 time 14、HitDef 90、sourceFrame 33），源招式时长 14/44，延迟 3/13，265 进入间隔 11，总伤害 146；单次聚合 146 被拒绝。
  - 5C→265：两条事件 `125`（源 215、time 7、HitDef 125、sourceFrame 12）与 `90`（源 265、time 14、HitDef 90、sourceFrame 69），源时长 50/44，延迟 6/13，间隔 44，总伤害 215。
  - 5C→265 防御：两条 guard 事件（f12：P1 215/time7/HitDef125；f57：P1 265/time14/HitDef90），P2 guard 序列 150→151→150→151，生命保持 1500，无伤害事件。
  - 投技：grab 帧 810/820 tm0；伤害 187 在 `sourceFrame-grabFrame=49`（P1 810 tm49、P2 820 tm49，生命下降在其下一帧）；释放 53（P1 810 tm53、P2 822 tm1）；P2 恢复 162（P1 恢复 79），P1 序列 `[810,0]`，P2 序列 `[820,822,5100,5101,5110,5120,0]`；错误伤害帧或任一方未恢复被拒绝。
  - 260 命中：一条 125（源 260/time20/HitDef125/sourceFrame25），P2 序列 `[5000,5030,5050,5100,5101,5110,5120,0]`，260 时长 50；260 空挥 40 帧且 P2 保持 0。
- 原创负例 `tools/CloneZero/test_native_gate.py` 6 项全部通过：空移动 trace、265 单次聚合 146、265 防御单事件、投技错误伤害帧/未恢复/错误释放帧、trace 帧重复/缺口/根缺失/字段缺失/done 错误、trace 摘要不匹配与旧指纹合并拒绝。
- 75 个原生用例全部按新门禁重跑并写入脱敏报告；gate 指纹保持：引擎 `d15fdabcc85456db2ccc94ea1f3a76d29976023e5ab2a2ca2b8d3a89edf255ac`、插桩 `9449f7c63324bea9797d6818df841f21a599cc9df9a5d4e1a561e6adde04cce0`、原包 `5d65c9159a4949a0aefaec5813fe9250eb135688f764278867c5bd4b16ceb1cc`。

## 9. 第三阶段：260/265 取消专用路由与 265 防御滑行

### 9.1 通用 `cancelOnly` opt-in

- `MoveDefinition.CancelOnly`（JSON `cancelOnly`，缺省 false）不是 `IsFollowUp`：`FindMoves(commandId)` 只返回可中立/跑步选招的招式，`FindCancelMoves(commandId)` 额外包含 cancelOnly；`FighterStateMachine` 取消匹配（普通/优先/保留目标）使用取消候选，中立/跑步/空中/恢复缓冲/AI 中立选招使用可选中立候选。
- 校验：cancelOnly 不能与 `isFollowUp` 组合；必须被某条 `Cancels` 或同指令 `ReservedCancels` 引用；同指令下多个 cancelOnly 变体不参与距离排序歧义校验。
- 贯通：`MoveDto`、加载器、`FighterAuthoringView.AuthoringMove.CancelOnly`、`MoveListRow.CancelOnly`、AI（中立与闪避跳过，取消规划允许）、恢复缓冲（不把 265 当预输入选招）。
- 通用回归 `CancelOnlyRoutingTests`：中立按共享指令选普通招式、命中确认后可取消到 cancelOnly 目标、空挥/中立不选、非法组合与未引用校验、IsFollowUp 仍不可选中/取消。

### 9.2 假零 6A、260、265 数据（源证据驱动）

- 指令 `6A`：`Zero2k0.cmd` L768/L791 `Command="x" && Command="holdfwd" && Command!="holddown"`，即按住前 + LP；`directions=["Forward"]`、`matchHeldDirection=true`、priority 6、`bufferLifetimeFrames=2`、`bufferPolicy.preserveDuringHitPause=true`（原生 5C 命中后 rel13 按下、44 帧 hitstop 后 rel56 进入 265）。验证 Down+Forward+LP 不会误入 260。
- `CloneZero2000Special260`：allowedFrom Standing/Crouching、faceOpponentOnStart；AIR 260 起手 19 / 生效 3 / 收招 18（总 40）；Clsn1 与逐帧 Clsn2 由 AIR 260 生成；PosAdd +8 在源 AnimElem 6/7（tick 15/17，`positionSteps`）；HitDef 在 tick 19（AnimElem=8），`dynamicDamage 18/21` + Ceil，`hitstun=19`、`blockstun=18`，hitstop 命中 10/11、防御 10/9（原生 trace 攻击方状态时间在命中 tick 前进，故后续冻结 10 帧；防守方 11/9 帧），height High（guardflag H），blockKnockback 10.35（guard.velocity -10.35），`groundKnockback=0`，get/give 285/20；**第四阶段**：`launchVelocityX=20/17`、`airLaunchVelocityX=-2`、`launchVelocityY=20`、`launchGravity=0.55`、`knockdownFrames=30`、`wakeupFrames=27`、`forceKnockdown=true` 与 `LaunchGroundSlam` 弹地参数（见第 10 节）。
- `CloneZero2000Special265`：`cancelOnly=true`，AIR 265 起手 13 / 生效 3 / 收招 18（总 34）；Clsn1/Clsn2 由 AIR 265 生成；PosAdd +8 在源 AnimElem 6/7（tick 9/11）；HitDef 在 tick 13（AnimElem=8），`dynamicDamage 13/16` + Ceil（正常 90），`hitstun=19`、`blockstun=18`，hitstop 命中 10/11、防御 10/9，height Mid（guardflag M），`groundKnockback=10.35`、摩擦 0.85（源 ground.velocity -10.35 可表达）；`blockKnockback` 字段**省略**且 `guardVelocityDefaultsToGround=true`（源省略 guard.velocity；Ikemen `char.go:946` `ifnanset(&hd.guard_velocity[0], hd.ground_velocity[0])` 默认取 ground.velocity.x；显式 0 仍保持 0，见 `GuardVelocityDefaultsTests`）；get/give 186/20。
- 假零配置 `continueGroundGuardWhileHeld=true`，允许防御硬直中继续持后防御（匹配原生 5C 防御后 265 第二段防御）。
- 取消路由（全部源 CMD State -1 L768–L812）：
  - 12 个地面普通技 → 265：200/205/220/225 使用 `MoveContact=[1,3]`；210/215/230/235/400/410/420/430 使用 `MoveContact=[1,5]`（`minimumContactAge=1`、`maximumContactAge=3/5`，命中/防御确认）。
  - 265 自身重入：`MoveContact=[1,5]`、`allowSameMove=true`。
  - 265 空挥 → 260：`AnimElem=8..9`（tick 13..15，`requiresWhiff=true`）。
  - 普通技空挥 → 260：按 CMD 各状态精确 AnimElem 窗口（200/205 3..5；210/410 7..9；215 5..7；220/225 4..6；230 4..8；235 4..7；400/420 3..5；430 5..7）。

### 9.3 第三阶段原生对照与功能回归

- 原生逐事件（`docs/clone-zero-import/native-probe.json`）：
  - `special260_hit`：P1 260 于 rel6 进入；伤害事件 sourceFrame 25（P1 260 time20、HitDef125）伤害 125；P2 状态 5000→5030(y=20)→5050(y=41.1)→5100→5101→5110→5120→0；260 时长 50（含 hitstop）。
  - `special265_from_2a_hit`：2A 命中 sourceFrame 9（56），265 于 rel20 进入、sourceFrame 33（90），总 146；400 时长 14、265 时长 44；265 进入间隔 11；P2 5000/5001→0 序列 `[5000,5001,0,5000,5001,0]`。
  - `special265_from_5c_hit`：5C 命中 sourceFrame 12（125），265 于 rel56 进入、sourceFrame 69（90），总 215；215 时长 50、265 时长 44；进入间隔 44。
  - `special265_from_5c_block`：两次防御事件 f12（215/time7/HitDef125）与 f57（265/time14/HitDef90）；P2 guard 序列 150→151→150→151→140→20→0，生命保持 1500；265 时长 44。
  - 投技与移动：见 8.3 节逐事件契约（与原生 trace 完全一致）。
- 假零功能回归 `CloneZeroSpecialRoutingTests`（29 项）：12 个地面普通技命中/防御在接触年龄 1 与上限（3/5）均进入 265、超过上限（4/6）不进入 265/260；中立/行走/跑步/镜像朝向 6A 进入 260 且永不选 265；Down+Forward+LP 不进入 6A；2A 命中取消 265 后命中并自身重入新实例；265 空挥 AnimElem 8..9 转 260、窗口外不取消不泄漏；失败取消输入过期不残留；成功取消消费输入不重复触发；5C 空挥窗口转 260；5C 防御取消 265 后第二段防御成功且 P2 获得 10.35 击退/0.85 摩擦；2A→265 伤害 56+90=146、5C→265 125+90=215、5C→265 双防御 0 伤害；AI 中立不选 265、命中确认后取消规划选 265；镜像朝向取消选 265。
- `CloneZeroSpecialBlockersTests` 第四阶段已更新：260 地面/空中砸地弹地已实装并由 `CloneZeroGroundSlamTests` 逐帧验收；`var(9)`、`Width(edge)`、`AttackDist`、priority 仍保留为未实现能力固定断言。**这些阻塞断言不是功能验收**。

### 9.4 真实已实装 vs 仍阻塞

真实已实装并通过功能回归：

- 17 个普通技（站/蹲/跳）与 C/D 投技、移动/防御/受击/倒地/起身（第一/二阶段，反击入口锁存第三阶段已对齐原生 5C/2C=125、5A=56）。
- 260/265 取消专用路由与可表达部分：共享 6A 中立/行走/跑步/镜像选 260；12 个地面普通技命中/防御按 `MoveContact=[1,3]/[1,5]` 取消到 265；265 自身重入；265 空挥转 260；260/265 起手/生效/收招、AIR 位移/受击框/攻击框、HitDef 伤害（260=125、265=90）、265 地面滑行 10.35/0.85 与省略 guard.velocity 的防御滑行默认、5C→265 双防御事件、2A→265 与 5C→265 连段伤害 146/215；AI、输入缓冲/消费、编辑器、出招表贯通。

仍阻塞（未伪造、未以通过断言冒充验收）：

- 260 地面命中完整反应：源 `ground.velocity` y=+20 向下速度与 `5030→5050→5100→5101→5110→5120` 弹地序列；当前 `groundKnockback=0`、无向下击飞，P2 仅按通用受击处理。
- `var(9)` 跨帧空中连击锁存/复位（`Zero2k0_-2.cns` L247–L285）：260/265/普通技的 `!var(9)` 未建模，可能命中源会限制的空中目标；现有 `rejectsFallingTargets/rejectsLyingTargets` 仅近似。
- `Width(edge=20,0)`、`AttackDist(0)`、`HitDef priority`（260 `6,Hit`、265 `5,Hit`）、模式变量 `var(12)/var(13)` 对 guard/ground/air velocity 与硬直的影响。
- 265 空中分支（`air.velocity -4,-7.5`、`air.hittime=60`、`air.fall=1`、`fall.recover=0`）在正常 1v1 因 `var(9)` 不可达，按源码静态推导登记，未实测。
- 受击/防御自定义状态时间线：265 命中/防御目前使用通用 Hitstun/Blockstun；原生 P2 的 5000/5001 与 150/151 逐帧状态时长/动画未逐帧等价；265 命中后 P2 击退位置与恢复帧未逐帧对齐（伤害、双防御事件、滑行初速/摩擦已对齐）。
- 其余 14 条必杀/超必杀/MAX 路由仍阻塞（第二阶段依赖图见 `specials-audit.json`），第二阶段列出的生命值防御补正、NoAirGuard、p2stateno 231/232、`var(10)/var(11)` 精确窗口、`var(12)/var(13)` 模式状态、墙角反推、受击 animtype、防御进出/蹲防待机等仍由小月推进。

## 10. 第四阶段：guard 默认修复、260 地面砸地弹地、反击锁存补证

基线 `f5d9d7a`；工作树 `build/isolated/clone-zero`，分支 `codex/clone-zero-import`。

### 10.1 `guardVelocityDefaultsToGround` 实证问题与 `cancelOnly` 歧义

- `BattleSimulation.ApplyProjectileHit` 改用 `hit.EffectiveBlockKnockback`（近战与投掷物/ timeline span 同一套有效值）；普通飞行道具无 `SpawnFacing` 且 `VelocityX == 0` 时方向回退到发射者朝向，修复镜像防御方向错误；有速度的普通弹仍按飞行速度方向。近战、普通弹、timeline/span 在左右朝向、省略字段（默认取 ground x）、显式 0、旧数据默认行为均加入 `GuardVelocityDefaultsTests`。
- `AttackDefinition` 在 `guardVelocityDefaultsToGround=true` 时只允许**省略** `blockKnockback`：显式 0 或任意非零（含负数）直接抛 `ArgumentException`，避免 `-1` 被静默忽略；非 opt-in 的负 `blockKnockback` 仍由 `ValidateMagnitude` 抛 `ArgumentOutOfRangeException`。生成器对 265 不再写出 `blockKnockback: 0`。
- `cancelOnly` 组合歧义：`MoveDefinition` 拒绝 `cancelOnly` 与 `isFollowUp`、`guardCancel`、`maxMode` 或 `maxModeCommandIds` 组合；`FighterDefinition` 拒绝保留指令（`reserveGroundInput`）组中出现 cancelOnly 变体；`FighterStateMachine` 的 ReservedCancel 目标显式过滤 `!CancelOnly`，不再按数组顺序误选。`CancelOnlyRoutingTests` 新增别名解析（中立不选、取消显式目标可选）、保留指令含 cancelOnly 拒绝、GuardCancel 与 cancelOnly 共享指令按上下文分离、非法组合校验。

### 10.2 State260 幻魔刻翔地面/空中命中反应（已实装）

- 源证据：`Zero2k0.cns` L1380 `priority=6,Hit`、L1386 `pausetime=11,11`、L1387 `guard.pausetime=11,9`、L1388–L1390 `ground.slidetime/hittime/guard.ctrltime=17`、L1391–L1394 `air.hittime=60/air.fall=1/fall=1/fall.recover=0`、L1395 `ground.velocity=-1/0.85,20`、L1396 `guard.velocity=-10.35-(var(12)||var(13))`、L1397 `air.velocity=2,20`、L1401 `yaccel=.55`；`Zero2k0.cns` L8 `liedown.time=30`；`Zero2k0_common.cns` L1251–L2197 状态 5000/5020/5030/5050/5100/5101/5110/5120；AIR 260/5030/5050/5100/5160/5170/5110/5120。
- 通用显式 opt-in：
  - `LaunchGroundSlam(BounceStartDepth, BounceEndDepth, ImpactHorizontalRetention, LyingHorizontalRetention)` 挂在 `LaunchReactionProfile.GroundSlam`；只允许与 `StartInFall`/`Slide`/`DiveSlam`/`GroundTech`/`AirTech` 互斥；`AttackDefinition` 要求 `forceKnockdown=true`、`launchOnAirborneOnly=false`、正向下幅值 `launchVelocityY`。
  - `AttackDefinition.AirLaunchVelocityX`（可空、带符号的远离攻击者幅值）用于源 `air.velocity` 与地面 `ground.velocity` 水平方向不同的情况；地面使用 `LaunchVelocityX * direction`，空中使用 `AirLaunchVelocityX * direction`。`ResolveAttack` 对 `GroundSlam` 把 `launchVelocityY` 取负为向下速度（绝不改成向上击飞）。
  - `ScriptedLaunchLanding.AdvanceGroundSlam` 逐帧复用现有 phase/动画时钟：Shake(hitstop) → Lift(1 tick, 5030) → Fall(1 tick, 5050，`HitLaunchGravity * TransitionGravitySteps=2`) → Impact(`impactFrames=4`, 5100) → Bounce(19 ticks, 5160；`BounceStartDepth=20`，`BounceVerticalVelocity=4.5`、`BounceGravity=0.4`，`BounceEndDepth=12`) → LyingImpact(3 ticks, 5170) → Lying(27 ticks, 5110；水平 `*0.85`) → Wakeup(27 ticks, 5120)。Impact 前水平 `*0.75`（源 5100 `VelMul x .75`）；LyingImpact/Lying 逐帧 `VelocityX *= 0.85` 并位移。
  - `FighterState` 仅在该 opt-in 的 Lift/Fall/Bounce 允许负 `PositionY`（原生地面下深度），并在 Bounce `GroundCrossed` 与 LyingImpact/Lying 水平滑行放行；`ApplySeparation` 把 GroundSlam Bounce 视为源 StateType=L 的地面推挤参与者（原生 5101 仍与站立对手互相推挤，空中命中 5101 的 -0.75/帧位移由此对齐）。
  - 假零绑定新增 `launch_Shake/Lift/Fall/Impact/Bounce/LyingImpact/Lying/Wakeup` → AIR 5030/5030/5050/5100/5160/5170/5110/5120；`FighterVisual` 对 GroundSlam 使用从 0 起的 phase tick（Ticks-1）。
  - 假零 260 数据：`launchVelocityX=20/17`、`airLaunchVelocityX=-2`、`launchVelocityY=20`、`launchGravity=0.55`、`knockdownFrames=30`、`wakeupFrames=27`、`forceKnockdown=true`、`groundSlamBounceStartDepth=20`、`groundSlamBounceEndDepth=12`、`groundSlamImpactHorizontalRetention=3/4`、`groundSlamLyingHorizontalRetention=17/20`、`transitionGravitySteps=2`、`bounceVerticalVelocity=9/2`、`bounceGravity=2/5`；`hitstun=19`、`blockstun=18`、命中 hitstop 10/11、防御 10/9。265 同步修正 `hitstun=19`、`blockstun=18`、hitstop 10/11、10/9（原生 5000 12 行 + 5001 18 行 = 30；150 10 行 + 151 17 行 = 27；265 行动 44 = 34+10）。
- 原生逐帧（`native-probe.json` 共 86 例；`special260_hit` 等逐帧摘要写入 `perFrame`）：
  - `special260_hit`：P1 260 rel6 进入、时长 50；伤害 125@sourceFrame25（P1 260/time20/HitDef125）；P2 5000 12 行（`sh 11..0`）→5030(y=20)→5050(y=41.1)→5100 4 行→5101 19 行（y=20,16.3,…,14.6；x 5030/5050 各 +1.176，5101 每帧 +0.882）→5110 30 行（前 3 行 anim5170，其余 5110）→5120 27 行→0@offset94；P1 tm20 11 行、tm21@offset11。
  - `special260_air_hit`：P2 空中 y=-8.8 命中进入 5020 12 行；5030 y=11.2、5050 y=32.3；5100 起归零；5101 起同地面 -20 深度弹地；水平 5030/5050 各 -2（源 air.velocity x=2 向攻击者），5100 推挤 +2，5101 受推挤后每帧 -0.75。
  - `special260_block`/`special260_mirror_block`：0 伤害；guard 事件 f25（P1 260/time20/HitDef125）；P2 150 10 行（sh 9..0）→151 17 行→140；P1 tm20 11 行、tm21@offset11；防御击退方向随朝向翻转。
  - `special260_corner_right_hit`/`special260_corner_left_hit`/`special260_mirror_hit`：逐帧状态/动画/y/时钟与地面一致，水平方向按攻击者/受击者朝向镜像，墙角 ±1000 内无越界；`special260_whiff` 0 伤害、260 40 行。
  - 门禁加强：`native_compare.py` 逐帧校验上述状态/动画/位置/硬直/P1 时钟/恢复，`test_native_gate.py` 增至 9 项（新增 260 逐帧篡改、260 防御双时钟/guard、反击取消入口 var(5) 未锁存拒绝）。
- 假零逐帧回归 `CloneZeroGroundSlamTests`（7 项）：真实 6A 输入地面命中逐帧对照 95 行（状态/phase/tick/位置/速度/硬直/`GroundCrossed`/P1 时钟与恢复）；空中命中真实跳跃输入；镜像与左右墙角；260 空挥 40 帧；265 命中 30 帧、防御 27 帧、265 动作 44 帧；绑定 clip→源 AIR 动作逐 phase 对照。
- 仍阻塞/未实测：265 空中分支（`Zero2k0.cns` L1491 `air.velocity=-4-(var(12)||var(13)),-7.5`、L1487–L1489）因 `var(9)` 与 265 仅可由接触取消触发，正常 1v1 仍不可达，按源码静态推导登记；未伪造 265 空中反应。

### 10.3 `CounterUsesPreviousState` 补证与修正

- 修正：`BattleSimulation.EntryCounterScript` 不再整份继承旧 `DamageScript`，只把上一状态反击锁存（`CounterAge`，对应 var(5)）复制到新实例当前帧脚本，保留新帧自己的 Variance/ContactDivisor/Pause；新增 `PersistentHitDefTests.EntryCounterInheritsOnlyCounterAgeNotWholePreviousDamageScript` 固定（旧 Variance=3/ContactDivisor=3 不泄漏，当前帧 Variance=0/divisor=1 → 24，而非旧脚本 7）。
- 原生补证（5 例）：
  - `counter_cancel_5a_5b`：5A 空挥取消 5B，入口 rel14 旧 StateNo=200 且对手攻击中 → `var(5)=2`、HitDef 锁存 69（非普通 56），命中 sourceFrame17 伤害 69。
  - `counter_exit_5a_5b`：对手 5A 于 P1 5B 入口次帧退出，入口仍锁存 69，随后命中 69。
  - `counter_same_frame_5c`：双方同帧进入 5C，入口 `var(5)=0`、双方 HitDef 锁存 125，互击各 125（var(5) 下一帧才可见）。
  - `counter_5c_cancel265`：P2 2C 攻击中，P1 5C 入口普通 125；HitPause 中取消 265；265 入口/命中 `var(5)=0`、HitDef 90，总 215；P2 序列 `[5010,5011,5010,5011,0]`。
  - `reentry_265`：2A 56 → 265 90 → 265 自身重入 90，总 236；两次 265 命中 `var(5)=0`、HitDef 90；P2 序列 `[5000,5001,0,5000,5001,5000,5001,0]`。
- 假零真实入口回归 `CloneZeroCounterLatchTests`（5 项）逐一对齐上述原生场景（含取消入口 payload Counter/69、同帧进入双方普通 125、5C→265 普通 90、重入 236）。

### 10.4 `var(9)` 审计（仅证据，未实装）

- 源码 `Zero2k0_-2.cns` L247–L285（`ignorehitpause=1`）：设置条件 `P2MoveType=H && !NumTarget(...)` 且（`P2Statetype=A && MoveHit=1` 或目标状态 250/255/260/430/640/1005/1106/1206/1305/2030 等且 MoveHit=1 或 `P2StateNo=1005`）；复位条件 `EnemyNear(var(58)),Ctrl`、`var(11)=[1,2]`、`P2MoveType!=H`、`P2StateType=L`、`P2StateNo=5120` 或搭档条件。
- 现状：本轮未新增运行时可观测字段，未修改探针源码/哈希；`var(9)` 仍为未建模能力，260/265 的 `!var(9)`（L1372/L1468 附近）未精确表达，继续登记在 `BLOCKED_CAPABILITIES.md` 第 13/16 条。

### 10.5 真实已实装 vs 仍阻塞（第四阶段更新）

真实已实装并通过回归：

- 第 10.1 节 guard 默认修复（近战/普通弹/timeline span、双向、显式 0 与省略）与 cancelOnly 组合歧义校验。
- 260 地面/空中真实命中反应：向下速度 20、水平 20/17 或空中 -2、HitPause 10/11（防御 10/9）、5030→5050→5100→5101→5110→5120 逐帧位置/状态/动画/恢复、镜像/墙角/空挥/防御；265 命中 30 帧、防御 27 帧、265 动作 44 帧。
- 反击入口锁存只继承 `CounterAge`，取消/对手次帧退出/同帧进入/HitPause 取消/265 重入均有原生与真实入口回归。

仍阻塞（未伪造，阻塞断言不作为功能验收）：

- `var(9)` 跨帧空中连击锁存/复位（见 10.4 静态审计）。
- `Width(edge=20,0)`、`AttackDist(0)`、`HitDef priority`（260 `6,Hit`、265 `5,Hit`）、模式变量 `var(12)/var(13)` 对 guard/ground/air velocity 与硬直的影响（交小月独立推进）。
- 265 空中命中分支（正常 1v1 不可达，未实测）。
- 265 命中/防御的 P2 自定义逐帧状态/动画时间线（5000/5001、150/151 当前由通用 Hitstun/Blockstun 表达，时长已对齐但未逐帧绑定源动画）。
- 其余 14 条必杀/超必杀/MAX 路由，以及生命值防御补正、NoAirGuard、p2stateno 231/232、`var(10)/var(11)` 精确窗口、墙角反推、受击 animtype、防御进出/蹲防待机等共享能力。

## 11. 第五阶段：MAX 方向语义、弹反应 profile、定点弹朝向、真实换边、GroundSlam 不变式与 `var(9)` 真实逐帧审计

基线 `8e10425`；工作树 `build/isolated/clone-zero`，分支 `codex/clone-zero-import`（本地提交，按用户要求**未推送**；未合并 main、未动正式包或实验分支）。

### 11.1 核心修正（4 个生产文件 + 1 个测试文件）

1. **飞行道具/span 实际反应 profile 与向下击飞**
   - `BattleSimulation.ApplyProjectileHit` 的选中反应改为 `selectedReaction = defenderAirborne ? span?.AirLaunchReaction ?? span?.LaunchReaction ?? hit.LaunchReaction : span?.LaunchReaction ?? hit.LaunchReaction`（按目标是否在空中选择，并回退到 `hit.LaunchReaction`，不再只看 span）；`profile = PlayerHitRecovery.ApplyGroundTechPermission(selectedReaction, ...)`。
   - GroundSlam 判定改用实际选中的 `profile?.GroundSlam is not null`：普通弹 `hit.LaunchReaction`、span `LaunchReaction`、span `AirLaunchReaction` 任一为 GroundSlam 时，`projectileLaunchY = -Impact(hit.LaunchVelocityY)`（绝不保持向上）；水平速度对空中目标取带符号 `AirLaunchVelocityX`（源 `-2`），地面取 `LaunchVelocityX`（源 `+3`）；`HitLaunchGravity = span?.LaunchGravity ?? hit.LaunchGravity`（修复普通弹丢失 `hit.LaunchGravity`）。
   - 修复前：span `LaunchReaction=Regular` + `AirLaunchReaction=GroundSlam` 对空中目标虽选中 GroundSlam profile 却按旧 `hit.LaunchReaction?.GroundSlam` 判方向（保持 `+20` 向上）；普通弹 `hit.LaunchReaction=GroundSlam` 也不取负；`HitLaunchGravity` 对普通弹为 null。
2. **MAX 加成方向语义（`AttackDefinition.ApplyImpactBonus`）**
   - 新增公开纯函数 `ApplyImpactBonus(speed, bonus, maxModeActive)`：MAX 关闭、`bonus==0` 或 `speed==0` 返回原值；正速度 `+bonus`，**负速度 `-bonus`（幅值增大、方向不变）**。近战 `ResolveAttack` 与飞行道具 `ApplyProjectileHit` 统一使用；GroundSlam 竖直 `-Impact(launchY)`、Slide/DiveSlam/地面抬升/近战水平均走同一函数。
   - `airLaunchVelocityX` 的 MAX 越界校验改为按幅值 `(|airX| + bonus) > MaxLaunchUnits(64)` 抛 `ArgumentOutOfRangeException`：`-64 + 0.5` 与 `+64 + 0.5` 均拒绝，`-63 + 0.5` 接受；修复旧代码“带符号相加”会把负速度的幅值增长漏检并错误校正方向的问题。
3. **未支持组合在加载期拒绝（`ProjectileHitSpan`）**
   - 构造器对 `launchReaction` 与 `airLaunchReaction` 均调用 `ValidateSpanLaunchReaction`：仅当 `reaction?.GroundSlam is not null` 时要求 `hit.ForceKnockdown == true`（否则抛 `Ground slam reaction requires a hit with forceKnockdown.`）且 `hit.LaunchOnAirborneOnly == false`（否则抛 `... launchOnAirborneOnly is unsupported.`）；反应与 `launchGravity` 的配对由 `ProjectileHitSpan`/`AttackDefinition` 校验（`launchGravity` 需有效击飞与正重力）。
   - 经 `FighterDataLoader.Load`（Kai.json 注入 `projectiles[0].timeline.hitSpans[0]`）验证 4 类非法组合均抛 `FighterDataException`：缺 `forceKnockdown`、`launchOnAirborneOnly=true` + `airLaunchReaction=Slam`、`launchVelocityY=0` 去掉 `launchGravity`（`requires a launch`）、span 去 `launchGravity`（`launch gravity`）；`FieldPath` 均以 `.projectiles[0].timeline.hitSpans[0]` 结尾。
4. **定点弹发射朝向锁存（含普通弹）**
   - 生成时所有弹 `SpawnFacing: fighter.Facing`（此前仅 timeline 弹）；`ApplyProjectileHit` 方向优先取 `projectile.SpawnFacing`（仅旧快照缺失时回退飞行方向/发射者当前朝向），发射后角色换边/转向不影响已有实体。
   - `StepProjectiles` 运动/命中分支改以 `incomingDefinition.Timeline is not null` 区分时间线弹与普通弹（普通弹走 `PositionX + VelocityX` 并保留 `incomingDefinition`）；timeline 快照缺 `SpawnFacing` 明确抛 `InvalidOperationException`；回合结束时只保留 timeline 弹（`ResolveProjectile(p).Timeline is null` 过滤普通弹）；`ReversalDef` 候选跳过 `definition.Timeline is null`/无命中 span 的普通弹。
   - 测试 `StationaryProjectileDirectionFollowsSpawnFacingNotCurrentOwnerFacing`：P1 在右面向右、P2 在左面向右，P1 帧末 Phase 9 转左后，锁定 `SpawnFacing=Right` 的静止弹仍向右击退 P2（`VelocityX=3`、摩擦 0.5）；`OrdinaryProjectileLatchesSpawnFacingAtSpawn` 验证生成即锁存与 `SpawnFacing=Right`。
5. **真实换边（真实输入，而非直接改状态）**
   - 新测试 `RealCrossoverKeepsFacingFrozenInAirAndUpdatesOnLanding` 用真实 `Up|Right` 输入越过对手：空中越过对手后仍 `Facing.Right`（不空中翻面），落地回 `Standing` 同帧更新为 `Facing.Left`；生产逻辑无需改动，补齐此前仅靠状态构造的近似验证。
6. **GroundSlam 状态不变式（`FighterState.Validate`）**
   - 仅当 `LaunchReaction.Profile.GroundSlam` 存在时新增：阶段只允许 `Shake/Lift/Fall/Impact/Bounce/LyingImpact/Lying/Wakeup`；`Shake/Lift/Fall` 必须 `VelocityY < 0`；`Bounce` 必须 `PositionY < 0`、`HitLaunchGravity is null`、`PositionY >= -BounceStartDepth`，若 `GroundCrossed` 则 `PositionY <= -BounceEndDepth`。`GroundSlamStateInvariantRejectsInvalidReactionSnapshots` 用真实 6A 260 逐帧（Shake/Lift/Fall/Bounce tick1/Bounce crossed/Impact/Wakeup）构造快照，断言非法阶段/速度/高度/重力/超深抛 `InvalidOperationException`，合法边界通过。

### 11.2 新增测试（`CloneZeroStage5Tests`，14 项，全部通过）

- MAX 方向：`ApplyImpactBonusPreservesNegativeDirectionAndValidatesMagnitude`（-2+0.5→-2.5、+2+0.5→+2.5、0→0、MAX 关闭不变、±64 越界拒绝、-63 接受）；`MaxModeProjectileSlamPreservesSignAndGrowsMagnitude`（地面 -20.5/3.5、空中 -20.5/-2.5）；`MaxModeMeleeSlamPreservesNegativeAirVelocity`（近战空中 -20.5/-2.5）。
- 真实命中三路 profile：`OrdinaryProjectileSlamUsesDownwardLaunchAndSignedAirVelocity`（普通弹 `hit.LaunchReaction=Slam`：地面 -20/3、空中 -20/-2、`HitLaunchGravity=0.55`、GroundSlam profile 且 `target.Validate()`；反例断言不为 `+20`、不为 `+2/-3`）；`SpanLaunchReactionSelectsGroundSlamProfileForSelectedTarget`（span 携带 GroundSlam、`hit.LaunchReaction=Regular`；地面走 span `LaunchReaction=Slam`，空中走 span `AirLaunchReaction=Slam`，验证 -20/3、-20/-2、0.55、选中 profile 相等）；`AirborneSpanReactionAcceptsAirLaunchReactionWhenLaunchReactionIsAbsent`（span 仅 `AirLaunchReaction=Slam` 时空中命中仍为 -20/-2 GroundSlam）。**三路均覆盖 `-20/+20` 与 `-2/+3` 两项反例。**
- 加载拒绝：`LoaderRejectsUnsupportedGroundSlamSpanCombinations`（4 类非法组合，如上）。
- 定点弹与换边：`OrdinaryProjectileLatchesSpawnFacingAtSpawn`、`StationaryProjectileDirectionFollowsSpawnFacingNotCurrentOwnerFacing`、`RealCrossoverKeepsFacingFrozenInAirAndUpdatesOnLanding`。
- 不变式：`GroundSlamStateInvariantRejectsInvalidReactionSnapshots`。
- 全量回归：`dotnet test tests/BattleCore.Tests/BattleCore.Tests.csproj -c Release` → **4631 通过 / 0 失败 / 0 跳过**（38 s）。

### 11.3 原生探针 `v9`、门禁与全量重跑

- 探针：`build/isolated/r19t/build/probe-runtime/src/r19t_probe.go` 的 `r19tBrief` 在 `v5` 后新增只读字段 `v9: c.varGet(9).ToI()`；直接 `go build` 重建 `Ikemen_GO.exe`（SHA-256 `64c5f0e578b9eb6bbec4d9396773c5c0111122c37b73baa9fa443f3a31929ae3`，旧文件保留为 `Ikemen_GO.exe.bak`；探针源码 SHA-256 `967f79319a4b5b6190b8149f6915e255440d07eb636dcdc500e7b0c940eacda9`）；未改动原包、正式包或实验分支。
- `tools/CloneZero/native_compare.py`：`validate_trace_rows` 要求 root actor 必带 `v9`（旧探针/旧 trace 直接拒绝）；`summarize` 全 trace（before-command 采样）记录 `p1Var9`/`p2Var9`（变化帧、值、自身状态、目标状态/StateType/MoveType）；`validate` 新增 `_validate_var9_audit`：时间线从 f0=0 起单调且值∈{0,1}；`v9=1` 时目标必须 StateType `A` 且 MoveType `H`；`hit_230`/`hit_430`/`hit_640`（地面击飞 231/5070/231）精确锁定置位/清零帧与双方状态；四类 260 命中（`special260_hit`/`special260_air_hit`/`special260_mirror_hit`/`special260_corner_hit`）精确要求：命中帧 `+1` 置 1（P1=260、P2=5000 或空中 5020、A/H），P2 首个 5100 run 的 `+1` 清 0（P1=260、P2=5100、L/H），P2 时间线恒 `[(0,0)]`；`special260_block`/`special260_mirror_block`/`special260_whiff`/`chain265`/`chain265_block`/`chain265_counter`/`reentry265`/`throw`/`movement` 要求 P1/P2 均恒 `[(0,0)]`。
- `tools/CloneZero/test_native_gate.py` 负例由 9 项增至 10 项：trace 完整性用例追加缺 `v9` 字段拒绝；新增 `test_var9_timeline_gate_rejects_missing_misplaced_and_fake_latches` 对 260 地面/空中、265 两例以及 `hit_230`/`hit_430`/`hit_640` 篡改时间线（去锁存、锁存帧偏移、StateType 改 S、原点改为 f1、伪造 P2 锁存、给 265 伪造锁存）全部拒绝。
- 全量重跑：`python tools/CloneZero/native_compare.py`（旧探针哈希缓存全部失效）→ 86 例全部重新运行；`docs/clone-zero-import/native-probe.json` 恢复 86 个用例，全部通过逐事件与 `var(9)` 门禁；`python tools/CloneZero/test_native_gate.py` → **Ran 10 tests in 0.09 s — OK**（原 9 项；新增 `test_var9_timeline_gate_rejects_missing_misplaced_and_fake_latches`，并在 trace 完整性负例追加缺 `v9` 断言）。

### 11.4 `var(9)` 真实逐帧审计与可实现范围

- 探针逐帧采样（`after-charUpdate` 与 `before-command` 一致，以下为相对 rs2 起始帧 rel）：

| 用例 | 命中帧与目标状态 | `var(9)` 0→1 | 锁存期间 | `var(9)` 1→0 | 说明 |
| --- | --- | --- | --- | --- | --- |
| `special260_hit` | rel25 命中，P2→5000 | rel26（P1 260 tm20；P2 5000 tm1，StateType A / MoveType H） | P2 5000×12 → 5030 → 5050 → 5100 | rel40（P1 260 tm25；P2 5100 tm2，StateType L；P2 于 rel39 进入 5100） | P1 于 rel6 已进 260（总 50 帧），命中当帧 var9 仍 0，次帧置 1；P2 于 rel39 进入 5100 'L'，次帧清 0 |
| `special260_air_hit` | rel25 命中，P2→5020 | rel26（P1 260 tm20；P2 5020 tm1，A/H） | P2 5020×12 → 5030 → 5050 → 5100 | rel40（P2 5100 tm2，L） | 空中目标首次命中仍允许（命中帧 var9=0），随后同样锁存/复位 |
| `special265_from_2a_hit` | rel9 2A 命中 56；rel33 265 命中 90 | 无（全程 0） | — | — | P2 5000/5001 均为 StateType S / MoveType H，不满足 `P2Statetype=A`，265 也不在 `NumTarget` 名单 |
| `special265_from_5c_hit` | rel12 5C 命中 125；rel69 265 命中 90 | 无（全程 0） | — | — | 同上 |

- 全量 86 例摘要：86 例均含 `p1Var9`/`p2Var9` 且通过门禁。P1 `var(9)` 出现 1 的仅 **8** 例：`special260_hit`/`special260_air_hit`/`special260_mirror_hit`/`special260_corner_left_hit`/`special260_corner_right_hit`（均 rel26 置 1、rel40 清 0，目标 5000/5020→5100）、`hit_230`（rel15 置 1：自身 230、目标 231 StateType A/MoveType H；rel49 清 0：目标 232 StateType L）、`hit_430`（rel16 置 1：自身 430、目标 5070 A/H；rel60 清 0：自身已回 0、目标 5110 L/H）、`hit_640`（rel18 置 1：自身 640、目标 231 A/H；rel53 清 0：自身 52、目标 232 L/H）。其余 **78** 例 P1 恒 0（含全部 265 命中/取消/重入/防御、5A/5B/2A/2C/2B/5C/5D 近身、投技、防御、移动）；P2 在全部 86 例恒 0。

- 结论：`var(9)` 是 P1 自身角色级 State -2 锁存变量（`Zero2k0_-2.cns` L247–L285，`ignorehitpause=1`）；在命中后的下一帧 State -2 置 1（命中当帧仍为 0，因此 `trigger1 = !var(9)` 的 HitDef 可在命中帧生效，如 260 空中命中 125），设置前提 `P2MoveType=H` 且 `MoveHit=1` 且（`P2Statetype=A` 或目标处于 250/255/260/430/640/1005/1106/1206/1305/2030 等；另有 16 组 `NumTarget` 排除名单与 `P2StateNo=1005`）；复位由 `P2StateType=L` 等条件在下一帧 State -2 生效（故 rel39 进入 5100 后 rel40 清零）。265 命中把目标留在 5000/5001（StateType S），因此 265 自身命中/重入/防御全程 var9=0，`!var(9)` 不会阻止 265 地面连段（`reentry_265` 双 90）。

- **可实现范围（本轮交付真实审计与门禁；`!var(9)` 门控仍未实装，明确列为阻塞）**：
  - 已可实测/验收：探针 `v9` 逐帧值、上表时间线、86 例 `p1Var9/p2Var9` 摘要、`native_compare` 时间线门禁与负例；后续任何实现都必须保持这些时间线。
  - 完整语义阻塞：需通用 State -2 跨帧变量执行、`MoveHit` 持久命中标志、`NumTarget` 多目标及排除名单、`EnemyNear(var(58))` 搭档、`var(10)/var(11)` 反击窗口、`P2StateNo=1005/5120` 等条件；`!var(9)` 是 101 个 HitDef 的激活 trigger（贯穿 17 普通技、260/265 与未实装必杀态），不是“目标过滤”字段。现共享运行时均无对应能力，按现有近似（`rejectsFallingTargets/rejectsLyingTargets`）无法表达且 Clone Zero 数据未启用该近似。
  - 最小可实现子集（仍未实装、列阻塞）：针对已实装的 1v1 单目标，可新增角色级“空中命中锁存”：命中当帧不置位，次帧起在目标处于空中受击（'A'/MoveType H）时置位，目标进入倒地（'L'）/5120 或可行动/脱离受击后复位；带该门控的 HitDef 在锁存期间不得命中。它需要新增通用状态字段、命中历史与招式激活门控及配套原生行为场景验收；不能用“目标在空中即跳过”近似，否则会错拒首次对空命中（`special260_air_hit` 命中帧 var9=0 仍造成 125 伤害）和 265 地面重入（`reentry_265` var9 恒 0 双 90）。本轮不伪造该门控，保留 `CloneZeroSpecialBlockersTests` 的未建模断言。
- 仍阻塞（第五阶段更新，未伪造、阻塞断言不是功能验收）：`!var(9)` 门控与完整 State -2 语义；`Width(edge=20,0)`、`AttackDist(0)`、`HitDef priority`（260 `6,Hit`、265 `5,Hit`）、模式变量 `var(12)/var(13)`；265 空中命中分支（正常 1v1 不可达，按源码静态推导登记）；265 命中/防御的 P2 自定义逐帧动画/位置时间线；其余 14 条必杀/超必杀/MAX 路由及共享能力阻塞项见 `BLOCKED_CAPABILITIES.md`。

## 12. 第六阶段：复审反例修复、严格 `var(9)` 证据门禁与 1v1 运行时最小子集

基线 `4a3b920`；工作树 `build/isolated/clone-zero`，分支 `codex/clone-zero-import`。未合并 main、未改正式包或实验分支、未上传原包/引擎二进制/私有素材；`CloneZero2000.hidden` 保持 `true`。

### 12.1 复审反例修复

1. **DiveSlam 弹/飞行道具符号、MAX 与完整落地**
   - `ApplyProjectileHit` 按实际选中的 `profile`（`span?.AirLaunchReaction ?? span?.LaunchReaction ?? hit.LaunchReaction`）同时识别 `GroundSlam` 与 `DiveSlam`：两者均写向下速度 `-LaunchVelocityY`，不再只识别 GroundSlam 而把合法 DiveSlam 普通弹对空命中写成 `+20`。
   - MAX 加成：`GroundSlam` 保持第五阶段语义（`-Impact(20)`）；**恢复旧 `Slide/DiveSlam` 的 MAX 例外**（`ResolveAttack` 与弹均不对其 launch velocity 应用 `maxModeImpactSpeedBonus`），避免误改已有行为。`ProjectileHitSpan` 对 `launchReaction`/`airLaunchReaction` 的 DiveSlam 要求 `hit.LaunchOnAirborneOnly == true`，否则构造/加载期以 `ArgumentException`/`FighterDataException` 拒绝（错误字段路径 `.projectiles[0].timeline.hitSpans[0]`）。
   - 新增 `CloneZeroStage6Tests`：普通弹 DiveSlam 对空命中（四组合：P1/P2 两席 × 左右镜像）断言 `VelocityY=-20`、`VelocityX=3*direction`、MAX 例外不产生 `-20.5`/`3.5`、逐帧 `Validate` 直到 `Standing`（完整落地，含 `GroundCrossed`/`Bounce`）；span `LaunchReaction` 与 `AirLaunchReaction` DiveSlam 两路同样向下、落地；近战 DiveSlam 与 Slide MAX 例外回归；加载期拒绝 span DiveSlam 与 `launchOnAirborneOnly=false` 的组合。
2. **GroundSlam 弹地配置约束与合法快照范围**
   - `LaunchReactionProfile` 构造期调用 `LaunchGroundSlam.ValidateBounce`：按与 `AdvanceGroundSlam` 同一套离散弹地方程（`y=-StartDepth`、首帧 `vy=BounceVerticalVelocity-BounceGravity`、逐帧 `vy-=BounceGravity`、`y+=vy`）模拟到触地，要求全程 `y<0` 且不跌破 `-BounceStartDepth`，否则加载期抛 `FighterDataException`（字段 `.launchReaction`）。这拒绝了 `BounceStartDepth=2,BounceEndDepth=1`、`20/19`、`19/12`、`V=9,G=1` 等目前可加载但会在战斗中弹到 `+1.7`/越过合法快照范围的配置。
   - `FighterState.Validate` 对 GroundSlam 快照增加阶段白名单（允许 `Rise`）与逐阶段计数上限：`Shake=0`、`Lift=1`、`Rise=1..RiseFrames`、`Fall>=1`、`Impact=1..ImpactFrames`、`LyingImpact=1..LieImpactFrames`、`Lying=1..(LieDownFrames-LieImpactFrames)`、`Wakeup=1..WakeupFrames`、`Bounce=1..bounceTickLimit`；`GroundCrossed` 仅允许在 `Bounce` 且必须恰为最后一拍；`Bounce` 仍要求 `PositionY<0`、`HitLaunchGravity=null`、不低于 `-StartDepth`，触地拍不高于 `-EndDepth`。合法标准/边界配置（`20/12`、`20/1`、`20/18`）从命中推进到恢复逐帧 `Validate` 不抛异常；非法计数/GroundCrossed 组合测试全部拒绝。
3. **高空 GroundSlam 物理与真实 native 证据**
   - 根因：旧 `AdvanceGroundSlam` 在 `Fall` 分支直接 `PositionY=0` 进入 Impact，导致本地高空目标 `y=160` 在 `y≈119.4,vy≈-21.1` 处瞬移落地。按源码 5030/5035/5050 与实测原生数据修正：
     - `Lift`（5030，1 拍）之后：若当前已满足 `native PosY>=10`（engine `PositionY<=-10`）直接进 `Fall`；否则进入新 `Rise` 阶段（5035）。
     - `Rise` 每拍 `vy -= HitLaunchGravity`；离开条件为 `Ticks>=RiseFrames`（5035 动画结束）或 `PositionY<=-10`；进入 `Fall` 的首拍额外乘 `TransitionGravitySteps`（`vy -= gravity*steps`）。
     - `Fall`（5050）每拍 `vy -= gravity` 并继续下落，直到 `PositionY<=-25`（native `PosY>=25`）才在下一拍进入 Impact（`PositionY=0`）。
   - 数据/绑定：CloneZero 260 `launchReaction.riseFrames` 由 1 修正为 15（AIR Action 5035 共 15 tick）；binding 新增 `launch_Rise` → action 5035；生成器同步。`CloneZeroGroundSlamTests` 绑定表与 Stage5 不变式测试同步更新。
   - 新原生场景（92 例证据）：
     - `special260_high_hit`（起手高度 native -160 / engine +160，7 拍 Rise + 1 拍 Fall）与 `special260_very_high_hit`（native -500，15 拍 Rise 动画超时 + 5 拍 Fall）；验证器逐帧核对 5030/5035/5050/5100/5101/5110/5120 的 y、动画 id（高空位移样本中 Fall 首拍 animation 仍为 5035，动画超时后为 5050）、状态/StateType/MoveType 与恢复帧。
     - 引擎测试 `HighAltitudeGroundSlamContinuesFallingThroughRiseAndFall`（y=160 与 y=500）核对 native 数值：y=160 的 Rise 为 118.9/97.25/75.05/52.30/29.00/5.15/-19.25（vy -21.1..-24.4）、Fall -44.75（vy -25.5）；y=500 的 15 拍 Rise 后 Fall 为 75.85/45.40/14.40/-17.15/-49.25（vy -29.9..-32.1），总阶段行数 1+7/15+1/5+4+19+3+27+27。
     - 真实墙角触界：`special260_corner_contact_hit`（P1=930,P2=985 宽舞台）P2 在 5101 滑行到 `x=1000` 并被墙钳制；引擎 `CornerContactGroundSlamClampsAtStageBoundAndKeepsReaction` 逐帧对齐钳制、倒地、恢复。
     - KO：`special260_ko`（p2Life=100，260 伤害 125 实扣 100）原生 P2 序列 `5000→5030→5050→5100→5101→5110→5150`（KO 死亡倒地状态，不进 5120/0），P1 正常恢复；引擎 `GroundSlamKoFinishesRoundWithoutValidateFailure`（outro 关/开）验证 P1Win、无 Validate 异常、KO 清 `var(9)`。
     - 受身：`special260_no_tech`（P2 在落地段持续按 a+b）原生仍走 `5000→…→5110→5120→0`，未进入 5200/5210；引擎 `GroundSlamIgnoresRecoveryInputsAndNeverEntersTech` 同样验证。
4. **普通弹时间线专属快照标志、回合结算与 BattleScene 审计**
   - `StepProjects` 先按 `ResolveProjectile` 得到真实定义：普通弹（`Timeline is null`）携带 `Reversed=true`、`HasContact=true`、非空 `DynamicDamagePayload` 或 `DynamicCounterHit=true` 时立即抛 `InvalidOperationException`；时间线实体仍接受这些状态。保留旧普通弹快照兼容性（`SpawnFacing=null` 仍按速度/发射者朝向移动并命中，专门测试覆盖）。
   - 回合结算保留 `Timeline is null` 普通弹、移除时间线实体；新增 `RoundFinishKeepsOrdinaryProjectilesAndDropsTimelineEntities`（真实 Step 杀死 P2 后验证只剩普通弹）。交互反射普通弹不置 `Reversed`（`ReflectionCount/DefinitionOwner/velocity flip`）且后续 Step 继续有效；时间线实体仍接受 `Reversed/HasContact`；固定弹静止命中与防御按 `SpawnFacing` 决定方向，覆盖 P1/P2 两席与左右镜像（4 组）。
   - `BattleScene` 的 `--scripted-pause-audit` 波形审计改为按 `_activeRoster` + `DefinitionOwner/SourceMoveId/TypeId` 解析真实定义，仅 `Timeline is not null` 才打印 `[WaveEntityAudit]`/`[WaveRestrictionAudit]`，不再把有 `SpawnFacing` 的普通弹误算为 Helper。
5. **实际 Godot 逐帧动画验收**
   - `tools/CloneZero/godot_launch_audit.py` 在真实 Godot 4.7.2 Mono/Vulkan 的 Game 壳中运行临时 CloneZero-only 名单（由 `data/roster.json` 派生到 build 下，提交的 `hidden=true` 不变），用 `--ui-logic-key` 注入真实按键（P1 前进后 6A；P2 高跳），解析 `[SpriteFrameAudit]` 逐帧 clip/action。结果写入 `docs/clone-zero-import/godot-launch-audit.json`：P2 在高度 ≈59.4 被 260 命中（health 875），实际逐帧 clip 顺序 `launch_Shake(5030)→launch_Lift(5030)→launch_Rise(5035)→launch_Fall(5050)→launch_Impact(5100)→launch_Bounce(5160)→launch_LyingImpact(5170)→launch_Lying(5110)→launch_Wakeup(5120)→idle`，`launch_Rise` 实际渲染 ≥1 帧（本次 1 帧，高空更高时可为多帧），`launchSequenceMatched=true`。脚本可重跑（`python tools/CloneZero/godot_launch_audit.py --godot <exe>`）。

### 12.2 `var(9)` 证据门禁与探针基线

- `native_compare.py` 对当前全部 **92** 例（原 86 + 6 个新场景）严格核对 **P1 与 P2 双方** `var(9)` 时间线：逐例固定观测契约 `VAR9_OBSERVED_LATCHES`（**14** 例锁存，其余恒 0；P2 全部恒 0；第七阶段修正原报告的 13 例误写），拒绝额外写入、缺失、重复/乱序帧、负帧或 ≥`traceFrames` 的越界帧、非法值、错误 ownState/目标状态/StateType/MoveType，且严格拒绝 `bool`/`float` 冒充 `v9`/`f`/`ownState`/`targetState`/`traceFrames`，且 `var(9)=1` 必须对应目标 StateType A + MoveType H。该门禁只声明当前 92 个既有场景的观测契约，不声称所有游戏历史都不可达。
- `test_native_gate.py` 11 项负例通过：新增 `test_strict_var9_gate_rejects_fake_extra_missing_out_of_range_and_wrong_fields`，覆盖向 `hit_200` P1 伪造非零记录、向 `hit_230` P2 伪造非零记录、额外/缺失写入、越界帧、负帧、乱序/重复、错误状态/姿态/ownState/非法值、缺失 timeline；原 260/265 锁存负例同步更新。
- 原创探针补丁与固定源码基线已提交（纯文本，无原包/引擎二进制/私有素材）：
  - `tools/CloneZero/probe/r19t_probe.patch`（888 行；包含 `src/r19t_probe.go` 新增与 `bytecode.go/char.go/input.go/system.go` 插桩，含 `v9: c.varGet(9).ToI()`）；
  - `tools/CloneZero/probe/pinned-source.json`：上游仓库 `https://github.com/ikemen-engine/Ikemen-GO.git` 提交 `5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0`、7 个固定源文件 SHA-256、插桩后源文件及 `r19t_probe.go` SHA-256（`967f79319a4b…`）、补丁 SHA-256、引擎 SHA-256（`64c5f0e5…`）；
  - `tools/CloneZero/probe/README.md`：另一台机器复现步骤；已验证在 pinned 源码上 `patch -p1` 应用后 5 个被改文件的 SHA-256 与本机探针源完全一致。
- 探针/引擎哈希保持 `64c5f0e5…`/`967f7931…`，92 例全部缓存命中并通过门禁（0 次重跑）。

### 12.3 `var(9)` 1v1 可选运行时最小子集（已实装）

- 源码核对 `Zero2k0_-2.cns` L247–L285：State -2 顺序为先设置 VarSet（P2MoveType=H + MoveHit=1 +［P2Statetype=A 或目标 HitDef ID ∈ {250,255,260,430,640,1005,1106,1206,1305,2030}］且不在 16 组 NumTarget 排除名单，或 P2StateNo=1005）再复位 VarSet（`P2StateType=L`、`P2MoveType!=H`、`P2StateNo=5120` 等）；两者均 `ignorehitpause=1`，同拍同时满足时后执行的复位赢。`MoveHit` 是当前招式实例的持久命中标志（跨暂停保持，换招/失效清零）；`NumTarget(id)` 统计当前目标中 `ghv.hitid` 等于该 ID 的目标。
- 通用可选配置 `var9Rule`（`SourceVar9Rule`）+ 攻击字段 `sourceHitDefId`/`requiresVar9Clear`：生成器读取源 HitDef 控制器的 `ID=`、`!var(9)` 和 `Time=0`/`AnimElem=8` 写入并拒绝多余 trigger（第七阶段已移除旧 `sourceHitDefId=state_no` 硬编码）；顶层规则经第七阶段核实后只包含源码确实存在 `type=HitDef` 的 ID：`latchHitDefIds=[250,255,260,430,640,1005,1106,1206,1305]`（移除原包不存在的 HitDef ID `2030`）、`excludedHitDefIds=[900,950,1000-1004,1100-1105,1200-1205,1300-1304,2000-2029]`（移除属于 Projectile 而非 HitDef 的 `2410-2417/2420-2427`）、`resetOnTargetCanAct/Lying/WakeupState=true`（未证明/不支持的源分支见第 13.5 节阻塞说明）。
- 明确拒绝未支持条件（不近似）：loader 对 `var9Rule.partnerReset=true`、`counterWindowReset=true`、`setOnTargetStateNo`、`resetOnTargetStateNo` 抛 `FighterDataException`（字段级路径）；要求至少一个 `requiresVar9Clear` 攻击、任一 gated 攻击必须有规则、带 `var9Rule` 的角色不得有 projectile move（当前仅支持 1v1 近战）。
- 运行时：
  - `FighterState` 新增强制快照字段 `Var9Latch`、`LastReceivedHitDefId`（`BattleState.CurrentStateVersion=30`，旧版本快照携带非零值抛 `ArgumentException`；`BattleState` 与其他新状态一起在 Step 中升级版本）。
  - 在非全局暂停（`!SuperPause.Frozen(seat)`，即 `pauseBool=false`）的逻辑帧（含普通 hitstop 冻结帧，等价 `ignorehitpause=1`）在命中检测前由上一快照计算；`pauseBool=true` 时冻结 latch：`MoveHit = IsInMove && HitConfirmFrame >= MoveStartedFrame`；设置条件=目标 MoveType H（Hitstun/AirHitstun/Blockstun/AirBlockstun/Knockdown/Thrown）、未命中排除 ID、且 MoveHit 且（目标 StateType A（AirHitstun 且非 Bounce）或目标 LastReceivedHitDefId ∈ latchHitDefIds）；复位条件=目标非 MoveType H / 目标 StateType L（Knockdown/Wakeup/Bounce）/目标 Wakeup(5120)；复位优先。首次对空命中在命中帧 `Var9Latch` 仍为 0，下一帧才置 1；目标落地/倒地/恢复后下一拍清除。
  - `!var(9)` 在真实 HitDef controller 执行/锁存处 `BattleSimulation.AdvanceHitDefPayloads` 检查（`attack.RequiresVar9Clear && fighter.Var9Latch` 时不安装该执行拍的 payload）；`GetActiveHitboxesWithIndex` 不再按每帧 latch 隐藏已安装攻击。无 payload 的 gated Retained HitDef 不产生攻击框也不结算。
  - KO/回合结束帧清除双方 `Var9Latch`；新回合默认 false。
  - 未实现/不转换条件：`EnemyNear(var(58))` 搭档复位、`var(10)/var(11)` 反击窗口复位、`P2StateNo=1005` 设置 trigger、搭档/多目标 `NumPartner`、projectile HitDef 的 var(9)，继续列为阻塞。
- 测试 `CloneZeroVar9Tests`（11 项，全绿）：
  - 真实按键：`RealInputAirHitCancelGateBlocksSecondHitUntilLatchClears`（真实 P2 短跳 + P1 5A 空中命中 + 5A 取消；命中帧 latch=0、次帧=1、第二段 5A 激活窗口 latch 仍 1 且无第二次命中、目标仅扣 56、最终 health 1444、落地后清除）；`ControlWithoutVar9GateLandsTheFollowUpHit`（同一 JSON 去掉 var9Rule/requires 标记作为对照，第二击真实命中并造成额外伤害）。
  - 证据对齐：`Var9GroundedHitDoesNotLatchAndGrounded265ReentryStillHits`（2A 命中→hitstop 暂停内取消 265→265 自重入，latch 全程 0，命中 56/90/90）；`Var9GateIsCheckedAtHitDefActivationForBothSeatsAndMirrors`（4 组 P1/P2 两席×镜像：latch=true 时同一 gated 攻击零命中，latch=false 时同目标状态命中 10，证明门控在 HitDef 激活而非目标过滤）；`Var9LatchUpdatesDuringHitstopAndResetsWhenTargetCanActOrLies`（hitstop 内 latch 更新 + 目标恢复站立清除）；`Var9RoundFinishClearsLatch`（KO 回合结束清除）；`Var9SnapshotPreservesLatchAndReplayAndRejectsOldVersion`（快照保留、旧版本 29 拒绝、20 帧双实例同输入逐帧一致、整段重放确定）；`Var9LoaderRejectsUnsupportedSourceConditionsAndIncompleteOptIn`（unsupported/缺失字段/projectile 拒绝）。

### 12.4 第六阶段已实现/未实现清单

已实现并通过测试/原生/Godot 验收：

- 复审四类反例：弹/span/AirLaunchReaction DiveSlam 符号与 MAX 例外、GroundSlam 弹地配置加载拒绝与状态不变式、高空 Rise/Fall 物理与 native/Godot 逐帧验证、普通弹非法时间线标志拒绝与回合/审计修正。
- 静/动态 `var(9)` 证据：92 例严格双方时间线门禁（14 例 P1 非零、P2 全 0）+ 12 项负例 + 探针补丁/固定基线。
- CloneZero `var(9)` 1v1 最小子集：配置/加载校验/快照字段/每帧锁存与复位/首次对空命中允许/命中后次帧锁存/落地清除/265 地面重入不误判/HitDef 激活门控/两席镜像/暂停与 KO/回放快照。

仍未实现（阻塞，不伪造）：

- `var(9)` 未支持条件：`EnemyNear(var(58))` 搭档复位、`var(11)=[1,2]` 复位、`P2StateNo=1005` 设置、`NumPartner` 多目标、projectile HitDef 的 var(9)、其他角色复用该规则时的非 CloneZero 源条件。
- 260/265 其他：`Width(edge=20,0)`、`AttackDist(0)`、`HitDef priority`、模式变量 `var(12)/var(13)`、265 空中分支（仍按源码静态推导未实测）、265 命中/防御 P2 自定义逐帧动画、其他 14 条必杀/超必杀/MAX 路由以及共享能力阻塞项（详见 `BLOCKED_CAPABILITIES.md`）。
- 真实 Godot 逐帧验收覆盖当前 260 地面/高空落地路径与 `launch_Rise`；未逐帧捕获 265 全部自定义动画或 Godot 实机高空的更高多帧 Rise（引擎/原生已覆盖 7/15 拍 Rise 曲线）。

## 13. 第七阶段：控制器级 `!var(9)`、`pauseBool` 时钟、弹载荷入口与精确 GroundSlam 快照修复

基线精确为 `1ad2c2611138bc5d16c8f8db3eaf4dc1a23ae77d`；工作树 `build/isolated/clone-zero`，分支 `codex/clone-zero-import`。本轮只修复复审反例、收紧证据门禁与已证明 1v1 子集边界，不接其余 14 条必杀/超必杀/MAX 路由，不合并 main、不动正式包/实验分支、不上传原包/引擎二进制/私有素材；`CloneZero2000.hidden` 保持 `true`。小月的 `AttackDist`/`priority`/`NoAirGuard`/防御倍率保持实验隔离，未合并、未重写。

### 13.1 `!var(9)` 接入真实 HitDef controller 执行/锁存（`AdvanceHitDefPayloads`）

- 原反例：普通技 `RetainedHitDef.ticks=[0]`，进入 Time=0 时 `Var9Latch=true` 且目标仍在 `H`；目标随后退出 `H`，latch 在启动阶段清零，Active 帧时仍能生成 payload 并扣 10。根因是门控只放在 `GetActiveHitboxesWithIndex` 每帧隐藏攻击框，而 `AdvanceHitDefPayloads` 在 latch=true 的 Time=0 照样安装 payload，latch 清零后框又出现。
- 修复：
  - 删除 `GetActiveHitboxesWithIndex` 中的 `RequiresVar9Clear && fighter.Var9Latch` 每帧过滤；Retained HitDef 的出框与结算仍按既有 `HitDefPayloads` 存在且未 Disabled 检查。
  - 在 `AdvanceHitDefPayloads` 的执行拍检查 `if (attack.RequiresVar9Clear && fighter.Var9Latch) continue;`：在 `MoveElapsedFrames` 命中 `execution.Ticks` 的那一拍检查，门控失败不安装 payload，之后 latch 清零不会补装/复活；若同 identity 已有先前合法安装的 payload，本拍被门控也不删除它（直接 `continue`，不执行 `RemoveAll`）。
  - `AttackDefinition` 构造器要求 `requiresVar9Clear` 必须带正 `sourceHitDefId` 与 `retainedHitDef`；无 Retained controller 的 HitDef 无法走 controller 锁存门控，加载/构造期拒绝。
  - `MoveDefinition` 对同 `RetainedHitDef.Identity` 分组新增 `SourceHitDefId` 与 `RequiresVar9Clear` 一致性校验，避免 `DistinctBy(identity)` 只取第一框时门控元数据分歧。
- 测试（`CloneZeroStage7Tests` + 收紧的 `CloneZeroVar9Tests`）：
  - 真实复现修复前失败：Time=0、260 `MoveElapsedFrames=19`、265 `MoveElapsedFrames=13` 三个测试在修复前均报告 `Assert.Null` 实际存在 payload（special260 125、special265 90、probe 10）；修复后对应拍 `HitDefPayloads == null` 且后续 latch 清零也不出现 payload/命中。
  - 反向生命周期：`LegitimatelyInstalledHitDefIsNotKilledOrHiddenByLaterLatch` 证明 Time=0 latch=false 合法安装 payload 后，后续 `Var9Latch=true`（目标持续 `H`）不销毁 payload 且仍能命中 10 扣血（health 990）；修复前该测试因框被后续 latch 隐藏而失败。
  - 多框共 identity：两块不同几何 AttackDefinition 共享 `HitDefExecution("shared",[0])` 只安装一个 payload；被门控时 `null`；同 identity 不同 `sourceHitDefId` 或不同 `requiresVar9Clear` 抛 `ArgumentException`；缺 `sourceHitDefId`/`retainedHitDef` 的 gated 构造拒绝。
  - 覆盖真实 260/265 执行拍、重入/取消（2A→hitstop 取消→265→265 自重入 `56/90/90` 全程 latch=0；空中 5A→5A 取消第二段连 `HitDefPayloads` 都未安装）、HitPause（见下节）、P1/P2 两席 × 左右镜像 4 组。

### 13.2 `pauseBool` 与 `ignorehitpause=1`：实际 frozen clock 与暂停矩阵

源码证明（已写入 `docs/clone-zero-import/hitdef-audit.json` 的 `pauseBoolSourceEvidence`，含提交和 SHA-256 并逐行断言核对）：

- 上游 `https://github.com/ikemen-engine/Ikemen-GO.git` 提交 `5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0`；插桩源 `char.go` SHA-256 `84da6e61a7d00499b24245f1ba3f95679c09bb042221265046ac82820fa99463`、`bytecode.go` SHA-256 `f98e86e07ea6c16f4d08f0cb9e96fd65002d45188568cfe0a55854d860890039`（引擎二进制不改、不提交）。
- `src/char.go` L12250–L12258（`actionPrepare`）：`pauseBool` 初值 false；仅当 `sys.supertime>0 && c.superMovetime==0` 或 `sys.pausetime>0 && c.pauseMovetime==0` 置 true。局部 `hitPauseTime` 不在 `pauseBool` 条件里。
- `src/char.go` L12473–L12487（`actionRun`）：State -3 / **State -2** / State -1 整体包在 `if !c.pauseBool { ... }` 中；因此 `pauseBool=true` 时连 State -2 本身都不运行，`VarSet` 上的 `ignorehitpause=1` 不会执行。
- `src/bytecode.go` L5070–L5074（`StateBlock.Run`）与 `src/char.go` L9560–L9562：`c.hitPause()` 是局部 `c.hitPauseTime > 0`；`ignorehitpause` 只绕过这一层。源 `Zero2k0_-2.cns` L247–L272（设置）与 L274–L285（复位）均为 `ignorehitpause = 1`。

引擎修正与矩阵：

- 根因：主 Step 的 `frozenThisFrame` 同时混入 SuperPause 冻结与普通 hitstop；原代码无条件对每席执行 `ComputeVar9Latch(i, state.Fighters)`，导致 `SuperPause` 冻结席位在暂停中清除/写入 latch。
- 修复：主 Step 中 `Var9Latch = state.SuperPause.Frozen(i) ? fighter.Var9Latch : ComputeVar9Latch(i, state.Fighters)`；`ScriptedPause` 早退分支与 `CommitMaxActivationPause` 本来就不调用 `ComputeVar9Latch`，保持冻结值。

| 场景 | 原生/本地判定 | 本轮结果 |
| --- | --- | --- |
| SuperPause 非发起者，或发起者 `MovetimeRemaining<=0` | `SuperPause.Frozen=true` → `pauseBool=true` | latch 冻结不变（即使目标非 H、且本地同时有 hitstop） |
| SuperPause 发起者 `MovetimeRemaining>0` | `pauseBool=false` | 正常重算 latch（非 H 目标会清 latch） |
| 普通 HitPause（`HitstopRemainingFrames>0`） | `pauseBool=false` 且 `hitPause=true` | `ignorehitpause=1` 继续运行，锁存/复位照常；HitDef controller 时钟冻结不刷新 payload |
| SuperPause 与本地 HitPause 同时存在 | 全局 `pauseBool=true` 优先 | latch 冻结不变，不被 `ignorehitpause` 绕过 |
| ScriptedPause（`ScriptedPause.IsActive`） | 本地全局脚本暂停早退 | latch 保持不变；MAX 墙钟按既有规则递减（100→99） |
| MAX activation 画面冻结拍 | 本地 `CommitMaxActivationPause` | latch 保持不变；MAX 计时按墙钟递减；非冻结拍（`MoveElapsedFrames>=ActivationEffectFrames`）恢复正常计算 latch |
| KO / `Round.IsFinished` | **本地回合生命周期约束（非原生等价）** | KO/回合完成帧清 `Var9Latch`，终局帧冻结 |

- KO 原生差异明确登记：原生 `special260_ko` trace 中 P1 `var(9)` 在 rel26 置 1（P2 5000 A/H），P2 于 rel39 进入 5100（StateType `L`），rel40 State -2 复位为 0；P2 后续进 5110 后直接进入 5150（不进 5120）， latch 并未等到起身才清。原生不是“KO 立即清 latch”，本地在 KO/回合结算帧清 latch 只是本地回合生命周期约束，测试 `Var9RoundFinishClearsLatch` 只断言这一本地约束，不冒充原生语义。
- 旧角色行为：无 `var9Rule` 的角色 `ComputeVar9Latch` 恒 false，冻结分支只保留既有 false；新增 `LegacyCharacterWithoutVar9RuleNeverAcquiresLatchAcrossPauseOrRoundLifecycle` 与全量回归保证不变。

### 13.3 Projectile / Timeline span 真实载荷入口拒绝与 Authoring 透明

- `ProjectileDefinition` 构造器对 `hit`（以及 timeline spans 的 `hit`）检查；`ProjectileHitSpan` 构造器直接对载荷 `hit` 检查：只要 `RequiresVar9Clear == true` 或 `SourceHitDefId != 0` 即抛 `ArgumentException`。这类弹/Helper var(9) 机制尚未实装，绝不允许只写标记而忽略门控。
- `FighterDataLoader` 在构造弹和 span 前按精确字段路径拒绝：`...projectiles[i].hit.sourceHitDefId/.requiresVar9Clear` 与 `...projectiles[i].timeline.hitSpans[j].hit.sourceHitDefId/.requiresVar9Clear`，抛 `FighterDataException`。
- 验证：Kai 不带 `var9Rule` 时，`projectile.hit` 写 `sourceHitDefId=500`+`requiresVar9Clear=true` 修复前可加载、修复后 loader 拒绝；直接 `new ProjectileDefinition` 与 `new ProjectileHitSpan` 对 `requiresVar9Clear`、仅 `sourceHitDefId` 均拒绝；timeline span 在 loader 层分别测试仅 ID 和仅 gate。
- Authoring/read-only view：`AuthoringAttack` 新增 `SourceHitDefId`/`RequiresVar9Clear`（非默认才输出 JSON），`FighterAuthoringView` 新增只读 `Var9Rule`（`AuthoringVar9Rule`），普通弹与 span 经 `ToAttack` 同步透明。`AuthoringReadOnlyViewExposesSourceHitDefAndVar9FieldsTransparently` 通过 `FighterAuthoring.Load` 与 JSON 断言验证字段可见。

### 13.4 GroundSlam 离散运动方程逐拍精确快照验证

- 共享方程：`LaunchGroundSlam.AdvanceBounceStep(y, vy, gravity)` 返回 `(y+vy', vy-gravity)`（其中 `vy' = vy - gravity`），由 `ValidateBounce`、快照校验与 `ScriptedLaunchLanding.AdvanceGroundSlam` 共同调用，不做位置盲钳。
- `FighterState.Validate` 对 `GroundSlam` 各阶段验证阶段白名单、`Ticks`、`GroundCrossed`、重力/高度/速度/Stun 剩余拍与转换可达性：
  - `Shake`：`ticks=0`、`PositionY>=0`、`VelocityY<0`、有 `HitLaunchGravity`；
  - `Lift`：`ticks=1`、`VelocityY<0`、`PositionY-VelocityY>=0`（反推 Shake 高度 ≥0）；
  - `Rise`：`1..RiseFrames`，用 `g` 与 `TransitionGravitySteps` 逐拍反推每个前驱 Rise 快照（前驱必须未超时且 `PositionY > -10`），并校验 tick1 前驱 Lift 满足 `y_L > -10` 及 `Shake` 高度 ≥0；
  - `Fall`：逐拍反推要求每个 Fall 前驱 `PositionY > -25`（否则上一拍应已转 Impact），对 Fall tick1 检验来自 Lift（`y_L<=-10`）或任一合法 Rise 超时/穿阈（`riseTick==RiseFrames` 或 `y_R<=-10`）的真实离散转换；
  - `Impact`：`1..ImpactFrames`、`y=0, vx=vy=0, gravity=null`、`StunRemainingFrames == ImpactFrames - ticks + 1`；
  - `Bounce`：由 `BounceAtTick(ticks)` 算出**精确** `PositionY`/`VelocityY` 与 `limit`，要求 `1<=ticks<=limit`、`PositionY==y`、`VelocityY==vy`、`GroundCrossed==(ticks==limit)`、`HitLaunchGravity==null`；第 1 拍固定为 `(-BounceStartDepth, BounceVerticalVelocity-BounceGravity)`；
  - `LyingImpact`/`Lying`/`Wakeup`：`y=0, vy=0, gravity=null`，`ticks` 范围与 `StunRemainingFrames` 按 GroundSlam 转移方程逐项核对（`Wakeup` 还要求 `vx=0`）。
- 反例 fail→pass：旧代码允许 `Bounce(ticks=1, y=-0.5, vy=4)` 构造并在下一拍因 `y=3.100006` 抛错；修复后 `forged.Validate()` 和 `new BattleState(...)` 快照接受时都立即抛 `InvalidOperationException`。额外覆盖 y 上越界（`>起点`）、y 下越界（`<-StartDepth`）、错误 vy、tick 与 GroundCrossed 错配。
- 合法覆盖：真实 260 高空（y=160，含两席×左右镜像与 HitPause 冻结不改变 snapshot）、y=500 高空超时 Rise、墙角触界、KO、受身、Slam 边界配置 `(20,1)/(20,18)` 均逐拍 `Validate` 推进到恢复，无异常。

### 13.5 原包全部 HitDef 核实、ID 证据与保持阻塞项

- 新增可重跑脚本 `tools/CloneZero/audit_hitdefs.py`（支持 `--check`）与脱敏证据 `docs/clone-zero-import/hitdef-audit.json`（SHA-256 `6d2696fc79f6c4ffad3a68410bc5162cb939d67fbd72eb570b6c043664329906`）。文件只包含来源文件名/SHA-256、控制器行号/字段行号、ID、结构化 trigger、控制器 canonical SHA-256 与关键行哈希，不含源文本块、原包、引擎二进制或私有素材。
- 核实结果（全包 `type=HitDef` 共 **86** 个控制器）：
  - **84** 个带 `!var(9)` trigger；**85** 个有显式整数 `ID=`（85 个唯一 ID，无重复 ID；唯一无 `ID=` 的是 State 800 投技 HitDef L2710）；另有 State 1500 HitDef（L5384）无 `!var(9)`。
  - 19 个已实现源状态 HitDef 对应 22 个生成的 `AttackDefinition`（400/420/430 的多个 Clsn1 段共享同一 HitDef `identity`/`ID`）；每一个都已核对源 `ID`、`!var(9)`、`Time=0`（tick 0）或 `AnimElem=8`（260/265 tick 19/13 且等于 `startup`）。
- `build_clone_zero.py` 不再写 `sourceHitDefId=state_no`、`requiresVar9Clear=True`：改为从解析后的源 HitDef 控制器读取 `ID=`、扫描所有 trigger 行得出 `requiresVar9Clear`，从 `Time = 0` 或 `AnimElem = N` 计算锁存 tick，并对已实现状态执行 fail-closed：缺/多 ID、缺 `!var(9)`、缺执行 trigger 或存在任何未转换额外 trigger 都直接终止生成。
- **不能证明/不支持的字段从运行时规则移除并保持阻塞**：
  - `NumTarget(2030)`（`Zero2k0_-2.cns` L268）在整个原包中没有任何 `ID=2030` 的 `type=HitDef` 控制器，也没有 Statedef 2030 控制器证据；因此不再伪造为可匹配 HitDef ID，从 `latchHitDefIds` 移除并保持该源条件阻塞。
  - `NumTarget(2410..2417 / 2420..2427)`（L260–L263）对应的是 State 2100 的 `type=Projectile` 控制器 `ID`（`ID=2410` 的控制器 section 位于 L7257，其余逐条行号见审计 JSON 与源码），**不是 HitDef ID**，且弹载荷的 `LastReceivedHitDefId`/var(9) 均未建模；从 `excludedHitDefIds` 移除，连同 projectile HitDef 的 var(9) 一起保持阻塞并在弹入口拒绝伪造标记。
  - `P2StateNo=1005` 设置 trigger（L270）、搭档 `EnemyNear(var(58))`（L276）、`var(11)=[1,2]`（L277）、`NumPartner`（L281–L283）继续未转换并阻塞；`SourceVar9Rule` 中其余 latch/excluded ID 均断言属于原包真实 `type=HitDef` 的 `ID` 集合（`latchIdsNotSourceHitDefs=0`）。

### 13.6 严格 `var(9)` 门禁、快照断言与验证汇总

- 修正计数：`native-probe.json` 92 例中 **P1 实际 14 例**出现 `var(9)=1`（列表：`air_normal_cancel_gate`、`hit_230`、`hit_430`、`hit_640`，以及 10 个 `special260_*` 命中变体：hit、air_hit、mirror_hit、corner_left_hit、corner_right_hit、high_hit、very_high_hit、corner_contact_hit、ko、no_tech），**P2 为 0 例**。
- 严格类型门禁：`type(x) is int` 用于 `f`、`v9`（且只 0/1）、`ownState`、`targetState`、`traceFrames`；`targetStateType`/`targetMoveType` 必须为 `str`；原始 trace 的 `v9` 也检查严格 int 0/1。时间线仍逐例固定 92 场景双方观测契约，拒绝额外/缺失/越界/负帧/乱序/重复/错误状态或姿态；只声明这 92 个既有场景，不宣称其他历史不可达。
- 类型冒充 fail→pass 实证（用 `git show HEAD:` 旧 `native_compare.py` 与新代码对比同一报告）：将 `hit_230` 的置位记录改为 `v9=True`、`v9=1.0`、`ownState=230.0` 时，旧 `_validate_var9_audit` 三种全部返回 `[]`（漏检），新实现三种均返回非空错误。
- `test_native_gate.py` 由 11 项增至 **12 项，全部 OK**：新增全报告 92 例严格复核、14/0 非零计数、原生 KO latch 到 L 证据，以及对上述 `True`/`1.0`/`230.0`/`1.0` 状态号/`True` 原始 trace 等全部拒绝的负例。全量 `native_compare.py` 重跑汇总 92 例（缓存命中 0 次引擎重跑）通过，`native-probe.json` 的探针哈希仍为 `967f7931…`。
- 快照测试清理：删除 `CloneZeroVar9Tests` 的 `LastReceivedHitDefId == 0 || true` 无效断言及 `finalState... || p1Frames[^1]...` 同义反复，改为精确断言 P1 latch 方 `LastReceivedHitDefId==0`、被击 P2 `LastReceivedHitDefId==205`；新 `SnapshotRecordsExactReceivedHitDefIdAndReplaysDeterministicallyWithCompatibility` 验证中途快照恢复 `LastReceivedHitDefId`、后续逐帧与真实回放完全一致、无 var9 字段的旧版本 29 快照仍兼容而携带非零 var9 数据的 v29 拒绝。
- 全量 core：**4703 通过 / 0 失败 / 0 跳过**（45 s，含 `CloneZeroStage7Tests` 26 项与 `CloneZeroVar9Tests` 更新）。
- 实际 Godot 验收：先 `dotnet build NewKOF.csproj`（0 警告/0 错误），再跑 `tools/CloneZero/godot_launch_audit.py`（Godot 4.7.2 Mono/Vulkan 真实 Game 壳与 `--ui-logic-key` 按键）：`p2Health=875`、`riseFrames=1`（`launch_Rise` action 5035 实际渲染）、`launchSequenceMatched=True`，完整序列 `launch_Shake(5030)→launch_Lift(5030)→launch_Rise(5035)→launch_Fall(5050)→launch_Impact(5100)→launch_Bounce(5160)→launch_LyingImpact(5170)→launch_Lying(5110)→launch_Wakeup(5120)→idle` 逐帧匹配；最新一次命中的高度为 63.2528（P2 跳起相位略有提前一帧的脚本相对帧位移），结果已写入 `docs/clone-zero-import/godot-launch-audit.json`。

### 13.7 本轮后仍阻塞（不伪造）

- `var(9)` 未支持条件：搭档 `EnemyNear(var(58))`、`var(11)=[1,2]`、`P2StateNo=1005` 设置、`NumPartner`、多目标 `NumTarget` 多实体语义、`NumTarget(2030)` 无 HitDef ID 证据条件、Projectile-origin `2410..2427` 目标排除与一切 projectile/Helper HitDef 的 var(9)（loader/构造器明确拒绝携带伪造标记）。
- 260/265 与其他共享项：`Width(edge=20,0)`、`AttackDist(0)`、`HitDef priority`、模式变量 `var(12)/var(13)`、墙角反推、连段击退修正、265 空中分支与 P2 自定义逐帧动画/击退时间线、其余 14 条必杀/超必杀/MAX 路由，继续阻塞；小月的 `AttackDist`/`priority`/`NoAirGuard`/防御倍率留在实验分支择取，不整体合并。


## 14. 第八阶段：250 地面 CD、255 防御取消 CD 与共用 `p2stateno 231→232→5120`（230/250/255/640）

[独立复审记录](stage8-review/REVIEW.md)覆盖气量和输入边界、预防御、起身免疫、暂停交叠、移动入口及 640 落地原因。以下为原始第八阶段验收记录。

### 14.1 快速修复项与源码边界（同轮完成）

- 导入器边界（`tools/CloneZero/test_importer_boundaries.py` 12 项全过）：
  - `verified_hitdef` 验证 trigger **分组**语义（同组多 `triggerN` 为 AND、不同组为 OR），拒绝 `trigger1=!var(9)` 与 `trigger2=Time=0` 分属不同组的伪等价 HitDef；`AnimElem` 严格限制为有效正索引（拒绝 0、负数与超出动作元素数）。
  - `audit_hitdefs.py` 的 `section_owner` 按最近前置 `Statedef` 归属，不再按 `[State X,...]` 标签数字误判归属。
- GroundSlam Bounce 第 1 拍与 Impact→Bounce 转换一致：`IsExact...`/快照校验拒绝伪造 `LandingKnockdownFrames`/`LandingWakeupFrames` 与非零初始 `VelocityX`，并逐拍复核其他阶段必要字段（`CloneZeroStage7Tests` 与 `CloneZeroAirComboTests` 覆盖）。

### 14.2 CMD、CNS 源事实与数据生成（`build_clone_zero.py`）

- CMD `c+d` = 物理 `HeavyPunch + HeavyKick`（探针键 `['y','b']`，Godot 默认键 `K`+`I`）。
- 250（`Zero2k0.cmd` State -1）：`RoundState=2, StateType!=A, !var(59)`，`Trigger1 = Ctrl || (StateNo=[100,101])`。本地普通地面/蹲姿选招经共享指令 `jCD`（priority 9）按姿态分流：`Standing,Crouching` 选 250（`Normal250`），`Airborne` 选 640（`Normal640`）。奔跑 `100/101` 取消进 250 不在普通选招内，明确记为差异而非伪造。
- 255：CMD `Trigger1 = !var(12) && !var(13)` 与 `Trigger1 = (StateNo=150 || StateNo=152) && Power>=1000` 同组 AND（`var(12)/var(13)` 在常态非模式变体下为 0，`!var(59)` 同理）。本地用独立指令 `gcCD`（priority 10，与 `jCD` 互不抢占普通选招）+ `GuardCancelDefinition(commandId=gcCD, powerCost=1000, allowDuringBlockShake=true)` 精确表达 `150/152` shake 窗口：
  - `GuardCancelDefinition` 新增 `allowDuringBlockShake`；`FighterStateMachine.TryGuardCancel` 在 hitstop 冻结分支（`Blockstun && HitstopRemainingFrames > 0`，对应原生 `150/152` 的 `sh=9..1`）与非冻结 `BlockShakeBoundary` 边界拍（`hs` 1→0 的快照，对应 `150/152` 的 `sh=0` 最后一拍）尝试发动，跳过 `MinimumBlockstunTicks`。
  - hitstop 路径手动构造 255 `Startup` candidate、当拍清 `HitstopRemainingFrames=0`（原生 255 入口行 `hp=0`）、扣 `guardCancel.PowerCost`、设置 `superPauseRequest=(i,10,10)`，`frozenThisFrame[i]` 保持 false；非冻结路径复用主路径统一扣气与 `SuperPause` 请求。
  - **只扣一次气**：`guardCancel.powerCost=1000` 而 `move.PowerCost` 保持 **0**（避免主路径 `costMove.PowerCost` 二次扣气）。
  - `Pause(time=10, movetime=10)` 用本地 `SuperPause(time=10, movetime=10)` 表达，`SuperPauseState` 时钟与原生 trace `spt`（入口行 `spt=10` 至 `E+10` 的 `spt=0`）逐拍 0 差异。`State 255` 出口为源 `ChangeState AnimTime=0 → 0`：空挥总动作长 44（`8+6+30`），命中时因 P1 `hitpause` 在快照 `E+8`..`E+18`（`hs=10..0`）冻结 10 拍，于快照 `E+54` 退出（如 `E=14` 时 `255` 运行 rel 14..67、rel 68 退出，与原生 trace 完全一致）。
- 255 `NotHitBy value=SCA` 条件 `AnimElem = 8, < 0`：由 AIR 255 元素起点与 `curtime = tm`（非冻结时 `tm = MoveElapsedFrames + 1`）换算得闭区间 `MoveElapsedFrames ∈ 0..12`（`MoveInvulnerabilityWindow(0, 12, All)`；本地 `IsMoveInvulnerable` 在命中检测时的 `nextFighters` 上读取 `MoveElapsedFrames`）。`CloneZeroAirComboTests.State255InvulnerabilityWindowCoversOnlyTicks0Through12` 对 Strike/Projectile/Throw 三类型验证 0..12 免疫、13+ 不免疫、`None` 不免疫。
- HitDef 伤害/气量/防御硬直：
  - 250 `damage = Ceil((21+var(5))*fvar(1)*1000/145)`：`dynamicDamage` 普通基 21（`Ceil(21000/145)=145`）、反击基 24（`Ceil(24000/145)=166` 静态公式值；原生从待机入 250 的 `Time=0` 锁存实测 `var(5)=0` 伤害为 **145**，`counterUsesPreviousState=true` 与其余普通技一致）。255 `damage=0` → `base=0, counter=0`（原生实测 255 命中 P2 不掉血）。
  - `getpower` 230=125、250/255/640=166，`givepower` 均 20；`guard.ctrltime` 230=17（blockstun 18）、250/255/640=21（blockstun 22）；`guard.velocity` 250/255 为 `-13.75` → `blockKnockback = 55/4`。
  - `audit_hitdefs.py`：全包 `HitDef` 控制器仍为 **86** 个；已实现源状态 HitDef 由 19 增至 **21** 个（新增 250、255），生成 `AttackDefinition` 由 22 增至 **26** 个（250/255 各 2 个 Clsn1 段共享同一 `retainedHitDef.identity` 与 `ticks=[0]`）。250/255 自动纳入 `Normal*` 审计命名与 `Time=0`/`!var(9)`/`ID` 检查。更新后 `hitdef-audit.json` SHA-256 为 `7dcbb80b71f0ca50c6608b84a2ffdff31ec711562810a926d9d9d5e6faf24990`（`audit_hitdefs.py --check` 一致）。
  - 命名说明：255 在招式表命名为 `CloneZero2000Normal255`（对应源状态号 255、sourceHitDefId=255），但因带 `GuardCancel` 不进入普通 `EligibleGroundMove`（构造器/选招均已过滤 `GuardCancel != null`）；在 MoveList 中因 `SuperPause` 归入 Super 展示组（测试已固定该分组）。

### 14.3 `AirCombo` 受击方程、hitstop、SuperPause 与 `var(9)` 精确对齐

- `LaunchReactionProfile` 新增 opt-in `airCombo`（与 `startInFall`/受身/滑行/俯冲/砸地互斥；`AttackDefinition` 要求 `forceKnockdown`、非 `launchOnAirborneOnly`、非零 `launchVelocityX` 作为方向载体，且 `launchGravity` 非空以过通用入口校验；进入 AirCombo 结算后这些弹道参数被清为精确 AirCombo 状态）。
- 离散方程（快照 `Ticks` 与原生 trace `tm` 逐拍相等；本地引擎 `PositionY` 向上为正 = `-trace.y`）：
  - `231`：`Ticks = t`（入口 `t=0`），`t<=12` 时 `vx=vy=0`，`t>=13` 时 `vx = away*8`、`vy = 4.5 - 0.4*(t-12)`（即 `t=13` 为 4.1，已含 VelSet(-4.5)+VelAdd(.4) 的当拍积分顺序）；`Stun=0`；入口保持目标位置（空中目标保留进入 `PositionY`）。在从快照 `t` 推进到 `t+1` 时计算 `vyStep = vy(t+1)`，若 `PositionY <= 0 && vyStep < 0` 则产出 232 首拍（`Ticks=1, PositionY=0, VelocityY=0, PositionX += away*3.9, VelocityX=away*3.9, Stun=29`），否则积分至 `t+1`。`IsExactAirComboSnapshot` 对负 `PositionY` 快照使用精确离散下界 `PositionY > vy(t)`（等价于前驱 `PositionY > 0`），支持高空目标，不做深度魔数钳制。
  - `232`：`s = Ticks ∈ 1..29`，`PositionY=0, VelocityY=0, Stun=30-s`，`vx = away*(4 - 0.1*s)`（`s<=20`；`s>=21` 为 0）。第 `s>=29` 拍步进至 `5120`（Alive）或本地 `Knockdown`（`Health==0` 非 outro 兜底路径）。
  - `5120`：`s = Ticks ∈ 1..27`，`PositionY=0, vx=vy=0, Stun=28-s`；`s=27` 的下一步回 `Standing`（清 `LaunchReaction, Stun=0`）。地面目标自 231 `Ticks=0` 快照到 `Standing` 共 `35+29+27 = 91` 个非冻结步进（230 rel 13→104、250 rel 15→106，与 trace 逐帧一致）。
- hitstop 与残留 hitpause 清理：
  - `hitstopByOutcome.hit` 配为 `{attackerFrames: 10, defenderFrames: 0}`：原生 trace 命中行 `P1 hp=10` 并在 10 拍后归 0（`tm` 从 `hp=10` 的 8/9/10 恢复），本地快照 `E+startup` 起 P1 `HitstopRemainingFrames` 为 `10..0`，随后恢复 `MoveElapsedFrames`，`230` 于快照 rel 64、`250` 于 rel 68、`255` 于 `E+54` 退出，均与原生 P1 `tm` 全帧一致。`defenderFrames=0` 保证 P2 的 231 不被本地 hitstop 冻结而像原生那样按 `Time` 推进。
  - 关键修复：255 在 P2 自身招式（如 `230`）仍有残余攻击方 hitstop（`hs≈8`）时命中 P2，本地旧结算末段 `Math.Max` 会把 P2 残余 `hs` 带进 231 冻结其 `Ticks` 约 10 拍。现对 AirCombo 目标将 `HitstopRemainingFrames` 直接设为 `DefenderFrames`（0），清掉被中断旧招式的残余 hitstop（原生 231 用 `hitshaketime` 而非 hitpause 冻结 `Time`）。修复后 P2 `Ticks`/`tm` 在 GC 255 命中中逐拍 0 差异。
  - SuperPause 豁免：原生 `char.go` 的 `pauseMovetime = Max(pauseMovetime, hitshaketime)` 使 P2 一进入带 `sh` 的 231 便摆脱 `Pause` 冻结。本地 `BattleSimulation` SuperPause 冻结条件改为 `state.SuperPause.Frozen(i) && fighter.LaunchReaction?.Profile.AirCombo != true`（显式 `!= true` 避免 `bool?` 误放非 AirCombo 反应）。P2 在 150 中被 255 命中的 tick（`E+7→E+8`）仍因 P2 处于 hitstop/`Blockstun` 冻结分支而可正常被命中结算送入 231。
- `var(9)` 精确对齐（`SourceVar9TargetStateTypeA` 修正）：
  - 源 State -2 设置组：`trigger1 = P2Statetype=A && MoveHit=1`（适用于 230，230 不在 `latchHitDefIds`）；`trigger2 = NumTarget(250)||NumTarget(255)||... && MoveHit=1`（250/255/640 已在 `latch_ids` 中，不依赖 `StateType`）。复位组含 `P2StateType=L`。
  - trace 实测：地面目标经 `p2stateno` 进 231 的入口行（`tm=0`）`stt` 仍为 `S`、下一行（`tm=1`）才变 `A`；因此 230 地面命中的 `v9` 在 `231入口+2`（`hit_230` rel 15）置 1，而空中目标进入 231 时原本 `stt` 即为 `A`，故空中目标 `v9` 在 `231入口+1`（如空中 230 rel 25）置 1。250/255/640 因走 `NumTarget` 分支均在 `231入口+1` 置 1。所有场景 `v9` 都在进入 232（`StateType=L`）后下一行清零。
  - 本地映射：`SourceVar9TargetStateTypeA` 对 `AirCombo231` 在 `Ticks=0` 时仅当 `PositionY > 0`（空中入口）返回 true，`Ticks>=1` 恒 true；配合 `latchHitDefIds` 的 NumTarget 分支与 `ComputeVar9Latch` 读取 `state.Fighters` 写入 `nextFighters` 的既有节拍，使本地 `Var9Latch` 在所有 23 个 bundle 回放案例（含地面/空中/镜像/230/250/640/255 GC）与原生 trace `p1v9` **逐帧布尔值完全相等**。
  - AirCombo 期间 `IsMoveInvulnerable` 对 Strike/Projectile/Throw 恒 true（对应 231/232/5120 各自的 `NotHitBy SCA`），测试逐帧断言。

### 14.4 原生探针门禁与逐事件 / 两席镜像 / KO 证据

- `tools/CloneZero/native_compare.py`：
  - `BUTTONS` 增加 `250: ['y','b']`、`HIT_DELAY[250]=9`（自动生成 `hit_250`、`whiff_250`、`block_250`）；`case()`/`scenario_payload` 支持 `p1Power`；`ensure_stage` 新增 `no_screen_wall=True`（物理墙仍 ±1000，但 `screenleft/screenright=-400` 消除屏幕边推挤钳制，使 `232` 滑行至闭式终点 x≈225/245/313 不被 trace 墙截断），默认 False 不改变既有场景场地与哈希。
  - `perFrame` 扩展到 `hit_230/block_230/hit_640/block_640/hit_250/block_250` 及新 `air_combo_replay`/`guard_cancel_255` 案例，含 `p1tm/p1hp/p1spt/p1pw/p1v9/p2st/p2tm/p2x/p2y/p2sh/p2lf` 等。
  - 新增案例 **24** 个，另有 `BUTTONS[250]` 自动 3 个 → 原生报告由 **92** 增至 **116** 例，全部通过原生完整性/trace 哈希/逐事件/严格 `var(9)` 契约：
    - `air_combo_replay`（8 例，`expectedDamage` 固定）：`ac_230_far_hit`（118）、`ac_230_air_target_hit`（118，空中 231 持续 **46** 拍 rel 24..69）、`ac_250_far_hit`（145）、`ac_250_close_hit`（近距 x=-55/-25 仍 250 且 145）、`ac_250_crouch_hit`（蹲姿 C+D 仍 250 且 145）、`ac_250_mirror_hit`（两席左右镜像：P1 facing=-1、P2 向左飞 231、伤害 145、`v9` 置/清帧与正向完全一致）、`ac_250_air_target_hit`（空中目标 231 持续 **40** 拍 rel 30..69，伤害 145）、`ac_640_air_target_hit`（640 命中空中目标 231 持续 **43** 拍 rel 17..59，伤害 132，`v9` 清 0 时 P1 已在 `52`）。
    - `air_combo_ko`（3 例，`p2Life=80`）：`ac_230_ko`、`ac_250_ko`、`ac_640_ko`。原生门禁精确锁定 P2 序列 `231 → 232 → 5150`（232 后不进 5120 而进 `5150`，`minP2Life=0`，`v9` 于 232 `L` 后清零，如 `ac_230_ko` `(15,1)/(49,0)`、`ac_250_ko` `(16,1)/(51,0)`、`ac_640_ko` `(18,1)/(53,0)`）。
    - `guard_cancel_255`（10 例，统一远 `230` 防御几何距离 60 避免近远 5C/5D 变体差异，`p1Power=2000` 避免全局 `MaxPower=3000` 上限截断）：
      - `150` 站姿 shake 窗口：`gc255_150_k13`（k=13 接受 → 255 入口 rel **14**）、`gc255_150_k22`（k=22 最后接受 → 255 入口 rel **23**）、`gc255_150_k12_reject`（k=12 拒绝）、`gc255_150_k23_reject`（k=23 拒绝，进 `151`）、`gc255_150_low_power`（`p1Power=900`，k=15 拒绝；含防御奖励后 `pw` 最高 920 < 1000）、`gc255_150_mirror_k13`（镜像站位 `p1_x=70, p2_x=10`、P1 按 `right` 防御、facing=-1：k=13 触发 255 入口 rel 14，P2 左飞 231，帧表与正向逐项一致）。
      - `152` 蹲防 shake 窗口（`down+left` 防 `b`）：`152` 在 rel 13..22，`gc255_152_crouch_k13`（k=13 接受，255 入口 14，收招后按 `down` 回 `10/11`）、`gc255_152_crouch_k22`（k=22 接受，入口 23）、`gc255_152_crouch_k12_reject`、`gc255_152_crouch_k23_reject`（`153`）。
      - 原生门禁逐例校验：255 run 精确 `[first,last]`（命中时 `E..E+53`）、P2 序列 `230 → 231 → 232 → 5120 → 0` 及精确起点、`damage == 0`（255 不掉血且无 `lifeChanges`）、`spt` 序列 `10..0`、入口行 `pw == power - 1000 + 20`（扣气只一次）、`p1Var9` 完整六元组时间线（接受例 `v9` 在 P2 231 入口+1 置 1、232 入口+1 清 0）。严格 `var(9)` 审计同步固定全部 116 例（P1 非零 **31** 例、P2 恒 0），`test_native_gate.py` 12 项（含类型冒充与篡改时间线负例）全过。
  - 全量重跑与缓存说明：原生重跑曾因同轮沙箱单命令 50 次文件删除阈值中断旧缓存刷新，后续分批完成并通过；最终一次重生成 **116 例全部缓存命中（0 次引擎重跑，`EXIT=0`）**；探针 Go 源码与 `Ikemen_GO.exe` 二进制未在本轮重编或改动；相对第七阶段报告，当前运行时哈希更新为已插桩 `p1Power`/`pw`/`spt` 的版本（engineHash=`35fc84a0…`、probeSourceHash=`2b669bc4…`，全值见 `native-probe.json` 的 `gate` 字段），`docs/clone-zero-import/native-probe.json` 新 SHA-256 为 `c09a71da933c3842c36cff6010bb839bfa53593541a0304615a5d59bac924014`。

### 14.5 C# 逐帧回放测试与本地生命周期边界

- 新增 `docs/clone-zero-import/air-combo-native.json`（由 `native_compare.py` 门禁通过后直接导出，SHA-256 `d0c8dbaa98def263b64c7289b394ddf11a1d226d6837475dd36da114d87294ac`）与 `tests/BattleCore.Tests/CloneZeroAirComboTests.cs`（`.csproj` 复制到测试输出目录 `data/clone-zero-air-combo-native.json`）。
- 23 个 bundle 案例（8 个 `air_combo_replay`、10 个 `guard_cancel_255`、以及 `hit_250`、`block_250`、`whiff_250`、`hit_640`、`block_230`）在本地 `BattleSimulation`（`StageDefinition(-1000,1000,0,0)`，物理墙内无屏幕推挤）按相同初始坐标/血量/气量与逐 `rel` 输入重放，逐拍断言：
  - `Var9Latch` 等于 trace `p1v9` 布尔值，且本地 latch 变化帧列表与 trace 变化帧列表完全一致；
  - `state.SuperPause.RemainingFrames` 等于 trace `spt`；
  - 本地处于 230/250/255 时：trace P1 必在对应 state 号、`MoveElapsedFrames + 1 == p1tm`、`HitstopRemainingFrames == p1hp`（全帧精确）；
  - P2 在 AirCombo 三阶段时：phase 对应原生 state 号（231/232/5120）与 trace `p2st` 相同、`Ticks == p2tm`、`HitstopRemainingFrames == 0`、`PositionX/Y` 与 trace（`-p2y`）误差 < 0.05、`StunRemainingFrames` 精确等于 `0 / 30-Ticks / 28-Ticks`、`LogicState` 与 phase 映射一致、`Health` 等于下一 trace 行的 `p2lf`（吸收原生 1 拍 `lf` 写入相位），且 Strike/Projectile/Throw 免疫均成立；反之 trace P2 在 231/232/5120 的每一行本地都必在对应 AirCombo phase；
  - GC 接受例本地在 255 入口快照（`E`）的 `Power == power - 1000 + 20`，最终结算后本地 `Power` 等于 `power + 20 - 1000 + 166` 且等于 trace 末行 `p1pw`（净额一致，气量未重复扣减）；255 本地 run 的首末帧与原生完全相同；
  - GC 拒绝例本地 `MoveId` 全程不为 255、P2 零伤害、本地 `Power` 从不因 255 下降（低气例本地最高 `Power < 1000`），并在窗口末脱离 `Blockstun`；
  - `block_230`/`block_250`：trace `150/152` 行本地 `LogicState == Blockstun` 且 `HitstopRemainingFrames == trace p2sh`（全帧精确），零伤害、P2 未进 AirCombo；`whiff_250` 零接触、P1 正常收招。
  - 以上全部 **0 失败**（`LocalSimulationReplaysNativeFramesForAllBundleCases` 23 例全绿）。
- 本地 KO 与已记录边界（不捏造）：
  - 原生 KO 为 `231 → 232 → 5150`；本地默认 outro 在 `koDetected` 拍走全引擎统一的 `ForceKnockoutFall` → 本地 `Knockdown(Stun=240, LaunchReaction=null)`、清双方 `Var9Latch`、目标 `Health=0`，永不伪造 `5120` 起身或 `5150`（测试 `AirComboKoLocalRoundLifecycleNeverFakes5150AndClearsLatch` 锁定，且每步 `Validate` 通过）；非 outro 模式（`playRoundEndOutro=false`）在 `Round.IsFinished` 后按既有 D89 终局冻结停住，测试固定位置不再变化。
  - `lf`/`pw` trace 相位差：本地在命中结算快照提交伤害/奖励/扣气，原生 `before-command` trace 的 `lf`/`pw` 晚 1 行显示。因此在 block 接触的**同一入口快照**上，本地 `Power` 已含该次防御的 `givepower`（`+20`），而原生 State -1 `Power>=1000` 检查看到的是未加奖励的值——仅当 `Power ∈ [1000-20, 999]` 且指令恰好打在接触入口那一拍时判定可能相差 1 拍；低气拒绝契约因此选 `p1Power=900`（加 20 后 920 < 1000）干净拒绝。测试不断言任何人为延迟。
  - 接触前预防御态 `120/130/131`（源 `ctrl=0`）在本地不是独立 `LogicState`：若 C+D 指令在块接触发生前的预防御段（如 `230` 接触 rel 13 前的 `k=11`）按下，本地可能按站姿/蹲姿普通选招启动 250，而原生在 `130/131`（`ctrl=0`）中拒绝。`150/152` shake 窗口内外的精确边界（`k=12` 拒绝、`k=13` 接受、`k=22` 接受、`k=23` 拒绝）已实测两端完全一致；接触前 `120/131` 的 `ctrl=0` 差异记录为既有防御状态模型差异。
  - 空中技落地相位（`640`）：本地 `AirAttack` 落地积分在位置 `<=0` 后于下一拍转 `Landing`（本地 `Landing` 为 5 帧 `Stun 5..1`），因此 `640` 本地于 rel 54 进 `Landing`、rel 59 回 `Standing`，原生于 rel 53 进 `52`、rel 58 回 `0`（整体晚 1 拍，与 `600/610` 等全引擎 `AirAttack` 共用规则一致）。本地 `640` 的 AirCombo 受击方 P2 序列/位置/`tm`/`var(9)` 在回放中全帧一致。
  - 255 原生空挥证据说明：255 的前向 `Clsn1`（`x=36..115`）比 `230`（`x=8..70`）更远且 P2 在 `sh`/`Pause` 中被钉在原地，因此在 230 能防御到的几何内 GC 255 都会命中 P2（扫描全部历史 trace 中 42 次 255 进入也全部命中 P2）。本地 255 空挥恢复（44 拍、不二次扣气）由源 AIR 总长 44 与 `AnimTime=0 → 0` CNS 契约推导，并由本地单测 `Local255WhiffExitsAtExact44TicksWithoutDoublePowerCharge` 精确验证；未伪造原生 255 空挥 trace。
  - 全局 `FighterState.MaxPower=3000` 为既有引擎上限，未改动；`priority=7,Hit`、通用 `AttackDist`、`NoAirGuard`、按血量防御倍率、`var(12)/var(13)`/`var(59)` 模式变量仍按通用约束保留给通用负责人，不在本地伪造近似。

### 14.6 Godot 真实壳动画验收

- `tools/CloneZero/godot_launch_audit.py` 新增 `--mode air-combo`（默认 `ground-slam` 模式行为不变）。临时 roster 仅派生到 `build/`（`CloneZero2000.hidden` 在正式 `data/roster.json` 中保持 `true`）。
- 使用真实 `Godot_v4.7.2-stable_mono_win64`（4.7.2 Mono / Vulkan forward_plus）与 `--frozen-default-bindings`（P1 `HeavyPunch=K`、`HeavyKick=I`），通过 `--ui-logic-key` 让 P1 前进后在逻辑帧 38 同时按 `K` 与 `I`：
  - P1 实进 `CloneZero2000Normal250`（`p1Move250Seen=True`），P2 最低血量 **855**（1000 − 145）；
  - P2 的 `[SpriteFrameAudit]` clip/action/state 序列依次包含精确三元组：`air_combo_231(action=231, AirHitstun)` → `air_combo_232(action=232, Knockdown)` → `air_combo_5120(action=5120, Wakeup)`；
  - 各 clip 的 `tick` 集合精确等于 `0..34`（35 帧）、`1..29`（29 帧）、`1..27`（27 帧），且实际渲染源精灵（`5030,*` / `5040,*` / `5120,*` 组，含 231 末帧 `duration=-1` 停留与 232 第 29 拍循环回第 0 帧）；
  - 零 `ERROR:`/`SCRIPT ERROR:`，报告写入 `docs/clone-zero-import/godot-air-combo-audit.json`（SHA-256 `c7db768d46a5acab451c290824a70b4c6d481668fbe9af7614b5dc5288183ad8`）。
- 同机复跑原 `ground-slam` Godot 审计：`hitY=63.2528`、`p2Health=875`、`launchSequenceMatched=True`，`docs/clone-zero-import/godot-launch-audit.json` 内容零变化。
- `dotnet build core/BattleCore/BattleCore.csproj -c Release` 与 `dotnet build NewKOF.csproj` 均 **0 警告 0 错误**；全量 `dotnet test tests/BattleCore.Tests/BattleCore.Tests.csproj -c Release` 为 **4734 通过 / 0 失败 / 0 跳过**；Python `test_native_gate.py`（12 项）、`test_importer_boundaries.py`（12 项）与 `audit_hitdefs.py --check` 全部通过。

### 14.7 独立复审补验：首拍气量与每席暂停可动帧快照（版本 31）

- 复审来源：`audit/clone-zero-stage8-review` 的 `689766313cb4b15a93169ba466913d9a2858059c`（基线 `217bcc35c78de72c86cd2c64bf03e70ea69f6450`）已核实并择取以下已复现修复到 `codex/clone-zero-import`：CD255 首拍气量/按钮边沿/预防御和弦，AirCombo 后续暂停与 5120 起身保护，投射物非法 AirCombo 配置拒绝；生成器同步把 `gcCD.bufferLifetimeFrames` 收为 0。
- 快照版本：`BattleState.CurrentStateVersion` 升至 **31**；`BlockShakeEntryPower` 与 `SuperPauseState.Player1AirComboMovetime`/`Player2AirComboMovetime` 作为权威快照字段公开（后者由内部改为公开 init 以便字段可被外部读取/测试重建）。**范围说明**：当前分支没有生产级完整 `BattleState` 快照编解码器；`CloneZeroStage8SnapshotTests` 仅用手工测试 record + `System.Text.Json` 对选定字段做 JSON 文本往返并重建 `BattleState`/新数组，验证字段级往返语义与版本门禁，不声称或验证全量对象序列化。版本号低于 31 的快照携带任一新增字段即拒绝（`Block shake entry power requires snapshot version 31` / `AirCombo pause movetime requires snapshot version 31`），未携带新增字段的旧版（含 v29/v30 干净快照）保持兼容；`BattleSimulation` 在新增状态实际出现的帧自动把推进快照升到 31。
- 补验测试 `CloneZeroStage8SnapshotTests`（7 项，手工字段 JSON 往返范围，非全量快照序列化）：
  - 防御首拍气量：真实模拟站/蹲姿与两席防御，在首次 shake 快照（rel13，`HitstopRemainingFrames>0`）断言 `BlockShakeEntryPower` 保存防御奖励前原气量（测试取 980/1000）；气量 980 首拍拒绝即使防御奖励后 `Power==1000`，气量 1000 首拍接受并只扣 1000（余 20）。字段经 `System.Text.Json` 文本往返后重建全新 `BattleState`/新数组（不复用旧状态对象引用），逐步回放与原件相等；v30 携带字段被拒、清空字段的 v30 兼容。
  - 每席暂停可动帧：构造发起方分别位于两席的活跃 SuperPause，真实命中触发 AirCombo231 后对应受击席获得 11 拍 `AirComboMovetime`，另一席保持 0；`Frozen(seat)` 按席放行；暂停越界（movetime > RemainingFrames）在快照接受时拒绝；字段 JSON 往返重建新快照后连续 13 拍回放与原件逐项相等，可动帧逐拍递减至 0 后该席恢复冻结。
- 明确未改：640/610 共用 `FixedPoint`/`AirborneMovement` 积分残值（`396` raw，0.0060424805 单位）与统一积分规则保留，不在本阶段改动。
- 复跑结果：全量核心 **4760/0/0**；`tools/CloneZero` Python 测试 **25/25**（含 116 例 `native-probe.json` 严格门禁）；`native_compare.py` 116 例缓存命中 0 次引擎重跑全部通过；`stage8_review_probe.py` 实际重跑 81 场（主 71 + 补充 8 + 移动 2），三组 manifest 与 trace SHA-256 与提交证据逐项相等，逐帧 CSV 归一化换行后逐字节相等。`CloneZero2000.hidden` 保持 `true`，未合 main、未改正式包或通用实验分支、未上传私有素材。

## 15. 第九阶段：紧急回避 State 700/750（含防御取消 705/755）与 2026-12-26 双席补证

[第九阶段独立复审](stage9-review/REVIEW.md)记录了旧角色兼容修复、双席输入反例和 3000 气的结算顺序。

### 15.1 源事实与路由

- CMD `Zero2k0.cmd` L742–765：`750`（后）`Command = "a+b" && Command = "holdback" || var(2) = 13`，`700`（前）`Command = "a+b" && Command != "holdback" || var(2) = 14`；`!(Command = "a+b+c" || Command = "holddown")`，`RoundState=2, StateType!=A, !var(59)`，`Ctrl || StateNo=[100,101]` 或 `(StateNo=150||StateNo=152) && Power>=1000` 且 `!var(12)&&!var(13)`（防御取消）。L337–345 定义 `a+b` = 物理 `x+a`（LP+LK）或第 6 键别名 `z`。
- `Zero2k0.cns` L2409–2686：State 700/750 `type=S, physics=S, movetype=I, ctrl=0`；`anim = 700/750 + (PrevStateNo=150||PrevStateNo=152)*5`；`velset=0,0`；State 700/750 内 `PlayerPush=0`；PlaySnd `S2,4` @ AnimElem2；`Turn/ChangeState` State -2 入口/换边（PrevStateNo 150/152 时 `Pause(10,10)`、`PowerAdd=-1000`、`EnvColor`、`Explod 8000`）；普通版 `HitBy SCA,AT`（`AnimElem=9,<0` 期间仅允许投技类属性）与 `AfterImage`；防御取消版 `NotHitBy SCA` 全程、`VelSet` `6` / `-9`（普通 `5.5` / `-7.5`）；AIR Action 总长 700=33、750=33、705=35、755=34；`CtrlSet AnimTime=-1` 在末拍归还控制、`End AnimTime=0 ctrl=1`。
- 已实装（`build_clone_zero.py` 生成 + `data/fighters/r17/CloneZero2000.json` / binding / presentation）：四个命令、四个招式（精确位移含 0.85 摩擦尾步、`playerPushOffFromFrame=0` 默认分离跳过、普通版 `Strike|Projectile` 0..23、取消版 `All` 全程、`SuperPause(10,10)`、一次 `powerCost=1000`、音效/clip/出招表）；`controlReturnsAt = 总拍数-1` 对齐末拍 `CtrlSet`。

### 15.2 复审补证（`dodge-native.json` 44 例，P1/P2 双席完整逐帧）

- 证据：`tools/CloneZero/dodge_probe.py` 固定运行时/授权源哈希（与 `native-probe.json` gate 相同）采集 **44** 例；投影每帧含 P1/P2 的 `st/tm/an/x/y/f/lf/pw/ctrl/sh/hp/spt/pm/sm` 与 `hitby`，`CloneZeroDodgeTests`（45 项）逐帧回放并校验：两席位置/朝向、dodge 身份与经过拍、`hitby`→本地免疫语义、气量/生命（含 trace 晚 1 行采样对齐）、拒绝帧不得入招、真实投技命中/免疫事件、末拍控制归还与气量边界。
- 覆盖：
  - 双席普通回避：P1 前/后/镜像、P2 前/后（P2 前回避穿越 P1 并触发退出后分离）；`dodge_from_run` 保留既有奔跑相位差（自 rel13 起本地比原生少一个 `1621/256` 步长，700 自身相对位移逐拍精确，测试显式断言该常量）。
  - 位置/朝向/推挤：`PlayerPush=0` 期间 P2 不被穿越推动、退出下一拍恢复推挤；对手移动穿身（`dodge_push_opp_left`）；右墙角 980 部分触墙（原生 pushDetection 等权：`P1=1000,P2=968.175`）、右墙角 P2 钉墙（`P1=970,P2=1000`）与左墙镜像（`P1=-1000,P2=-968.175`）逐拍一致。
  - 150/152 防御取消窗口：150 首拍 k13 与末拍 k22 接受，k12/k23 拒绝；152 必须在和弦拍松开 Down（k13/k22 接受，k12/k23 拒绝），持续按住 Down 时拒绝（源 `!holddown`）。
  - 气量边界（初始值，块拍后 +20 再扣 1000）：980 在 k13 拒绝（首拍快照 `BlockShakeEntryPower=980`），k14/k22 接受（余 0）；999 在 k13 拒绝，k22 接受（余 19）；1000 在 k13/k22 接受（余 20）。`BlockShakeEntryPower` 仅首拍快照非空并按未获防御奖励前原气量门禁，后续 shake 拍按当前气量判定。
  - 预按/重复消费：第 10 拍（首次按 Back 且仍中立可动）Back+和弦触发普通 750（免费）；第 11 拍进入防御起始后按下并持续按住通过 block 不触发取消；启动 755 后重复按和弦不二次扣气（2600→1620），退出后新按下 Back+和弦触发普通 750（仍免费），持续按住跨退出不重复触发。
  - 真实投技：普通 700 可被真实命令投技抓取（P2 抓 P1 活跃段/收招段、P1 抓正在 700 的 P2；`ThrowHit` 命中时目标仍在 dodge，目标进入 Thrown；中段案例 `ThrowDamage=187`）。防御取消 705（5A 防御后取消）与 755（左墙角钉住）面对真实 Throw800 尝试均不被抓：P2 确实进入 Throw800 招式，无 `ThrowHit/ThrowDamage`，P1 保持 dodge 与 1500 生命。注：本地 `Throw800C/D` 采用 1 拍 Startup 的既有近似，抓取状态行比原生 trace 的即时 810/820 晚 1 行；测试在原生抓取行之后改以真实 `ThrowHit/Thrown/ThrowDamage` 事件与免疫断言验收，不声称 810/820/822 逐帧等价。
  - `CtrlSet`：原生末拍行 `ctrl=true`（700 rel38、755 rel47、705 rel48）；末拍按下攻击在退出同拍执行（700→Normal205，755→Normal200），提前 1 拍（rel37）按下不触发。四个回避通过 `controlReturnsOnFinalFrame=true` 启用末拍语义，自然退出拍丢弃动作锁定期缓冲输入与捕获的恢复输入，保留当拍新输入。
  - Godot 真实壳：`tools/CloneZero/godot_launch_audit.py --mode dodge` 用真实 `J+U` 键入触发 Special700；真实日志 `idle→move_700(Startup)→idle`，action 700 tick 0..32 共 33 拍、`frame` 序列与 `binding.json` `move_700.frameSchedule` 逐项相等、`MoveAudit` 记录 `CloneZero2000Special700`；结果 `godot-dodge-audit.json`。原 `air-combo` 与 `ground-slam` Godot 审计同步复跑通过且 JSON 未变。

### 15.3 本轮补证驱动的修复（均以原生证据转回归）

- `GuardCancelDefinition.forbidHeldDown`（`GuardCancelDto`/loader/generator）：普通防御硬直与震停共用该门控。Down 按住时拒绝且保留未消费的匹配；震停仍要求当拍按钮，152 松开 Down 的同拍可取消。
- `ConsumePreGuardChord` 仅在上一帧已按住 Back（`fighter.Movement.BackHeld`）时生效：修复“首次按 Back+和弦”被误吞掉普通 750 的问题，同时保留“防御起始/硬直期间按住旧和弦不触发取消”。
- `legacyAutoTurn`（CloneZero opt-in，源 def `MugenVersion` 为空/MUGEN<1.0）：待机自动转身用帧起始位置 + 整数截断（|间距|<1 不转身）并在下一拍体现；动作/防御退出到待机的同拍按新位置转身（对应 `changeStateEx ctrl=1`）。修复穿越/退出朝向差 1–2 拍；其它角色保持既有 D72 行为。
- 墙角分离：双方显式开启 `allowWallPushOvershoot` 时，按 Ikemen `pushDetection` 等权公式对齐部分触墙间距 31.825 与钉墙间距 30。混用及缺省恢复 D71 的实际剩余距离补偿，冻结锚点优先。
- `controlReturnsOnFinalFrame` 须与 `controlReturnsAt=total-1` 同用，动作运行到自然退出，清除锁定期替代指令与恢复捕获输入。`ControlReturnsAt` 的通用阈值和缓冲沿用原契约。
- 640/610 共用 `FixedPoint`/`AirborneMovement` 积分残值（`396` raw）与统一积分规则未改；普通模式气量上限/积分规则未改。

### 15.4 仍阻塞 / 已知差异（未伪造）

- 6 键别名 `z`（`a+b` 备选）与 `c`（`c+d` 备选）无法在 4 键 `InputBits` 表达，仅暴露 `x+a`/`y+b` 物理和弦。
- CMD `var(2)=13/14/15` 原包无写入（静态不可达，不建模）；模式门控 `!var(12)&&!var(13)` 无模式系统；`AfterImage`/`EnvColor`/`Explod 8000` 表现控制器未渲染。
- 既有奔跑相位差：`dodge_from_run` 自 rel13 起本地比原生少一个 `1621/256` 步长（700 自身相对位移/时长精确；测试显式断言常量偏移，未改通用奔跑时钟）。
- 气量 3000 上限处：双席首拍取消原生得到 2020（先扣 1000，再入账挂起的防御奖励 20），本地防御奖励入账时按 `MaxPower=3000` 钳制，取消后为 2000。双席末拍均为 2000。现有配置无法将已钳制的奖励保留到取消结算。
- 原固定探针支持 `p1Power`。独立补采探针增加 P2 开局气量注入，P2 站防/蹲防的 980/999/1000 首末拍共 12 例均与本地一致。[脱敏补采记录](stage9-review/guard-cancel-meter-native.json)
- 本地 `Throw800C/D` 1 拍 Startup 与原生状态 800 即时转入 810/820 的表示差异见 15.2；不声称抓取后 810/820/822 帧等价。
- Godot 真实动画审计覆盖普通 700；705/755 防御取消剪技共享动作数据但未单独 Godot 逐帧采样；152 蹲防取消与投技命中/免疫的 Godot 壳亦未采集。
- 下一条必杀路由核查：剩余路由均缺当前运行时能力，未实现/未伪造——900/950（模式计时 `var(12)/var(13)`、模式倍率/护甲、NoFG、EnvColor/Explod）；1000/2100（Helper 实体与状态机）；1100/1200/1300/1500（7 段多 HitDef 的 `var(6)/fvar(2)` 动态伤害缩放、TargetState 1005/1006 或 1501/1502 自定义受击状态、Width/AttackDist/PosAdd/TargetBind/TargetLifeAdd）；1400（Projectile + TargetDrop/TargetState + 1406 Pause/GameTime）；2000（30 个 HitDef、多段 TargetState/TargetDrop、SuperPause/PosSet/AssertSpecial/多状态脚本）。以上阻塞与 `specials-audit.json`/`BLOCKED_CAPABILITIES.md` 一致，待对应通用机制落地后再逐帧补证。

### 15.5 验证汇总

- `dotnet test tests/BattleCore.Tests/BattleCore.Tests.csproj -c Release`：**4805 通过 / 0 失败 / 0 跳过**（含 `CloneZeroDodgeTests` 45 项、原全部套件）。
- `dotnet build NewKOF.csproj`：0 警告 0 错误；Godot 4.7.2 Mono 真实壳 `--mode dodge` 通过（33/33 tick、帧表逐项一致），`--mode air-combo` 与 `--mode ground-slam` 复跑通过，原 JSON 未变。
- `python -m unittest discover -s tools/CloneZero -p 'test_*.py'`：25/25；`audit_hitdefs.py --check` 与 `audit_specials.py` 通过；`native_compare.py` 116 例缓存命中 0 次引擎重跑通过。
- [择取后的独立复验、同素材 R19Q 基线及满气快照需求](stage9-review/INTEGRATION.md)。
- [下一条攻击型必杀 State 1000 的证据与接入门槛](STATE_1000.md)。
- 分支与边界：`CloneZero2000.hidden=true`；未合 main、未改正式包/通用实验分支、未上传私有素材。
