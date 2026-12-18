# R19-D：通用攻击转换与原生战斗闭环

当前为独立实验分支 `codex/r19-c-real-action`，起点 `236a74e`；main `ee001ba`、PR #2 草稿均保持。本记录随最终复核和累计测试更新；没有正式发布或安装。

## 实现边界

统一 `source_ir` 为源码节/命令/状态/控制器及其 AST 的共同前端，`action_profile` 接受序列化 IR，不再单独重新分节。旧非攻击结果保持；新攻击 lowering 为 `combat_profile.py`。旧整人物转换器仍单独报告整人物缺项，未把有限环境适配冒充整人物兼容。

选定动作生成正式 MoveDefinition/AttackDefinition、AIR 攻击框和完整受击框时间线；可选的有界控制器程序只管理条件、变量和 HitDef 的启用，伤害、防御、硬直、回气、击退、停顿、输入及动作时钟继续使用原 BattleCore。运行时不执行源脚本，不使用 eval，不按人物名或固定状态号分支。

程序支持动态整数表达式、动画/时间/命中/防御/对方受击条件、变量写入与读取、触发器组短路和普通布尔表达式求值顺序、源赋值、StateTypeSet、persistent 0/1 及 ignorehitpause 0/1。停顿中变量可执行而动作时钟不前进，接触年龄冻结，不重复结算伤害。精确整数的 fvar 计数写入有范围门禁，**动态 float 读取/运算尚不支持**。persistent >1、暂停中声音事件重放等明确拒绝。源声音仅在真实控制器执行时播放，保留频道及原 SND 身份。

每席变量/执行记录不可变且独立，招式结束/中断需清理动作所属状态；变量按演员保留，重新创建回合角色时重置。新增源状态使用快照版本 30，旧版本不能携带新状态。没有控制器程序的角色不进入该分配/执行路径。

## 来源与适配

真实授权 `terry.zip` 指纹仍为 `299203338248952735fd33b4951aba84b39580123290abd8ac70387580ff4698`。State 200 的 3/4/5 帧 AIR、伤害 7、地面硬直 9、停顿 11/13、攻击框及命中/防御回气等由真实 CMD/CNS/AIR 自动生成。8 个动作体控制器全部进入转换/验证；空属性 HitDef 为明确的禁用载荷，没有静默删除。

这是真实攻击在**明确隔离环境内的 NewKOF 转换**：人控、新鲜中立入口、普通模式、无 counter/variance/MAX 的只读源变量环境；Helper(40000)/Helper(99999) 读取值作为显式外部常量声明，不计为 Helper 已编译。源码 AI、全局控制器及完整取消入口还没有执行。终端 0 是明确原生站立适配，不能算作重新编译源状态体。对照源环境及公共适配记录在生成报告中。

源 spark/接触声音及空中受击相关字段由显式公共策略转为 NewKOF 既有反馈和空中恢复机制，原字段保留在 IR，报告逐项列出适配；不声称原引擎像素/音色或空中恢复逐帧等价。不会改现有生产人物平衡。缺少的 10,10 与 0,0 动作声音从原 SND 导出到按源哈希命名的隔离目录，逐字节核对后原生导入；不存在即停止，没有默认声音回退。

另外两组[原创源数据](../tests/fixtures/combat-import/owned-a.cns)与[不同结构的数据](../tests/fixtures/combat-import/owned-b.cns)，使用不同状态编号、CMD、AIR 时序、触发器组、变量写法和命中/防御后写入路径。源伤害分别为 29/37，不取自已有手工动作。公共策略只有公共摩擦/恢复/反馈规则；[生成工具](../tools/R19D/generate_acceptance.py)是生成配置的唯一来源。普通攻击显式预输入 11、特殊技仍为 5，未填属性关闭的既有规则不变。

## 验证进度

- 真实 State200 与两组原创攻击通过正式加载器；核心完整战斗矩阵 36/36，覆盖两席、两朝向、命中/防御/空挥、伤害/硬直/回气、停顿不重复伤害、完整结束/恢复控制和动态出招表。
- 首轮完整 Windows Vulkan 实机 18/18：实际键盘事件、三组数据双席/三结果，完整逻辑及精灵时间线、源声音、变量结果与最终体力一致。该轮之后补了快照和反击状态边界修正，须再跑最终轮。
- 初次累计核心 4310/4310、Python 209/209，0 失败/跳过；后续修正的最终累计结果另记，不用这份历史数量替代。
- 原始完整日志、失败用例和 TRX 在 `build/r19def-20261218/`。首轮缺音频被门禁拒绝的日志保留。
- 人工试听、原引擎像素 A/B、手感为 **NOT TESTED**。固定逻辑步长的 Vulkan 行为测试不是 FPS 成绩；性能专项继续暂停。

## 覆盖口径及后续

待最终验证后确认的新攻击为 1 个授权真实源、2 个原创源；原先真实非攻击 1 个作为回归保留。动作成功不能代替整人物覆盖：Terry 实际重新编译的源状态体只有 160/200，其余 256 个不同非负状态体没有完成编译；其中 0 仅为原生终端适配。原创状态 73/819 单列，不混入 Terry 的 258 分母。原生终端为 1 种（0），在不同隔离 profile 中使用。

仍需验证/实现的代表性部分动作根为 100（地面）、600（空中）、205（动态/近身入口）、300（取消/派生）、1000（对象，依赖 1020）；这 5 个候选根只有解析/依赖审计，不计入运行成功。旧整人物路径仍约 2000 缺项，205 组诊断根因、1655 重复、140 上游后果；不是证明只缺 205 个独立机制。

R19-E 尚缺 VelSet/PosAdd 的真实碰撞时序、空中物理与落地分支、MoveHitReset 的重启接触语义，以及 CMD 取消依赖闭包，不能只把动作体编译成功就宣称取消完成。R19-F 只有在 D/E 完整通过后推进；目前 Helper/父子变量/生命周期等尚未转换，不提交占位对象。剩余机制会保持明确错误及可复现测试。

复现：
```powershell
$env:PYTHONPATH='tools/MugenImporter'
$env:NEWKOF_TERRY_AUDIT='<授权源工作区>'
python tools/R19D/generate_acceptance.py --archive "$env:NEWKOF_TERRY_AUDIT/local-mugen/terry.zip" --output <新生成目录>
dotnet run --project tools/CharacterImportValidator -- <新生成目录>/real
dotnet test tests/BattleCore.Tests/BattleCore.Tests.csproj -c Release
python -m unittest discover -s tools/MugenImporter/tests -p 'test_*.py'
dotnet build NewKOF.csproj -c Debug
python -X utf8 tools/R19D/windows_combat_acceptance.py --godot <Godot-Mono-console.exe> --archive "$env:NEWKOF_TERRY_AUDIT/local-mugen/terry.zip" --output <新证据目录>
```
