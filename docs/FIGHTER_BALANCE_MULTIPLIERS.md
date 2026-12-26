# 角色与形态的最终伤害系数

本次边界复审基于 `26c50dfb76e4abed5dc66ad6378f1508a7abdfc1`，继续独立分支 `codex/fighter-balance-multipliers`。角色文件、训练菜单及正式包均未改动。

## 配置与读取

在 v1 或 v2 战斗角色 JSON 的根对象中填写。每个形态沿用自己的 `fighterId` 和战斗文件，显示名、资源目录、选人模式文字不参与取值。省略任一项时该项为 `1.0`。

| 可选根字段 | C# 只读属性 | 取值方 |
| --- | --- | --- |
| `outgoingDamageMultiplier` | `OutgoingDamageMultiplier` | 实际造成这次伤害的角色 |
| `incomingDamageMultiplier` | `IncomingDamageMultiplier` | 这次被命中或防御的角色 |

示例为原创形态的根字段片段，其余必填字段照常保留。

```json
{
  "fighterId": "EmberBright",
  "outgoingDamageMultiplier": 1.10,
  "incomingDamageMultiplier": 0.90
}
```

这个形态攻击默认目标时，100 点原伤害变为 110 点。默认角色打它时为 90 点。两个相同形态镜像对战时为 99 点。

- 用 `FighterDataLoader.Load(...)` 取得 `FighterDefinition`，或从 `simulation.Roster.Fighter(seat)` 取本局的定义。两个属性也在 `FighterAuthoringView` 的只读报告中。程序构造器可传 `outgoingDamageMultiplier: 1.10m, incomingDamageMultiplier: 0.90m`。
- 两个系数各自允许 **0.10～10.0，含端点**，精确到百万分之一。支持等值指数写法和尾零。JSON 中显式 null、重复字段、字符串、布尔、对象、数组、非有限值、超精度、下溢和越界均报 `FighterDataException`。C# 构造器对非法数值抛 `ArgumentOutOfRangeException`。两种入口都拒绝 0，不提供零倍率测试开关。测试零伤害的命中确认和取消时，直接配置招式原生伤害为 0。
- 系数在加载时确定。恢复快照和回放要使用同一组战斗定义。本轮不新增快照字段或运行时调节入口。

## 溢出反例与修复

先在旧版运行[真实 JSON 加载和近战命中测试](../tests/BattleCore.Tests/FighterBalanceConfigTests.cs)。同一形态的输出、承伤均为 `2147.483647` 时，500 点伤害舍入得到 `2,305,843,007`。旧版允许载入，在命中帧从 Int128 转回 Int32 时抛出 `OverflowException`。现在加载器报告越界字段，不替换为默认值或边界值。

仅收紧输入仍不足以防护。双方倍率均为 10，原伤害为 `Int32.MaxValue`，旧版也在实际命中时溢出。现在先算出完整结果，再将超出 Int32 的伤害封顶到 `2,147,483,647`。任何合法目标的体力均可由 Int32 表示，因此实扣与使用无限精度结果再扣至零相同。正常伤害的舍入位置不变。

## 一次结算的顺序

按《格斗游戏设计规则总览》第 6.2 节核对扣血入口。每条路线沿用已有的连段修正、保底和去重语义。不引入全局按 Hit 数或出招次数衰减、额外保底百分比、硬直衰减或同招重复上限。

1. **归属与去重**　先判定实际接触或时间线事件，确定此刻的攻击者和受方。多框与重复执行按原有接触组去重，投技用 `DamageMask`，实体用其自身接触记录。脚本、控制器、锁存载荷和事件消费者都不预乘。
2. **原生伤害**　按各自路线计算整数 `D`。保留反击、原生连段除数、MAX、原生攻防、受击状态防御与各层取整。[动态伤害规则](../core/BattleCore/Combat/DynamicDamageRules.cs) 对零载荷返回零，正伤害原生保底为 1。此基线没有通用低血量防御倍率。以后接入原包低血量防御也应先在原生层处理。
3. **角色平衡**　只调用一次 [`FightRoster.SettleAttackDamage(attacker, defender, currentHealth, D)`](../core/BattleCore/Combat/FightRoster.cs)。它内部调用 `ScaleAttackDamage`。令 `S = 1_000_000`，`O`、`I` 为两个系数各乘 `S` 的整数。原伤害为 0 时保持 0，倍率合乘为 1 时原值直通。其余正伤害用 Int128 计算 `floor((D × O × I + S²/2) / S²)`，恰好半点向上。仅在此处合乘后舍入一次，再限制到 `[1, Int32.MaxValue]`。
4. **实扣与事件**　统一返回剩余体力和实扣值。先乘系数，再取剩余体力与缩放结果的较小值作为实扣。75 HP 承受原本 100 点、削弱至一半的攻击，实扣 50，剩 25。事件沿用各自单位。
5. **保护与裁决**　所有攻击结算后按原顺序执行训练回复和 `PreventKnockout`。训练防 KO 将零血抬至 1，已记录的实扣事件保持原值。之后按双方最终体力裁决 KO 或双 KO，优先于同帧超时。启用终局演出时先锁定结果，演出结束后才进入终局冻结。冻结后仅推进帧号，不再发布扣血或终局事件。

