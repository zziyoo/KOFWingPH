# R19-Q 克隆零（CloneZero2000 / clone-zero-2000）导入审计与验收

状态：`hidden=true` 预览角色（未开放正式可选）。本轮完成素材/绑定审计与基础状态绑定修复；战斗招式的源逻辑转换阻塞，未编造任何攻击/伤害/超必杀数据。

## 来源与身份

- 授权 ZIP：`V1.3克隆Zero（2000版）.zip`，SHA-256 `1fa306b8cf7d74721b6ce294f4696a2e25b0fd5ad743d8c479b333b010bfa4e4`（与 `docs/r17/sources/clone-zero-2000.json` 及 `manifest.sources` 一致）。
- 原始解包 45 个文件全部哈希匹配：`True`；SFF/AIR/DEF/ACT 来源匹配：`{'sff': True, 'air': True, 'def': True, 'act': True, 'zip': True}`。
- DEF 引用的 Zero2k0_common.cns 已在包内；AIR 11 无本角色蹲姿，沿用 R17 紫色剪影占位

## 素材完整性（R19-P 口径）

- SFF 精灵 827 个全部与源解码逐像素一致（character 调色板策略；像素差异 0，尺寸差异 0）。
- 源内合法全黑精灵：[[7005, 1], [7300, 1], [7301, 1]]；图集与源完全一致（`sourceBlackEqualsAtlas=True`），未发现误染黑剪影或错色。
- 源 AIR 诊断 17 条（其中 missing sprite 诊断 17 条），均为未绑定的非预览动作；绑定剪辑缺失帧/引脚错配 0 条。

## 基础状态绑定修复（本轮实际改动）

- `crouch_guard` 改名为引擎查询的 `guard_crouch`（修复蹲防 Blockstun 实际播放站防动作的问题）。
- 新增 `landing` -> 动作 47（源 State 52），`air_guard` -> source State 152 显式 ChangeAnim 151（源自身复用 151）。
- 新增 `run_stop` -> 动作 101；源 State 106 头部 anim=47，BackDashLanding 复用 `landing`。
- 表现状态表补充 Landing / AirBlockstun / RunStop / BackDashLanding（源 State 106 复用 landing），绑定/表现/必需剪辑检查全部通过。

## Windows Vulkan 实机验收（候选包 `build/r19q-candidate`）

