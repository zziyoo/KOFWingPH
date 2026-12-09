# MVP-D 计划（D0 收口 → D1–D10）

阶段 34 继续暂缓；不开启 MVP-E。所有新增战斗规则进入 BattleCore 权威层，表现层只读。

## D0 收口（先决条件）

| 项 | 内容 | 验收载体 |
| --- | --- | --- |
| D0-A | 五个空中攻击的命中/格挡/空挥/HitStop/越身/落地 | `tools/MvpDValidation/d0_air_evidence.py`，真实 Vulkan + 练习木桩 |
| D0-B | AB 穿身：双方/同时/距离/版边/攻击/推挤恢复 | `tools/MvpDValidation/d0_ab_evidence.py` |
| D0-C | 收招后按住上：普通/蹲/远近/必杀/命中/格挡/空挥/HitStop/换边/提前松开 | `tools/MvpDValidation/d0_jump_evidence.py` |
| D0-D | 快捷键默认值、schema 4 迁移、自定义保留、设置恢复默认/显示、手柄 | `tools/MvpDValidation/d0_shortcut_evidence.py` |
| D0-E | 全部 20 张竞技 SWF 导入、分类、BGM、逐图地面 | `tools/WingStageImporter`，`data/stages/wing-*.json` |
| D0-F | C#/Python/13C/Stage14–26/33/UI smoke/30–60fps/Release/独立包 | 见 `docs/MVP_D_ACCEPTANCE.md` |

D0 锁定前不改黄金、不改输入、不放宽断言。历史冻结使用 `--frozen-default-bindings`。

## D1 战斗规则精度

1. 空中 600/610/630/640/650：以 `Terry.air` 的 Clsn1 窗口和 `Terry-N.cns` 的 HitDef 为准；
   630 已改为 Active=14、lastActive=13、受击框覆盖 18 帧（D0 收口的一部分），
   其余四招窗口核对后无数据改动。
2. 普通 AB 700/710：原版 HitBy=`SCA,NT,ST,HT`（可被打击与投技命中），仅
   `PlayerPush=0`；普通 AB 的 25 帧打击无敌已移除。守卫取消 AB（var16=1）才是
   `NotHitBy SCA`，留到 D6 由能量系统启用。
3. CD 250/650：组合指令、双键不同帧、与 C/D 竞争、追击与取消权限。

## D2 Wing 操作方案

- Wing 手册实测默认：P1 WASD，A/B/C/D=U/I/J/K，AB=L，CD=P，挑衅=T，爆气=O，
  P1 确认=J；P2 方向键，攻击/确认使用小键盘（菜单说明“数字键1确定”）。
- NewKOF 保持自身默认与玩家自定义；设置界面显示 ABCD 的拳脚名与实际物理键。
- 历史研究入口继续使用固定物理键位，不受 UI 方案影响。

## D3 能量系统（已完成核心）

- `FighterState.Power`（0..3000）进入权威状态与快照；`AttackDefinition`
  增加 getPowerHit/GetPowerGuard/GivePowerHit/GivePowerGuard，默认 0
  保持历史配置不变。
- `tools/MvpDValidation/apply_d3_power.py` 只读解析原版 Terry-N.cns/Terry.cns，
  按 State 完整表达式求值（fvar(8)=15.625、var(40)=0 时 floor）：200/205=46、
  210/215×2=93、300=62、310=109、650 字面量 150，受击方 givepower=15。
- 命中/防御结算按原版分别给攻击方/被击方加气并钳制到 3000；空挥不加。
- 测试：PowerTests 8/8；C# 全量 1732/1732；`--power-audit` 输出 tick/席位/前后值/
  事件来源/招式/攻击实例；KO 后下一回合实测继承 46/15。
- 未做：守卫取消/爆气消耗（D6）、MAX（D8）。

## D4 能量槽 HUD（已完成）

- 血条下方三个 1000 分段，读取 `FighterState.Power`，左右镜像；
  不显示假 MAX。截图 `docs/mvp-d/screenshots/power/hud-power-{3000,1500}.png`。
- MVP-C UI smoke 通过。

## D3 能量系统（原始计划）

- 原版 Terry 常量 `power=3000`（3 格）；Wing 包装层另有 3/4/5 格选项与爆气消耗记录。
- 需要从 `PowerAdd/GetPower/GivePower/PowerSet` 与命中/防御/空挥数据取证，默认模式与
  模式 2 分组配置；数值不得直接套用其它拳皇。
- 能量作为权威状态进入快照/复制/审计/确定性；历史阶段默认关闭新规则。

## D4 能量槽 HUD

