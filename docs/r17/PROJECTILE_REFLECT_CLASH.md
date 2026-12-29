# 飞行道具抵消与反射

基线为 `2899adfc1c8d65d650cfbfb76583beedf6853039`。这里定义的是 NewKOF 的可选战斗规则。示例沿用仓库的 [R17 合成角色](../examples/R17EditorExample.fighter.json)。不推定 Wing、KOF 或任何源引擎的所有版本都采用同一规则。正式数据、角色可见性与输入绑定未改动。

## 给技能配置

在来波的 `moves[].projectiles[].interaction` 中配置哪些交互成立。以下对象可直接替换示例的 Fireball 策略。

```json
{
  "reflectable": true,
  "destructibleByStrikes": true,
  "clashesWithProjectiles": true,
  "clashHits": 1,
  "priority": 1,
  "freezeDuringSuperPause": true,
  "maxReflections": 2,
  "clashHitbox": {
    "minX": { "numerator": -8, "denominator": 1 },
    "maxX": { "numerator": 36, "denominator": 1 },
    "minY": { "numerator": -8, "denominator": 1 },
    "maxY": { "numerator": 8, "denominator": 1 }
  }
}
```

在反波方的 `moves[].reversals[]` 对应窗口中加入以下字段，保留该窗口原有的起止帧、框和停顿。每个角色版本可以独立给每招、每个窗口定值。

```json
{
  "projectileResponse": "Reflect",
  "reflectionDamageMultiplier": 1.5
}
```

- `clashHitbox` 是相对飞行道具中心的正面积矩形。X 沿当前朝向镜像，Y 向上，按分数加载到 Q16.16。它控制波与波、反射、消波和专用反射传感器的接触。打人的攻击框、角色受击框、反波招式本身的窗口框保持独立。
- 普通波缺省使用原攻击框。时间线只在有效 HitSpan 内参与新交互，依次选该段的 `clashHitbox`、策略的 `clashHitbox`、该段的攻击框。两边都省略策略级独立框时保留历史帧末相撞检测。完全省略 `interaction` 时沿用原有普通波和时间线的相杀开关。
- `maxReflections` 只允许用于可反射的来波，范围 1 到 1200。缺省由寿命和每帧一次的规则限制。达到上限后 Reflect 失效，原波继续飞行，仍按消波、抵消和命中规则处理。要禁反，设 `reflectable=false`。独立框不会自动打开反射或消波开关。
- `reflectionDamageMultiplier` 只接受 Reflect 上的 JSON 数值，范围 0.1 到 10，精度至多六位小数。缺省 1，显式 1 也归一为默认值。**最后一次反射的窗口覆盖旧倍率**。例如原伤 40 先遇到 1.5，再遇到 1.25，最终基准为 50。第二次为默认时回到 40。上限为 1 且仅第一次成功时仍为 60。

## 一帧如何结算

沿用 [BattleSimulation](../../core/BattleCore/Simulation/BattleSimulation.cs) 的飞行道具阶段。实体按递增 ProjectileId 遍历，包括乱序恢复的数组。

1. 先推进在场实体的时钟和位置。普通波寿命归零或中心出界即退场，中心刚好在墙线上可反。时间线沿用自身运动截止帧、边界和退场条件。反射不重置寿命、位置、年龄、已用耐久或命中记录。实体 HitStop 的最后一个冻结 tick 也不参加新交互。SuperPause 按原有 `freezeDuringSuperPause` 选择是否冻结道具，整段世界冻结照旧跳过道具阶段。
2. 先运行已有专用 ReflectionHelper。随后按角色席位、响应窗口声明顺序、实体 ID 处理 Reflect 和 Destroy，再处理该席位的普通打击消波。窗口可处理同帧多枚敌波。每枚波每帧至多由一个显式窗口响应，避免双方同时开窗导致无限往返。角色自身被冻结或处于投技限制时不能借用旧窗口。
3. Reflect 立即转交当前所有者，水平速度取反，记录了朝向的实体同时翻面，垂直速度保留。原定义所属席位、招式、类型与实体 ID 不变。每个存活的异主实体对按 ID 顺序判定一次，对撞使用反射后的归属。反射引入实体停顿时，该波等停顿结束后再接触。
4. 相同优先级时双方各花一点耐久，高优先级保留耐久，低优先级花一点，归零即移除。耐久 1 到 64，优先级 0 到 64。活着的实体可以接着抵消下一枚。持续重叠沿用每个有效 tick 各算一次的规则。抵消、反射、消波均不增加命中数、连段或命中回气。
5. 再运行旧 Helper ReversalDef 和对人判定。每个目标每帧至多结算一次实体接触，实际接触才消费命中或防御机会。普通波移除，已接触的时间线记录 HasContact 并按原规则退场或继续演出。多点抵消耐久不增加对人命中次数。新实体在相杀之后生成，时间线仍可按原合同显式选择出生帧对人接触。

