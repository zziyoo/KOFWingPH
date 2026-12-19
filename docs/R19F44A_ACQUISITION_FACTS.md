# R19-F44-A：接受接触的目标取得事实（生命周期未完成）

F44-A 限定成果：在实验记录模式中保存真实结算已接受的取得事实。**没有实现可供控制器使用的当前 Target 集合，F44-C/D 未完成，整个 F44 未验收。**

## 保留基线与测试

沿用 F43 `e25c89e0437d574243115dfc54c32f26f0ebfaf9`，tree `70efde439d4ca25a7f580d62f8fd6987d6ebf959`。原独立工作区 `build/isolated/r19-f44`、8 项 RED 及停止文档均保留；本轮开始前另存到 `build/validation/f44-continuation/original/`，含 SHA-256 清单。比较器逐字节核对原 RED 文件和停止文档未变。

原 8 项在检查 `SourceTargets` 前已执行完整 40 帧 BattleCore：命中和零削血防御各 1 次真实结算、7 次原始重叠候选；空挥和无敌拒绝均无候选和结算。伤害、受击/防御状态和逐帧恢复断言已执行。它们不是被共同的配置门禁挡住。原断言没有删除、减弱或跳过，仍在“尚无当前 Target 域”处失败。

新写的 F44-A 18 项首次运行全部在“取得事实尚未捕获”处失败，均通过各自真实结算前提。随后实现，扩大至 35 项。所有正向登记只来自 `BattleSimulation.Step`，没有手工注入记录；检查点篡改仅用于负例拒绝测试。

## 实现合同与调用链

`BattleSimulation(..., recordTargetAcquisitions: true)` 显式启用，缺省 `false`。没有在产品配置、导入器或正式对局入口开启，没有添加 NumTarget、TargetState、Target 重定向或其他生命周期消费者。

- 根→根：`StepCore → ApplyCombatSettlement → ResolveSettlement`。只有真正接受的 `CombatSettlement` 才生成事实，使用被选中的 ContactGroup、ContactEpoch 和 HitDef 控制器位置。几何候选不直接登记。
- 对象→根：`ResolveObjectContacts` 在实际攻受框、资格、去重及 `ResolveAttack` 接受之后登记，取得者为该对象实例。
- 根→对象：同一函数先经过 NotHitBy、载荷与入射账本检查，在实际接受的对象接触处登记。受保护对象不因另一条根→根结算而被误登记。
- `CaptureRootAcquisitions → Step` 外层提交：合并本拍接受事实与旧归档，检查后放入 `BattleState.TargetAcquisitions`。暂停、终局冻结等提前返回路径也经过同一外层，保留已有事实。

依据是**接受接触**，不检查最终伤害是否大于零。反制、投技、飞行道具、对象→对象及未受证的命中覆盖路径不在此限定登记范围。

身份字段包括双方席位、实例 ID、实例出生帧、攻击发动帧、对象攻击相位、本拍 ContactGroup/ContactEpoch、载荷控制器位置及 MoveId。根实例 ID 为 0；正数为真实对象实例 ID，源 Helper ID 不替代实例 ID。相同攻击/目标事实去重；新攻击实例、多段与 MoveHitReset 纪元分别保留。父子或同席根不会自动取得另一实例的目标。

这是**历史事实归档**：恢复自由行动、攻击结束或对象退役后，事实仍然记录曾经发生的接触。它不持有对象引用、不提供实时查找，也不声明事实中的目标仍有效。对象消失后的数值身份不会被解引用或自动指向重建对象。每回合新建 BattleState 开始新的归档；不把归档寿命当作源 Target 寿命。

归档最多 16384 项，超限明确失败，不按固定帧数清空、丢弃最老记录或静默截断。已开启的晚期检查点不能在关闭模式下继续；开启模式也拒绝从缺少归档的晚期旧检查点中途启动，以免遗漏早先接触。

## 检查点与兼容

取得事实是可选的独立检查点域，格式包络增加 10000；原 StateVersion、对象/表现域和两个命令采样掩码仍按原规则验证。关闭模式不输出该域，旧检查点格式不变。恢复同时验证包络、完整字段、时序、席位及重复身份；缺域、伪造包络、未来帧、跨错席和重复记录均拒绝。

