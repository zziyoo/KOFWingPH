# R18 开发计划：特瑞双模式移植与四人接入准备

**目标**：先把特瑞的玩家入口、模式隔离和派生依赖核清，再逐个验证招式。四人仍是隐藏预览。本次不实装招式、不升级 R17 候选、不改运行包或玩家设置。

**架构**：Godot 4.7.2 Mono / Vulkan；战斗规则归确定性 BattleCore，沿用 fighter v2、binding v2、presentation v1、roster v1。先复用已有导入器和编辑器接口，不在表现层按角色名加规则。

**基线**：`f52489922907ed675cab017601d733910fff84ab`。[R17 验收](R17_ACCEPTANCE.md) · [候选包指纹](r17/package-fingerprint.json) · [特瑞待办](r17/TERRY_R18_BACKLOG.md) · [CMD 摘录](r17/terry-route-gaps.json) · [公共机制](r17/MECHANISM_DESIGN.md) · [角色接口](CHARACTER_AUTHORING.md)。下文“已有”仅指该基线记录，不代表本轮运行过对应招式。

## 1. 先定范围

- **可排入取证的新增入口**：默认 1010、1500/1510；模式 2 为 1060、1550/1560；共同候选 1100/1110、1300/1310。合计 **10 个不同 State、14 个模式槽**。只是 CMD 满足模式条件，不是可直接启用清单。
- **不补错模式**：1200/1210 已在默认模式，模式 2 不开放；1600/1610、1700、3300/3350 依赖第三分支 `var(10)=1`。它不是模式 2，也不是 ADV/EX 的 `var(9)`。暂不创建第三模式。
- **Power Dunk 先查玩家入口**：1400/1450/1460 在本次收录的 **7 条**路由中都要求 `var(59)=1`（AI）。不能据此给玩家映射按键；也不能认定原包不存在表达式目标、CNS 内派生或其他人类入口。
- **配置与素材分开**：所有新参数须有原始证据和双席回归。不能拿 AI 距离当判定框，不能把 HitStop 当硬直，不能照抄弱版到强版。未定的受身保护、反射倍率、耐久与等级不设正式值。

### 证据边界

`tools/R17/audit_contracts.py` 只摘录 State −1 中数字常量目标的 ChangeState（1000 ≤ State < 4000），按 MoveId 的数字缺口分模式存放，**没有**把每条路由都判成该模式可用。默认 44 个 MoveId / 42 条缺口，模式 2 为 42 / 49。按原行号合并、核对重复记录后共 51 条，25 条玩家、26 条 AI，覆盖 22 个目标。某一模式已有的入口可在另一模式的缺口里查到。行号以下均取 R17 摘录；早期取证的行号有小幅偏移，复查须同时匹配 State、控制器和条件。

| 证据级别 | 本次可复核内容 | 不支持的结论 |
|---|---|---|
| C：固定 CMD 摘录 | `Terry.cmd` SHA-256 `ee57ffe1d6d4a2770b47590ab69177de79b24ccfc0153702dd3602f633507b59`；逐条 trigger、源行、MoveId 与两套 profile 哈希见上方 JSON | 不含完整 [Command] 定义、表达式路由、CNS/AIR 全文或运行结果 |
| H：历史取证 | Stage 19/31/32/33 与 MVP-E 的原包审查、探针结论，具体出处见 §3。历史 Terry ZIP SHA-256 `299203338248952735fd33b4951aba84b39580123290abd8ac70387580ff4698` | 云端本次没有可读的同版 Terry ZIP、CMD/CNS/AIR 或两份生成的 fighter JSON，未重跑原版，不能把历史摘录当成本轮直接审源 |
| N：项目实现 | Git 跟踪的生成器、测试、名册及 R17 稽核文件 | 生成器中的参数或测试夹具不等于原版规则；不推断当前导出包逐字节一致 |
| Z：四人原包 | 四个 ZIP 已只读核对；见 §4 | 未执行其脚本、AI，未把原包或图集加入 Git |

## 2. 玩家路由矩阵（C，物理指令引自 H；可执行一致性检查见 §5）

**读取方法**：左栏是原始 State；“已有”保留回归，“候选”只排审查，“隔离”不为该模式新增，“待证”没有足够玩家证据。默认 = 根 `var(10)=0`，模式 2 = 2。每行另接 §3 同号的动作/判定/消耗数据；派生条件与姿态按下列公共条件加表内增量。

