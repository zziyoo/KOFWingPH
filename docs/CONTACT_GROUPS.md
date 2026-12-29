# 一次出招中哪些攻击框共用一次结算

这里讨论 1 对 1 中角色本体的近身打击对同一对手的结算。要让一招的前、中、后三段任一段先打到就结束这次机会，在角色 JSON 的 `moves[].attacks[]` 中**全部省略 `contactGroup`，或全部写 0**。打空不会占用机会。**命中和被防御都会占用**，即使削血为 0、随后松开防御或硬直结束，后面的框也不会再结算。当前没有“仅命中消耗，防御后允许再打”的开关。

[完整可加载示例](examples/ContactGroupExample.fighter.json) 是测试用的原创三段招式，未登记到名册。输入 `Down → Forward + LightPunch`，朝左时前方向左。三个判定窗分别是生效段的第 0～1、7～8、14～15 帧，均从 0 计且包含端点。初始位置为 ±20 时，首段扣 11，后两段仍能与站立对手相交。初始位置为 ±50 时，首段够不到，第二段扣 17，第三段不再扣血。

## 如何分组

下表每个数对应按时间排列的一段攻击的 `contactGroup`。假设各段依次有机会命中，且没有其他防护、取消或源程序限制。

| 配置 | 可结算的段次（从第 1 段数起） |
| --- | --- |
| `0,0,0` 或 `7,7,7` | 第 1 段。若它打空则第 2 段，前两段都空则第 3 段 |
| `1,2,1` | 第 1、2 段。若第 1 段打空则第 2、3 段，若第 1 段被挡则第 3 段仍被锁住 |
| `1,2,31` | 第 1、2、3 段 |
| `2,1,2,9,8,9` 或 `1,2,1,3,4,3` | 第 1、2、4、5 段。第 3 段与第 1 段共享，第 6 段与第 4 段共享 |
| `0,1,0` | 加载失败。一个招式不能混用整招模式与显式分组 |

正整数 1～31 只表示分组身份。组号可以重复、跳号、倒序。建议手写新招式时按首次出现顺序从 1 连续编号，方便查阅。保留已有来源的编号即可。上表两种六段写法有相同的结算效果，但内部已消费组掩码分别为 `0x183` 和 `0x00F`，不要要求配置摘要或存档字节相同。

`firstActiveFrame` 和 `lastActiveFrame` 控制时段，多个同帧的判定框不保证同帧产生多次伤害。站立、停顿、硬直结束、判定中间的空档均不会刷新分组。自然收招后再次发动、成功取消进入另一招都会产生新的发动帧，重开比赛会初始化接触历史。

## 作者修改与检查

1. 修改原始角色 JSON 的 `moves[i].attacks[j].contactGroup`。同一段覆盖多个判定框时，把它们设为同一组。使用 `damageAfterPriorContact` 或动态伤害的 `useContactDivisor` 时需要正整数的组号，想共享一次时可统一填 1。同一 `retainedHitDef` 身份还须保持分组与载荷一致。
2. 用 [FighterAuthoring.Load](../core/BattleCore/Authoring/FighterAuthoringView.cs) 检查 `Ok` 与 `Diagnostic.FieldPath`，成功后查看 `View.Moves[i].Attacks[j].ContactGroup`。保存原始 JSON，派生视图只供读取。开赛前用 [FighterDataLoader.LoadDocument](../core/BattleCore/Data/FighterDataLoader.cs) 校验，越界、混用 0 与正组都会失败。
3. 在 [BattleStepResult](../core/BattleCore/Simulation/BattleStepResult.cs) 里，`Contacts` 表示几何相交。确认实际结算要看 `Events` 的 `Hit` 或 `Blocked`，并核对 `ContactBoxes` 和生命变化。停顿中重复相交、已锁组相交和被防御但没有削血都应分别观察。

## 原生招式、源程序与旧导入

- **原生招式**按上述分组结算。`moves[].contactResetTicks` 按整招的有效 tick 清除命中、防御等确认信息，影响取消条件。目标保存的已消费分组仍在。
- **带源程序的招式**还受同一接触纪元只结算一次的限制。[源控制器](../core/BattleCore/Combat/SourceControllerProgram.cs) 执行 `MoveHitReset` 会推进纪元。[角色结算](../core/BattleCore/Simulation/BattleSimulation.cs) 同时检查整招内的消费记录。首次命中后，只换到另一个 HitDef、只做重置、重置后继续用同组，都不能再打。重置后，当前有效且尚未消费的组才有下一次机会。首次打空则仍可在当前纪元命中。
- [动作导入](../tools/MugenImporter/mugen_importer/action_profile.py) 或整角色 `compile_character(..., source_domain=...)`（命令行 `--source-domain`）走源程序路径时，[编译器](../tools/MugenImporter/mugen_importer/combat_profile.py) 为每个有效非空 HitDef 控制器分配一个正组。检查 `sourceProgram.attackOwners` 对应的控制器、触发条件及 `attacks` 各窗，不按每帧、每个 Clsn1、HitDef 的 `id` 或动画空档重新分组。相同控制器重复执行复用原组，空 HitDef 可关闭窗口，`MoveHitReset` 本身不分配组。
- [旧常量子集入口](../tools/MugenImporter/mugen_importer/combat.py) 未传 `source_domain` 时保留独立 HitDef 分组，没有上述源程序纪元限制，遇到不支持的重置会报告缺项。依赖源触发语义时请走带域的路径。检查导入报告 `gaps`，第 32 组超出核心范围，应在导入时报告，不能截断、取模或自动合并组。

[仓库自制源样例](../tests/fixtures/combat-import/owned-c.cns) 的两个 HitDef 之间有两帧执行重置。命中时扣 11、13，首段防住时第二段仍在防御硬直中，两段各削 1。使重置条件恒为假或让两段共用同一组，都只能结算第一段。这些数字只用于验证机制。飞行道具、投技和独立对象的目标记录另有规则。

## 重现实验

在仓库根目录运行以下命令。第一条使用 .NET 8，第二条使用 Python 3.11 及以上。

```sh
dotnet test tests/BattleCore.Tests -c Release --filter FullyQualifiedName~ContactGroupContractTests
PYTHONPATH=tools/MugenImporter python3 -m unittest discover -s tools/MugenImporter/tests -p test_contact_group_contract.py -v
```

[战斗测试](../tests/BattleCore.Tests/ContactGroupContractTests.cs) 逐帧经 `RoundInputBuffer.Sample` 和 `MatchSession.Advance` 提交双方方向与按钮，核对镜像席位、取消、重开和再次出招。独立比赛用原输入逐帧回放，并从第一次停顿的 `BattleCheckpoint` 续跑。[导入测试](../tools/MugenImporter/tests/test_contact_group_contract.py) 使用公开样例构造跨帧多框、重置和边界条件，核对各入口输出和缺项报告。
