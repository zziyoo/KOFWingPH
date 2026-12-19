# R19-F34：创建者所有的确定性 Explod 域

基线 c1ffc1a。新增独立于 Helper、碰撞体和原生战斗火花的源特效域；现有原生特效管线没有重建。

- 创建、精确创建者所有权、独立实例分配、同 ID 多实例、NumExplod、RemoveExplod，全部在控制器顺序内可见。Helper 的效果不计入根的 NumExplod。显式删除立即影响后续控制器；动画/时限到期在所有控制器之后提交，因此上一拍到龄的效果在下一次控制器读取时仍可见。
- 支持源自身 AIR 的有限正时长周期、LoopStart、动画首周期结束删除、明确正时限、永久存活；绑定 P1/P2、绑定时长、出生面向和位置。创建者退场不隐式删除效果；失去绑定者后保持最后位置。回合结束有独立清理原因。场景节点只读取核心状态。
- 普通/超级暂停使用效果累计年龄与声明额度比较，超级暂停优先；不是 Helper 的余额模型。命中停顿只观察准确创建者，ignorehitpause 决定是否继续。MAX 为宿主硬冻结。暂停不补额度。快照 v41/format12 包含实例、创建位点、创建者、计时、绑定及分配器；旧配置不增加字段。
- 统一入口从源 CNS/AIR 生成控制器、时长和真实图集引用，所有字段均有门禁。动态参数、屏幕坐标、速度/缩放/透明、公共 FX 重定向、负时长 AIR 及动态调色尚未支持；不能静默删除这些字段来提高闭合率。恢复会重新验证真实来源位点和编译参数。

参考固定 Ikemen GO `5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0` 的 [Explod 维护与暂停](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/char.go#L1876-L2155)、[精确创建者选择与立即删除](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/char.go#L7326-L7510)。引用的是固定源码，微测仅执行其函数和受控宿主，不能当作完整参考对局。Elecbyte 旧版与 1.1 的默认 removetime 文档不同，本实现明确采用固定参考的 -2、bindtime=1、效果 ignorehitpause=true；编译产物明写全部参数。

本地验证：新增核心 14 项；与 F31–F33 根/KO 等相关矩阵合计 **46/46**，Python 新专项 **3/3**。原创源码经统一 CLI 生成完整单组件、2 根/3 对象、真实图集；实际 MatchSession 双席完整/打断 **4/4**，恢复 **356/356** 帧，每个完整场景实际创建 2 个根效果和 5 个对象效果。没有补写生成配置。Linux 云端全量、固定参考运行与 Godot 呈现随最终集成复验记录，尚不计作已完成；没有新增 Windows/Vulkan 验收。

复跑：

```sh
python tools/R19F/component_acceptance.py --explods --out "$EVIDENCE/f34"
dotnet run --project tools/R19F/ComponentReplay -c Release -- "$EVIDENCE/f34/generated" --effects
python tools/R19F/reference_f34_explods.py "$PINNED_REFERENCE"
dotnet test tests/BattleCore.Tests -c Release --filter 'FullyQualifiedName~R19F34|FullyQualifiedName~R19F31WinnerRootTests'
```

F35 继续复用同一控制器执行器，而不是为每个胜利对象增加固定寿命。私有参考对象图未在此阶段重算；局部机制通过不代表任何真实图闭合。main、正式包、设置与名册未改。
