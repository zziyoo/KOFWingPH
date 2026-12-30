# 单击优先点、场上数量和本体接触组

本文数据对应 `e94c8ed`。接入首招预热、局部模糊后的训练重试、火花和逐帧图像对照见[训练与渲染联测](../../tools/ContactRender/README.md)。

## 结论

同一角色可以先发出显式启用优先点的单击波，再发动分段本体攻击。波碰撞会扣优先点，对人实际命中才会锁住 `HitOnly` 组，防御只消耗本体当前段。反射改变当前归属，原定义、点数余额和剩余寿命继续沿用。计数读取帧初的归属以及同拍已执行的发射槽。

保留[单击优先点的范围](PROJECTILE_SOURCE_PRIORITY.md#审核和运行边界)。导入时仍须逐条审核并选择 `prioritySource = ikemenSingleHit`，配置 `airClsn2`，源 `projpriority` 仅接受 1 到 64 的十进制字面量。数量审核 `countSource = ownerAtFrameStart` 不会自动启用优先点。省略 `sourcePriorityPoints` 的旧配置仍按原等级和耐久运行，发射帧不对撞。动态点数、动态伤害、多次命中和未证明的来源组合仍会拒绝。单条招式内同时带本体框和波时，v3 仍需显式 `HitOrBlock`。详见[接触锁](../CONTACT_GROUPS.md)和[数量条件](PROJECTILE_SOURCE_COUNT.md)。

## 两父复核

| 版本 | 提交 | 相对共同祖先的变更文件数 |
| --- | --- | ---: |
| 共同祖先 | `7e2c0649645a929988cf1d965d4162ea1e84befc` | 0 |
| 接触组、数量和训练帧表 | `68bb1f4501afeac3fe59abea9a4a6279f105f9c5` | 166 |
| 单击优先点 | `17a19af2164c687a5ba039e7ca49f0d13d7f8457` | 16 |

逐项审阅 7 个重叠文件。分别把每一父相对共同祖先的完整补丁应用到另一父的独立索引，两次结果和自动合并树均为 `054fd19889cbf4b47365ce0eda71d926d2d42574`。

| 重叠文件 | 保留的行为 |
| --- | --- |
| `FighterDataDtos.cs`、`FighterDataLoader.cs`、`FighterAuthoringView.cs` | v2、v3 本体默认值和可选的来源 ID、计数、点数分别读写，未配置点数时作者视图省略该字段 |
| `MoveDefinition.cs`、`ProjectileDefinition.cs` | 段号只给本体使用，计数控制器不跨发射阶段，要求单次接触和静态载荷 |
| `BattleSimulation.cs` | 先按本体历史判定接触，显式优先点波在对撞前生成、旧配置在对撞后生成。点数和本体锁分别存储 |
| `combat.py` | 仅已审核的对应控制器能读取优先点，HitDef 组号仍限 1 到 31，溢出时撤销链接并记录源行 |

纯合并之上，正式代码只改了 [TrainingMeterHistory.cs](../../scripts/Game/TrainingMeterHistory.cs)。战斗内核和导入器沿用纯合并树，未增加存档或网络字段。剩余点数仅在新模式下复用 `RemainingClashHits`，空值表示满点。对战和重演需要相同角色定义及兼容构建。

## 出生当帧抵消的漏记

帧表原本只检查帧末仍存在的新实例。两个新波当拍抵消，`NextProjectileId` 已增加，两个实体却均已移除。两席因此显示「起手」。仅按 `ProjectileSpawnMask` 推断也会误报，因为达到上限或数量条件不满足时，发动记录仍可能置位。

修复后仍先查存活实体。在本帧分配过新编号时，也查已提交的碰撞锚点。单击优先点路径的两个编号依次属于 P1、P2，出生帧不能反射，旧模式的对撞只涉及帧初已有实例。只把对应席位本拍真正发射记作「生效」，不虚报有波在场或打到对手。同一组 48 项联测在原帧表上有 6 项失败，分别为出生抵消、反射分支对照和连续补发的两席用例。使用修复版全部通过。Godot 探针也复现了首个误判并验证修复。

## 输入和结算

[新增 18 项 Core 测试](../../tests/BattleCore.Tests/ContactProjectileIntegrationTests.Priority.cs) 使用[上一轮](../CONTACT_PROJECTILE_INTEGRATION.md)的公开夹具，在内存中选择点数和计数。两席从 ±30、各 1000 HP 开始。由 `RoundInputBuffer` 和 `MatchSession` 逐帧执行。下表帧号从 0 起算，数值仅适用于这些测试。

| 场景 | 观察 |
| --- | --- |
| F1 等点相撞 | 生成实例 1 和 2，两个前沿恰好接触。双方抵消，下一编号 3。两席均为生效，无在场波或对人接触标记。仅删点数字段时 F1 保留两枚，F2 才撞 |
| F1 强 3 对弱 1，持续补发 | 强波依次剩 2、1，F3 平点抵消，F4 才能重发。F1 至 F6 共 8 枚。弱方每拍确实发射，强方只在 F1 和 F4 发射 |
| 寿命 2 的胜者 | F2 余 1 帧、2 点，F3 到期仍占帧初名额，F4 新实例满点，F6 消失。退出招式后不再补发 |
| F4 补入反射 | F5 转手后原 3 点波保持 2 点，寿命逐拍递减。F35 双方重发，未反射时旧波胜出剩 1 点。反射后原施放者发出新 3 点波并胜出剩 2 点，新归属方受 `SameId` 限制 |
| F10 补入防御 | F3 对撞后，F10 本体和一枚波原应命中，补入后变为两次防御。F19 本体第二段命中锁组。单波分支末血量从 959 改为 978，双波从 918 改为 975。双波中第二枚在 F11 结算 |
| 组号 `4,7,4` | v3 首段被挡只消耗段 1，后两段均命中，剩 955。v2 缺省规则防御消耗组 4，只再结算组 7，剩 978 |

同拍两强波对一弱波时，沿用[第二父的固定遍历规则](PROJECTILE_SOURCE_PRIORITY.md#审核和运行边界)。P1 两枚强波只首枚减点。交换席位后，P1 单枚弱波耗到零命中时仍会继续处理下一个候选，P2 两枚强波各减一点。两席对人结算顺序和最终血量相同，不能用完全对称的碰撞事件数作为预期。

双席录放用 `DummyRecorder` 根据提交前朝向编码输入，重启后逐帧比对输入、事件、碰撞锚点、接触框、检查点字节和双席帧表。迟到输入用同一个帧表分别替换单帧和较长预测区间，回到输入前的检查点重演至 F39。两种写法读回后都核对当前编码，断点续跑核对阶段、标记及资格。断点之前的连续段长不补算。

[导入门禁](../../tools/MugenImporter/tests/test_priority_contact_integration.py) 运行 12 次真实 CLI。31 个 HitDef 与两个优先点控制器可以共存，第 32 个在源行被拒绝，无残存角色、绑定或链接。第一父单独运行拒绝新优先点策略，第二父单独运行会接受第 32 组。旧策略和只启用计数的输出在三版逐字节相同。新策略两种控制器顺序的输出与第二父逐字节相同。另将两份合法输出原样加载进临时 Core 对局。F5 先 10 号 `Owner` 后 9 号 `SameId` 发两枚，反序只发 9 号，F16 余 1 帧，F17 消失。

## 复跑

在本候选的独立检出目录执行。使用 .NET 8、Python 3.11 以上、Godot 4.7.2 .NET。`GD` 指向 Godot 可执行文件。联合场景只在显式引入 `Probe.targets` 时编译。成功标记为 `PROJECTILE_PRIORITY_CONTACT_PASS`。

```sh
dotnet test tests/BattleCore.Tests -c Release --filter 'FullyQualifiedName~ContactProjectileIntegrationTests|FullyQualifiedName~SourceProjectilePriorityTests'
PYTHONPATH=tools/MugenImporter:tools/MugenImporter/tests:tools/R19E python3 -B -m unittest \
  test_contact_group_contract test_action_combat test_action_profile test_hitdef_lifetime \
  test_hitdefattr test_whole_registry test_contact_projectile_integration test_priority_contact_integration
dotnet build NewKOF.csproj -c Debug -p:CustomAfterMicrosoftCommonTargets="$PWD/tools/ContactGroup/Probe.targets"
"$GD" --headless --path . --import
"$GD" --headless --path . --audio-driver Dummy --quit-after 120 res://tools/ContactGroup/ProjectileContactProbe.tscn
dotnet test tests/BattleCore.Tests -c Release --logger 'trx;LogFileName=core.trx'
```

其余命令见[优先点专项](PROJECTILE_SOURCE_PRIORITY.md#云端验证)和[上一轮训练、历史回放及双检查点](../CONTACT_PROJECTILE_INTEGRATION.md#复跑)。可用以下命令核对纯合并树与差异。负向对照只在临时副本替换帧表，保留全部新门禁，预期出现 6 条 `Active` 与 `Startup` 的差异。

```sh
candidate=e94c8ed0c61b7f5d1c333a8c74b4c7f12e586b9d
merged=$(git merge-tree --write-tree "$candidate^1" "$candidate^2")
git diff --name-only "$merged" "$candidate"
git diff --exit-code "$merged" "$candidate" -- core data scenes tools/MugenImporter/mugen_importer
control=$(mktemp -d)
git archive "$candidate" | tar -x -C "$control"
git show "$merged:scripts/Game/TrainingMeterHistory.cs" > "$control/scripts/Game/TrainingMeterHistory.cs"
dotnet test "$control/tests/BattleCore.Tests" -c Release --filter FullyQualifiedName~ContactProjectileIntegrationTests
```

## 云端结果和边界

- Python 两父原专项 196 项，189 通过，7 项缺少私有输入跳过。联合新增 4 项全通过。
- 使用 Go 1.26.12 核对参考提交的 5 个固定 Git blob 后，离线探针通过 1,000 组，含 972 组配对矩阵和 28 组顺序、几何、停顿及命中次数等场景。这些是隔离的参考方法，未跑完整引擎或真实角色。
- Godot 无头联合场景新增 5 局，加原有 6 局，每局 36 帧无丢步。另有接触配置 4 组、训练控件 88 个观察点、Boot 普通 8 局和 48 次 CLI 导入后的 24 局通过。首次资源导入退出码 0，日志出现既有 `file_access_memory.cpp:101` 定位错误。再次导入无错误，359 份数据文件摘要一致。
- 训练布局 1,858 帧、三模式录放 2,445 帧、272 行观察记录均与第一父相同，1,575 对快照的 CSV 与存档一致。Xvfb 和 llvmpipe 下 54 张原训练控件裁图与第一父逐字节一致。
- N 1,466 帧、N2 7,202 帧、K 9 人 162 局 316,087 帧。七份历史输出与第一父的 Linux 结果逐字节一致。MechanicsRollback 16/16，768 个确认帧、232 个重演帧。
- Core 联合专项 63 项全通过，含 48 项接触组与飞行道具联测和 15 项单击优先点测试。

完整 Core 使用[前轮说明](PROJECTILE_REFLECT_CLASH.md#全量-core-的已知缺口)中的同一套公开测试依赖。第一父沿用已核验的 TRX，第二父及联合版在本轮独立完整执行。

| 版本 | 总数 | 通过 | 失败 | 跳过 |
| --- | ---: | ---: | ---: | ---: |
| 第一父 `68bb1f4` | 7,312 | 7,186 | 100 | 26 |
| 第二父 `17a19af` | 7,135 | 7,009 | 100 | 26 |
| 联合版 | 7,345 | 7,219 | 100 | 26 |

按测试名、结果、失败缺失路径或跳过原因对照，保留同名重复记录。两父共有 7,120 条，合并后共 7,327 条既有记录，全部保持原结果。新增 18 条全通过。完整命令仍返回 1，100 项失败对应相同的 8 个 Terry 历史文件，26 项仍因缺少授权编译输入跳过。没有新增失败或跳过。部分旧用例在资料缺失时提前返回，通过数不能证明这些场景已验证。

本轮只使用公开样例、合成输入和既有历史回放。未导入或实测五份私有原包，声明统计无法确认整招可用。未验证真实网络联机、实体显卡或导出包。