[高速交叉](../../core/BattleCore/Simulation/BattleSimulation.ProjectileClash.cs)仅在至少一方定义了策略级独立框时启用。帧末未重叠才按相对速度检查两轴是否在同一段时间内存在正面积重叠。分数交叉相乘使用 Int128，单纯擦边或分时穿过两轴均无效。初次飞行可从重叠开始，之后仅分离不再扣一次，冻结期间进入重叠后直接分离也不补算。当帧改主、切换或新出现的 HitSpan 只看帧末。对人、反射窗和消波仍看当前帧。多对同时交叉按 ID 顺序结算，不对分数接触时刻全局排序。

## 伤害、状态与接入边界

- 复用原 HitDef、CounterHit、防御和资源支付。只有实际命中才把窗口倍率与当前所有者的输出倍率、受击方的承伤倍率合乘，统一取整一次再按剩余体力截断。零伤保持零。防御削血、双方回气、硬直和停顿取原规则。伤害事件、连段与 KO 使用当前所有者。
- 出生锁存的动态伤害在整个实体寿命内保留。非出生锁存的动态波在反射时采样原定义所属角色的**当前有效段**，切段时丢弃该次采样，避免下一段误用。带分数基础或攻击倍率的动态波保存缩放前的样本，命中时与普通动态波按相同次序计算，避免提前截断。旧快照载荷仍按已应用基础倍率解释。以上修复覆盖旧实现可能取错段或重复取整的场景。
- 旧 LegacyReversal 标记并冻结 Helper，不改主。专用 ReflectionHelper 只接收其原先许可的普通来波，消耗选中的一枚并由自己的定义另发返波，保留 PendingReturn 延迟支付。不得对该专用返波叠加通用窗口倍率。通用 Reflect 原地改主，未创建另一套返波。
- [导入器](../../tools/MugenImporter/mugen_importer/combat.py)的通用 Projectile 路径仅接受单次接触与移除等受限参数。仓库已有 [E5 脚本](../../tools/MvpEValidation/apply_e5_player_controls.py)能为特定时间线生成分段抵消框。通用静态路径可选[逐招审核的导入策略](PROJECTILE_IMPORT.md)，缺省不从 AIR、Clsn2 或 projpriority 猜测新策略。
- 保持角色 schema、BattleState 版本与事件编号不变。新增可选的 `ProjectileState.ReflectionDamageUnits`（百万分制）与 `IsUnscaledEntitySample` 在默认值时不写出。版本 30 以下的状态拒绝这两种扩展。两个当前快照写法均可恢复，历史 O2 v29 投影只允许省去非活动字段，遇到活动扩展显式拒绝。老程序可能拒读带新字段的角色或快照。回放和联机双方需要一致的程序和配置。
- `ProjectileInteractionProfile` 和 `MoveReversal` 构造函数追加可选参数，旧源码可重编译，二进制引用需重建。FighterAuthoringView 增加窗口倍率并暴露策略。导出视图内的策略沿用运行时类型，框坐标为定点原值，写回角色 JSON 须用上面的分数格式。集成时关注共享的 BattleSimulation、FightRoster、DynamicDamageRules、数据加载器、状态字段和 O2 布局白名单。没有修改 L8、训练、渲染或选人逻辑。
- 每帧仍受 `BattleEvent.MaxEventsPerFrame = 16` 限制，包含同帧其他事件。例如两方各五枚高耐久波全重叠时可能需要 25 条抵消事件，超限按现有协议报错。未扩展事件编号或截断超限事件。设计多波招式时需保留事件预算。

## 云端复核

