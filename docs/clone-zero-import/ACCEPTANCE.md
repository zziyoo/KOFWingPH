# 假零（Clone Zero / CloneZero2000）导入 · 第一/第二阶段验收

- 工作树：`build/isolated/clone-zero`
- 分支：`codex/clone-zero-import`（已推送第一阶段 `995739a`；第二阶段在其上提交）
- 基线：第一阶段 `8923bbe`；第二阶段先合并 `origin/main` 的 RB2 修复 `28363a1`（保留本分支全部角色成果）
- 复用：R19Q 假零素材、绑定审计、提交 `a29be06`（未重复解包）
- 可见性：`data/roster.json` 中 `CloneZero2000.hidden` 保持 `true`
- 正式包：未改动；第一阶段独立候选包 `build/clone-zero-candidate-20261225` 保持原样，本阶段未重新导出
- 全量回归：`dotnet test tests/BattleCore.Tests/BattleCore.Tests.csproj -c Release` → **4558 通过 / 0 失败 / 0 跳过**
- 原生对照：`docs/clone-zero-import/native-probe.json` 共 **75** 个用例，全部通过证据门禁（见第 3 节）

## 1. 原包核对与绑定修复（第一阶段保留）

原包：`local-mugen/r17/raw/clone-zero-2000/V1.3克隆Zero（2000版）`
（`Zero2k0Boss.def` / `Zero2k0.cmd` / `Zero2k0.cns` / `Zero2k0_common.cns` / `Zero2k0_-2.cns` / `Zero2k0.air` / `Zero2k0.sff`）。

- 素材审计复用 R19Q：`visual.pixelMismatch = 0`、`dimensionMismatch = 0`、`rawFileMismatches = []`、`binding.issueCount = 0`，证据 `asset-audit.json`。
- 蹲姿 `crouch` 绑定 action 11（源 AIR 11 复用 group 0 帧，去掉紫色剪影）；站防待机 `guard=130`；新增站防受击 `block_hit=150`；蹲防受击 `guard_crouch=151`；`presentation.states.Blockstun = block_hit`。

## 2. 已实装招式（17 普通技 + 投技 C/D + 移动/防御/受击/倒地/起身）

| 源 State | 招式 | 指令 | 起手/生效/收招 | 伤害（普通/反击，源 Ceil 公式） | 硬直 | 防御硬直 | 停顿（命中/防御） | 击退 | 回气（攻/受） | 防御高度 | 原生普通伤害 |
| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |
| 200 | 5A 远 | 5A | 3/4/7 | 56 / 69 | 11 | 9 | 0,1 / 0,1 | 5.75 | 62 / 20 | Mid | 56 |
| 205 | 5A 近 | 5A | 3/4/7 | 56 / 69 | 11 | 9 | 0,1 / 0,1 | 5.75 | 62 / 20 | Mid | 56 |
| 210 | 5C 远 | 5C | 13/5/16 | 125 / 145 | 19 | 18 | 44,44 / 32,30 | 10.35 | 125 / 20 | Mid | 125 |
| 215 | 5C 近 | 5C | 6/5/16 | 125 / 145 | 19 | 18 | 44,44 / 32,30 | 10.35 | 125 / 20 | Mid | 125 |
| 220 | 5B 远 | 5B | 3/4/14 | 56 / 69 | 11 | 9 | 0,1 / 0,1 | 5.75 | 62 / 20 | Mid | 56 |
| 225 | 5B 近 | 5B | 3/3/13 | 56 / 69 | 11 | 9 | 0,1 / 0,1 | 5.75 | 62 / 20 | Mid | 56 |
| 230 | 5D 远 | 5D | 7/11/30 | 118 / 132 | 击飞 | 18 | 11,11 / 11,9 | 击飞 8/4.5/0.4 → 倒地29/起身27 | 125 / 20 | Mid | 118 |
| 235 | 5D 近 | 5D | 5/10/24 | 118 / 132 | 19 | 18 | 11,11 / 11,9 | 10.35 | 125 / 20 | Mid | 118 |
| 400 | 2A | 2A | 3/4/25 | 56 / 69 | 11 | 10 | 11,11 / 11,9 | 5.75 | 62 / 20 | Low | 56 |
| 410 | 2C | 2C | 13/5/16 | 125 / 145 | 19 | 18 | 44,44 / 32,30 | 10.35 | 125 / 20 | Mid | 125 |
| 420 | 2B | 2B | 3/4/25 | 49 / 63 | 11 | 10 | 11,11 / 11,9 | 5.75 | 62 / 20 | Low | 49 |
| 430 | 2D | 2D | 9/5/27 | 118 / 132 | 击飞 | 18 | 11,11 / 11,9 | 击飞 2/8.5/0.55 → 倒地31/起身27；防御击退 10.35 | 125 / 20 | Low | 118 |
| 600 | jA | jA | 3/12/1 | 69 / 83 | 11 | 10 | 11,11 / 11,9 | 5.75 | 62 / 20 | High | 69 |
| 610 | jC | jC | 3/12/1 | 118 / 132 | 19 | 10 | 11,11 / 11,9 | 5.75 | 125 / 20 | High | 118 |
| 620 | jB | jB | 3/12/1 | 69 / 83 | 11 | 10 | 11,11 / 11,9 | 5.75 | 62 / 20 | High | 69 |
| 630 | jD | jD | 3/12/1 | 125 / 125 | 19 | 10 | 11,11 / 11,9 | 5.75 | 125 / 20 | High | 125 |
| 640 | jCD | C+D（空中） | 3/12/1 | 132 / 132 | 击飞 | 22 | 11,11 / 11,9 | 击飞 8/4.5/0.4 → 倒地29/起身27；防御击退 4 | 166 / 20 | Mid | 132 |
| 800 | 投技 C | 前/后 + C | 1/1/52（总 54） | 187（第 49 tick） | 捕获 53 tick | — | 0 | 释放 (4,6)/重力0.4，朝投技者身后 | 0 / 0 | 不可防御 | 187 |
| 800 | 投技 D | 前/后 + D | 1/1/52（总 54） | 187（第 49 tick） | 捕获 53 tick | — | 0 | 同上 | 0 / 0 | 不可防御 | 187 |