- **G**（下面除 AI 行外全部适用）：`var(59)!=1`、`!IsHelper`、`RoundState=2`、`StateType!=A`，且命令或其 Helper 通道成立。普通许可为 `ctrl`、State 40、100–101、`var(2)>=1`、`var(1)=1` 或 `var(1)=2` 任一。不能把“非空中”翻译为无条件可用，也不要把自然恢复当作命中取消。
- **Hn**：同一命名指令或 `Helper(99999),var(n)>0`，不是根模式变量。**B**：另须 `Helper(40000),var(3)=1`。**P**：另须 `!NumProj`。**E6(S)**：额外 OR 许可，来源状态 S 且 `AnimElemTime(6)>0 && AnimElemTime(7)<0`；不可把两侧端点算入。
- **G 的来源**（H：[Stage 31](STAGE31_REFERENCE.md)、[Stage 32](STAGE32_REFERENCE.md)、[Stage 33](STAGE33_REFERENCE.md)）：`Terry-2-3.cns:52–78` 的旧动作有效 tick：200/205 为 4–6，215 为 4–12，235 为 5–8，245 为 4–8，250 为 24–25，400 为 4，410 为 6–12，440 为 11–17；300 限第六元素内接触/反制，310 需接触/反制确认。430 的自然许可不是中途取消。这是回归取样表，不是给所有新招硬写取消表。
- 输入按右向、`x/y/a/b → A/C/B/D`。物理序列有 H 证据才写出；“键待核”表示仅知命令名和 Helper 通道，须从原 CMD 的同名 [Command] 还原方向、按键及窗口。不能按游戏惯例猜。

| State | 来源招式 | 默认 | 模式 2 | CMD 行号 | 指令、姿态/额外条件与派生 |
|---|---|---|---|---|---|
| 1000 | Power Wave 弱 | 已有 | 隔离 | 1141–1152 | G，弱パワーウェイブ H10，236+A / 16 tick；根 0 → Helper 1020 |
| 1010 | Power Wave 强 | 候选 | 隔离 | 1155–1166 | G，強パワーウェイブ H11，键待核；根 0，不套 P |
| 1050 | Power Wave 横向弱 | 隔离 | 已有 | 1170–1182 | G+P，弱パワーウェイブ H10，236+A / 16 tick；根 1 或 2 → 1070 |
| 1060 | Power Wave 横向强 | 隔离 | 候选 | 1185–1197 | G+P，強パワーウェイブ H11，键待核；根 1 或 2，须核强分支生成 |
| 1100 | Burn Knuckle 弱 | 候选 | 候选 | 1201–1211 | G，弱バーンナックル H12，键待核；摘录无根 10 限制 |
| 1110 | Burn Knuckle 强 | 候选 | 候选 | 1214–1224 | G，強バーンナックル H13，键待核；同上 |
| 1200 | Rising Tackle 弱 | 已有 | 隔离 | 1077–1090、1255–1268 | G，根 0：弱ライジングタックル H14，623+A / 14 tick，或附加许可 E6(1500/1510)；裏分支另见下文 |
| 1210 | Rising Tackle 强 | 已有 | 隔离 | 1093–1106、1271–1284 | G，根 0：強ライジングタックル H15，623+C / 14 tick，同样有 E6(1500/1510)；不是 State 1201 |
| 1300 | Crack Shoot 弱 | 候选 | 候选 | 1228–1238 | G，弱クラックシュート H18，键待核；摘录无根 10 限制 |
| 1310 | Crack Shoot 强 | 候选 | 候选 | 1241–1251 | G，強クラックシュート H19，键待核；同上 |
| 1400 | Power Dunk 弱 | 待证 | 待证 | 2476–2495、3247–3265 | 仅 AI 非空中；根 0 应对攻击，根 0/2 有 205、235、400 命中分支；玩家键及许可待核 |
| 1450 | Power Dunk 弱分支 | 待证 | 待证 | 3116–3149 | 仅 AI 非空中、根 2、多来源命中及距离条件；玩家键及许可待核 |
| 1460 | Power Dunk 强分支 | 待证 | 待证 | 2454–2473、2762–2775、3618–3635、4222–4241 | 仅 AI 非空中、根 2，含对空/追击；玩家键及许可待核，不推导 1410 |
| 1500 | Power Charge 弱 | 候选 | 隔离 | 961–972 | G，弱パワーチャージ H22，键待核；根 0；E6 可接 1200 或 1210 |
| 1510 | Power Charge 强 | 候选 | 隔离 | 975–986 | G，強パワーチャージ H23，键待核；根 0；E6 可接 1200 或 1210 |
| 1550 | MOW Power Charge 弱 | 隔离 | 候选 | 1019–1030 | G，弱パワーチャージ H22，键待核；根 2，不能继承 1500 的 E6 |
| 1560 | MOW Power Charge 强 | 隔离 | 候选 | 1033–1044 | G，強パワーチャージ H23，键待核；根 2。分组依模式门及待办，标题未显式写 MOW |
| 1600 | Fire Kick 弱 | 隔离 | 隔离 | 990–1001 | G，弱パワーチャージ H22，键待核；仅根 1，需另查 1601 |
| 1610 | Fire Kick 强 | 隔离 | 隔离 | 1004–1015 | G，強パワーチャージ H23，键待核；仅根 1，需另查 1611 |
| 1700 | Double Kong | 隔离 | 隔离 | 1110–1122、1125–1137 | G+B，仅根 1，借弱/強ライジングタックル H14/H15（623+A/C），同一目标 |
| 3300 | Dunk Geyser | 隔离 | 隔离 | 893–906、909–922 | G+B，仅根 1，弱/強ハイアングルゲイザー H33/H34（236236+B/D），资源条件见 §3 |
| 3350 | MAX Dunk Geyser | 隔离 | 隔离 | 733–746、749–762、765–778 | G+B，仅根 1，MAXハイアングルゲイザー H35（236236+B+D）或弱/强 H33/H34，资源条件见 §3 |

