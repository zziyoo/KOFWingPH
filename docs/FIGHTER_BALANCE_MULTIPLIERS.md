# 角色与形态的最终伤害系数

基线 `28363a10e8f2c4ada817bf06c8a4b8b26b5dbd2e`，独立候选 `codex/fighter-balance-multipliers`。本次没有改动角色文件、训练菜单或正式包。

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
- JSON 必须为非负数，精确到百万分之一，含端点范围为 `0..2147.483647`。支持等值指数写法和尾零。显式 null、重复字段、字符串、布尔、对象、数组、负号、非有限值、超精度、下溢和越界均报 `FighterDataException`。C# 构造器对非法数值抛 `ArgumentOutOfRangeException`。
- 系数在加载时确定。恢复快照和回放要使用同一组战斗定义。本轮不新增快照字段或运行时调节入口。

## 一次结算的顺序

1. 沿用原始路径计算整数伤害 `D`。反击、接触组、连段除数、MAX、原生攻防、受击状态倍率和原有舍入规则在此层处理。此基线没有按剩余血量切换防御倍率的通用逻辑。将来若接入原包低血量防御，应在本层完成，不改角色平衡系数。
2. 在实际扣血前调用一次 `FightRoster.ScaleAttackDamage(attacker, defender, D)`。令 `S = 1_000_000`，`O`、`I` 为两个倍率各乘 `S` 的精确整数。任一倍率或原伤害为零时结果为零。乘积为 1 倍时原值直通。其余正伤害取 `max(1, floor((D × O × I + S²/2) / S²))`。仅在末尾四舍五入，恰好半点向上。三个非负 Int32 因子的乘积用 Int128 保存，结果超出 Int32 时抛 `OverflowException`，不回绕。
3. 保留原有生命值钳制、事件、训练防 KO、回合裁决的次序。例如 75 HP 受到原本 100 点、削弱至一半的攻击，实扣 50，剩 25。过量伤害按剩余生命值记录。训练保护在扣血后把零血抬至 1。

## 扣血入口与接入契约

[BattleSimulation](../core/BattleCore/Simulation/BattleSimulation.cs) 有六处实际减血，共用五个调用点。

| 入口 | 系数应用位置 | 保持原有行为 |
| --- | --- | --- |
| `ApplyCombatSettlement` 命中、削血 | 双方接触已解析，命中和防御分支前共享一次 | 多段按每个有效接触组结算。保留的 HitDef 只锁存原值。确认、硬直、停顿、气量及连段记录独立。 |
| `ApplyThrows` | 即时投或拆投过期后，按投手和目标结算 | 等待、拆投成功、相杀不扣血。 |
| `AdvanceThrowLock` | 原生投技计算完成后，在伤害事件去重条件内 | 每个时间点仅处理一次。捕获和释放不另乘。 |
| `ApplyProjectileHit` 命中、削血 | 实体原生命中或防御值已算出，按命中时的 `OwnerFighterId` 取输出 | 普通弹及已用实体时间线实现的 Helper 共用。反射后 `DefinitionOwner` 仍提供原始脚本。普通弹原本无削血时保持零。`ProjectileBlocked.Amount` 仍为防御硬直帧。 |

治疗、自损、训练手动设血、回气、耗气和队伍继承不接入。命中确认、取消、判定与移动不读取平衡系数。没有合入 AttackDist、priority、NoAirGuard 或防御倍率实验，也未改 F3、E2、State1000 的专用路线。

**后续接入**　通用 Helper 独立扣血、`TargetLifeAdd`、单招 `kill/guard.kill` 还没有通用执行入口。新路线须先明确当前攻击归属与目标，只有独立的攻击扣血才调用上述接口，然后执行该路线的不可杀下限、实扣记录与 KO 裁决。复用表内结算的控制器直接传原生值，不得在生成、反射、控制器执行或事件消费时预乘。当前可执行的不可杀测试针对 `TrainingRules.PreventKnockout`。

## 同机验证

| 项目 | 结果 |
| --- | --- |
| Release 全量 BattleCore.Tests | 基线 4,487 通过，候选 4,538 通过，新增 51 项，均无失败或跳过 |
| Python 3.11.9 | 两侧各 39 个测试文件、240 项全部通过，用例与结果逐项一致 |
| Godot.NET.Sdk 4.7.2 的 `NewKOF.csproj` | Debug、Release 均 0 警告、0 错误 |
| Godot 4.7.2 Mono 无界面构建 | 两侧在干净副本分开导入、构建，四次退出码均为 0，均生成 NewKOF.dll |
| 默认角色完整回放 | 9 × 9 个有序配对，2 套规则，162 局共 316,087 帧，逐帧相同 |

Godot 首次合并执行构建与资源导入时，基线在编译完成后导入资源期间曾异常退出。改用两份全新副本，依次运行 `--headless --import` 和 `--headless --editor --build-solutions --quit`，两侧均成功。两侧导入日志各有一次相同的 `p_position > length`（`file_access_memory.cpp:101`），构建日志均无此错误。没有更改相关资源。

原创夹具见 [配置与极值](../tests/BattleCore.Tests/FighterBalanceConfigTests.cs)、[近战、投技及训练保护](../tests/BattleCore.Tests/FighterBalanceTests.cs)、[实体与反射](../tests/BattleCore.Tests/FighterBalanceEntityTests.cs)。例如动态首段原生结果为 77.25，原生舍入到 77，再乘 1.2 得 92。把两层合并会错算为 93。

[回放工具](../tools/RosterReplay/Program.cs) 加载 `roster.json` 全部七项以及 Kai、Rei。四个隐藏预览角色没有可执行攻击，互打只验证输入和状态。每组用 Expert 双 AI，默认规则种子 7，玩家恢复及回合终局演出规则种子 42。每局从初态运行至裁决，限时 99 秒。129 局 KO、1 局双 KO、32 局超时。覆盖命中 1,552、防御 646、投中 155、投技伤害事件 144、实体命中 468、实体被防 245 次。

记录双方输入和逐帧 `BattleStepResult` 的 SHA-256，含状态私有字段、接触、事件、锚点及判定框。候选逐帧核对 AI 输入并回放基线输入，校验每帧摘要和末尾长度。此格式用于同机相同运行时比较。基线、基线复播、候选的二进制记录均为 11,386,899 字节，SHA-256 均为 `982f706d9bf3b9d25af237c2d30e73ae016d6ee6b2dd1c41e4dcf0b99a6eced0`。分别翻转首帧输入位和摘要位的对照均在第 0 帧报错。

### 复跑

基线和候选使用相同的本机历史夹具，包括 Git 忽略的旧版投技、Stage32/33 数据、角色 manifest、图集与 Python 原包审计输入。这些资源不随分支分发。仅默认对战回放不需要外部图集或历史夹具。下列 PowerShell 命令从候选工作树执行，示例使用 D 盘的全新输出目录。

```powershell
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
$base = 'D:\KOF-K\base'
$out = 'D:\KOF-K\rerun'
dotnet build $tool -c Release --no-incremental "-p:CoreRoot=$base" -o "$out\A"
dotnet "$out\A\RosterReplay.dll" $base "$out\A.bin"
dotnet build $tool -c Release --no-incremental "-p:CoreRoot=$PWD" -o "$out\B"
dotnet "$out\B\RosterReplay.dll" $PWD "$out\B.bin" "$out\A.bin"
Get-FileHash "$out\A.bin","$out\B.bin" -Algorithm SHA256
```