说明：反击列是源公式 `Ceil((base+var(5))*fvar(1)*1000/145)` 的精确结果（第二阶段已用 `hitDefRounding=ceil` 替换第一阶段 7×125/126 近似，5C/2C 反击由 146 修正为 145）。**原生 Ikemen 实测**中，普通技 HitDef 在 `Time=0` 锁存伤害时 `var(5)` 尚未由 State -2 写入（见第 3 节），因此原生 5A/5C/2C 反击实际伤害为 56/125/125；这是已记录的引擎执行顺序差异，不是取整误差。未逐项实测的反击值（如 5D/2D/空中技）在表中按源公式静态推导，已明确标注。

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

- 反击伤害：源公式/NewKOF 5C/2C 145、5A 69；原生 Ikemen 因上述 `Time=0` 锁存顺序实际为 125/125/56（`var(5)` 在命中帧已为 3/3/2 但未进入已锁存 HitDef）。
- 5D/jCD 的 `p2stateno 231/232` 自定义受击动画仍以通用击飞/倒地近似；232 滑行位移与 AIR 动画未播放。
- 2D 的 5070/5071→5110 仍用通用击飞/倒地近似。
- 投技 810 tick 54..77 尾部动画未在锁定后播放；800 空挥转 215/235 少 1 tick 状态 800。
- 蹲防待机 131 与防御进出 120/140 未单独呈现；受击 animtype 未区分。
- 260/265 未实装（第 4 节）。

## 4. 第二阶段：State 260/265 幻魔刻翔审计（保持未实装，不伪造占位）