| 场景 | 结果 | 证据 |
|---|---|---|
| `basics-clone-zero-2000` | verified | {"clipsObserved": ["crouch", "idle", "jump", "landing", "move_600", "pre_jump", "walk", "walk_back"], "statesObserved": ["AirAttack", "Airborne", "Crouching", "Landing", "PreJump", "Standing"], "screenshots": 6} |
| `normals-clone-zero-2000` | verified | {"movesExecuted": ["CloneZero2000Normal200", "CloneZero2000Normal210", "CloneZero2000Normal220", "CloneZero2000Normal230", "CloneZero2000Normal400", "CloneZero2000Normal410", "CloneZero2000Normal420", "CloneZero2000Normal430", "CloneZero2000Normal600", "Clo... |
| `guard-stand-clone-zero-2000` | verified | {"blockedFrames": 21, "clip": "guard", "health": 1000} |
| `guard-crouch-clone-zero-2000` | verified | {"blockedFrames": 21, "clip": "guard_crouch", "legacyBehaviour": false, "health": 1000} |
| `recovery-clone-zero-2000` | verified | {"statesObserved": ["AirHitstun", "Knockdown", "Wakeup", "Standing"], "clipsObserved": ["air_hurt", "knockdown", "wakeup"], "minimumHealth": 878} |
| `pvp-swap-clone-zero-2000` | verified | {"crossed": true, "facingAfter": "Left", "xBefore": -4587520, "xAfter": 8958150} |
| `pvp-p2-clone-zero-2000` | verified | {"p2MoveExecuted": true, "crossed": true, "facingAfter": "Right"} |

- 汇总：7/7 通过；全部使用 Windows Vulkan Forward+、固定 60Hz、真实键盘事件、隔离用户配置。
- 双席/换边：`pvp-swap-*`（角色 P1 越过特瑞）、`pvp-p2-*`（角色 P2 越过特瑞并触发 P2 轻拳）均验证位置交叉与朝向翻转。
- 命中/防御/空挥：**未通过/阻塞** —— 角色自身 12 个预览普通技 `attacks` 为空，不会造成伤害（日志中木桩血量保持 1000）；命中与防御仅验证了特瑞攻击该角色时的受击（AirHitstun/Knockdown/Wakeup）与站/蹲防御（Blockstun）。

## 未通过 / 阻塞清单

### 1. 12 个普通技源转换全部阻塞（12/12）

按 R19-D 严格子集的保守判定（Plain schema 无法表达的源语义一律拒绝）：

| MoveId | State | 源行 | 阻塞原因（源事实） |
|---|---|---|---|
| `CloneZero2000Normal200` | 200 | `V1.3克隆Zero（2000版）/Zero2k0.cns:301` | controller:velset; controller:velset; controller:attackdist; controller:turn; controller:ctrlset; hitdef_trigger:!var(9) ... |
| `CloneZero2000Normal210` | 210 | `V1.3克隆Zero（2000版）/Zero2k0.cns:477` | controller:velset; controller:velset; controller:attackdist; controller:turn; controller:ctrlset; hitdef_trigger:!var(9) ... |
| `CloneZero2000Normal220` | 220 | `V1.3克隆Zero（2000版）/Zero2k0.cns:658` | controller:velset; controller:velset; controller:attackdist; controller:turn; controller:ctrlset; hitdef_trigger:!var(9) ... |
| `CloneZero2000Normal230` | 230 | `V1.3克隆Zero（2000版）/Zero2k0.cns:836` | controller:velset; controller:velset; controller:attackdist; controller:turn; controller:ctrlset; hitdef_trigger:!var(9) ... |
| `CloneZero2000Normal400` | 400 | `V1.3克隆Zero（2000版）/Zero2k0.cns:1518` | controller:velset; controller:velset; controller:attackdist; controller:turn; controller:ctrlset; hitdef_trigger:!var(9) ... |
| `CloneZero2000Normal410` | 410 | `V1.3克隆Zero（2000版）/Zero2k0.cns:1605` | controller:velset; controller:velset; controller:attackdist; controller:turn; controller:ctrlset; hitdef_trigger:!var(9) ... |
| `CloneZero2000Normal420` | 420 | `V1.3克隆Zero（2000版）/Zero2k0.cns:1692` | controller:velset; controller:velset; controller:attackdist; controller:turn; controller:ctrlset; hitdef_trigger:!var(9) ... |
| `CloneZero2000Normal430` | 430 | `V1.3克隆Zero（2000版）/Zero2k0.cns:1780` | controller:velset; controller:velset; controller:attackdist; controller:turn; controller:ctrlset; hitdef_trigger:!var(9) ... |
| `CloneZero2000Normal600` | 600 | `V1.3克隆Zero（2000版）/Zero2k0.cns:1869` | controller:attackdist; hitdef_trigger:!var(9); dynamic_damage:Ceil((10+var(5))*fvar(1)*1000/145); ground.velocity:-5.75-(var(12)\|\|var(13))*1.35 |
| `CloneZero2000Normal610` | 610 | `V1.3克隆Zero（2000版）/Zero2k0.cns:1989` | controller:attackdist; hitdef_trigger:!var(9); dynamic_damage:Ceil((17+var(5))*fvar(1)*1000/145); priority:5,Hit; ground.velocity:-5.75-(var(12)\|\|var(13))*1.35; hittime:9+(var(12)\|\|var(13))*8 |
| `CloneZero2000Normal620` | 620 | `V1.3克隆Zero（2000版）/Zero2k0.cns:2107` | controller:attackdist; hitdef_trigger:!var(9); dynamic_damage:Ceil((10+var(5))*fvar(1)*1000/145); ground.velocity:-5.75-(var(12)\|\|var(13))*1.35 |
| `CloneZero2000Normal630` | 630 | `V1.3克隆Zero（2000版）/Zero2k0.cns:2227` | controller:attackdist; hitdef_trigger:!var(9); dynamic_damage:Ceil((18+var(5))*fvar(1)*1000/145); priority:5,Hit; ground.velocity:-5.75-(var(12)\|\|var(13))*1.35; hittime:9+(var(12)\|\|var(13))*8 |

### 2. 必杀/超必杀/特殊机制（21 条 CMD 命令路由全部阻塞）

全部需要源状态程序（变量/Helper/Projectile/复杂触发器/多段 HitDef/超杀停顿等），未生成占位招式：

| 命令 | 目标状态 | 阻塞原因 |
|---|---|---|
| `a` | 220,225,420,620,625 | unsupported_controllers:attackdistx5,ctrlsetx3,turnx3,velsetx6 |
| `a+b` | 750,700 | unsupported_controllers:afterimagex3,ctrlsetx2,envcolorx2,explodx2,hitbyx2,nothitbyx2,pausex2,playerpushx2,poweraddx2,turnx2,velsetx8 |
| `a+b+c` | 900,750,700 | unsupported_controllers:afterimagex3,assertspecialx1,attackdistx1,ctrlsetx3,envcolorx3,explodx3,hitbyx2,nothitbyx3,pausex2,playerpushx2,poweraddx2,superpausex1,turnx3,varsetx1,velsetx8 |
| `b` | 800,230,235,430,630,635 | unsupported_controllers:attackdistx5,ctrlsetx3,turnx3,varsetx2,velsetx6 |
| `b+c+d` | 950 | unsupported_controllers:assertspecialx1,attackdistx1,ctrlsetx1,envcolorx1,explodx1,nothitbyx1,superpausex1,turnx1,varsetx1 |
| `c+d` | 255,250,640 | unsupported_controllers:attackdistx3,ctrlsetx2,envcolorx1,explodx1,nothitbyx1,pausex1,poweraddx1,turnx2,velsetx4 |
| `holdback` | 800,750 | unsupported_controllers:afterimagex1,ctrlsetx1,envcolorx1,explodx1,hitbyx1,nothitbyx1,pausex1,playerpushx1,poweraddx1,turnx1,varsetx2,velsetx4 |
| `holddown` | 750,700,400,410,420,430 | unsupported_controllers:afterimagex3,attackdistx4,ctrlsetx6,envcolorx2,explodx2,hitbyx2,nothitbyx2,pausex2,playerpushx2,poweraddx2,turnx6,velsetx16 |
| `holdfwd` | 800,265,260 | unsupported_controllers:attackdistx2,ctrlsetx2,posaddx2,turnx2,varsetx2,velsetx3,widthx2 |
| `holdup` | 40 | unsupported_controllers:changeanimx1,varsetx6,velsetx3 |
| `start` | 195 | requires_source_state_program |
| `x` | 265,260,200,205,400,600,605 | unsupported_controllers:attackdistx7,ctrlsetx5,posaddx2,turnx5,velsetx9,widthx2 |
| `y` | 800,210,215,410,610,615 | unsupported_controllers:attackdistx5,ctrlsetx3,turnx3,varsetx2,velsetx6 |
| `斬風燕破・凰牙` | 1200 | unsupported_controllers:attackdistx1,ctrlsetx1,nothitbyx1,posaddx4,targetstatex3,varaddx6,varsetx3,velsetx2,widthx1 |
| `斬風燕破・叛鏡` | 1000 | unsupported_controllers:attackdistx1,ctrlsetx1,helperx1,nothitbyx1,targetstatex3,varaddx5,varsetx3,velsetx2,widthx1 |
| `斬風燕破・殺魔` | 1100 | unsupported_controllers:attackdistx2,ctrlsetx1,nothitbyx1,targetstatex3,varaddx6,varsetx3,velsetx2,widthx1 |
| `斬風燕破・翔覇` | 1300 | unsupported_controllers:attackdistx1,nothitbyx1,posaddx1,statetypesetx1,targetstatex3,varaddx6,varsetx3,veladdx1,velsetx4,widthx1 |
| `獄鎖斬陣` | 2000 | unsupported_controllers:assertspecialx1,attackdistx1,envcolorx2,explodx2,nothitbyx2,possetx1,poweraddx1,statetypesetx1,superpausex1,targetstatex3,turnx1,varaddx29,varsetx3,veladdx1,velsetx7,widthx1 |
| `疾火煌陣` | 1400 | unsupported_controllers:attackdistx1,ctrlsetx1,explodx1,nothitbyx2,projectilex1,targetdropx1,targetstatex1,velsetx2,widthx1 |
| `白羅滅精` | 2100 | unsupported_controllers:assertspecialx1,attackdistx2,envcolorx2,explodx8,helperx1,nothitbyx1,possetx1,poweraddx1,projectilex17,removeexplodx1,superpausex1,turnx1,varaddx2,varsetx6,velsetx2 |
| `魔舞紅躁` | 1500 | unsupported_controllers:attackdistx1,ctrlsetx1,nothitbyx1,velsetx2 |

### 3. 其他阻塞与保留

- 角色自身普通技/必杀/超必杀/投技/MAX 的命中、防御、空挥与伤害：**未通过（阻塞，无攻击数据）**。
- 跑动/急退/影跳输入（`movement.advancedMovement`）未配置；本轮只绑定了源 AIR 中已存在的 run/back_dash 相关剪辑。
- 其余源缺失/身份问题按 R17 原记录保留，未用其他角色素材替代。