Linux x64，.NET SDK 8.0.428，Godot 4.7.2 stable Mono。红测先确认新增 JSON 字段无法加载、动态波取错段，接着验证高速穿越、首次重叠、混合旧时间线、旧投影与分数取整。分数用例修正前分别实扣 2、4、2，修正后与直击规则对应的 3、6、1 一致。

### 对战入口

在独立项目副本构建后运行[对战脚本](../../tests/ProjectileInteractions/godot_duel.py)。脚本从 R17 示例生成两份临时角色文件，使用游戏原有 Boot、按键采集、研究对战 BattleScene、VisualAudit 与 EntityAudit。按 60 Hz 注入逻辑输入，核对事件顺序、来源、伤害、最终 HP、实体 ID、归属、速度、TTL 以及清场。未安装角色。

```bash
dotnet build NewKOF.csproj
"$GODOT" --headless --import --path .
python3 tests/ProjectileInteractions/godot_duel.py --binary "$GODOT" --project .
```

| 场景 | 逻辑帧与结果 | 第 89 帧 P1 / P2 体力 |
|---|---|---|
| control，原框 | 窗口已过，F50 来波命中 | 1000 / 960 |
| normal，独立框 | F41 反射，F59 返波命中 | 960 / 1000 |
| enhanced，1.5 倍 | F41 反射，F59 实扣 60 | 940 / 1000 |
| mirror，交换席位 | F41 反射，F59 实扣 60 | 1000 / 940 |
| clash，双方各一枚 | F31 抵消，两枚同帧消失 | 1000 / 1000 |
| capped，限制一次 | F41 反射，第二次开窗未改主，F59 实扣 60 | 940 / 1000 |
| reset，后窗默认 | F41 和 F50 互反，第三次受上限限制，F68 实扣 40 | 1000 / 960 |
| rally，后窗 1.25 倍 | F41 和 F50 互反，第三次受上限限制，F68 实扣 50 | 1000 / 950 |

八场进程均正常退出且无运行时错误。首次导入出现一次 Godot `file_access_memory.cpp:101` 的 seek 报错，后续增量导入未重现。构建保留基线 `BattleSimulation.SourceObjects.cs:152` 的 CS8602 警告。此处为无头输入验证，未验证实体键盘、手柄、GPU 画面、音效、导出包或正式角色的可玩平衡。

### Core、录制与回滚

```bash
dotnet test tests/BattleCore.Tests -c Release --filter 'FullyQualifiedName~ProjectileReflectClashTests|FullyQualifiedName~ProjectileMatchReplayTests|FullyQualifiedName~R17ProjectileInteractionTests|FullyQualifiedName~FighterBalanceEntityTests|FullyQualifiedName~ReflectionHelperTests'
dotnet test tests/BattleCore.Tests -c Release --logger 'trx;LogFileName=core.trx'
dotnet run -c Release --project tests/MechanicsRollback
```

相关 128 项全通过。[碰撞与伤害测试](../../tests/BattleCore.Tests/ProjectileReflectClashTests.cs)覆盖非对称框、贴边、交叉、混合空档和冻结、互反、同帧多波、优先级、墙角、寿命、动态伤害与实际支付。[录制和回滚测试](../../tests/BattleCore.Tests/ProjectileMatchReplayTests.cs)通过 MatchSession 的输入缓冲和 DummyRecorder 录放 60 帧，重启后逐帧比较输入、事件、锚点、接触框和检查点字节。延迟补入反射时撤销原预测扣血，并分别从补入前、已反射飞行中的两个写法恢复。MechanicsRollback 通过 16 个场景，共 768 个确认帧和 232 个重演帧。未运行 L8 实际网络同步或训练界面。

### 历史回放

