# R19-A 通用数据导入：第一批可验证实现

这是独立于 R18 功能包和性能分支的数据工具，不修改正式名册、现有两套特瑞配置或 BattleCore 规则。任意 MUGEN 机制的完整兼容仍未完成。输出报告始终保留 `releaseAccepted: false`；成功转换也需要正式加载器、实际素材和战斗行为验收。

基准为主分支 `80861b353eb0a20c9a23e275defeef081b9fec89` 的两套完整特瑞配置（53/55 个 MoveDefinition）、`FighterDataDtos`、`FighterDataLoader`、`FighterAuthoring`、`SpriteBinding` 和 `MoveListBuilder`。旧 `MugenImporter` 已有 AIR/SFF/调色板与逐状态研究工具；`tools/R17/build_profiles.py` 的隐藏角色仍是动作预览，不能作为完整攻击导入成功的证据。新编译器不按角色名或固定 State 编号分派。

## 使用

先使用已有视觉导入器导入有权使用的 SFF/AIR/ACT。通用战斗导入可直接读取同一个授权 ZIP，自动沿 DEF 的 CNS/CMD/ST/STCOMMON/AIR 引用查找成员，不把压缩路径解包到工作区。多个 DEF 必须明确选择；缺少共享 CNS 会报告依赖缺项。

```powershell
$env:PYTHONPATH = 'tools/MugenImporter'
python -m mugen_importer.combat --archive <授权角色.zip> --def-file <角色.def> --policy <公共规则.json> --fighter-id MyFighter --visual-id my-fighter --output build/import-my-fighter
dotnet run --project tools/CharacterImportValidator -c Release -- build/import-my-fighter
```

也可用重复的 `--source <CNS/CMD>` 加 `--air <AIR>`，替代 `--archive`。输出目录必须不存在，工具不会覆盖旧配置。`policy` 显式提供按钮映射、NewKOF 公共移动/碰撞规则，以及来源未定义的摩擦、倒地等攻击适配字段；不从别的招式复制伤害。合成示例在 `tests/fixtures/generic-import/`。真实人物的公共策略要由已确认的项目规则建立，不能把这个合成数值样例当作实战调参。

输出为正式 schema v2 的 `fighter.json`、binding v2 的 `binding.json` 和独立 `import-report.json`。验证器直接调用正式加载器和编辑器接口，生成动态出招表、只读作者视图和 `validation.json`。`isolated-test-roster.json` 仅位于导入目录，包含这一个测试角色，不改正式名单，也不开放四名隐藏角色。画像、图集、声音和表现配置仍须经过授权资源导入及实际接线验证；没有素材不能宣称可视化验收通过。

## 已有自动转换路径

| 来源 | 输出 |
|---|---|
| CMD 方向、同时按钮、普通下蓄力、明确映射的逻辑按钮 | 正式 commands；不剥掉不理解的修饰符。不同源命令的复杂别名图另报缺项 |
| 单组 `ctrl` / `statetype` / `command` 入口 | `allowedFrom`、正式指令与入口；源状态负 `poweradd` 是扣气，`power >=` 只是资格条件，不据此虚构扣气 |
| 有限正时长 AIR、单次 Time/AnimElem 触发 | 起手/有效/收招、动作时钟、按 AIR Clsn1/Clsn2 生成攻击框和完整受击时间线 |
| 常量 HitDef 参数 | 伤害、削血、停顿、硬直、击退、双方回气、独立接触组和地面防御资格 |
| StateDef 水平速度、单次 VelSet/VelAdd/PosAdd | 精确有理数的逐 tick 水平 positionSteps；垂直/自动物理不伪装成地面位移 |
| 已知 walk/jump/yaccel 常量 | 对应 movement 字段；未提供的小跳等公共规则保留显式 policy，不猜测 |
| 明确 StateNo/时间窗/命中或防御确认的输入取消 | 来源招式的 cancels、实际目标与动作时钟；独立派生关闭普通预输入 |
| 招内明确时间点的自动 ChangeState | 独立 isFollowUp 与定时 contactTransition；不新增玩家入口 |
| 单次 PlaySnd、有限 Explod | 原采样身份与资源引用、特效 AIR/位置/层/寿命；跨状态绑定另报缺项 |
| 有限、一次接触、匀速的直接 Projectile | 实体、原 AIR 判定时间线、速度、出生位置、寿命、边界及 `projectile_<typeId>` 贴图绑定；并发上限必须由公共 policy 显式给出。当前要求零发动者暂停、出生帧与实体第 1 帧判定相同、每帧至多一矩形；其余报告缺项 |

普通攻击 NA/NP 明确写 11 帧，特殊攻击 SA/SP 明确写 5 帧，其他招式不填该属性；独立内部派生写 0。运行时仍按项目现有规则处理未填写、null、0 与玩家上限，导入器不增加隐式预输入默认值。

源控制器参数中的常量表达式只允许有界数字、正负号、加减乘除及括号，保留有理数。不会 `eval` 原脚本，也不执行控制器。相同参数换一个角色名或 State 编号仍使用同一转换路径。

## 缺项与发布条件

每个缺项包含文件、节起始行、字段、原表达式或控制器参数以及原因。源依赖与输入字节 SHA-256、DEF、policy 和输出状态均保留。`unroutedStates` 与 `convertedStates[].gaps` 防止把只有部分动作转换成功误报为整个人物完成。

目前仍需补公共机制：变量/Helper 重定向、布尔 OR/复杂表达式、源模式门、任意控制器执行顺序、重复每 tick 控制器、无限或循环状态、复杂空中运动、受击反弹与绑定、来源气力门槛与扣气不同的入口、投技、动态多段伤害、多击/反射道具、出生/第 1 帧不同的实体判定、实体暂停与同时多框、跨状态持续特效等。已有明确字段能转换的部分自动输出；其余完整保留在报告，不要求开发者逐招重抄原始参数，也不把缺项静默替换成近似数值。省略的回气参数依赖原游戏配置，必须显式提供 `lifeToPowerMultipliers`，不能默认为零。

源触发器的重复执行和 persistent 语义参考 [Elecbyte CNS 格式说明](https://www.elecbyte.com/mugendocs/cns.html)，防御旗标参考 [Elecbyte HitDef 教程](https://www.elecbyte.com/mugendocs/tutorial4.html)。当前转换故意只接受已实现的子集；报告无缺项仍不等于原引擎逐帧等价或人物发布验收。

自动化验证入口：

```powershell
$env:PYTHONPATH = 'tools/MugenImporter'
python -m unittest discover -s tools/MugenImporter/tests -p 'test_*.py'
python -m mugen_importer.combat --source tests/fixtures/generic-import/sample.cns --air tests/fixtures/generic-import/sample.air --policy tests/fixtures/generic-import/policy.json --fighter-id ImportedFixture --visual-id imported-fixture --output <新目录>
dotnet run --project tools/CharacterImportValidator -c Release -- <新目录>
dotnet test tests/BattleCore.Tests/BattleCore.Tests.csproj -c Release
```

运行记录单独保存为 `R19A_ACCEPTANCE.md`；性能测试和正式候选包不使用这些实验导入产物。
