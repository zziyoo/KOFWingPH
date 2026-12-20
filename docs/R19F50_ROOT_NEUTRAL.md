# F50：有真实源码的地面中立状态

以 F48 源码 `35b0523a686028173903f7438af8349ba044b863` 为基点。F49 的角色审计不算本阶段运行凭据：同源旧／新完整对象图仍 0/23；54 个不同根状态报告原生站立适配器遮盖真实状态，80 个非自身 ChangeState→0 控制器分布于 77 个状态。这不是一次可解除的数量。

## 接入合同

- 统一角色域可显式指定 `rootNeutralState`。必须是唯一真实站立终点、S/I/N、无中立指令入口；有作用域的真实源状态不是招式 ID。只有全部连接的攻击确有返回该状态的字面终端，才发布隔离数据。另一个 Standing、未知中立控制器、动画或资源未闭合时，都不发布可玩链接。
- `ChangeAnim` 只接受角色自身存在的 AIR 字面值。受限的 Time、当前 Anim 比较按当前源控制器列表顺序求值；后一控制器看到前一控制器同拍实际改过的动画。省略动画头时出生采用明确绑定的出生 AIR；已转换招式返回时不切换到默认站立图，保留出动作的 AIR 和时相，直到真实控制器换图。必须明确写出中立入场双轴零速；对带非零入口／速度设置或 VelAdd／VelMul 的前驱明确拒绝，不承诺继承未验证的残留源速度；不擅自把 S 轴摩擦、动态 Ctrl、AfterImage、Turn／动态取值或 Alive 分支转换成已经支持。仅无额外副作用、根上下文严格为假的 IsHelper 条件下的 DestroySelf 可记录为不可达而不译。
- 根中立路径复用已有源表达式求值器。在两席的持续全局控制器与 CMD 决策之后，普通动作相位推进当前程序；真实源动作／取消占用当前拍则不运行中立。返回站立时执行源码入口，再允许未来 CMD。普通命中暂停或已经建立的全场冻结不推进；若真实回到中立恰与对手启动 SuperPause 同拍，则保存零执行拍的待入状态和原 AIR，到解冻才执行 Time=0；旧路径、非站立源状态与原生走跳／受击状态不改写。根中立不与配对借库对象域混用。不等于对原版其他根姿态、通用状态图或混合 SuperPause 源控制器的完整移植。
- 当前中立动画的 Clsn2 逐元素实际提供碰撞，空列表不自动补旧框；继承的是上一根动作的 AIR，不继承其攻击框。表现按已验证键投影到原图集，不走默认几何回退。带中立状态的快照有独立能力位、来源指纹和程序／动画／进场帧／回合时钟校验，未选旧人物不输出空字段；恢复不重复执行当前控制器。
- 参考：固定 Ikemen GO `5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0` 的 [StateDef 头](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/bytecode.go#L5430-L5448)、[ChangeAnim](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/bytecode.go#L5988-L6027)、[全局/指令/当前帧相位](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/char.go#L12443-L12472)。没把固定引擎的原始角色画面当作本阶段实测。

## 复现与验收边界

```sh
PYTHONPATH=tools/MugenImporter python -m unittest discover -s tools/MugenImporter/tests -p 'test_r19f50*'
dotnet test tests/BattleCore.Tests --filter 'FullyQualifiedName~R19F50'
```

先在原 F48 上运行新增的真实 CLI 和核心用例，正向明确因该选项不存在而不能生成源产物。原创包真正读取 DEF/CNS/AIR/SFF，未经侧车手改。中立状态为 17 而非 0；`rootNeutralCoverage` 独立记录解析、源程序、依赖、最终链接，`installedInFighter` 仍只记实际可执行招式。双席测试触发 -2 的真实槽与 CMD、近身命中/远距空挥、命中取消到另一动作及实际继承、冻结和逐帧快照恢复。任何未经证明的真实状态都应继续报告缺项。Windows、同源原包新统计、真实特瑞及批量导入不在本阶段云端验收数之内；不动主线、名册、正式包、设置或 PR。

### 云端回执

- F50 核心 13/13，组合核心 383/383；F 系 Python 导入 149/149。包含两席同拍新 SuperPause 导致真实返回的 RED→GREEN、未证明残余源速度与临界快照／配对拒绝。
- 原创整人物入口链接 2 个根动作及 1 个独立根中立程序，实际解码 1 页、11 个 AIR；不以资源解码冒充画面实测。
- Godot 项目的现有构建资产缺失；尝试私有 NuGet 恢复达到 40 秒上限，未完成恢复或表现层真实编译/呈现。Windows／原包均未在本阶段云端执行。
