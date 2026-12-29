# 多段招式的命中锁与防御去重

**新建角色和招式请使用 [v3 可加载示例](examples/SegmentedStrike.fighter.json)**。在角色 JSON 根写 `"schemaVersion": 3`，本体近身攻击默认使用 `HitOnly`。防御只结算当前段。首次实际命中后，同组后续所有段都不能再打中或被防御。打空不消耗任何机会。判定依据是 `Hit` 或 `Blocked` 结果，伤害或削血为零也适用。

## 新招式的配置方法

`moves[i].contactLock` 可省略，默认 `"HitOnly"`。对应的 `attacks[]` 逐框配置两个身份。

| 字段 | 用法 |
| --- | --- |
| `contactGroup` | 控制哪些段共享命中锁。全 0 或全省略表示整招只允许一次实际命中。全部使用 1～31 时，同号共享命中锁 |
| `contactSegment` | 控制哪几个框属于同一段。取 1～31。一个攻击框可省略，自动取 1。多框时逐个明确填写，连续帧、重合框和分隔窗口都不会被系统自动拆段 |

同一段的所有框必须属于同一组。段号在整招内唯一标识这一段，允许多个不同段共用一个组号。防御只消耗当前段，其他段仍可根据当时的防御姿势和硬直规则继续防御或命中。松开防御键不保证立即解除已有防御硬直。命中后同组不再产生新伤害、削血、硬直、确认、反制或相杀。几何诊断仍可能显示相交。

下表是组 0、三段分别填 1、2、3 时的真实输入结果。两个角色起始 X 坐标为 ±20，攻击者按下、前、前加轻拳，以首个输入为第 0 帧。每个攻击窗口持续两帧。

| 防守方输入 | v3 默认结果 | 旧规则结果 |
| --- | --- | --- |
| 不防御 | 帧 6 命中，扣 11 | 同左 |
| 只在帧 6 防御 | 帧 6 挡住削 2，帧 15 命中扣 17，第三段锁住 | 只在帧 6 削 2 |
| 从帧 6 持续防御 | 帧 6、15、24 各削 2，每段只结算一次 | 只在帧 6 削 2 |

两组输入再次发动同一招都会获得全新的资格。起始 X 坐标改为 ±50，首段打空，第二段在帧 13 命中扣 17。示例仅使用仓库自制的演示数据，未登记到名册。

## 旧数据与迁移

- v1、v2 在没有段号或段号均为 0 时沿用命中或防御都锁组的旧规则。[原始 v2 示例](examples/ContactGroupExample.fighter.json) 可直接作为对照。在这个候选上，v1、v2 也能用全正的段号显式开启新模式，旧引擎不能读取新增字段。
- 新建招式时从 v3 示例开始。若旧角色文件仍使用 v1 或 v2，在其中新增招式请显式给所有攻击框填正段号，或先迁移整份文档。单靠招式位置、招式名或修改时间无法区分旧招与新招。
- 迁移到 v3 时，原来需要防御锁组的招式逐招写 `"contactLock": "HitOrBlock"`，省略段号或用 0。想要命中才锁组的招式可写 `"contactLock": "HitOnly"` 或省略，给每个攻击框标明所属段。未知策略、冲突段号和无法推断的多框配置都拒绝加载。v1 升级还需核对 v2 的爆气停顿与输入缓冲差异。
- 范围限于 1 对 1 的原生角色本体打击。带源程序、保留 HitDef 或混合投技／飞行道具的本体打击，在 v3 中要显式选择 `HitOrBlock`。纯投技、纯飞行道具、辅助对象保持原规则，不设置段号。没有本体攻击框的招式不接受 `contactLock`。

## 如何分组

下表每个数对应按时间排列的一段攻击的 `contactGroup`。假设各段的段号不同，依次有机会命中，且没有其他防护、取消或源程序限制。

| 配置 | 可结算的段次（从第 1 段数起） |
| --- | --- |
| `0,0,0` 或 `7,7,7` | 第 1 段。若它打空则第 2 段，前两段都空则第 3 段 |
| `1,2,1` | 第 1、2 段。若第 1 段打空则第 2、3 段，若第 1 段被挡，`HitOnly` 允许第 3 段，`HitOrBlock` 锁住第 3 段 |
| `1,2,31` | 第 1、2、3 段 |
| `2,1,2,9,8,9` 或 `1,2,1,3,4,3` | 第 1、2、4、5 段。第 3 段与第 1 段共享，第 6 段与第 4 段共享 |
| `0,1,0` | 加载失败。一个招式不能混用整招模式与显式分组 |

正整数 1～31 只表示分组身份。组号可以重复、跳号、倒序。建议手写新招式时按首次出现顺序从 1 连续编号，方便查阅。保留已有来源的编号即可。上表两种六段写法有相同的结算效果，但内部已消费组掩码分别为 `0x183` 和 `0x00F`，不要要求配置摘要或存档字节相同。

`firstActiveFrame` 和 `lastActiveFrame` 控制时段，多个同帧的判定框不保证同帧产生多次伤害。站立、停顿、硬直结束、判定中间的空档均不会刷新分组。自然收招后再次发动、成功取消进入另一招都会产生新的发动帧，重开比赛会初始化接触历史。

## 作者修改与检查