- 读取 BattleCore 真实能量；底栏在 D0 地面高度之上重新排布，不遮挡角色/练习信息。
- 未完成 MAX 前不显示 MAX 假状态。

## D5 Terry 普通投技（PASS，2026-12-08）

- 原版 800/805：`p2bodydist X <= 11`，`attr=S,NT`，`hitflag=M-`，抢招优先级低；
  810/815 与 820/825 为投技同步动作。
- 已实现数据驱动 `ThrowTimeline`：捕获 tick、逐段 TargetBind 偏移、定时伤害、
  原始 `time < 9` 拆投窗口、释放击飞/倒地/起身、KO 清理、`ThrowLock` 快照。
- 800/805 独立命令 `HeavyPunchThrow800` / `HeavyKickThrow805`：优先级 5、保留距离
  `bodyDistance <= 11`、失败回落 5B/5D；空中/受击目标拒绝。
- 目标捕获期间由 `ThrowLock` 权威绑定位置，表现层只读剪辑；旧 ThrowDefinition 路径不变。
- 证据：`docs/mvp-d/d5_native_audit.json`（23 场景原版审计）、
  `docs/mvp-d/d5_throw_vulkan.json`（默认/模式 2、800/805、拆投实机输入）。

## D6 防御取消 AB/CD（PASS，2026-12-09）

- 原版入口：Blockstun（150/152）且 HitShakeOver 后，方向 + AB 进入 700/710，
  CD 进入 255；三者都要求 `power >= 1000`，并在状态首帧 `PowerAdd -1000`。
- 实现：独立的 `TerryGuardCancelForward700/Back710/Blowback255`，`GuardCancelDefinition`
  只在 Blockstun 路径可进入；普通 AB/CD 仍走原招式，不会从 Blockstun 打开。
- 气量在状态转换时原子扣除一次；不足 1000 拒绝且不消费。默认/模式 2 数据相同。
- 证据：`docs/mvp-d/d6_guard_cancel_vulkan.json`（GC 前后/CD、无气拒绝、
  普通 AB/CD 对照）。

## D7 练习模式（PASS，2026-12-09）

- 15 行训练设置：假人动作/防御、生命回复、双方能量设置、无限能量、恢复/重置能量、
  训练项目（投技/拆投/防御取消）、站位、重置状态、数据/碰撞框/出招表。
- 能量设置经 `TrainingRules` 一次性请求写入；无限能量每帧补满 3000 并允许正常消耗；
  恢复/重置为双方 3000/0。
- 训练项目：投技（木桩站立、P1 练投）、拆投（木桩出投、9 帧拆投窗口）、
  防御取消（木桩压制、P1 1000 气）。
- 玩家操作说明已更新中文训练菜单与项目表。
- 证据：`docs/mvp-d/d7_training_vulkan.json`（真实 Vulkan/键盘注入，7 场景）、
  `docs/mvp-d/screenshots/training/`。

## D8 MAX 与超必杀研究（完成，不实现）

- 已完成原版取证：MAX 发动（750/1000 气/var40=1200）、ADV/EX 模式、
  普通与 MAX 超必杀入口、1000/3000 气消耗、28 帧 SuperPause、`NotHitBy SCA`、
  Helper 弹幕、3300/3350 空中 TargetBind 抓取。
- 结论与拆分建议见 `docs/MVP_E_DEPENDENCIES.md`；未新增任何 MAX/超必杀运行代码。

## D9/D10

- D9：PASS（2026-12-09）。锁 Debug 构建：C# 1760、Python 141、13C 323+69、
  542 对 / 65,069 帧 / 538,586 行、D0 空中/AB/跳跃/快捷键/20 图、D3/D5/D6/D7、
  GPU 像素、30/60 FPS、3v3 与 MVP-B/C 流程、Stage29 CD、Stage31 保留参考、
  Stage33 数据审计。汇总见 `docs/mvp-d/d9_regression.json` 与 D9 验收章节。
- D10：PASS（2026-12-09）。`build/windows-mvp-d` 重新导出并在独立目录通过
  对战/训练实测；Git bundle 完整可校验；`git push` 因网络连接重置失败，
  未 force、未改凭据。明细见 `docs/MVP_D_REPORT.md` 与 D10 验收章节。

## 兼容边界

若 D1–D6 的明确原版契约与旧黄金冲突：保留旧日志原件，新增“契约变更”记录与新黄金，
不静默修改旧数据；旧阶段默认关闭新规则。

## 当前进度（2026-12-08）

- D0 全部收口：空中 5×4=20 PASS、AB 7/7、跳跃 9/9、快捷键 7/7、地图 20/20、
  C# 1731/1731、Python 141/141、13C 323+69、Stage14–26 542 对 / 65,069 帧 /
  538,586 行、Stage29 CD、Stage31、Stage33、MVP-A/B/C smoke、独立包对战/练习。
  Checkpoint `e2fbc75`（关卡 542 使用 D0 构建）。
