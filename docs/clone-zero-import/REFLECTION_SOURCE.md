# E3 原包弹反局部转换

从 `44ee367094913190af5d4a1718c313e1532bcac0` 复现。将 R17 原包解析与 AIR 输入基线 `build_clone_zero.build()`，输出重定向到空闲的临时目录，得到 27 个招式、21 条命令和 0 个 Projectile。解析层已有 9000、5000、9001。E2 的 49 项测试用手写定义隔离了运行时，这一步补上从原包到加载器的路径。

## 复跑

在仓库根目录执行。重新生成需要原包位于 `local-mugen/r17/raw/clone-zero-2000`。普通构建和无原包的 .NET 回归使用仓库中的测试夹具。

```powershell
python tools/CloneZero/build_clone_zero.py --check-reflection-probe
if ($LASTEXITCODE) { throw 'Source or fixture mismatch' }
$env:NEWKOF_REFLECTION_SOURCE = (Resolve-Path build/state9001/ReflectionSource.json).Path
python -m unittest discover -s tools/CloneZero/state9001
dotnet test tests/BattleCore.Tests/BattleCore.Tests.csproj --filter 'FullyQualifiedName~ReflectionSourceTests|FullyQualifiedName~ReflectionHelperTests'
```

`--reflection-probe` 只写入忽略目录中的局部文档。`--check-reflection-probe` 还比对 [脱敏夹具](../../tests/BattleCore.Tests/Fixtures/ReflectionSource.json)。两者均先核对 [原生轨迹](state9001-native.json) 的 gate 和原包摘要，再通过 R17 的 CNS 分节解析器与 AIR 解析器从原始文件重建。源转换不读取轨迹里的数值填充战斗定义。默认构建路径、正式包、可见性及 var(9) 对 Projectile 的限制保持原状。

## 验证范围

* 只投影父状态的 AIR 时间、受击框、无敌期、启动气量和 Helper 创建条件。使用独立测试角色与单键命令，未安装 State 1000 的出招路径、近战或 TargetState。对手和暂停注入沿用 [E2 夹具和采样约定](REFLECTION_RUNTIME.md)。
* 第 8 元素创建固定在本体位置和朝向的 Helper。9000 的 HitBy 与 HitOverride 均限定 AP，框来自 AIR Clsn2。动画结束与父状态第 19 元素重合，监听共 23 拍。受击离开父动作时结束监听。探针没有 ID 9000 的飞行道具，不能据此推断其他 NumProjID 组合。
* 原生事件中同一 Helper 在 rel31 经 5000 进入 9001。转换时核验通用受击态对 Helper 的销毁条件及原生覆盖顺序。Core 在同一拍消耗来弹、进入待发射状态，5000 不占独立模拟帧。9001 在可执行的 Time 0 从本体生成一发，Time 3 自毁。再次接触不重发。
* 回弹使用原始偏移、速度、Clsn1、边界、受击停顿、击飞、重力和气量。按原包公式解析基础值和倍率，通过本体伤害规则锁存普通命中载荷。12 条轨迹只证明普通地面受击、无模式和无计数加成。保留 E2 的 60 拍安全上限，实测消亡由命中或越界决定。没有扩展防御、空中、多段、对消、再反射或额外暂停预算。
* 两席各 6 例、每例 107 拍。首发以 10 接近，回弹以 12 反向飞行且归属于本体，命中扣 111，目标增加 20 气，本体维持 208。另核对第二发穿过、早晚普通攻击、暂停 4 拍、免疫后越界。高低框边界测试属于本地额外检查。
* [对战测试](../../tests/BattleCore.Tests/ReflectionSourceTests.cs) 在 rel27、32、33、36、44、48、56 将状态序列化为 JSON 字节，重新读取、验证快照，重载定义并建立新模拟器。每拍比对后续事件与完整状态字节。序列化限同一构建内的测试，包含私有输入时钟及定点原值，未引入正式存档协议。
