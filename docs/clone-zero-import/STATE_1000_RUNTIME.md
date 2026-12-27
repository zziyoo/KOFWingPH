# E5 · State 1000 隐藏运行时

开发历史只继承 E4 `fcd3c28f5d8f5d2018f42b3ab91da32ece9c28b4`。Q2 验收后才冻结[兼容基线与接口差异](STATE_1000_BASELINE.md)。Q2、F8 只读，未移入两条分支的实现。正式数据、场景和脚本未改动，名单保持 `hidden=true`。

## 复现和使用

1. 在仓库根目录执行 `dotnet run --project tools/CloneZero/State1000Red`。这是默认角色的负对照，预期退出码 1。两种输入在 rel13 都进入 260，气量为 0。将 E4 的审计工程通过数计入运行时成功会漏掉这个问题。
2. 在已有原包和 E3 转换环境中运行下列命令。[生成器](../../tools/CloneZero/build_hidden.py)重新读取 9000、5000、9001，核对 1000 的 AIR 时钟、六个 HitDef、攻击框、衰减和 TargetState 条件，再以已验收的路由和结算参数生成本地文件。文件不进正式包。
3. 通过 [LoadHiddenSequence](../../core/BattleCore/Data/FighterDataLoader.HiddenSequence.cs) 显式加载一次。普通 `Load` 不接受隐藏格式。生成物 SHA-256 为 `3c6c44d1cc34edede33fe962924353fd21656554ef15ecf7aaca31c2a5fa9502`。没有原包时，`--offline` 可用受控夹具重新打包，本次两个文件摘要相同。未设置测试环境变量时，测试从仓库夹具组装同一输入，不能替代原包核验。

```powershell
python -B tools/CloneZero/build_hidden.py
$env:NEWKOF_HIDDEN_SEQUENCE = (Resolve-Path build/state1000/Hidden.json).Path
dotnet test tests/BattleCore.Tests --filter 'FullyQualifiedName~HiddenSequenceTests|FullyQualifiedName~HiddenRouteTests'
dotnet test tests/BattleCore.Tests
dotnet test tools/CloneZero/State1000Route
dotnet build NewKOF.sln
```

以下示例在两席都使用隐藏定义，P1 起手。带来弹的完整组局和双席输入见 [HiddenRuntime.cs](../../tests/BattleCore.Tests/HiddenRuntime.cs) 中的 `Joint`。对手用 E3 探针动作发弹，假零只输入方向和轻拳。

```csharp
var zero = FighterDataLoader.LoadHiddenSequence(File.ReadAllText("build/state1000/Hidden.json"));
var sim = new BattleSimulation(new FightRoster(zero, zero), new StageDefinition(-160, 160, 0, 30));
var world = new BattleState(0, [
    FighterState.Create(0, 1500, -70, Facing.Right),
    FighterState.Create(1, 1500, -30, Facing.Left)
], BattleState.CurrentStateVersion);
for (int t = 0; t < 212; ++t)
{
    var keys = t switch
    {
        8 or 9 => InputBits.Down,
        10 or 11 => InputBits.Down | InputBits.Right,
        12 or 13 => InputBits.Right | InputBits.LightPunch,
        _ => InputBits.None
    };
    world = sim.Step(world, new FrameInput(t, keys, InputBits.None)).State;
}
```

## 实际结算

[模拟器](../../core/BattleCore/Simulation/BattleSimulation.StrikeSequence.cs)沿用同一份角色定义。判定按动作时钟和双方碰撞框完成。接触时记录命中 ID，下一拍通过战斗结算产生血气变化和事件。待结算段、目标归属、借库位移、Helper 和弹体随 `BattleState` 保存。原生帧表只供测试比较。没有在 `Step` 外切换模拟器、覆盖血气或保存 E4 的 `Image.Sequence`。

| 联合样本的相对拍 | 双席镜像的期望观测 |
| --- | --- |
| 13 | 236A 进入 1000，起手 +208 气。 |
| 26、28、30、32、34、37 | 登记六次接触，末次登记 1005 时受击方仍用自身 5000，监听器仍在 9000。 |
| 27、29、31、33、35、38 | 依次扣 83、42、21、7、7、7，共 167。受击方 1500 → 1333，双方气量到 1600 和 120。六段全防共扣 58。 |
| 37 → 38 | 先结算第六段并切换目标到攻击方的 1005，此时目标无 Clsn2。随后处理速度 10 的来弹，监听器进入 9001，时钟为 0。 |
| 39、42、58 | 本体拥有唯一一发反向速度 12 的回弹，载荷 111。监听器和回弹分别在 42、58 消失。借库目标未被二次扣血。 |
| 103、107、156、183 | 受击方回到自身状态库并落地，随后弹起、解除目标关联并起身，最后恢复站立。 |

