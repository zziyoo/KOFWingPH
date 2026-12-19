# R19-F41：在 -2 顺序写入中读取有期的源命令按下沿

F40 的保持条件只能证明“本拍仍按住”。本阶段处理另一种常见而不同的语义：**只按一拍就能在松手后继续为真，持续按住却不会刷新**。沿用 DEF 指定 CMD 成员的唯一精确名称和原按钮映射。没有调整游戏设置、普通出招预输入、动作优先级或正式角色数据。

## 新增契约与边界

- 本轮接纳唯一的裸 `x/y/a/b` 单步按下，显式 `time=1`，`buffer.time=1..7`（可以唯一解析自源 Defaults）；该命令必须明确关闭 `buffer.hitpause` 和 `buffer.pauseend`。7 是**本实现的上限**，不是原引擎上限。未知按钮、非身份 Remap、歧义、释放、方向、连段、组合、暂停扩展、动态值及超限一律拒绝，不适用于胜利分支/Input Helper。
- 只允许按键作为本席 -2 VarSet/VarAdd 的条件，沿用源文件行、权限和有序写入。实际按边沿当拍计为第一帧；在窗口内查询不消耗，可供多个先后控制器读取。普通招式对自身输入的消费不影响这个窗口。
- 固定 [Ikemen 引擎根输入采样与暂停](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/char.go#L13861-L13947) → [单步检查／倒数／完成](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/input.go#L2543-L2708)。两个缓冲开关都为零时，根输入即使在命中停顿、普通暂停、超级暂停也仍采样，剩余时间照常扣；一个不获执行资格的 -2 控制器不提前执行也不补发错过的整次命令。已八拍的同键电平并不等于刚按。MAX 是 NewKOF 自身冻结，按同一来源窗口衰减处理，不将其说成参考引擎原生机制。
- 新的源历史仅在当席确实声明此操作时采集，使用每席独立的八个四位原始样本。其按下沿和有界寿命可直接从这些样本推导，不借普通招式的 RecognitionState、缓存决策或上一席的输入。开场采样和战斗行动分开，终局写入关闭并清空此源历史。另一个没有启用该操作的席位不被升级。AI 作弊、设备取得、切换角色时继承上一席历史均不在此证据内。
- 旧检查点格式、字段和状态版本不变。新格式是原域格式加 `100 × 已启用席位掩码`（左 1，右 2，两席 3）；例如原格式 5 两席启用是 305。恢复时验证内层原域版本、格式与在场字段的一致性及与实际计划的匹配；不把已初始化对象计划缺失的历史当成零。旧核心不能读此新域，部署时应同时更新源码和加载器。

## 证据与复跑

- `tools/R19F/reference_f41_global_edge.py` 对固定公开引擎的真实 Step、活跃计数、命令查询值逐拍对照。四个按钮 × 两席 × 七种窗口 × 32 拍，含折返、长按、重复查询、交叠暂停和异步命中停顿；系统设备层用输入序列代替。1792/1792。不是参考引擎整场对局。
- 红测：原 F40 导入器在同一个完整源码包给出阻塞而非产出，原 F40 核心拒绝 `rootedge/C`；混合名册测试还捕获到一个未配置席位被采集的实现差错。没有放宽任何旧断言或原包链接门禁。
- 原创整人物源 → 统一入口 → 战斗。4 根动作／10 对象状态、7 张对象图，产物生成及依赖闭合；核心真正运行 36 组战斗、8 条跨回合 KO。单拍轻脚、第 2 拍已松开、第 3 拍对象读取根槽；两席伤害均从 22 变为 23，仅对手按仍是 22，防御削血 4，空挥 0。对含外部动作消费、重叠冻结、连续两次全局读取及中途恢复分别断言。用例中累计逐字节恢复对照为战斗 3276 帧、KO 284 帧。
- Godot 4.7.2 Mono Linux headless 进行真实场景输入、资源绑定和扣血检查；不代替 Windows/Vulkan 或像素验收。导入器仍有已知的 Godot file_access_memory.seek 诊断，实际场景需独立通过。

```sh
export PYTHONPATH=tools/MugenImporter
python tools/R19F/reference_f41_global_edge.py tools/R19F/reference_winner_branch_lifetime.py "$REF" --go "$GO"
python -m unittest discover -s tools/MugenImporter/tests -p 'test_r19f41*.py'
dotnet test tests/BattleCore.Tests -c Release --filter FullyQualifiedName~R19F41
python tools/R19F/runtime_acceptance.py --phase-exit --full-combat --object-hitdef --root-edge --out "$OUT/owned"
dotnet run --project tools/R19F/RuntimeReplay -c Release -- "$OUT/owned/generated" --full-combat
dotnet build NewKOF.csproj
python tools/R19F/cloud_runtime_presentation.py --object-hitdef --root-edge --godot "$GODOT_MONO" --out "$OUT/scene"
python tools/R19F/acceptance_suite.py --baseline "$F40" --out "$OUT/compare"
```

## 成绩（同一云端环境）

| 验收 | F40 基线 | F41 |
|---|---:|---:|
| BattleCore 全量 | 4565/4665 | 4580/4680 |
| Python 导入器全量 | 333/381 | 335/383 |
| F41 核心／导入专项 | 不适用 | 15/15、2/2 |
| 对象核心专项／R19-E 工具 | 不适用 | 265/265、7/7 |
| Linux Godot 4.7.2 Mono 场景 | 非本轮新成果 | 12/12 |
| Windows／Terry 新实战 | 不沿用 | 未测 |

两版核心相同的 100 个历史角色资料缺失，Python 相同的 47 项私有夹具跳过、1 项 Linux 文件 URI 测试失败；已比较失败身份与标准化报错。整套测试不应标成全绿。

## 私有原包与下一阶段

F40 已授权同源静态结果：258 个状态、一个局部程序、零个完整图（23 图）、最终链接零。根 -2 VarSet/VarAdd 的 11 处直接引用涉及 10 个不同名字；9 个名字不符合单按钮保持形状，1 个缺失或不唯一。此统计**没有**给出九个定义的按钮、边沿或动作序列分布。F41 没有传输原包，也没有在 Windows 或 Terry 上实测，不报告任何 Terry 新闭合数。

下一步优先确认源 CMD 默认／按命令覆盖的 hitpause、pauseend 有效值、版本／角色常量和角色的移动资格怎样影响实际计时；只凭真实源作用域能证明时才转换。另一个有独立真实依据的工作点是 F37 图 2／9 等的 NotHitBy、对象接触后所持目标及取得／丢失规则。无论何者先做，都不能把对象当成根、把对手当现有目标、或将静态报告当实战。
