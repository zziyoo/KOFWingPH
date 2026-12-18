# R19-C：首个真实非攻击动作闭环

结果为 **1 个真实非攻击动作，在明确测试域内完整转换并运行**；攻击招式 0，完整人物 0。用户已接受先用非攻击动作验证闭环。本轮没有将有限测试域写成整人物兼容，没有修改隐藏名册或正式安装。

## 数据链路及范围

授权 `terry.zip` 的 SHA-256 为 `299203338248952735fd33b4951aba84b39580123290abd8ac70387580ff4698`。从真实 DEF/CMD/CNS/AIR/SND 解析 State 160，而不是手填挑衅时序。生成的 [fighter](../tests/fixtures/real-action/generated/fighter.json)、[binding](../tests/fixtures/real-action/generated/binding.json) 和[源报告](../tests/fixtures/real-action/generated/import-report.json)进入正式加载器和人物编辑器接口；原始私有素材未提交。

`action_profile.py` 复用源码分节、表达式 AST 和资源解析器，建立带源位置及每 tick 执行记录的控制器时间表，再转换成已有 BattleCore 配置。它是独立的有限动作 lowering，不等于整个 `source_ir.py` 已可执行。接口按参数选择状态，不以角色名或特定状态编号分支。

源 AIR 五段持续时间 **5、5、33、6、4**，总长 **53**；真实 CtrlSet 在第 **33** tick 恢复控制；PlaySnd **10,9** 在第 **10** tick、频道 **10** 触发；绘制层 **2**，面向对手；第 **53** tick 回到受控站立。上述数值来自源数据，出招表从生成配置与真实控制权恢复推导。未配置预输入属性，实际窗口为 **0**；普通攻击 11 帧、特殊技 5 帧的现有规则未改。

测试域由 [公共环境声明](../tools/R19C/human-active-round-neutral.json)限定为人控、根对象、活动回合、受控中立站立入口。实际匹配 1 条源入口；另 3 条因明确域条件为假被列出，不默默删除。AI、guard cancel、其他动作及全局控制器不属于此次等价性声明。原报告保留 `wholeCharacterStatus: partial`、`releaseAccepted: false`；运行验收结果另存，不把编译阶段的 pending 标志直接改为正式发布许可。

依赖为源状态 160 与站立终端 0：**1/2 源状态体重新编译**，另 1 个通过明确的原生站立终端适配，限定域依赖闭合 **2/2**。整份源有 **258 个不同非负状态、441 个全局控制器**，并未全部转换；不能将 2/2 当作整人物覆盖率。三个动作体控制器全部映射，未知控制器、未证明条件、非有限 AIR、动态未支持表达式、撤回控制等均导致不完整结果，不能产生可验收动作。

## 资源及运行时

`action_assets.py` 从原 ZIP 和受指纹保护的基础配置重新编译，逐项比较生成结果；核对原 AIR 时序/判定框、manifest、精灵身份/页索引、PNG 与 Godot 导入映射。语音从原 SND 解析并与实际 WAV **逐字节比较**，避免把另一条现存声音误作成功。10,9 的 25354 字节 WAV 哈希为 `2a5e0cb1ee6690873fcc6fe5fcb94c1c055a984b6d0f4724eccce9e2ab5e7a69`。

运行时增加可选的绘制层和按席位隔离的音效频道。同席同频道替换旧播放，另一席与原单次音效保持独立；原有未填写字段的默认路径保留。真实 Vulkan 测试发现研究 HUD 对 START 显示异常，已修复并另入 R18-G 功能分支。

使用独立 fighter 文件和私有 visual 命名空间，不开放角色、不改生产 roster。manifest/贴图使用授权资源硬链接；binding 仅切换隔离 visualId，语音仍指向真实授权资源。测试采用固定逻辑步长验证行为，不能作为性能成绩。

## 本轮实际验证

| 验证 | 实际结果 |
|---|---|
| 最终同步 R18-G（a11dc2d）后重新全跑累计 BattleCore Release | **4266/4266**，0 失败、0 跳过 |
| 全部导入器 Python（含真实源、原有工具与 Stage32） | **204/204**，0 失败、0 跳过 |
| 新增正式加载/编辑器/双席/结束/资源字段核心断言 | **7/7**，包含于累计核心 |
| Windows Vulkan 双席完整动画、双席恢复控制后打断 | **4/4**；实际输入触发、53/33 tick、逐 tick 精灵、绘制层、音频身份/时刻/频道及回站立均核对；双方血量保持 1000，无引擎错误或默认资源回退 |
| Godot 实际音频对象频道语义 | **1/1**，同席替换、另一席保留、原单次播放共存；使用 Dummy 驱动，不是人工试听 |
| 正式 CharacterImportValidator | 1 动作、1 指令、0 缺项，加载器/编辑器有效，退出 0 |
| Godot Debug 构建 | 0 错误、0 警告；核心构建保留既有 CS8600/xUnit2029 警告 |

