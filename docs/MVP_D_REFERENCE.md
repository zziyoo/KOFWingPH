# MVP-D 原版取证参考

只读取材：`local-mugen/stage32-native-engine/chars/terry/`（固定 Terry 98）与本地
拳皇 Wing EX 1.2 包。未修改原文件。

## 1. 空中攻击（Terry-N.cns / Terry.air）

| State | Anim | HitDef 生效 | AIR Clsn1 | 原版要点 |
| --- | --- | --- | --- | --- |
| 600 | 600 | AnimElemTime(2)>=0 && (3)<0 | 第 2 帧 7 tick | guardflag HA，空中可防；pausetime 11,13 |
| 610 | 610 | 同 600 | 第 2 帧 9 tick | guard.hittime 17；getpower 6 |
| 630 | 630 | AnimElemTime(2)>=0 && (6)<0 | 第 2-8 帧，约 14 tick | NewKOF 已改为 Active=14、lastActive=13、受击框 18 帧 |
| 640 | 640 | Anim=640 时 (2)-(3)；641 (3)-(4)；645 (3)-(5) | 第 2 帧 7 tick | 近/远/斜跳三套动作 |
| 650 | 650 | 650 动作第 2 帧 4 tick（前 16 tick 起手） | 第 2 帧 4 tick | 空中 CD |

空中招式状态一直持续到落地（原版依赖落地公共状态），不是“动作时长结束即回跳跃”。

## 2. 紧急回避（Terry.cns State 700/710）

- `PlayerPush = 0` 从 `AnimElemTime(1) > 0` 到状态结束；NewKOF 用
  `playerPushOffFromFrame = 1` 数据化。
- 普通回避（var16=0）：`HitBy = SC, NT, ST, HT`，**没有 NotHitBy SCA**；即普通
  回避仍可被打击/投技命中，只有推挤关闭与位移。
- 守卫取消回避（var16=1）：`NotHitBy = SCA`，才是全程打击无敌（D6）。
- 位移：AnimElem 3 起 `VelSet x=±5`，AnimElem 7 归零；700/710 动作共 16 帧，
  移动约 17 tick × 5 = 85 单位；起始 8 帧不移动，末尾 8 帧收招。
- `Turn` 在 Time=0 且 `P2Dist X < 0` 时转身。
- 已按原版取消普通 AB 的 25 帧打击无敌；守卫取消 AB（`NotHitBy SCA`）留给 D6，
  由能量系统完成后单独配置。

## 3. CD 吹飞（Terry.cns State 250 / 650）

- 250：前 13 帧每帧 `PosAdd x=8`，HitDef 在 AnimElem 11-12，`fall=1`、
  `fall.recover=1`、`fall.recovertime=600`。
- 地面 CD 与重拳/重脚共享按键；优先级由 CMD 决定；空中 650 起手 16 tick、Active 4。

## 4. 普通投技（Terry-N.cns State 800/805）

- 条件：`p2bodydist X <= 11`，`p2stateNo != [150,155]`，`attr=S,NT`，
  `hitflag=M-`（空中不可投），`priority=1,Miss`（低于普通拳脚）。
- 800 → 目标 815 / 投技方 810；805 → 825 / 820。
- 投技动作 810/820 期间 `NotHitBy=SCA`；结束回 5945/245 等专有状态。
- 投技目标位置由 TargetState/PosAdd 控制，UI 不得直接写目标权威状态。

## 5. Wing 默认键位（readme.pdf 第 3 页 + 主菜单截图）

| 功能 | P1 | P2 |
| --- | --- | --- |
| 方向 | W/A/S/D | 方向键 |
| A/B/C/D | U/I/J/K | 小键盘（菜单说明“数字键1确定”） |
| AB 闪避 | L | 小键盘（对应功能键） |
| CD 超重击 | P | 小键盘（对应功能键） |
| 爆气 | O | — |
| 挑衅 | T | — |
| 菜单 | W/S 选择，J 确定 | 方向键选择，数字键 1 确定 |

## 6. 能量（Constants.cns + HitDef）

- `power = 3000`，默认 3 格（1000/格）。
- `Terry-2-3.cns` State −2 无条件设置 `fvar(8) = 15.625`，所有
  `floor(N*fvar(8))` 形式的 HitDef 回气必须按此倍率取整；默认 `var(40)=0`
  （MAX 状态才抑制回气）。`getpower` 的双参数为命中/格挡，本角色两者相同。
- 实际值（`apply_d3_power.py` 按完整表达式求值）：
  - 200/205 等轻技：get 46，give 15。
  - 210/215 等重技：get 93（215 为两段，各 93）。
  - 300：62；310：109；1020/1070 飞行道具：109（记到 root）。
  - 650 空中 CD 是字面量 `getpower = 150,150`，不受 fvar(8) 缩放。