[E3 十二条](state9001-native.json)每条 107 拍。远距命中在 rel45 使发弹者 1000 → 889、气量 0 → 20，假零仍为 208 气。四拍暂停将结算推到 rel49。重复来弹时只有一次回弹，另一发使假零在 rel40 扣 43。非弹攻击不触发监听，另核对迟发、未命中和消亡。两席均检查所有者、定义来源、速度符号、单次生成以及空余队列。

[路由测试](../../tests/BattleCore.Tests/HiddenRouteTests.cs)覆盖 [P1 十八条](state1000-route.json)与 [P2 六条](state1000-joint.json)。6A、26A、36A 保持 260，单独的 23A 进入 400。延迟八拍仍可进 1000，九拍退回 260。215 命中和防御取消分别在 rel56 和 rel44 进入 1000，总气量 333。6A 取消仍走 265、125 气。初次直译镜像时 P2 在 rel6 误选 215，按 P1 已完成的后退位置重新判距后，从 rel3 持后退的对照走 210 再于 rel19 进入 1000，从 rel5 后退才走 215 防御取消。上述取消只验收到入口。623A 和其余三个按钮保留默认 Core 的结果，只验证不会误入隐藏动作。

## 回放与证据

* 对照 [E4 联合样本](state1000-joint.json)逐席执行 212 次真实 `Step`。每席 30 个切点只序列化当拍世界，解码后新建相同配置的模拟器，从切点一直重放到结束。每拍比较输入、事件、接触、接触框和完整状态字节。使用 E3 同构建测试序列化器。隐藏序列状态单独标记为 43，E4 默认仍为 32。未验证跨版本读档、Q2 联编、F8 同时接管或正式客户端入口。
* [十六组动作样本](state1000.json)覆盖双席、双朝向、命中、站防、蹲防和挥空。按 [CSV](state1000.csv) 比较至末帧。借库阶段按原生记录的三位小数核对位置和速度。归还后的弹地和滑行使用 Core 的定点运动，另以整数递推逐拍校验水平位移。对原生三位小数记录的误差界为横向 0.0024、纵向 0.0012。例为 rel155 的 115.289688 对 115.292。恢复重放仍要求字节一致。
* 依照 E4 原生环境准备本地 `build/ik`、探针和原包。运行 `python -B tools/CloneZero/replay_hidden.py --capture $R19T` 时，`$R19T` 指向已固定的 R19T 探针运行目录。省略该参数只复核已采集文件。此次重新采集了两席联合样本、恢复对照、18＋6 路由和 E3 十二条。首次 `miss_p2` 只采到 34 拍，未达到 123 拍，保留失败输出在本地，以同参数单独重采后通过。十二条整体摘要为 `2d76c9062a43201f882fff87f2b400cc8b502e7b49995fe3b583d6077a19bc89`，未覆写历史期望。
* 仅支持已验证的地面距离和组合。双发同招、未验证的反射或投技接管、占用或免疫目标、混合防御、冲突暂停、篡改配置和无效快照继续拒绝。另测了暂停跨生成、KO 截断和回合终止清理。

## 本次回归

| 范围 | 结果 |
| --- | --- |
| BattleCore，原包局部产物 | 4,971 通过，0 跳过，含新增 62 例。离线入口单独复跑 62 例通过。 |
| E4 独立审计工程 | 158 通过，单列。 |
| NewKOF.sln | 构建通过，0 错误、0 警告。 |
| Python 工具 | 15 组共 298 个测试。R19Q 的 `test_real_local_audit_has_zero_visual_and_binding_defects` 有 3 个失败子例，其余通过。 |

R19Q 涉及 `rugal-2002`、`kyo-orochi`、`krizalid` 的既有动作绑定，缺少 `air_guard`、`guard_crouch`、`landing`。沿用 E4 原始文件和原门槛，本分支没有修改这些资产。