实际恢复比较：根四场景双席逐拍恢复 **320 帧**；父子对象双席各从 35 个切点续跑到末帧，共 **1260 帧**。合计 **1580 帧**取得事实与战斗状态一致，含登记前后、重复接触、对象退役前后；逐帧比较检查点字节、接触候选、对象接触、战斗事件及新取得事实。另有双席 80 帧开/关模式对照：除显式归档和包络外，旧状态及回执完全相同。

**源语义释放及当前有效 Target 的一致帧数仍为 0。** 不能把归档在对象退役后保留的事实称为一个仍有效的目标。

## F44-B 的证据与 F44-C 的边界

见 [固定参考微测与状态转换表](R19F44B_TARGET_LIFECYCLE_EVIDENCE.md)。76/76 为哈希固定的 Go 方法/相位片段微测，原版整局 0；没有执行原版完整 common 状态脚本，也没有用主机桩替它计算恢复时长。

已定位的实际缺口是：参考默认受击分支会请求实际状态库中的 5000/150 等状态，而现有独立对象计划只接纳 I/A 执行态，入射结算不进入可恢复的 H 状态图。KeepState、HitOverride、反制、根/Helper KO 又有不同条件。没有可用源状态库及出口证明时，不能从 HP、HitStop、寿命或一个合成定时器推出释放。本轮没有增补空受击状态、统一根状态机或推测的清理规则。

F44-C 下一项仍是证明并绑定对象的受击状态归属/状态库、恢复出口及特殊结果策略，再提供独立的活关系管理；不是继续扩充本归档。F44-D 原 8 项及其余释放矩阵保持未完成。本轮不推进 F45。

## 本轮实跑

| 验证 | 结果 |
|---|---|
| F44-A 新增专项 | 35/35 通过 |
| 原 F44 完整生命周期 RED | 原样 8/8 失败，均仍缺 SourceTargets |
| F43 | 15/15 通过 |
| E4 接触/MoveHitReset | 10/10 通过 |
| F 系历史专项（不含 F44） | 302/302 通过，内含 F43，不重复累加 |
| 工作区 BattleCore 全量（含未提交原 RED） | 4652 通过 / 108 失败 / 0 跳过 / 4760 执行 |
| Python 导入器全量 | 342 通过 / 47 既有跳过 / 0 失败 / 389 发现 |
| 固定参考微测 | 76/76；原版整局 0 |

比较原 F43 基线的全部 4717 项及上轮 8 项 RED：结果名称、错误和堆栈逐项一致，新增 35 项全过。47 项 Python 跳过未增减；没有删除用例、降低历史断言或新增跳过。没有新增 Windows/Vulkan 实测，没有读取私有角色素材，main、正式包、设置与隐藏名册未改，性能专项暂停。

原 RED 测试与停止记录保留为工作区未提交文件，未混入本次 A 提交；上述工作区全量明确包含它们，不能用提交时的文件选择掩盖失败。F44-A 独立提交应在标题和 PR 中注明“生命周期未完成”，不能标记整个 F44 通过。

证据目录 `build/validation/f44-continuation/`：首轮 RED、F44-A、原 RED、F43/E4/F 历史专项和全量 TRX、Python 日志、参考 JSON、`comparison.json`。上轮证据仍在 `build/validation/f44/`。

```powershell
dotnet test tests/BattleCore.Tests -c Release --filter FullyQualifiedName~R19F44
dotnet test tests/BattleCore.Tests -c Release --filter FullyQualifiedName~R19F43
dotnet test tests/BattleCore.Tests -c Release --filter FullyQualifiedName~R19E4
dotnet test tests/BattleCore.Tests -c Release --filter 'FullyQualifiedName~R19F&FullyQualifiedName!~R19F44'
dotnet test tests/BattleCore.Tests -c Release
$env:PYTHONPATH='tools/MugenImporter'
python -m unittest discover -s tools/MugenImporter/tests
python tools/R19F/reference_f44_targets.py build/reference/f44 --go build/reference/f44/toolchain/go/bin/go.exe --out build/validation/f44-continuation/reference-targets.json
python build/validation/f44-continuation/compare_results.py
```