- 入口（不按名字猜键）：`Zero2k0.cmd` L768–L820 的真实 Command 定义是 `Command = "x" && Command = "holdfwd" && Command != "holddown"`（`x` 为物理键 LightPunch，`holdfwd` 为按住前，`!holddown` 排除下方向；逻辑组合键为“前 + A”，非方向指令）。260 入口为 `Ctrl || StateNo=[100,101]`，或从 200..430 空挥取消（各状态有精确 `AnimElem` 窗口）；265 仅能从 200/205/220/225（`MoveContact=[1,3]`）或 210/215/230/235/400/410/420/430（`MoveContact=[1,5]`）取消，另有 265 自身 `MoveContact=[1,5]` 重入与 265 空挥 `AnimElem=8..9` 转 260。
- 源码关键行（`Zero2k0.cns`）：
  - 260：Statedef L1323；全局 -2 `VelSet x=0 if !(PrevStateNo=[200,700))` L1334–L1337、`VelSet y=0` L1340–L1342、`AttackDist 0 @ AnimElem=9` L1345–L1348、`Turn @ Time=0 && P2Dist X<0` L1350–L1353；`Width edge=20,0 @ AnimElem=3..4` L1355–L1357；`PosAdd x=8 @ AnimElem=6,=1 / 7,=1` L1406–L1410；HitDef L1370–L1404（`!var(9) && AnimElem=8`、`damage=Ceil((18+var(5))*fvar(1)*1000/145)`、`animtype=Up`、`ground.type=Low`、`guardflag=H`、`priority=6,Hit`、`pausetime=11,11`、`guard.pausetime=11,9`、`ground.hittime/slidetime/guard.ctrltime=17`、`air.hittime=60`、`air.fall=1/fall=1/fall.recover=0`、`ground.velocity=-1/0.85,20`、`guard.velocity=-10.35-(var(12)||var(13))`、`air.velocity=2,20`、`yaccel=.55`、`getpower 285,285`、`givepower 20,20`、`ID=260`）；`End ChangeState 0 @ AnimTime=0` L1418–L1421。
  - 265：Statedef L1426；全局 -2 `VelSet y=0` L1436–L1438、`AttackDist 0 @ AnimElem=9` L1441–L1444、`Turn` L1446–L1449；`Width edge=20,0 @ AnimElem=3..4` L1451–L1453；`PosAdd x=8 @ AnimElem=6,=1 / 7,=1` L1499–L1503；HitDef L1466–L1498（`!var(9) && AnimElem=8`、`damage=Ceil((13+var(5))*fvar(1)*1000/145)`、`animtype=Hard`、`ground.type=Low`、`guardflag=M`、`priority=5,Hit`、`pausetime=11,11`、`guard.pausetime=11,9`、`ground.hittime/slidetime/guard.ctrltime=17`、`air.hittime=60`、`air.fall=1/fall.recover=0`、`ground.velocity=-10.35-(var(12)||var(13))`（无 y 分量，未设 fall=1）、`air.velocity=-4-(var(12)||var(13)),-7.5`）；`End` L1511–L1514。
  - AIR：Action 260（40 tick，Clsn1 在 tick 19..21）、Action 265（34 tick，Clsn1 在 tick 13..15）；`PosAdd` 对应 260 tick15/17、265 tick9/11；`Width(edge)` 对应 260 tick3..6、265 tick3..4；`AttackDist(0)` 对应 260 tick22、265 tick16。
- 原生逐帧实测（`native-probe.json` 与 `build/clone-zero-native/special260_*` / `s265_*` trace）：
  - 260 命中：P1 于 rel6 进入 260，x 在 tm17/tm19 从 -70→-62→-57（含推挤修正），Active 命中于 rel25；`HitDef.hitdamage=125`，P2 生命 1500→1375；P2 `5000(0..11)→5030(y=20)→5050(y=41.1)→5100→5101(y=20→0)→5110→5120→0`，命中→站立 94 帧，P1 260 总 40 tick 后回到 0。
  - 265 命中（2A 取消）：P1 400 命中 rel9，hitstop 后 rel20 进入 265，x 在 tm12/tm14 从 -70→-62→-54，Active 命中 rel33（`HitDef.hitdamage=90`，P2 1444→1354）；P2 5000(0..11)→5001(滑行 18 帧)→0，命中→站立 30 帧，P1 265 总 34 tick。
  - 265 命中（5C 取消）：P1 215 命中 rel12，hitstop 后 rel56 进入 265，rel69 命中（90），P2 1375→1285；P1 265 于 rel100 回到 0。
  - 265 防御（5C 防御后取消）：P2 在 rel12 防住 215，rel44 取消 265，rel57 防住 265（State 150→151→140，伤害 0）；P2 因无 guard.velocity 而延续 5C 防御滑行速度（-10.35，摩擦 0.85）。
