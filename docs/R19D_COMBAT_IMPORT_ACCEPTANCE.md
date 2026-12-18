# R19-D：通用攻击转换与原生战斗闭环

当前为独立实验分支 `codex/r19-c-real-action`，起点 `236a74e`；main `ee001ba`、PR #2 草稿均保持。本轮达到限定环境内的普通攻击运行里程碑；没有正式发布或安装。实现提交 `ec580d4`，复核修正 `4f9b765`，后续收紧导入门禁不改变已验收的三份运行配置。

## 实现边界

统一 `source_ir` 为源码节/命令/状态/控制器及其 AST 的共同前端，`action_profile` 接受序列化 IR，不再单独重新分节。旧非攻击结果保持；新攻击 lowering 为 `combat_profile.py`。旧整人物转换器仍单独报告整人物缺项，未把有限环境适配冒充整人物兼容。

选定动作生成正式 MoveDefinition/AttackDefinition、AIR 攻击框和完整受击框时间线；可选的有界控制器程序只管理条件、变量和 HitDef 的启用，伤害、防御、硬直、回气、击退、停顿、输入及动作时钟继续使用原 BattleCore。运行时不执行源脚本，不使用 eval，不按人物名或固定状态号分支。

程序支持可证明 int32 范围的动态整数表达式、动画/时间/命中/防御/对方受击条件、变量写入与读取、触发器组短路和普通布尔表达式求值顺序、源赋值、StateTypeSet、persistent 0/1 及 ignorehitpause 0/1。停顿中变量可执行而动作时钟不前进，接触年龄冻结，不重复结算伤害。精确整数的 fvar 计数写入有范围门禁，**动态 float 读取/运算尚不支持**。persistent >1、暂停或终止边界声音事件、反转确认的数字年龄等明确拒绝。movereversed 当前只支持布尔使用，不能把 0/1 标志冒充完整源年龄。源声音仅在真实控制器执行时播放，保留频道及原 SND 身份。

当前限定单一非空 HitDef 载荷，必须证明只执行一次、只在一个动作 tick 执行，或具有强制的未接触条件。多载荷、可能重新发动的 HitDef、暂停中重执行和 MoveHitReset 需要接触 epoch 支持，会报告缺项，不能以原生单接触组静默吞掉后续伤害。

每席变量/执行记录不可变且独立，招式结束/中断需清理动作所属状态；变量按演员保留，重新创建回合角色时重置。新增源状态使用快照版本 30，旧版本不能携带新状态。没有控制器程序的角色不进入该分配/执行路径。

## 来源与适配

真实授权 `terry.zip` 指纹仍为 `299203338248952735fd33b4951aba84b39580123290abd8ac70387580ff4698`。State 200 的 3/4/5 帧 AIR、伤害 7、地面硬直 9、停顿 11/13、攻击框及命中/防御回气等由真实 CMD/CNS/AIR 自动生成。8 个动作体控制器全部进入转换/验证；空属性 HitDef 为明确的禁用载荷，没有静默删除。

这是真实攻击在**明确隔离环境内的 NewKOF 转换**：人控、新鲜中立入口、选定远普通攻击、普通模式、无 counter/variance/MAX 的只读源变量环境；Helper(40000)/Helper(99999) 读取值作为显式外部常量声明，不计为 Helper 已编译。源码 AI、全局控制器、近身/远身入口竞争优先级及完整取消入口还没有执行。终端 0 是明确原生站立适配，不能算作重新编译源状态体。控制流覆盖 2/2 必须与这两个未编译的外部 Helper 取值声明分开报告。对照源环境及公共适配记录在生成报告中。

源 spark/接触声音及空中受击相关字段由显式公共策略转为 NewKOF 既有反馈和空中恢复机制，原字段保留在 IR，报告逐项列出适配；不声称原引擎像素/音色或空中恢复逐帧等价。不会改现有生产人物平衡。缺少的 10,10 与 0,0 动作声音从原 SND 导出到按源哈希命名的隔离目录，逐字节核对后原生导入；不存在即停止，没有默认声音回退。

另外两组[原创源数据](../tests/fixtures/combat-import/owned-a.cns)与[不同结构的数据](../tests/fixtures/combat-import/owned-b.cns)，使用不同状态编号、CMD、AIR 时序、触发器组、变量写法和命中/防御后写入路径。源伤害分别为 29/37，不取自已有手工动作。公共策略只有公共摩擦/恢复/反馈规则；[生成工具](../tools/R19D/generate_acceptance.py)是生成配置的唯一来源。普通攻击显式预输入 11、特殊技仍为 5，未填属性关闭的既有规则不变。

## 最终实际验证

