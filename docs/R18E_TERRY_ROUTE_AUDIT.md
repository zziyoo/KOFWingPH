# 特瑞玩家入口收尾与模式 2 CPU 派生

本轮以 `4ce50fd8ea3a0a61c2b1af3d64550efe1fbf6f77`＋R18-C（默认与 MOW 冲撞）＋R18-D（Power Dunk）为基线。未改正式名单、两个现有模式、角色素材、按键、玩家入招表或发布包。

## 两个现有模式：没有遗漏的必杀 / 超杀本体

`tools/R18E/audit_terry_routes.py` 按原包固定 SHA、逐条读取 `Terry.cmd` 的 **82** 条人类 ChangeState 分支，分离 AI 路由、根 `var(10)` 和第二层 ADV/EX `var(9)`。对照当前两个实际 fighter JSON（含 R18-C/D 生成产物）中的 MoveId 与真实 CommandId：默认0允许的 19 个必杀/超杀本体、MOW2 允许的 15 个均存在，重复强弱指令进同一状态只算一个本体，不把内部派生误认为独立入口。完整输入与原文行号见审计 JSON；这不是外部原引擎对照。

| 招式 | 官方游戏配置保持 | 原始入口与差异 |
| --- | --- | --- |
| Power Wave | 默认1000/1010，模式2 1050/1060 | 166–174 定义弱强按键；门见 CMD 1141–1197；1050/1060 原 1、2 共用 |
| Burn Knuckle / Crack Shoot | 两模式1100/1110及1300/1310 | CMD 1201–1251；无根模式门 |
| Power Charge / MOW | 默认1500/1510、接对应升龙；模式2 1550/1560及内部派生 | CMD 961–1044、1077–1106；输入41236+B/D。R18-C 已移植 |
| Power Dunk | 默认1400/1410、模式2 1450/1460（弱版 AB 刹车） | CMD 1048–1073，623+B/D；R18-D 已移植 |
| Rising Tackle | 默认1200/1210；模式2不开放 | 默认623+A/C（CMD 146–154、1077–1106）。原模式1蓄2至少30 tick→8+A/C，另有辅助锁存及 Fire Kick 第二段 E6 严格取消（CMD 196–204、1255–1284） |
| Fire Kick | 两模式均不开放 | 原模式1 1600/1610，41236+B/D（CMD 990–1015），后继1601/1611（Terry-S.cns 4472–4477、4685–4690） |
| Double Kong | 两模式均不开放 | 原模式1 623+A/C 都进1700，要求 Arrange 许可（CMD 1110–1137，Config.cns 21–29 默认启用） |
| Dunk Geyser / MAX | 两模式均不开放 | 原模式1 3300/3350，236236+B/D、双踢 MAX 或爆气下单踢按原资源分支触发（CMD 733–778、893–922）；是独立招式，不是 Power Dunk 落地状态 |
| Power Geyser / High Angle / Buster Wolf | 保留原 NewKOF 两种模式的既有映射 | Power Geyser 3000/3010/3050 共通。原 0 以双半圆踢键进 High Angle 3100/3110/3150；原 2 相同踢键条件进入 Buster Wolf 3200/3250。NewKOF 两模式保留高轨喷泉、狼咆以及此前制定的卡槽分键（参见 `R18_IMPLEMENTATION_PLAN.md` 的保留决定），不以导入剩余招式为名覆盖玩家键位 |

原作模式 1 与 MOW 2 的选择有直接源证据：Helper.cns 1539–1560 的调色板默认/Grant/Kain分支；Config.cns 32–40 将根1、2区分为 RB2/MOW。未新增第三个可选特瑞，不把四个模式1专属系列或蓄力升龙塞入现有模式。

另有原 Start 挑衅（160；CMD 1487–1496、Terry.cns 7–37）并未实装。它是两个模式共缺的可选**系统动作**，不是必杀/超杀；当前战斗输入位没有 Start/挑衅，本轮不引入新的玩家控制与键盘/手柄映射。原 EX 前跃110、原地闪身720、主动蓄气760也要求未启用的 `var(9)=1` 副系统；不能把“能在原 CPU/EX 找到状态”误报为当前两种特瑞遗漏的必杀。这些差异在审计报告中明确列出。

## 模式 2 CPU：只产生真实手柄输入

本轮补前两份候选明确未实现的 CPU 派生，不修改共享战斗状态、取消、停顿、识别算法，玩家仍须输入原有按键。可选 `inputFollowUp.ai` 缺省 `None`，通过作者视图读取。仅新增以下五处编制：

- 1450：源 CPU 在允许窗口内无条件置位，再切1455（Terry-S.cns 2947–2960）。以真实 AB 同拍表达，最早在动作 t6 捕捉、t7 刹车；强版或默认无此动作，玩家无输入仍会正常起跳。
- 1550、1560：前段需命中、对手在地面硬直，不把防御和倒地当作命中（3822–3831、4213–4222）。
- 1551：二段需命中，且对手处在空中硬直（3959–3967）；1561 原句为 `movecontact` 而非 `movehit`，同时仍需对手处在空中硬直（4350–4358）。强分支按这个区别建模；本招配置原本仅能地防，未人为放开空防。
- 仍走同一 66B/D 普通指令。两段均核对自己当前攻击实例的确认和动作时钟；个人打停期间方向识别继续计时，若接近执行窗，CPU 在解冻前两帧刷新首个方向并释放，解冻后才送第二个方向与按键。没有改变战斗时钟或突破 (10) tick 指令窗口。
- 人类输入快照与输入回放格式不变。CPU 镜像和原快照重复决策由专项验证覆盖；不主张整套原作 AI 选招、难度或原引擎行为一比一。

## 复跑顺序

必须先应用 R18-C 累计、再应用 R18-D 与本增量。保留已授权原包和原角色导入基线。应用完最终增量再按顺序生成：

```bash
python tools/R18C/build_charges.py --write --report build/r18e/charge.json
python tools/R18C/build_mow.py --write --report build/r18e/mow.json
python tools/R18D/build_dunk.py --write --report build/r18e/dunk.json
python tools/R18E/audit_terry_routes.py --out build/r18e/player-routes.json
dotnet test tests/BattleCore.Tests/BattleCore.Tests.csproj --filter 'FullyQualifiedName~R18E|FullyQualifiedName~R18C|FullyQualifiedName~R18D|FullyQualifiedName~Ai'
dotnet test tests/BattleCore.Tests/BattleCore.Tests.csproj
python tools/R18E/cpu_client_smoke.py --godot <Godot-Mono> --out build/r18e/cpu-client
```

本轮实际结果：Core 专项 12/12（新增 6 条验证真实受击成功与弱版刹车，首轮缺行为时 6 红；另外 6 条为隔离负例）。全量为 **4073/4131**，58 个历史红项与 R18-D 云端逐一同名、无新增失败、无跳过。R18-C/D 导入和源核 12/12；Godot Mono 构建 0 错误、0 警告。人机菜单端三组全通过：1550→1551→1552、1560→1561→1552、1450→1455。为隔离派生而非选招倾向，三次客户端使用仅限定 CPU 可选根招的临时测试名册，仍使用正式 AI 选招、真实指令、原角色图集与正式结算。原候选完整可选招表的随机人机探索未抽到这三条根招，不据此承诺其随机使用频率。

未用玩家 Windows 或验证 Windows Vulkan/导出包；未提交或推送。云端缺正式历史原始夹具的全量失败应与前一候选逐项比较，不能按全绿发布。本轮未做任何性能开发或性能验收。