- 仍缺共享运行时能力（因此保持 260/265 未实装）：
  1. **向下地面速度与地面弹地反应**：260 `ground.velocity y=+20`（向下砸地）及 `5030→5050→5100→5101→5110→5120` 弹地序列；`AttackDefinition` 的击飞只接受非负大小且语义为向上，`DiveSlam` 又要求 `launchOnAirborneOnly`（仅空中目标），无法表达地面目标向下速度与弹地。
  2. **取消专用招式路由**：265 只能在接触取消时由 6A 触发，中立 6A 必须走 260；NewKOF `FindMoves(commandId)` 排除 `IsFollowUp`，`TryCancel` 又通过 `FindMoves` 匹配目标，缺少“不可中立选招但可被取消匹配”的通用上下文招式路由；且 260 未实装时中立 6A 会回退到 5A（`CloneZeroSpecialBlockersTests.NeutralSixAFallsBackToFiveAUntilState260Exists` 固定此现状）。
  3. **`var(9)` 精确语义**：`!var(9)` 不是简单“目标处于空中受击”，而是“本次/特定招式命中过空中或 250/255/260/430/640/1005 等目标状态”的跨帧角色级锁存，并在目标 Ctrl / 离开受击 / 5120 等条件下复位；现有 `rejectsFallingTargets/rejectsLyingTargets` 只是近似。
  4. **`Width(edge=20,0)`**：引擎无 widthEdge/舞台边缘宽度字段，260/265 在 tick3..6 / 3..4 的边缘宽度改写无法表达（非墙角时对命中框/受击框无影响）。
  5. **`HitDef priority`（6,Hit / 5,Hit）与模式变量 `var(12)/var(13)`**：同第 2/6 条阻塞。
  6. **265 防御滑行保持语义**：源 265 无 `guard.velocity`，防御时不重置目标既有滑行速度；NewKOF 每次进入 Blockstun 都会重设速度，无法表达“无 guard.velocity 时保持原速度”。
  7. **265 空中分支**：`air.velocity -4,-7.5`、`air.hittime=60`、`air.fall=1`、`fall.recover=0` 因 `var(9)` 阻止接触取消后命中空中目标，正常 1v1 路径不可达；按源静态推导登记，未实测。
- 可执行回归（当前通过、待共享能力落地后翻转）：`CloneZeroSpecialBlockersTests.State260And265AreNotFakedInCharacterData`、`NeutralSixAFallsBackToFiveAUntilState260Exists`、`State260NeedsDownwardGroundVelocityAndGroundBounceReaction`、`CancelOnlyCommandTargetRoutingIsNotAvailable`。
- 其余 14 路由依赖图已补全（`specials-audit.json`，evidence 不再截断）：逐路由记录可达状态图、边、控制器计数、HitDef 全量次数/参数（如 2000 有 30 个 HitDef）、HitBy/NotHitBy、Pause/SuperPause、TargetState/TargetBind/TargetLifeAdd/TargetDrop、Helper 状态机、Projectile、触发器中 StateNo 引用与全局 State -2 控制器统计。

## 5. 第二阶段新增的两类通用可选配置（已在本分支实现并全量回归）

### 5.1 精确 HitDef 伤害 Ceil 取整

- 数据：`damageRules.hitDefRounding` 可选 `"legacy"`（缺省，旧角色行为不变）或 `"ceil"`；Clone Zero 配置 `baseScale=1000/145`、`attackMultiplier=1/1`、`hitDefRounding="ceil"`。
- 运算位置：近战 HitDef 载荷走 `EvaluateMeleePayload/ApplyMeleePayload/ComputeMelee`；Ceil 模式在原表达式位置 `ceil(quotient * BaseScale * AttackMultiplier)` 取整（模式倍率 `fvar(1)` 以 `attackMultiplier` 进入 Ceil 内），之后才应用受击方防御/受击修正（保持 `RoundAppliedDamage` 最近舍入与最小 1）；零伤害保持 0。投技 `TargetLifeAdd` 在 Ceil 模式沿用同位置 Ceil（Clone Zero 投技 27→187），Legacy 保持原 floor/nearest；飞行道具仍走 `EvaluatePayload/ComputeEntity/ApplyEntityChip` 旧顺序，不受 Ceil 模式影响。
- 贯通：`DamageRulesDto` JSON、`FighterDataLoader` 解析与非法值校验（字段路径 `damageRules.hitDefRounding`）、`FighterAuthoringView.DamageRules`（`AuthoringDamageRules`）、`MoveListRow.HitDefRounding`；AI 估算同步 Ceil。
- 回归：`HitDefDamageRoundingTests`（5 项）覆盖正常/反击不同基数（8/10、18/21、17/19、13）、零伤害、模式倍率 5/4（Ceil 156/182 vs Legacy 155）、受击方防御 1/2 与受击修正 3/4（63/47/73）、投技/飞行道具旧顺序、JSON/校验/编辑器/出招表贯通；`CloneZeroImportTests` 断言 5C 反击 145、5A 反击 69。