**裏 Rising Tackle**：1255/1271 的另两条玩家路由要求根 1；输入为 `(裏命令 && Helper(99999),fvar(6)>0) || Helper(99999),var(16或17)>0`，另有 E6(1601/1611) 许可。此许可不绕过命令门。不要把这两条和根 0 的 H14/H15 混用；AI 入口也不扩展玩家权限。

## 3. 动作与接触矩阵（按上表 State 关联）

**约定**：t 为从 0 开始的有效逻辑 tick，E 为从 1 开始的 AIR 元素。框为 AIR 坐标，速度另注明方向。“硬直”列为命中/防御，不含打停；“待”是此项**缺原始证据、禁止落正式值**，不是 0、无判定或可复用相邻行。同一对弱/强行合列仅因待核项目相同，填表和回归必须分开。每个 State 都须补查出边，未列即未知。

| State | 动画、动作帧与状态链 | HitDef / 判定框 | 位移、速度 | 命中/防御硬直 | 能量消耗 | 音效、特效 | 证据 |
|---|---|---|---|---|---|---|---|
| 1000 | Action 1000 共 52；t15 生 1020，E8 转 I，结束回 0；1020 共 25 | 根无 Clsn1；1020 E2–5 首触击飞、E6–7 首触平推，MA，共用一次接触；逐元素框待复核 | 根 0；Helper 从 (0,0) 前速 2.5，E7 停 | N：ground.hittime+2 / +1；测试夹具 19/18，早段另走击飞 | N：构造无启动消耗；源扣气待核 | 1020 尾段保留，命中/防御 6002/6012，SND 待 | W0 |
| 1010 | 待，核起手到生成、回 0 | 待，先证实 Helper 身份与分段框 | 待，核停速元素 | 待/待 | 待 | SND/FX 待 | C 1155；S |
| 1050 | Action 1050 共 52，t14 生 1070，1071 判定，1075 消散 | S,SP；MA/MAF；1071 Clsn1 [-12,-56,11,-1]，地面滑退、空中击飞；N 有首帧近身补偿 | 出生前方 64，前速 4，地面推 10.5，空中前 4.5、上 6.5 | N：19/18 | N：构造无启动消耗；源扣气待核 | 1070 循环可见，1071 不可见，1075 Explod；SND 待 | W2 |
| 1060 | 待，须核根到 1070 的实际路径 | H 有 1070 强分支基数 13/15（普通/反击），独立判定及触发待 | H 强分支前速 7，出生锚点待 | 待/待 | 待 | SND/FX 待，不能套弱版 | C 1185；W2、S |
| 1100 / 1110 | 各待：起步、离地、收招 | 各待：突进段与接触后撤框 | 各待：前速、制动、板边 | 各待/待 | 各待 | 各 SND/FX 待 | C 1201/1214；S |
| 1200 | 1200 共 41 → 1205 共 14 → 0；无敌 t0–1，反制 t2–4 | ID50；t5–8 [12,-52,59,-21]，t9、12–13、16–17、20 [-4,-116,35,-29] | t0/2/5 各前移 8；t9 前 1 上 8，前速 ×0.9、重力 0.5 | H 地面 17/17；N 空中命中 12 | N：构造无启动消耗；源扣气待核 | 1205 收尾，反制停 11/11；独立 SND/FX 待 | RTw |
| 1210 | 1210 共 52 → 1215 共 16 → 0；无敌 t0–4，反制 t2–4；裏 1211 不替代 | ID50；t5–8 [12,-72,51,-33]，t9、12–13、16–17、20–21、24–25 [0,-132,31,-45]；t28–29 只验旧锁存资格 | t0/2/5 各前移 8；t9 前 6 上 10.5，前速 ×0.9、重力 0.5 | N：17/17，地面首段防御换算 18 | N：构造无启动消耗；源扣气待核 | 1215 收尾；独立 SND/FX 待 | RTs |
| 1300 / 1310 | 各待：起跳、空中、着地 | 各待：逐元素 Clsn 与站/蹲/空防 | 各待：抛物线、落点 | 各待/待 | 各待 | 各 SND/FX 待 | C 1228/1241；S |
| 1400 / 1450 / 1460 | 各待：先找玩家入口、命中分歧与落地状态 | 各待：升段、落段、空挥是否续段 | 各待：起跳和下落 | 各待/待 | 各待 | 各 SND/FX 待 | 仅 §2 AI 行；S |
| 1500 / 1510 | 各待：E6/7 时长决定 RT 许可端点 | 各待：接触、空挥与被反制 | 各待：突进、停速和推挤 | 各待/待 | 各待 | 各 SND/FX 待 | C 961/975、1077/1093；S |
| 1550 / 1560 | 各待：MOW 自有后继状态及动作帧 | 各待：HitDef 重置与追击资格 | 各待：冲刺、终点 | 各待/待 | 各待 | 各 SND/FX 待 | C 1019/1033；S |
| 1600 / 1610 | 各待：1601/1611 是否由本体产生及其 E6 | 各待：分段、命中后续 | 各待：分段位移 | 各待/待 | 各待 | 各 SND/FX 待 | C 990/1004、1255/1271；S |
| 1700 | 待：双指令是否改变动作分支 | 待：不能从名称推断段数或投属性 | 待 | 待/待 | 待 | SND/FX 待 | C 1110/1125；S |
| 3300 | H：3305→3306，目标 3310→3311，SuperPause 28/28；逐帧待 | 抓取、TargetBind、NotHitBy SCA；碰撞框和失败分支待 | 绑定 (42,-40)→(64,0)，非自身速度；速度待 | 待/待，另记目标锁定时长 | H：−1000，清 MAX；分支待核 | 末端 Helper id 3000，SND/其他 FX 待 | DG |
| 3350 | H：MAX 抓取链，SuperPause 28/28；逐状态编号与动作帧待 | H：SCA，空中绑定；逐框与释放条件待 | 绑定坐标及速度另核 | 待/待，另记目标锁定时长 | H：通常 −1000 再 −2000、清 MAX；低门槛分支实际扣量待核 | MAX 演出、SND/FX 待核 | DG |