| 验证 | 本轮实跑结果 |
|---|---|
| 累计 BattleCore Release | **4317/4317**，0 失败/跳过；包含既有 R18-F/G、R19-B/C 与新增 51 项 |
| 全部 Python 导入器 | **214/214**，0 失败/跳过；最后增加的导入拒绝门禁与 AIR 改框专项已纳入重跑 |
| 新攻击核心战斗矩阵 | **36/36**，两席 × 两朝向 × 三份源 × 命中/防御/空挥；含伤害、硬直、回气、停顿、完整恢复和出招表 |
| 新攻击 Windows Vulkan 最终轮 | **18/18**，实际键盘事件、完整逻辑/精灵时间线、源声音、变量及最终体力一致 |
| 原 R19-C 非攻击 Vulkan 回归 | **4/4**，双席完整动画和控制恢复后打断 |
| 既有 R18-F/G Vulkan 回归 | **32/32**，RB2/练习 19、暂停四页出招表与冻结 1、Dunk 12 |
| Stage32 原始证据审计 | **13/13**，0 跳过，原踪迹复核而非重新采集 IKEMEN |
| 当前转换重新生成与逐项比较 | 三份 fighter/binding 均与提交配置完全相同 |
| Godot Debug 构建 | 0 错误/0 警告；核心测试保留既有 CS8600/xUnit2029 警告 |

本轮 Windows 合计 **54/54** 行为场景，不能与旧轮的 70 场景混计。426 用例包含于累计核心；旧 Windows 36 项专门矩阵本轮未重跑。未运行 GitHub Actions，不用历史数字或云端成绩替代本机结果。

Astra 独立只读复核发现的函数参数丢弃、算术类型/除数与溢出范围、终止 tick 写入、无效 HitDef 字段、旧实例对方 MoveType 和快照索引问题，均补充失败用例后修正。终止 tick 的变量写入现在在原生结束清理前执行，终止边界音频仍明确拒绝。后续全部累计和实际 Vulkan 重跑通过；最后的纯导入门禁收紧后，三份运行配置重新编译结果不变。复核没有替代任何实跑测试。

复核 Minor 保留：生成器对已在基础 binding 中出现的声音身份不会自行再次读 SND 对比；**实际运行前 `action_assets` 门禁会对每个引用声音逐字节比较原 SND**。若单独只运行生成器，资源仍是待验收状态。当前 State200 两条声音均新导出，已过完整门禁。

原始完整日志、失败用例和 TRX 在 `build/r19def-20261218/`，摘要/指纹见 [verification.json](r19d/verification.json)。首轮缺音频及复核失败日志保留。人工试听、原引擎像素 A/B、手感为 **NOT TESTED**；counter/MAX/variance 模式、完整源空中恢复等超出本轮等价性域。固定逻辑步长 Vulkan 不是 FPS 成绩，性能专项继续暂停。

## 覆盖口径及后续

完整转换并运行的新攻击为 **1 个授权真实源、2 个原创源**；原先真实非攻击 **1 个**回归保留。动作成功不能代替整人物覆盖：Terry 实际重新编译的源状态体只有 160/200，其余 256 个不同非负状态体没有完成编译；其中 0 仅为原生终端适配。原创状态 73/819 单列，不混入 Terry 的 258 分母。总计实际源状态体 4 个（含旧非攻击），原生终端 1 种（0）、共 4 个 profile 使用；外部 Helper 声明仍不是对象/状态体编译。

仍需验证/实现的代表性部分动作根为 100（地面）、600（空中）、205（动态/近身入口）、300（取消/派生）、1000（对象，依赖 1020）；这 5 个候选根只有解析/依赖审计，不计入运行成功。当前源码重新整人物审计仍为 **2000 缺项、205 组诊断根因、1655 重复、140 上游后果、15 个触发器解析问题**；不是证明只缺 205 个独立机制。IR 的静态状态边不涵盖所有隐式物理/全局依赖，不能把空边表当作依赖闭合。

R19-E 尚缺 VelSet/PosAdd 的真实碰撞时序、空中物理与落地分支、MoveHitReset 的重启接触语义，以及 CMD 取消依赖闭包，不能只把动作体编译成功就宣称取消完成。R19-F 只有在 D/E 完整通过后推进；目前 Helper/父子变量/生命周期等尚未转换，不提交占位对象。剩余机制会保持明确错误及可复现测试。

具体真实源拒绝探针与后续实现顺序见 [R19-E/F 剩余项](R19E_F_REMAINING.md)。本轮未新增完整候选包，最新功能候选仍为 `build/windows-r18g-candidate/NewKOF.exe`，不含本导入器；没有安装或覆盖它。

复现：
```powershell
$env:PYTHONPATH='tools/MugenImporter'
$env:NEWKOF_TERRY_AUDIT='<授权源工作区>'
python tools/R19D/generate_acceptance.py --archive "$env:NEWKOF_TERRY_AUDIT/local-mugen/terry.zip" --output <新生成目录>
dotnet run --project tools/CharacterImportValidator -- <新生成目录>/real
dotnet test tests/BattleCore.Tests/BattleCore.Tests.csproj -c Release
python -m unittest discover -s tools/MugenImporter/tests -p 'test_*.py'
dotnet build NewKOF.csproj -c Debug
python -X utf8 tools/R19D/windows_combat_acceptance.py --godot <Godot-Mono-console.exe> --archive "$env:NEWKOF_TERRY_AUDIT/local-mugen/terry.zip" --generated-root <新生成目录> --output <新证据目录>
```