1. 修改原始角色 JSON 的 `moves[i].attacks[j].contactGroup`。同一段覆盖多个判定框时，把它们设为同一组并在新模式下填写相同段号。使用 `damageAfterPriorContact` 或动态伤害的 `useContactDivisor` 时需要正整数的组号，想共享一次时可统一填 1。同一 `retainedHitDef` 身份还须保持分组与载荷一致。
2. 用 [FighterAuthoring.Load](../core/BattleCore/Authoring/FighterAuthoringView.cs) 检查 `Ok` 与 `Diagnostic.FieldPath`，v3 成功后查看 `View.Moves[i].ContactLock` 和各框的 `ContactGroup`、`ContactSegment`。保存原始 JSON，派生视图只供读取。开赛前用 [FighterDataLoader.LoadDocument](../core/BattleCore/Data/FighterDataLoader.cs) 校验，越界、混用 0 与正组都会失败。
3. 在 [BattleStepResult](../core/BattleCore/Simulation/BattleStepResult.cs) 里，`Contacts` 表示几何相交。确认实际结算要看 `Events` 的 `Hit` 或 `Blocked`，并核对 `ContactBoxes` 和生命变化。停顿中重复相交、已锁组相交和被防御但没有削血都应分别观察。

## 原生招式、源程序与旧导入

- **原生招式**按所选策略结算。`moves[].contactResetTicks` 按整招的有效 tick 清除命中、防御等确认信息，影响取消条件。目标保存的已消费分组仍在。
- **带源程序的招式**还受同一接触纪元只结算一次的限制。[源控制器](../core/BattleCore/Combat/SourceControllerProgram.cs) 执行 `MoveHitReset` 会推进纪元。[角色结算](../core/BattleCore/Simulation/BattleSimulation.cs) 同时检查整招内的消费记录。首次命中后，只换到另一个 HitDef、只做重置、重置后继续用同组，都不能再打。重置后，当前有效且尚未消费的组才有下一次机会。首次打空则仍可在当前纪元命中。
- [动作导入](../tools/MugenImporter/mugen_importer/action_profile.py) 或整角色 `compile_character(..., source_domain=...)`（命令行 `--source-domain`）走源程序路径时，[编译器](../tools/MugenImporter/mugen_importer/combat_profile.py) 为每个有效非空 HitDef 控制器分配一个正组。检查 `sourceProgram.attackOwners` 对应的控制器、触发条件及 `attacks` 各窗，不按每帧、每个 Clsn1、HitDef 的 `id` 或动画空档重新分组。相同控制器重复执行复用原组，空 HitDef 可关闭窗口，`MoveHitReset` 本身不分配组。
- [旧常量子集入口](../tools/MugenImporter/mugen_importer/combat.py) 未传 `source_domain` 时保留独立 HitDef 分组，没有上述源程序纪元限制，遇到不支持的重置会报告缺项。依赖源触发语义时请走带域的路径。检查导入报告 `gaps`，第 32 组超出核心范围，导入时报告该 HitDef 所在的文件与行号，不能截断、取模或自动合并组。

[仓库自制源样例](../tests/fixtures/combat-import/owned-c.cns) 的两个 HitDef 之间有两帧执行重置。命中时扣 11、13，首段防住时第二段仍在防御硬直中，两段各削 1。使重置条件恒为假或让两段共用同一组，都只能结算第一段。这些数字只用于验证机制。飞行道具、投技和独立对象的目标记录另有规则。

## 存档与回放兼容

分段历史保存在被打的一方，按攻击方本次发动帧匹配。换边或转身不清空记录，新发动帧不继承旧记录。命中停顿和回滚都带上已结算段号。默认旧模式不写新字段，原 `BattleCheckpoint` 的版本、字节与摘要不变。

分段攻击首次实际结算后，`SettledContactSegments` 的低 31 位记录已命中或防御的段，`LastHitContactGroups` 只记录已命中的组，最高位表示整体组 0。快照的 `Format` 在原值上按接收方席位分别加 20 和 40，两席同时有记录则加 60。这样恢复时能核对缺失字段。基础 `StateVersion` 仍为 30。带新字段的快照需要新版读写器，离线 v29 编码器会拒绝不能表示的有效段记录。双方和回放必须使用相同构建与角色配置，迁移后的配置不要拿来回放原先的旧比赛。

## 重现实验

在仓库根目录运行以下命令。第一条使用 .NET 8，第二条使用 Python 3.11 及以上。

```sh
dotnet test tests/BattleCore.Tests -c Release --filter 'FullyQualifiedName~ContactGroup|FullyQualifiedName~ContactSegmentCheckpoint'
PYTHONPATH=tools/MugenImporter python3 -m unittest discover -s tools/MugenImporter/tests -p test_contact_group_contract.py -v
```

[战斗测试](../tests/BattleCore.Tests/ContactGroupContractTests.cs) 逐帧经 `RoundInputBuffer.Sample` 和 `MatchSession.Advance` 提交双方方向与按钮，核对镜像席位、取消、重开和再次出招。独立比赛用原输入逐帧回放，并从第一次停顿的 `BattleCheckpoint` 续跑。[导入测试](../tools/MugenImporter/tests/test_contact_group_contract.py) 使用公开样例构造跨帧多框、重置和边界条件，核对各入口输出和缺项报告。

[新作者配置](../tests/BattleCore.Tests/ContactGroupAuthoringTests.cs)、[防御段和命中组](../tests/BattleCore.Tests/HitOnlyContactGroupTests.cs)、[回滚与快照](../tests/BattleCore.Tests/ContactSegmentCheckpointTests.cs) 分别覆盖新旧默认、连续帧去重、镜像、换边和跨执行重放。在安装 Godot 4.7.2 .NET 版的源码目录，还可以运行独立无头场景，成功标志为 `CONTACT_GROUP_PASS`。

```sh
dotnet build NewKOF.csproj -c Debug -p:CustomAfterMicrosoftCommonTargets="$PWD/tools/ContactGroup/Probe.targets"
godot --headless --path . --audio-driver Dummy --quit-after 120 res://tools/ContactGroup/ContactGroupProbe.tscn
```