**证据索引和容易误读的边界**

- **S**：C 只能定位 CMD 行。待同版原包到位，从 `Terry-KOF98.def` 的 [Files] 解析实际生效的 CNS（先查 `Terry-S.cns`）、`Terry-2-3.cns`、`Helper.cns`、AIR/SFF/SND；以表中 State 搜索 `[Statedef N]`，跟踪 ChangeState、Helper、TargetState、HitDef 的 p1/p2stateno 及动态表达式。未知行号不补猜。CMD 追溯同名 [Command] 的所有定义与顺序，保留重复 trigger。
- **W0**：[Stage 19 源审查](STAGE19_SOURCE_AUDIT.md)（`Terry-S.cns:6–57,132–462`、`Terry.cmd:166–169`）；[导入器](../tools/MugenImporter/mugen_importer/state_power_wave.py) 与[夹具](../tools/MugenImporter/tests/test_state_power_wave.py)。命中/防御的打停是 0/13、0/11，不是硬直。`state_power_wave_heavy.py` 做的是 **215 取消到波**，不是强波本体。
- **W2**：[Stage 33](STAGE33_REFERENCE.md)（`Terry-S.cns:471–522,582–762`）；[生成器](../tools/Stage33Validation/build_mode2_wave.py) 与 [patch_wave_reach](../tools/MvpEValidation/apply_e5_player_controls.py)。1050 对人的首帧后缘扩至 −76，要求目标在前；相杀仍用 −12，后续恢复 −12。1070 生成的是标准 Projectile，不能给纯 Helper 1020 套同样相杀或数量门。
- **RTw / RTs**：分别见 [Stage 31](STAGE31_REFERENCE.md)（`Terry-S.cns:1061–1314`、`Helper.cns:2074/2079`）、[弱版导入](../tools/MugenImporter/mugen_importer/state_rising_tackle.py)、[Stage 32](STAGE32_REFERENCE.md)（`Terry-S.cns:1323–1599` 起、`Helper.cns:2091–2099`）、[强版构造](../tools/Stage32Validation/build_strong_tackle.py)。强版 E14 新 HitDef 条件恒假不等于旧 HitDef 必须失效，MoveHitReset 不重新授予已用资格。阶段文档的历史“未过”不能覆盖 [Stage 33 的后续回归](STAGE33_ACCEPTANCE.md) 或 R17 的 MoveId。
- **DG**：[MVP-E 依赖审查](MVP_E_DEPENDENCIES.md) §2–5（`Terry.cmd:87–132`、`Terry-H.cns:2921–2970,3165–3312,3361–3410,3605–3790`）。令 ADV/EX 分别为 `var(9)=0/1`，M 为 `var(40)`，低血为 `1000*Life/LifeMax<=250`。3300 需 ADV 且气≥1000、M=0，或 EX 且（低血或 M 非零）；3350 的 H35 需 ADV 且气≥3000、M=0，H33/H34 需 ADV 且气≥1000、M>0，或 EX 且低血且 M 非零。**门槛不是实际扣气量**，入口以 C 分支为准；保持现有 High Angle / Buster Wolf 入口，不按这张历史表改写玩家指令。