## 扣血入口与接入契约

[BattleSimulation](../core/BattleCore/Simulation/BattleSimulation.cs) 的六条实际扣血路线共用五个调用点。近战命中与防御在写回状态前共用同一次计算。

| 入口 | 进入统一结算前 | 验证要点 |
| --- | --- | --- |
| `ApplyCombatSettlement` 命中 | 原生固定值、反击、前段接触分支或动态 HitDef 先得出伤害 | 多段保留原生除数及受击防御，`Hit.Amount` 为实扣。 |
| `ApplyCombatSettlement` 削血 | 按原生固定或动态防御伤害结算 | 零削血保持零，`Blocked.Amount` 为实扣。防御不增加连段。 |
| `ApplyThrows` 即时投 | 成功抓取或拆投过期才使用固定投技伤害 | 等待、拆投成功和相杀不扣血。成功时 `ThrowHit.Amount` 为实扣。 |
| `AdvanceThrowLock` 分段投技 | 每个未处理的伤害事件先按原生投技顺序取整、应用受击防御 | 抓取事件为 0，每段各有一次 `ThrowDamage`。已置位的事件跳过，释放不另扣。 |
| `ApplyProjectileHit` 命中 | 普通弹和已有 Helper 时间线使用原生固定值、出生锁存或接触帧计算值 | `DefinitionOwner` 保留脚本来源，`OwnerFighterId` 决定此刻的输出系数和命中归属。 |
| `ApplyProjectileHit` 削血 | 时间线原生削血先走 `ApplyEntityChip`，无削血的普通弹保持 0 | 反射后同样取当前所有者。`ProjectileBlocked.Amount` 仍表示防御硬直帧，实扣看 HP。 |

治疗、自损、训练手动设血、回气、耗气和队伍继承不接入。命中确认、取消、判定与移动不读取平衡系数。没有合入 AttackDist、priority、NoAirGuard 或防御倍率实验，也未改 F3、E2、State1000 的专用路线。

**后续接入**　通用 Helper 独立扣血、`TargetLifeAdd`、纯演出固定扣血和单招 `kill/guard.kill` 尚无通用执行入口。F3、E2、State1000 新路线如复用表内路径，只传未乘角色系数的原生值。新增独立攻击事件需要定义当前归属、目标、稳定的事件标识及快照去重方式，然后进入同一接口。纯演出固定值是否豁免原生连段修正需明确标记，不能从演出名称推断。若未来接入单招不可杀，应在倍率之后、记录实扣之前按该招的生命下限限制伤害。本轮不可杀测试覆盖现有训练防 KO。

## 同机验证

| 项目 | 结果 |
| --- | --- |
| Release 全量 BattleCore.Tests | 基线 4,538 通过，候选 4,569 通过，原有用例逐名保留，均无失败或跳过 |
| FighterBalance 专项 | 原有 51 项单独复跑通过，零倍率和旧上界相关断言按新契约调整。新增 31 项，共 82 项通过 |
| Python 3.11.9 | 两侧各 39 个测试文件、240 项全部通过，用例与结果逐项一致 |
| Godot.NET.Sdk 4.7.2 的 `NewKOF.csproj` | Debug、Release 均 0 警告、0 错误 |
| Godot 4.7.2 Mono 无界面构建 | 基线与候选构建均成功。缓存就绪后两侧导入、构建的四次退出码均为 0 |
| 默认角色完整回放 | 9 × 9 个有序配对，2 套规则，162 局共 316,087 帧，逐帧相同 |

