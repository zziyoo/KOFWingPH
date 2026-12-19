# R19-F39：独立攻击对象在 HitDef 激活时取值

**范围。** 这是实验分支的原创数据验收，不是特瑞移植或 Windows/Vulkan 验收。F38 对象的固定伤害与根动作读取对象的动态 HitDef 是两条已经存在的路径。F39 新增第三条：发起攻击的是对象，值由该运行实例按源控制器顺序捕获。基线为 F38 云端补验提交 `5df66a1550c6d219d386e53ee5208b11a193320d`。

## 从源到真正的命中

- 整人物 CLI 在 `mugen_importer/source_objects.py:lower_combat` 保留攻击指令的源顺序。沿用 `object_value` 和已证明变量范围；依赖图显式记当事对象的局部槽及所属席的根槽。每个战斗体独立持有身份、位置、朝向、攻击框、接触组及快照；不按源 Helper 编号挑选一个匹配实例。
- 动态字段限伤害、削血与命中／防御双方各自的停顿，共六项。每个动态字段必须可证为界内整数；字面量保留原静态含义。缺少防御停顿时沿用该源配置原本的命中停顿表达式，不是读取结算时的值。未定根提供者、越界值、歧义 Helper 重定向、重复字段等分别在导入或运行时拒绝。捕获失败的攻击没有攻击框，也不能结算描述符的占位值。
- `BattleSimulation.SourceObjects.PrepareObjectCombat` 在第一个有效攻击框的源时刻、碰撞之前执行当拍的纯局部程序；同帧前面的写入可见，后面的写入不回改载荷。沿用 `SourceControllerProgram.Capture` 和实际 `ResolveAttack`。晚阶段接收已执行状态，只占用一次控制器预算，不再运行一次。每个对象从该席本帧已提交的全局视图读根变量，不借根的动作状态模拟攻击者。
- 重用既有快照中的执行实例、指令位置、激活帧、故障与载荷；没有新增序列化字段。无动态定义的旧数据没有新增指纹字段；旧静态回执另行比对。新对象执行标记需要支持 F39 的读端，不承诺旧程序可读新功能快照。

## 可重现的原创夹具

同一隔离配置从 DEF/CNS/CMD/AIR 经统一入口链接，不后改生成 JSON。对象激活前同拍将自己的槽写为 **4**，HitDef 后同拍写为 **8**；本席已初始化根槽为 **5**。实战伤害为 **13+4+5=22**（不是 26），削血 **4**；命中停顿为攻／受 **4/5**，防御停顿为 **2/6**。另一个根动作的动态 16 伤和普通根攻击 11 伤保持独立。双席命中、打防、空挥，以及三个同源 ID 的不同实例分别打出 **12、7、7**，均通过真实碰撞而不是直接调用算式验证。对象被毁、自己的停顿和接触组仍由原战斗体独立结算。

首次失败不是改阈值：旧导入器在对象 damage 上要求字面量；把新生成配置交给旧运行时，加载器拒绝 `sourceHitDefController`。负例要求完整入口不生成可玩侧车，并保留位置诊断。运行时另测本席根槽未初始化及实例值越界，均不得造成伤害。

```sh
export PYTHONPATH=tools/MugenImporter
python -m unittest discover -s tools/MugenImporter/tests -p 'test_r19f39*.py'
dotnet test tests/BattleCore.Tests -c Release --filter FullyQualifiedName~R19F39
python tools/R19F/runtime_acceptance.py --phase-exit --full-combat --object-hitdef --out "$E/full"
dotnet run --project tools/R19F/RuntimeReplay -c Release -- "$E/full/generated" --full-combat
dotnet build NewKOF.csproj
python tools/R19F/cloud_runtime_presentation.py --object-hitdef --godot "$GODOT_MONO" --out "$E/scene"
python tools/R19F/acceptance_suite.py --baseline "$F38_WORKTREE" --out "$E/regression"
```

## 明确未支持

只处理单一有限攻击状态的一次 HitDef，首次激活与其首个真实 Clsn1 同拍。没有把多状态攻击体、多载荷重置、任意父／其他对象读取、运行时浮点、主动重选目标，或尚未证明的输入／保护规则伪装成已支持。对象拥有自己的受击框，但本阶段没有扩展既有打击资格、目标持有或跨状态追踪。特瑞未在本轮重跑私有原包；[F37 审计](R19F37_ALL_OBJECT_GRAPHS.md) 的 258 个状态、187 的 1 个局部产物、完整对象图 0/23 是历史基线，不能凭原创夹具改写。下一步优先从获授权数据证明 CMD／持续全局提供者和接触资格，再沿完整依赖图增加目标所有权与多状态攻击。未触碰 main、正式包、玩家设置、隐藏名册和性能专项。

## 同环境回归及实际运行回执

| 云端对比 | F38 同机基线 | F39 |
|---|---:|---:|
| BattleCore 通过/执行 | 4553/4653 | 4557/4657 |
| Python 通过/发现 | 329/377 | 331/379 |

不是全绿：两版同样的 100 个历史核心失败（缺少历史生成资料），规范化错误文本一致；同样的 47 个私有夹具跳过、1 个 Linux 文件 URI 断言失败。没有降低阈值。对象专项 242/242，新增核心 4/4（含伪造未到激活点却已执行的保存记录被拒绝）；新增导入 2/2，含 4 个拒绝子情形。E 工具 7/7，F 工具 6/6。F10 与 F23、F25–F27、F29–F33 旧原创回执同基线，F34–F38 原有入口亦复跑。

- 原创：统一转换解析、局部生成、依赖闭合与最终链接均为 4 根动作、7 张对象图（10 对象状态）。独立 MatchSession 真正运行 28/28 战斗、8/8 真 KO，分别中途恢复 2548/2548、284/284 帧逐字节一致；观察到 10 个对象状态、3 个胜利根分支。导入器自身不冒充核心或 Windows 运行。
- Godot 4.7.2.stable.mono.official.ed1daf0bf，SDK 8.0.419，Linux headless：同一候选 assembly，F39 动态配置和 F38 静态配置各 10/10；同一测试站位双方实扣分别 22 和 18，根普通／动态各 11／16。游戏场景实际加载原图集，无几何回退，未验证像素或 Windows/Vulkan。两次编辑器导入均曾记录已知的 file_access_memory.cpp:101 seek 诊断，场景日志未出现该错误；没有把它算作已修复。无实测特瑞或新可玩角色。