## 4. 四人后续移植清单（Z + N，全部 hidden=true）

本次在云端逐个验证 ZIP 与 [sources](r17/sources) 的哈希、190 个非目录成员哈希、DEF 引用（按 Windows 大小写规则）、SFF/SND 文件头、AIR 动作声明、48 个预览 State 的定义行；并对照 [名册](../data/roster.json)、[战斗 JSON](../data/fighters/r17)、[表现 JSON](../data/presentation)、[binding](../tools/R17/profiles) 和 [resources](r17/resources) 的 8 份 fighter/binding 指纹。资源清单共 303 个文件，**不是**本次重新生成或重验了 303 份资源。未运行原包，也未改 ZIP。

| 角色 / 资料 | fighterId / visualId | ZIP 成员 / SFF 精灵 / AIR 声明 / SND 样本 | 非负唯一 State / CMD 路由记录 / 预览 HitDef 记录 | 依赖与阻塞 |
|---|---|---|---|---|
| [卢卡尔](r17/contracts/rugal-2002.json) | Rugal2002 / rugal-2002 | 61 / 1182 / 301 / 73 | 212 / 57 / 14 | Rugal2k22.def → Rugal.cmd、Rugal.cns、Rugal_Helper、Rugal_-2、Rugal_Common1；`Rugal_AI.txt` 单列作静态资料 |
| [草薙京](r17/contracts/kyo-orochi.json) | KyoOrochiType / kyo-orochi | 43 / 812 / 235 / 70 | 116 / 55 / 12 | Kyo-OrochiType.def → Kyo-98.cmd、Kyo-98.cns 及 -N/-S/-H/-2-3；**缺外部 common1.cns** |
| [古力查力度](r17/contracts/krizalid.json) | Krizalid / krizalid | 41 / 1127 / 260 / 66 | 150 / 94 / 16 | Krizalid.def → krizalid_N.cmd、krizalid_N0–N3.cns；N0 被重复引用；**缺外部 common1.cns** |
| [克隆零](r17/contracts/clone-zero-2000.json) | CloneZero2000 / clone-zero-2000 | 45 / 827 / 200 / 56 | 128 / 42 / 12 | Zero2k0Boss.def → Zero2k0.cmd、Zero2k0.cns、Zero2k0_Helper、Zero2k0_-2、Zero2k0_common；`BossAI/Zero2k0_AI.txt` 单列作静态资料 |

**状态与资源的连接方法**：同一 visualId 的 `sources` 取 [Command] 和 State 定义行，`contracts` 取路由及机制控制器，[characters](r17/characters) 取 12 个预览动作的原始 HitDef、动作号及 diagnostics。补查包内每个生效文件的 ChangeState / Helper / Projectile / TargetState / ReversalDef / HitOverride，逐边保留条件、目标归属、终止和被中断路径。上述路由数含重复条件或 AI；不是独立玩家招式数。两个缺 common1 的角色须确认原包使用的引擎公共文件版本和哈希，未确认前不把通用受击、起身和投技出口判为完整。

**四键不能按数组下标互换**：MUGEN `x/y/a/b` 对应 NewKOF **A/C/B/D** = LightPunch / HeavyPunch / LightKick / HeavyKick。按此顺序，卢卡尔和克隆零的站/蹲/跳预览分别为 200/210/220/230、400/410/420/430、600/610/620/630；草薙京和古力查力度为 200/210/230/240、400/410/430/440、600/610/630/640。预览有输入、贴图和受击框，`attacks/cancels/throws/projectiles` 都空；54 条源 HitDef 不是可用攻击。各自走以下依赖分组，数字是状态而非 Damage：