复跑 N2 时请一并准备同一 L2 提交的 `core/BattleCore/State/BattleCheckpoint.cs`，供离线 Protocol 工程编译。见[两文件准备命令与联合验收](../CONTACT_PROJECTILE_INTEGRATION.md#复跑)。

仓库内的 [N / N2 记录](../feature-o-stage-lighting/results/replay.json)和 [K 记录](../integration-q2/exact.json)提供历史摘要。N2 的离线输入使用 `338caaad3128935817ea2b2597fe750ad1aa7d56` 的 `core/BattleCore/Netplay/TerryDemo.cs`，按原相对路径放在 `$L2ROOT` 下。当前项目的 O2 协议负责旧版投影。以下命令从仓库根目录运行。

```bash
out=$(mktemp -d)
dotnet build -c Release tests/CombatReplay
dotnet build -c Release tests/CombatReplayN2 -p:L2Root="$L2ROOT"
for lane in off on; do
  dotnet tests/CombatReplay/bin/Release/net8.0/CombatReplay.dll "$PWD" "$out/n-$lane.jsonl" "$lane"
  dotnet tests/CombatReplayN2/bin/Release/net8.0/CombatReplayN2.dll "$PWD" "$PWD" "$out/n2-$lane.jsonl" "n2-$lane" "$out/n2-off.checkpoints"
done
cmp "$out/n-off.jsonl" "$out/n-on.jsonl"
cmp "$out/n2-off.jsonl" "$out/n2-on.jsonl"
dotnet run -c Release --project tools/RosterReplay -- "$PWD" "$out/roster.bin"
sha256sum "$out"/*
```

| 验证对象 | 结果 | SHA-256 |
|---|---|---|
| N | 1,466 帧，开关两路字节相同 | `90848509c9ad025e86f1398b612bf0a824d637009c6dac5239bf3ef3862625b5` |
| N2 | 7,202 帧，356 个事件，6 次 KO，开关两路字节相同 | `4af9fe3433b6e8bb8bae7dd8f0dbe6a5ea56820c4e1ed519a475e6cb2333c538` |
| N2 poses | 120 个采样 | `7706fabd811b8ec5c5bedda54deb7ae019efb4dc5b81b9544a3934ffa5a22e06` |
| N2 checkpoints | Linux LF 原始文件 | `17e4c04b52091bd3233826325c014b36a6973e0f9d6af329003d327e74d9ae6e` |
| N2 checkpoints | 仅换行转为 CRLF 后与 Windows 记录一致 | `f56030c5b20baef1f1f312d491aa9397345db64f4e1cd844bd6bf017d7c3d5fd` |
| K 角色矩阵 | 9 人，162 局，316,087 帧，含 8 次波抵消 | `982f706d9bf3b9d25af237c2d30e73ae016d6ee6b2dd1c41e4dcf0b99a6eced0` |

### 全量 Core 的已知缺口

两份工作树都按[仓库的复跑说明](../integration-q/README.md)在忽略目录放入 `5bc102c` 的 LanternPilot.svg 和 atlas-000.png，提供测试依赖的 `fd902324d49f0dffdced7578800fca804f4efe2c` Git 对象。未提交这些测试资源。相同环境、相同 Release 命令，逐项比较 TRX 中的测试名、结果和失败时缺失的相对路径，保留重复项。

| 版本 | 总数 | 通过 | 失败 | 跳过 |
|---|---:|---:|---:|---:|
| 原始基线 | 7058 | 6932 | 100 | 26 |
| 本分支 | 7100 | 6974 | 100 | 26 |

完整命令均返回 1。原 7058 项结果一致，新增 37 项机制测试和 5 项录制回滚测试全部通过。100 项失败的测试名和缺失路径逐项相同。

| 测试类 | 数量 | 缺失输入，路径相对 data |
|---|---:|---|
| BusterWhiffAnimationTests、PlayerMaxActivationImmunityTests | 40 + 2 | `characters/terry98-mvp-d-{default,mode2}/manifest.json` |
| PowerTests | 8 | `characters/terry98-stage32-default/default.fighter.json` |
| Stage32StrongInputTests、Stage32StrongTackleTests | 17 + 6 | `imported-characters/terry98-stage32-tackle-r1/{default,mode2}.fighter.json` |
| Stage33Mode2WaveTests | 12 | `imported-characters/terry98-stage33-wave-r1/{default,mode2}.fighter.json` |
| ThrowTimelineTests | 15 | `imported-characters/terry98-mvp-d-throws-r1/default.fighter.json` |

26 项跳过来自 R19RealThrowTests（11）、R19NormalPursuitTests（7）、R19DashThrowTests（4）、R19CommandBranchTests（2）、R19RootBindScheduleTests（1）和 QCheckpointTests（1）。部分旧测试如 TerryAirImportTests、JsonForwardLightPunchProbeTests 在找不到历史文件时会提前返回。通过计数不能证明这些本地资源场景已验证。参见[角色数据说明](../../data/characters/README.md)和 [Q7 复现条件](../integration-q7/replay.md)。
