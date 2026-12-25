# R19-F40：连续全局控制器读取本席有源定义的保持指令

F40 在 F39 上增加一个**有限子集**，不是特瑞完成度提升：每个可执行战斗帧，角色自己的 -2 VarSet/VarAdd 可用唯一、显式不跨停顿缓存的单攻击键保持作为条件。真实生效顺序为：本帧本席输入 → 按源顺序执行全局写入 → CMD 资格 → 动作及对象 → 激活时捕获 HitDef → 真实碰撞结算。没有设置额外预输入帧数，没有将一次样本回放成若干帧。未使用源全局控制器的正式角色不走新路径。

## 为什么不能把一般的 command 读成按键电平

参考 [Ikemen GO 固定版本：根命令更新](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/char.go#L13861-L13947)、[控制器前采样](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/char.go#L14003-L14023)、[-2 在 -1 前](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/char.go#L12451-L12470)、[命令生命周期](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/input.go#L2543-L2559) 和[字段读取](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/compiler.go#L8691-L8712)。根的 command 查询的是实际缓冲剩余值，不是硬件电平。固定源码探针 20/20：两个席位分别按、保持、释放，验证两类冻结结束；对照使用同样按键并开启原版缓冲时，松键后第一拍确实仍可得到真。此探针以确定输入代替 OS，不是原版整场实战。

- 只认 DEF 指定的 CMD 文件内的唯一名字、无歧义同键映射、单一 `/$x`、`/$y`、`/$a` 或 `/$b`，time 与 buffer.time 都为 1（后者可由明确的源 Defaults 提供）。**命令自身必须显式写 buffer.hitpause=0 且 buffer.pauseend=0**。默认原版开启，缺省绝不猜成关闭。条件求值可以与已有有界条件组合；不增加新的动作路由。忽略 hitpause 的写入、值表达式、创建条件及 -1 条件中的此新操作都不授权。方向、释放、连段、歧义与缓冲型命令仍需其各自时钟。
- 编译器复用胜利选项已有的唯一 CMD 解析，并在依赖图记录精确 CMD 定义行、消费控制器、来源摘要及 pre-CMD 相位；原有赛后专用 Hold 域未放宽。核心使用 FrameInput 的所属席，不拿根动作识别历史或独立对象上次输入代替。
- 没有新持久状态；旧指纹和快照形状不变。新配置携带 rootheld 操作，不承诺旧核心前向可读。旧导入器对同一结构红测于 `unsupported global runtime expression symbol/command`；将新生成配置交给原 F39 核心，稳定拒绝 `rootheld/C`（最初红测使用重拳，此后完整实战夹具用轻脚，避免混入正常重拳连击）。

## 实际验证（原创，不是特瑞）

源夹具单独声明焦点指令、-2 顺序先写 5，按住则覆为 6。运行中对象的局部槽先为 4、HitDef 后写成 8：真实对象伤害 13+4+5=22 或 13+4+6=23。仅对手按住仍是 22，打防 4，空挥 0。另一核心测试由这个通用运算当拍直接放行本席拳脚，另一席相同拳脚仍被自身命令条件拦住；停顿中按后释放不在恢复时补发。训练正式角色没有套用这套原创规则。

| 层级 | 云端结果 |
|---|---|
| 统一入口解析／局部生成／依赖闭合／最终链接 | 各 4 根动作、10 对象状态，7 张对象图；不是 7 个新角色 |
| 核心实际运行 | 4 根动作、10 个对象状态；36/36 战斗、8/8 跨回合真 KO；中途恢复逐字节分别 3276/3276 与 284/284 帧 |
| 云端 Godot 4.7.2 Mono | headless 12/12；两席对象实扣各 22 → 23，确认加载原图集，无几何替代。编辑器 import 仍记录既有 file_access_memory seek 诊断，场景无脚本错误；不是 Windows/Vulkan 或像素验收 |
| 同环境全量 | F39：核心 4557/4657，Python 331/379；本轮：4565/4665、333/381。两版同样 100 个缺历史生成资料的核心失败；Python 同样 47 项私有夹具跳过与 1 项 Linux 文件 URI 断言失败。对象专项 250/250；不能写成全绿 |
| Windows／真实 Terry | 此云端回执未访问 Windows 或原包，不以别的设备的历史结果收功 |

## 未闭合证据与下一步

[同源历史 F37](R19F37_ALL_OBJECT_GRAPHS.md) 解析 258 个状态，187 是一个局部程序，完整图 0/23；这是先前同源基线，不是本轮云端重跑。已确认的源范围不能直接扩大为新增加的可运行对象：

1. [State 300 的双席原生记录](R19F_TERRY300_NATIVE_EVIDENCE.md)说明：在忙碌角色换边时，99999 对象 F25 写 3，根在 F26 的入口才读到；若根仍面朝旧向，直接 CMD 分支还能先进入。独立对象的读写时相、朝向和缓冲绝不能用这里的根保持替代。另一个 40000 对象提供动态停顿操作数，原版上槽值与停顿结果须分别验证。F37 图 9、23 仍有保护、变量、输入及资源依赖。
2. F37 图 2（1020）同时需要 NotHitBy、TargetState、MoveHit/MoveGuarded 与 NumTarget。NewKOF 的 ResolveObjectContacts 已逐实例检查有效载荷、已消费接触组、目标可被打、免疫、攻受框交叠、格挡。**接触回执不是源 Target 列表。** 固定源码 [增加/继承目标](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/char.go#L12068-L12099)、[目标状态/丢弃](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/char.go#L8759-L8843) 使用具体当事者 ID、当前目标集合和条件；某些 Helper 另按 inheritJuggle 更新根/父。防御、反制、多对象、毁灭/换态要分别证明。F40 不改变既有接触组，也不把“对席”伪装成“所持目标”。
3. 优先按同一授权原包、DEF 和原策略逐源分类（命令缓冲、对象资格、目标取得/丢失），再接最早可验证的具体依赖。不从其他位置寻找或公开原包。不修改 main、正式包、名册、设置、性能任务。

## 复跑

```sh
export PYTHONPATH=tools/MugenImporter
python tools/R19F/reference_f40_global_cmd.py tools/R19F/reference_winner_branch_lifetime.py "$REF" --go "$GO"
python -m unittest discover -s tools/MugenImporter/tests -p 'test_r19f40*.py'
dotnet test tests/BattleCore.Tests -c Release --filter FullyQualifiedName~R19F40
python tools/R19F/runtime_acceptance.py --phase-exit --full-combat --object-hitdef --root-cmd --out "$E/f40"
dotnet run --project tools/R19F/RuntimeReplay -c Release -- "$E/f40/generated" --full-combat
dotnet build NewKOF.csproj
python tools/R19F/cloud_runtime_presentation.py --object-hitdef --root-cmd --godot "$GODOT_MONO" --out "$E/godot"
python tools/R19F/acceptance_suite.py --baseline "$F39" --out "$E/comparison"
```