1. **卢卡尔**：[普通技证据](r17/characters/rugal-2002.json)。`Rugal.cmd:1005–1297` 分辨 200/205 等远近、600/605 等垂直与方向跳，240/640 吹飞、250 特殊、800/850 投（持前+y/b、身体距离 −5..18）；再核 900/905/910/915/930、950/951、980 及 44。CMD 522–902 核 1000、1100/1150、1200/1250、1300/1350、1400/1450、1500/1550、1800、2000/2050/2100、2500/2600/2800、3000/3500。优先 1500/1550 → Helper 1505/1506 的 HitOverride 与 Projectile；`Rugal.cns:5878,5975` 重复定义 1501，须查实际生效顺序，不能合并两组控制器。1200/1250 的受方 1220–1222 与公共退出分开测。
2. **草薙京**：[普通技证据](r17/characters/kyo-orochi.json)。`Kyo-98.cmd:910–1304` 核 205/215/235/245、635/645，300/650、310/320/330、700/710/720/721、800 的 y 或 b 两路入口、900/910 与 2210。CMD 469–909 的同名输入受 `var(5)` 分流：0 时 1600/1700、1800/1850，1 时 1000/1050、1500/1550；不可按标题接线。追 `Kyo-98-S.cns:1952–2783` 的 1600→1605→1610/1620→1630/1640 分支和 1700→1710→1720；另核 1100/1150、1200/1250、1300/1350、1400/1450 及 2000/2200/2500/3000 的反制、投与 Helper。Action 3011 等缺图诊断需区分刻意不可见与真缺帧。
3. **古力查力度**：[普通技证据](r17/characters/krizalid.json)。`krizalid_N.cmd:441–1093` 含 AI，不当玩家入口；1136 的表达式按后方向选 830/835，另核 840/850/851/860、201/211/231/241、202、250/650、630/631 和 800→810→受方 821。1174–1506 追 1000/1005、1010/1017、1020/1023、1030/1035、1040/1041/1045、1050/1053/1055/1057，2100→2101→2102 与 Helper 2104，3000/3001、3100、3200、3300、3400/3405/3410、3500→3505 反制。AIR 7060 重复声明，只有 259 个唯一动作；SFF 7510,0 重复，2104/2109 各 30 条缺帧诊断。先查资源和分支可达性；不能直接舍弃或补别人的图。
4. **克隆零**：[普通技证据](r17/characters/clone-zero-2000.json)。`Zero2k0.cmd:327–357` 中命令名 `a+b` 实为 x+a 或 z，`c+d` 为 y+b 或 c；不能按名称拆键。核 205/215/225/235、605/615/625/635、250/255/640、260/265、700/750、800→810 与目标 820–822、900/950。CMD 477–677 追 1000/1100/1200/1300 及受方 1005–1007、1400/1500、2000/2100；核 Helper 9000/9001/9500、HitOverride 8800/9000。190/191 在主 CNS 与 common 双定义，另查加载优先级。420 用 Action 400、610/620/630 用 Action 600，不能按 State 号强绑。AIR 11 用自己的站姿组、SFF 缺 10–12 组，继续 [Action 0 + 自身紫色剪影](r17/crouch-identity-audit.json)，严禁使用包内错误蹲防 GIF 或他人素材。

各角色均先补 100/105 移动、跳跃/落地、受击、防御、倒地/起身和近远判定，再做普通技、系统技、投技、必杀与超杀。按 [生成器](../tools/R17/build_profiles.py) 的现状，−1 保持帧暂作 1 tick、小跳初速暂取高跳一半、水平跳共用前跳；必须用原脚本退出条件和轨迹替换预览折算。四人绑定的 moveSounds 分别覆盖 12/0/0/12 个预览动作，不等价于 SND 样本齐备或缺失。每组完成后核对图集帧、调色板、声效时点、受方归属、条件性 HitDef 与动态伤害，再做双席、镜像、快照恢复和真实按键验证；**任何一步单独通过都不改变隐藏状态**。

## 5. 可执行静态核对

在本基线仓库根目录以 Python 3.11+ 运行下段（标准库、只读）。它读取本文 §2 的 22 行，逐项复核已登记的 CMD 范围、模式列、MoveId 和四人预览。**它不是 MUGEN 表达式解释器、完整性证明或游戏回归。** 后续基线变化导致断言失败时，查清新证据再更新矩阵，不能自动放宽。