两份全新副本分开运行 Godot 的 `--headless --import` 和 `--headless --editor --build-solutions --quit`。基线首次导入异常退出（-1073741819），随后构建成功。候选首次导入和构建均成功。基线构建和候选导入日志各出现一次 `p_position > length`（`file_access_memory.cpp:101`）。缓存就绪后重复以上步骤，两侧日志均无错误或警告。未改动相关资源。

原创夹具见 [配置与极值](../tests/BattleCore.Tests/FighterBalanceConfigTests.cs)、[近战、投技及训练保护](../tests/BattleCore.Tests/FighterBalanceTests.cs)、[实体与反射](../tests/BattleCore.Tests/FighterBalanceEntityTests.cs)。例如动态首段原生结果为 77.25，原生舍入到 77，再乘 1.2 得 92。把两层合并会错算为 93。

- [同一判定身份与重复事件](../tests/BattleCore.Tests/FighterBalanceIdentityTests.cs) 覆盖同一 HitDef 的多个框、重复执行、不同接触组以及下一次出招。第 1、3、9、11 帧分别命中 46、17、46、17 点，防御时削血 8、5、8、5 点。从首段快照恢复后逐帧核对角色状态与事件。重复配置执行帧或投技伤害帧会被拒绝，投技快照中已置位的事件也不会二次扣血。
- [边界与双 KO](../tests/BattleCore.Tests/FighterBalanceBoundaryTests.cs) 覆盖六条路径在 10 × 10 下扣尽 Int32 最大体力、低血量时先执行原生保底、同时反击与超时相撞。双方原生反击均为 135，乘各自倍率后实扣 101 和 162。无论是否启用终局演出，双 KO 与回合结束事件各一次，冻结后继续输入均无新接触或事件。

[回放工具](../tools/RosterReplay/Program.cs) 加载 `roster.json` 全部七项以及 Kai、Rei。四个隐藏预览角色没有可执行攻击，互打只验证输入和状态。每组用 Expert 双 AI，默认规则种子 7，玩家恢复及回合终局演出规则种子 42。每局从初态运行至裁决，限时 99 秒。129 局 KO、1 局双 KO、32 局超时。覆盖命中 1,552、防御 646、投中 155、投技伤害事件 144、实体命中 468、实体被防 245 次。

记录双方输入和逐帧 `BattleStepResult` 的 SHA-256，含状态私有字段、接触、事件、锚点及判定框。候选逐帧核对 AI 输入并回放基线输入，校验每帧摘要和末尾长度。此格式用于同机相同运行时比较。本轮基线、候选和最初 main 基线（`28363a1`）的二进制记录均为 11,386,899 字节，SHA-256 均为 `982f706d9bf3b9d25af237c2d30e73ae016d6ee6b2dd1c41e4dcf0b99a6eced0`。

### 复跑

基线和候选使用相同的本机历史夹具，包括 Git 忽略的旧版投技、Stage32/33 数据、角色 manifest、图集与 Python 原包审计输入。这些资源不随分支分发。仅默认对战回放不需要外部图集或历史夹具。下列 PowerShell 命令从候选工作树执行，示例使用 D 盘的全新输出目录。

```powershell
dotnet test tests/BattleCore.Tests/BattleCore.Tests.csproj -c Release --filter 'FullyQualifiedName~FighterBalance'
dotnet test tests/BattleCore.Tests/BattleCore.Tests.csproj -c Release
dotnet build NewKOF.csproj -c Debug
dotnet build NewKOF.csproj -c Release

$env:PYTHONPATH = "$PWD\tools\MugenImporter"
$env:NEWKOF_TERRY_AUDIT = "$PWD"
$dirs = Get-ChildItem tools -Filter test_*.py -Recurse | Select-Object -ExpandProperty DirectoryName -Unique
foreach ($dir in $dirs) {
    python -m unittest discover -s $dir -p "test_*.py" -v
    if ($LASTEXITCODE) { throw $dir }
}

$tool = 'tools/RosterReplay/RosterReplay.csproj'
$base = 'D:\KOF-K\review\pre'
$out = 'D:\KOF-K\review\rerun'
dotnet build $tool -c Release --no-incremental "-p:CoreRoot=$base" -o "$out\A"
dotnet "$out\A\RosterReplay.dll" $base "$out\A.bin"
dotnet build $tool -c Release --no-incremental "-p:CoreRoot=$PWD" -o "$out\B"
dotnet "$out\B\RosterReplay.dll" $PWD "$out\B.bin" "$out\A.bin"
Get-FileHash "$out\A.bin","$out\B.bin" -Algorithm SHA256
```