### 5.2 取消条件 `minimumContactAge` / `requiresWhiff`

- JSON/加载/校验：`CancelDto` 与 `ReservedCancelDto` 新增可选 `minimumContactAge`（≥1）与 `requiresWhiff`（默认 false）；构造函数校验区间下界≤上界、接触年龄必须配合命中/防御/反击确认且不能与 `allowWhiff/requiresWhiff` 混用、`requiresWhiff` 不能与确认条件混用；未知/非法组合抛错。
- 运行时：沿用现有 `MoveElapsedFrames`（HitPause 冻结）作为有效逻辑帧接触时钟；`minimumContactAge` 与 `maximumContactAge` 组成闭区间 [min,max]（默认 min=1）；`requiresWhiff` 仅当当前招式实例无命中/防御/反击确认时可取消；`MoveDefinition.TracksContactAge` 纳入最小年龄；AI 取消评估支持 requiresWhiff 与同招重入。
- 贯通：`AuthoringCancel/AuthoringReservedCancel` 暴露字段（默认 false 不改变旧 JSON 形状）；`MoveCancelSummary` 将 requiresWhiff 规则计入空挥窗口；Clone Zero 取消数据已按源 CMD 改为精确区间与空挥规则。
- 回归：`CancelContactConditionTests`（8 项）覆盖命中/防御/空挥、下界/上界、HitPause 冻结与解冻后缓冲执行、同招重入重置确认与接触时钟、6A 输入消费与残留、非法配置校验、`ConfirmSatisfied` 闭区间；Clone Zero 相关测试更新为精确窗口并全量通过。

## 6. 复现步骤

在 `build/isolated/clone-zero` 下执行：

```powershell
# 1) 生成角色配置/绑定/表现
python tools\CloneZero\build_clone_zero.py

# 2) 素材/绑定审计（复用 R19Q）
python -c "import sys,json; sys.path.insert(0,r'tools\R19Q'); sys.path.insert(0,r'tools\R17'); sys.path.insert(0,r'tools\MugenImporter'); import audit_characters as a; from pathlib import Path; r=a.audit_character('clone-zero-2000','CloneZero2000','克隆零',Path('.').resolve()); Path('docs/clone-zero-import/asset-audit.json').write_text(json.dumps(r,ensure_ascii=False,indent=1)+'\n',encoding='utf-8'); print(r['visual']['pixelMismatch'], r['binding']['issueCount'])"

# 3) 必杀/超必杀/MAX 路由完整依赖图审计
python tools\CloneZero\audit_specials.py

# 4) 原生对照（需 R19T 隔离探针运行时；75 例，带哈希/场景/结束标志/状态门禁）
python tools\CloneZero\native_compare.py

# 5) 全量回归（4558 项）
dotnet test tests\BattleCore.Tests\BattleCore.Tests.csproj -c Release --nologo
```

## 7. 提交记录（第二阶段）

- 合并 `origin/main` 的 `28363a1`（RB2 Double Kong 修复），保留本分支角色成果。
- 原生证据门禁与新增对照（`native_compare.py`/`native_probe.py`/`analyze_native.py`/`native-probe.json`）。
- 精确 HitDef Ceil 取整配置（核心、JSON/加载/校验/编辑器/出招表、回归）。
- 取消条件 `minimumContactAge`/`requiresWhiff`（核心、JSON/加载/校验/编辑器/出招表、回归、Clone Zero 取消数据）。
- 260/265 审计、阻塞回归与依赖图补全、文档更新。