```python
from pathlib import Path
from hashlib import sha256
import json, re

def read(path):
    return json.loads(Path(path).read_text(encoding="utf-8-sig"))

if not __debug__:
    raise RuntimeError("请关闭 -O，不能跳过断言")
gap = read("docs/r17/terry-route-gaps.json")
assert gap["sourceSha256"] == "ee57ffe1d6d4a2770b47590ab69177de79b24ccfc0153702dd3602f633507b59"
assert gap["sourceSha256"] == read("tools/Stage32Validation/evidence-index.json")["originalSourceSha256"]["Terry.cmd"]
doc = Path("docs/R18_IMPLEMENTATION_PLAN.md").read_text(encoding="utf-8")
lines = [s.split("|") for s in doc.splitlines() if re.match(r"^\| \d{4} \| [^|]+ \| (已有|候选|隔离|待证) \|", s)]
table = {int(a[1]): [x.strip() for x in a[3:6]] for a in lines}
routes, live, by_state, human = {}, [], {}, set()
for mode, size, missing in [("default", 44, 42), ("mode2", 42, 49)]:
    profile = gap["modes"][mode]
    assert len(profile["moveIds"]) == size and len(profile["unrepresentedSourceRoutes"]) == missing
    live.append({int(re.search(r"\d+", m)[0]) for m in profile["moveIds"]})
    for row in profile["unrepresentedSourceRoutes"]:
        assert routes.setdefault(row["line"], row) == row
for line, row in routes.items():
    number, fields = row["state"], row["fields"]
    by_state.setdefault(number, set())
    terms = {f["value"] for f in fields if f["key"] == "triggerall"}
    if "var(59) = 1" in terms:
        continue
    assert {"var(59) != 1", "!Ishelper", "roundstate = 2", "statetype != A"} <= terms
    gates = {(f["key"], f["value"]) for f in fields}
    assert {("trigger1", "ctrl || stateno = 40 || (stateno = [100,101]) || var(2) >= 1"),
            ("trigger2", "var(1) = 1"), ("trigger3", "var(1) = 2")} <= gates
    assert ("!NumProj" in terms) == (number in {1050, 1060})
    assert ("Helper(40000),var(3) = 1" in terms) == (number in {1700, 3300, 3350})
    human.add(line)
    filters = [x for x in terms if x.startswith("var(10)")]
    if filters:
        assert len(filters) == 1
        by_state[number].update(map(int, re.findall(r"var\(10\) = ([012])", filters[0])))
    else:
        by_state[number].update([0, 1, 2])
assert (len(lines), len(table), len(routes), len(human)) == (22, 22, 51, 25)
assert table.keys() == by_state.keys()
for n, roots in by_state.items():
    expected = ["已有" if n in ids else "待证" if not roots else "候选" if mode in roots else "隔离"
                for mode, ids in zip([0, 2], live)]
    assert table[n][:2] == expected, (n, expected)
    locations = {f"{i}–{r['fields'][-1]['line']}" for i, r in routes.items()
                 if r["state"] == n and (i in human or not roots)}
    assert set(table[n][2].split("、")) == locations, n
assert sum(r[:2].count("候选") for r in table.values()) == 14
roster = read("data/roster.json")["characters"]
ids = {"Rugal2002", "KyoOrochiType", "Krizalid", "CloneZero2000"}
previews = [e for e in roster if e["fighterId"] in ids]
assert len(previews) == 4 and {e["fighterId"] for e in previews} == ids
for e in previews:
    v, f = e["visualId"], e["fighterId"]
    assert e["hidden"] is True and e["fighterPath"] == f"res://data/fighters/r17/{f}.json"
    fp, bp = Path(e["fighterPath"][6:]), Path(f"tools/R17/profiles/{v}.binding.json")
    fighter, binding, view = read(fp), read(bp), read(f"data/presentation/{f}.json")
    hashes = {x["path"]: x["sha256"] for x in read(f"docs/r17/resources/{v}.json")["files"]}
    for path, key in [(fp, "fighter.json"), (bp, "binding.json")]:
        assert sha256(path.read_bytes().replace(b"\r\n", b"\n")).hexdigest() == hashes[key], v
    assert binding["visualId"] == view["visualId"] == v and fighter["fighterId"] == view["fighterId"] == f
    assert len(fighter["moves"]) == 12 and set(binding["moves"]) == set(view["moves"]) == {m["moveId"] for m in fighter["moves"]}
    assert all(m[k] == [] for m in fighter["moves"] for k in ("attacks", "throws", "projectiles", "cancels"))
    buttons = {"A":"LightPunch", "C":"HeavyPunch", "B":"LightKick", "D":"HeavyKick"}
    assert {c["commandId"]: c["buttons"] for c in fighter["commands"]} == {s+k:[p] for s in "52j" for k,p in buttons.items()}
    if f == "CloneZero2000":
        assert binding["clips"]["crouch"] == {"action": 0, "silhouetteColor": "#ff00ff"}
print("R17 静态一致：22 State / 25 玩家 + 26 AI / 14 候选槽 / 4 人隐藏、48 预览")
```

## 6. R18 实施顺序与准入测试（均未在本轮实施）