Astra 独立只读复核发现数值提升、触发器编号空洞、CMD 默认缓冲/映射、顺序按键、入口必要性及资源验证边界；已逐项补充先失败的测试并修正。终端才恢复控制的动作当前不能适配 recovery-only 运行时，明确拒绝；没有为使其通过而硬改正式战斗机制。首次 Vulkan 失败和过早退出音频诊断的泄漏日志保留，最终测试在修正后重跑。

原始 TRX、完整日志、帧记录、参数、截图及失败证据在 `build/r19bc-20261218/`。[公开摘要和指纹](r19c/verification.json)仅保存可复核统计，不包含私有原始脚本或素材。

## 未完成与下一阶段

| 真实动作类别 | 当前状态与首要阻塞 |
|---|---|
| 非攻击挑衅 160 | 限定域完整，已实际运行 |
| 普通攻击 200 | 部分解析；HitDef、VarAdd、StateTypeSet 和命中/防御上下文尚未进入此 lowering |
| 地面位移 100 | 部分解析；VelSet、AssertSpecial、多目标转换及循环/结束语义待映射 |
| 空中攻击 600 | 部分解析；空中物理、落地依赖、变量写入及 HitDef 待映射 |
| 含取消/派生的攻击路线（含 300） | 部分解析；应共同编译 CMD 入口/取消条件、PosAdd、MoveHitReset 与 HitDef，不能只编译一个动作体 |
| 独立对象 1000 → 1020 | 部分解析；Helper、父变量、TargetState、DestroySelf、独立生命周期及动态能量表达式待支持 |

这些是拓展候选的真实源码审计，**没有宣称另外 3～5 类已经运行**。它们目前不能由有限非攻击适配器完整生成；不提交临时占位动作。攻击的命中、防御、空挥及取消一致性仍 **NOT TESTED**，此非攻击动作无这些行为可验收。

整人物旧转换器仍是 **0 招、2000 条缺项**，分为 205 组诊断根因、1655 次重复、140 条上游后果；还剩 15 个触发器解析问题。这些分组不是 205 个已证明独立机制，详情见 [R19-B](R19B_ACCEPTANCE.md)。下一步先统一攻击/变量/状态变化的中间表示与执行语义，再按上述动作依赖闭包扩展；不能把离线解析计为完整导入。

人工试听、像素级原引擎 A/B、手感为 **NOT TESTED**。R18-P3 未采集、未优化、未合入。导入器仍在实验分支，没有覆盖正式包。

## 重现

在仓库根目录设置 `NEWKOF_TERRY_AUDIT` 为持有授权 `local-mugen/terry.zip` 的原工作区。输出必须使用新目录。

```powershell
$env:PYTHONPATH='tools/MugenImporter'
$env:NEWKOF_TERRY_AUDIT='<授权素材根目录>'
python -m mugen_importer.action_profile --archive "$env:NEWKOF_TERRY_AUDIT/local-mugen/terry.zip" --def-file Terry-KOF98.def --baseline-fighter data/characters/terry98-mvp-d-mode1/mode1.fighter.json --baseline-binding data/characters/terry98-mvp-d-mode2/binding.json --profile tools/R19C/human-active-round-neutral.json --entry-state 160 --fighter-id RealTaunt --visual-id terry98-mvp-d-mode2 --output <新生成目录>
dotnet run --project tools/CharacterImportValidator -- <新生成目录>
python -X utf8 tools/R19C/windows_action_acceptance.py --godot <Godot-Mono-console.exe> --archive "$env:NEWKOF_TERRY_AUDIT/local-mugen/terry.zip" --def-file Terry-KOF98.def --generated <新生成目录> --output <新证据目录>
dotnet test tests/BattleCore.Tests/BattleCore.Tests.csproj -c Release
python -m unittest discover -s tools/MugenImporter/tests -p 'test_*.py'
```

## 功能主线同步交付

用户明确授权后，R18-F/G 已经 [PR #1](https://github.com/zziyoo/KOFWingPH/pull/1) 合入 main `ee001bafd5c724ec51ae9dbf76e35cdd35b6a71d`。合并前功能核心重新全跑 4252/4252、0 跳过，远端合并文件树与功能候选源码完全一致。R19 分支已同步这一主线合并；同步前后文件树相同，继续保留独立实验分支，未将导入器或性能实验纳入 main。GitHub Actions 没有本次运行记录，上述成绩来自本轮授权的本地测试。