- D1：630 Active=14/受击框 18 帧、普通 AB 取消无敌、650 空中 CD 命中/格挡/越身、
  地面 CD 由 Stage29 CD 场景与 C# `GroundCd_AcceptSplitPressAndOutranksSingleKick` 覆盖。
- D2：Wing 对照表与自定义保留写入 `docs/PLAYER_CONTROLS_ZH.md`；
  验证脚本使用冻结默认键位并恢复玩家配置。
- D3/D4：`FighterState.Power`（3000/3 格）、原版 get/give 取证、命中/防御加气、
  三段 HUD；PowerTests 7/7、C# 1731/1731、MVP-C smoke；checkpoint `ae7b16c`。
- D5：完成 800/805 时间线、拆投、KO/快照清理与 Vulkan 实机证据（见 D5 章节）。
- D6：完成 700/710/255 防御取消、原子扣气与不足拒绝（见 D6 章节）。
- D7：完成训练菜单（双方能量/无限/恢复/重置、投技/拆投/防御取消项目），
  实机 7 场景 PASS（见 D7 章节）。
- 未开始：D8 MAX 研究。
- 待重跑：D9 在 D3/D4 构建上重跑 542、C#/Python 与真实 Vulkan 全量；
  D10 重新导出 `build/windows-mvp-d`（现有包是 D0 构建，不含能量槽）并做独立目录实测。

## D3-R 复核结论（2026-12-08）

- 原报告 3/6/4/7/1 是错误基线：实际加载 `Terry-2-3.cns` State −2 设置
  `fvar(8)=15.625`，正确值为 46/93/62/109/15；650 是字面量 150。
- 已修正生成器、两套角色 JSON、PowerTests 与 HUD 证据；投射物 1020/1070
  按 `7*root,fvar(8)` 记到发射者，命中/格挡均加气。
- `FighterState.Power` 进入权威状态；CoreVersion/StateVersion 升至 19。
- `--power-audit` 输出 tick/席位/前后值/事件/招式/攻击实例；实测轻拳 46/15。
- 回合继承：KO 后下一回合 `PowerStart round=2 p1=46 p2=15` 通过；
  重开/返回选人清零。3v3 按席位在 StartNextBout 前捕获继承。
- 未覆盖：AB 回避/投技/反制等特殊接触的加气归属仍需 D5/D6 后复验。

## D5 取证进度（未实现）

- CMD：800 = 前/后 + `y`（重拳），805 = 前/后 + `b`（重脚）；
  条件 `p2bodydist X <= 11`、`p2statetype != A`、`p2movetype != H`、ctrl。
- 810/820 通过 TargetState 815/825 控制目标，`NotHitBy SCA`；
  TargetLifeAdd 为 `-floor((((20/18-var(21))*fvar(7))*fvar(0))*(Const(data.attack)/100.0))`，
  依赖 var(21)/fvar(0)，必须用原版动态探针取值，不能猜。
- 已完成：原版物理输入触发 800/805 的完整轨迹、810/815/820/825/816/826 绑定与双方同步。

## D5-A 动态取证结果（2026-12-08）

- 使用固定 Stage27 引擎（`stage27-native-engine`，SHA 见 trace metadata）真实物理输入。
- **805（F+b）**：805→820，目标 5000→825；伤害在 attacker time=33 由 TargetLifeAdd
  执行，当时 var21=2、fvar7=9.615、fvar0=0.8、attackBase=100；raw=floor(16*9.615*0.8)=123，
  目标 finalDefense=0.97 → **实际 119**。目标 825 绑定至 time 47，826 在 attacker time=48，
  目标随后 5690/5691/5692。模式 2 同样通过。
- **800（F+y/B+y/y）**：在距离 30/35/40/41.5、按键单帧/长按/先持方向、目标普通/防御/AB/
  受击/空中、默认与模式 2 下均落到 215；State 800 的 HitDef 额外受 `var(18) != 2`
  限制（805 无此限制）。固定 trace 未导出 var17/18，无法判定是变量门禁还是入口问题，
  因此**不写 153/138 等未验证数值**，也不提交半成品 800。
- 证据：`docs/mvp-d/d5_native.json`（含 trace SHA 与状态转移），探针输入
  `tools/MvpDValidation/d5_native_cases.json`。
- 下一步阻塞：需要导出 var17/18/53 的原版 trace（本机无 Go 工具链，不能重建 trace
  二进制）；或确认该版本 800 在正常入口不可达，只实现 805。