每一步先留失败样本和预期，再改最小配置/生成器，重复生成须哈希稳定。结果按“源码证据、原版动态、BattleCore、引擎实机、同指纹导出包”分列；缺项标阻塞，不把跳过记通过。

- [ ] **A：补齐同版证据，先决条件。** 在获授权的云端取得 §1 的固定 Terry 包，先比对 ZIP 哈希及 [原始档案指纹表](../tools/Stage32Validation/evidence-index.json) 的 originalSourceSha256（Terry.cmd、Terry-S.cns、Helper.cns、Terry-2-3.cns、Terry.air），再核 DEF 引用、CMD 的表达式目标和 CNS 反向入边；按 State/模式/强度建记录，逐格补 §3 的“待”。至少记录文件 SHA、行段、GameTime、StateTime、AnimElem、Clsn1/2、HitDef ID 与条件、速度/重力、命中/防御硬直与停顿、取消窗口、PowerAdd/getpower/givepower、PlaySnd、Explod、Helper、目标状态及退出。未核准源和两份 profile 指纹前不发招式补丁；不得用同名其他版本补空。
- [ ] **B：锁定基线与按键竞争。** 在 `tests/BattleCore.Tests/` 先跑 Stage32StrongInputTests、Stage33Mode2WaveTests、R9FeedbackTests、E5R8CancelContractTests、RecoveryInputBufferTests、SuperPauseInputTests。双席镜像分别覆盖默认 236A→1000、623A/C→1200/1210、模式 2 的 236A→1050 和拒绝 1200/1210。含 623 与 236 同时成立、换边前后、按住/松开、HitStop、SuperPause、MAX 冻结、0/11/自定义缓冲、黑名单只阻断预输入、最后合法输入及 66 持前。不得让新路由篡改普通拳脚、AB/CD、66/44 或超杀优先级。
- [ ] **C：先 1010 再 1060，每次只做一模式。** 在原波导入器及现有模式生成链补同版命令与表现；测试弱/强竞争、近身/板边/中远距、出生前后打断、空挥、命中、站防、蹲防、空中目标、重复发波、双方对发、换边和快照恢复。额外固定 1020 不走标准相杀、1050 的 P 门与 1070 出生帧补偿。检查旧弱波逐帧结果不变，再核反射后归属、耐久和反射/相杀同帧顺序；无授权的机制参数仅做合成测试。
- [ ] **D：1100/1110 → 1300/1310。** 每对先弱后强，默认与模式 2 分别取轨迹。验证冲刺速度、入空/落地、推挤、板边、打断、末帧命中、空挥恢复及触地帧方向；同一 CMD 名不代表两模式 CNS 或 AIR 完全一致。
- [ ] **E：1500/1510 → 1550/1560。** 按同一 H22/H23 输入验证三分支互斥。默认 → 1200/1210 逐一测试 E6 起点、首个合法 tick、最后合法 tick、E7 起点及冻结跨窗，分别记录命中/防住/空挥；模式 2 不得走默认 RT。按[现行控制合同](PLAYER_CONTROLS_ZH.md)验证普通必杀不能凭入边反向获得超杀取消。
- [ ] **F：Power Dunk 与第三分支只做受阻项复核。** 先用非 AI 双席物理输入证明 1400/1450/1460 到达路径，否则保留待证；1600/1610、1700、3300/3350 持续跑双模式负例。仅在单独确认第三模式后，再验证资源边界、空中绑定、换边、受方解锁、KO/终局与回滚，防止目标永久被捕获。
- [ ] **G：四人按 §4 依赖逐人推进，不抢占特瑞主线。** 调整 [build_profiles.py](../tools/R17/build_profiles.py) 之前先让 [R17CharacterIntegrationTests](../tests/BattleCore.Tests/R17CharacterIntegrationTests.cs) 与 [导入测试](../tools/R17/test_import_characters.py) 固定键序、距离与姿态分流、缺图回退和 hidden。重复定义与缺公共文件未确认前，不让生成器合并冲突状态，更不能反向覆盖已译战斗数据。
- [ ] **交付门槛。** 运行 `python -m unittest discover -s tools/R17 -p 'test_*.py'`、`dotnet test tests/BattleCore.Tests/BattleCore.Tests.csproj -c Debug`、旧特瑞两模式及对应历史回归；按 [R17 工具说明](../tools/R17/README.md) 做候选包与源码双向核对，补齐练习、PvP/CPU、3v3、流程、导航、KO、同进程换模式和 12 轮换角。单跑 package_acceptance.py 不等于 62 项。保持相同硬件/60 FPS 门槛、三冷启三重进和帧时分布；任何关键失败或环境缺失均保留证据和候选状态，不能升级正式包。