- 命中与防御使用同一 getpower 参数（`getpower = X,X`）。
- 回避（普通）不耗气；守卫取消回避 `PowerAdd = -1000`。
- 权威状态 `FighterState.Power` 0..3000；`CoreVersion/CurrentStateVersion = 19`。
- Wing 包装层提供 3/4/5 格选项（见本地修订文档），模式 2 可能不同；D3 必须以
  固定模式取证后再落数据，不得直接套用。

## 7. Wing 竞技地图 SWF

- 20 个竞技 SWF 均由 `DefineBits` 单张位图 + `DefineShape` 位图填充组成；
  `DefineSprite bg1_mc` 两帧，AS2 只有 `bg1_mc/v_rate/bgArray` 注册与
  `System.security.allowDomain`，实际滚动/缩放由未随包的 game shell 处理。
- 因此导入等级为“单原版位图静态合成”：完整原图、按 900 世界宽重采样、按图校准
  地面线、缩略图裁剪 HUD 带；不执行 AS2，不伪造分层视差。

## 8. D5 投技动态合同（2026-12-08）

独立审计引擎副本 `local-mugen/stage27-d5-audit-engine`（固定源码 `5dac5caf…`，只增加观察；
补丁脚本 `tools/MvpDValidation/apply_d5_audit_trace.py`）。此前的 800“不可达”是探针前缀
不匹配：用例名 `standing-heavy-punch-throw-*` 未命中 `standing-heavy-kick-` 物理输入开关，
引擎只注入了单独 `y`，所以全部落到 215。审计引擎加入投技前缀后 800/805 均正常。

- 800（F/B + HeavyPunch，`p2bodydist X <= 11`）：800 → 810，目标 5000 → 815；
  `AnimElem=5`（抓取 tick 22）TargetLifeAdd，基值 20；实测 var21=1 时 raw floor=146，
  最终防御 97/100 → **142**；目标绑定相对攻击者 +35（前 4 tick）→ +36；tick 28 释放
  816（x=-4.5/y=-6.5），随后 5100/5101/5110/5120。技术窗口为 815 `time < 9`，
  需方向 + y/b，成功进入 890 → 5945/5940；模式 2 与镜像结果一致。
- 805（F/B + HeavyKick）：805 → 820，目标 5000 → 825；抓取 tick 33 伤害，基值 18；
  var21=2 时 raw 123 → **119**。绑定段（相对攻击者）：
  tick0–3 +40/0，4–13 +52/+68，14–20 +36/+72，21–26 −8/+112，27–32 −40/+84，
  33–47 −112/0；tick 48 释放 826（4.5×0.85 上抛）；攻击者 tick 48/54/58/61 各 −16。
  825 `time < 9` 可拆投。
- 800 HitDef 的 `var(18) != 2` 只影响投技命中，不是 CMD 入口；人类 CMD 分支
  （`var(59) != 1`）没有 var17/18/53 条件。AI 分支才有这些门禁。
- 伤害不硬编码：时间线保存基值/倍率，结算时按当前 DamageScript（var21 等价）和
  防御倍率求值；默认/模式 2 实机分别出现 148/142，原版场景为 142/119。

## 9. D6 防御取消（2026-12-09）

- `Terry.cmd`：防御取消只在 `(stateno=150||152) && HitShakeOver` 时成立；AB 方向决定
  700（前）/710（后），CD 进入 255。入口条件 `var(9)=0 && power>=1000`（普通模式），
  MAX 模式用 var(40) 抵扣；入口本身不扣气。
- `Terry.cns`：State 700/710 在 `var(16)=1 && AnimElem=1` 执行 `PowerAdd=-1000`；
  State 255 在 `time=0` 执行 `PowerAdd=-1000`。即“进入成功才扣、且只扣一次”。
- State 255 HitDef：`attr=S,NA`、`animtype=Hard`、`guardflag=M`、
  伤害 `floor((ifelse(var6,8,7)-var21)*fvar7)`、hitstun 21、blockstun 22、
  fall/击飞 -4.5,-6.5、yaccel .5。数据按这些常量落地；实机验证的是入口/耗气/独立状态。
- 实现使用独立 GC 招式，与普通 AB/CD 共用物理命令但排除在普通发动与保留解析之外：
  `FighterDefinition` 的保留指令唯一性只统计非 GC 招式；Blockstun 路径按
  `GuardCancelDefinition` 匹配命令。普通 AB/CD 在待机仍正常发动，不会从 Blockstun 打开。
- 同时修复 D3 遗留：`BattleScene.StartPower` 曾用 `ArgValue("--power=")` 导致实际查找
  `--power==`，`--power=` 从未生效；现改为 `ArgValue("--power")`，实机 GC 证据使用
  `--power=1000` 验证 1030→30。
