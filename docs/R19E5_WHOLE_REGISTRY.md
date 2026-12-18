# R19‑E5：整人物入口首次生成多动作隔离配置

本次计数按**不同源状态编号**，不是按控制器、测试用例、座位或渲染帧。源为仓库自有的一个完整测试角色：单个 CMD/CNS、AIR 和角色级域，未提供待转换状态列表。未修改名册、玩家配置或正式包。

| 同源对照 | 解析 | 已生成动作 | 可安装／依赖闭合 | 实际 BattleCore 验收 | Windows Vulkan |
|---|---:|---:|---:|---:|---:|
| 同一自有角色，原整人物入口 | 4 | 3（14 条显式诊断） | 旧报告未证明 | 未实测 | 未实测 |
| 同一自有角色，注册表入口 | 4 | 4 | 4 | 4（双席分别执行） | 本提交未实测 |

旧入口虽生成 73、88、164，却带有未转换源行为，不能把三个输出当作三招通过。新入口生成这些状态和循环移动 77：73 真命中扣 29，88 分别扣 11、13，77 在镜像双席向前移动、放开后退出，164 进入动作、零伤害并恢复站立。四种动作在**同一份角色配置**中竞争四个输入。4 项核心运行测试不是 8 个不同动作；生成报告中的运行数组在编译阶段始终为空。

**真实 Terry 是另一个数据集。** fd6f6d7 历史归档报告的 260 个解析、0 个整人物生成、2000 项诊断，以及此前按动作验证的 5 份配置，不能与上表混为一谈。本提交无权读取原包；附带比较命令，在有来源授权的环境运行后才有真实新基线。同一源上的诊断条数下降也不表示完成同样多的机制；新入口先证明边界再做转换，失败会带来源位置。

## 接口与证据

- `mugen_importer.combat.compile_character(..., source_domain=domain)`；同一 CLI 使用 `--source-domain`。旧调用未传该参数时保留原行为，可复验基线。角色级域只声明入口姿态、原生受控终点和循环观测预算，不能传选择动作列表或虚构外部变量。
- `whole_registry.CAPABILITIES` 为不可变的能力声明：攻击、有限非攻击、循环运动按源头部和动画形状选择。真实适配器负责证明自己支持的控制器、入口与退出，否则返回带原文件和行号的诊断。
- 调度先检查字面状态依赖、原生终点、输入和局部变量；没有确定入口初始化的跨动作变量保守拒绝，不假定为零；原生适配不能掩盖源中已有的另一个动作。不能证实不竞争的相同按键、重复状态或 AIR、未实现的全局逻辑、被覆盖的绑定不会偷偷安装。缺失 DEF 依赖时局部已生成数可保留，但整个角色闭合数为 0。
- 链接时合并每个动作真实生成的指令、动作、选用动画和授权音效，不从正式选手借招。来源、逐状态门禁、链接结果、未解决项在 `import-report.json`。此处的“闭合”仅指**声明的隔离测试域**，不是整人物等价、更不是可发布。
- `tests/fixtures/whole-import/generated` 的 JSON 可完整从公开的原创夹具再生；Python 使用黄金数据比较，C# 加载这**一份** JSON 通过真实输入逐帧走战斗。Windows 测试运行前再生成并比较，避免手写 JSON 替代真正导入。
- 不在适配范围内的任意跨状态取消链、动态全局和 Helper 对象仍是 E3/F 阻塞；未将这些条件折叠成常量。当前能力不构成素材可再发布或兼容整个原人物的声明。

## 复跑

以下命令从仓库根目录运行；输出目录不可已存在。直接使用当前 checkout 和已有缓存，无须安装/导出候选包。

```sh
# 在 Windows PowerShell 把环境变量设为 $env:PYTHONPATH="tools/MugenImporter"
PYTHONPATH=tools/MugenImporter python -m mugen_importer.combat \
  --source tests/fixtures/whole-import/owned.cns --air tests/fixtures/whole-import/owned.air \
  --source-domain tests/fixtures/whole-import/domain.json --policy tests/fixtures/generic-import/policy.json \
  --fighter-id OwnedMulti --visual-id owned-multi --output build/r19e5-owned-new

python tools/R19E/compare_whole_coverage.py --output build/r19e5-owned-new-comparison.json
# 同源、同策略，私有 ZIP 只在已获准的电脑读取，报告不含源正文或贴图：
python tools/R19E/compare_whole_coverage.py --archive local-mugen/terry.zip \
  --def-file Terry-KOF98.def --output build/r19e5-terry-comparison.json

dotnet test tests/BattleCore.Tests/BattleCore.Tests.csproj --filter FullyQualifiedName~R19WholeRegistryTests
# Windows：先构建本 checkout 的 Debug NewKOF.csproj。必须有已授权的测试 atlas/已导入的贴图。
python tools/R19E/windows_whole_acceptance.py --godot <Godot-console.exe> --output build/r19e5-windows-new
```

Windows 脚本单独读取现有测试图集、为本轮新建贴图硬链接和诊断目次；仅复用中立人物表现，测试动作输入、游戏数值、AIR 及攻击配置来自原创源。双席共 18 个真实 Vulkan 场景：单段与双段各测命中／打防／空挥，循环移动测两种保持／释放时机，非攻击测正常结束。逐例保存输入、游戏日志、实测扣血序列、动作时钟与判定，不把这个脚本的存在计入已通过数。它是专项，不替代 R19‑D/C、R18‑F/G 和 426 矩阵。
