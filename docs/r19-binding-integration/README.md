# R19 G2 动画绑定复核

基线为 `5bc102c386b900cfa2777f630bafb5b89cc414d2`，参考本地任务 G 的 `41bcc25e65b180917e2a424a2e04a79d5f2aea6c`。三人的 8 项绑定与 G 的运行配置、测试快照和表现表相符。按同一规则另补克隆零的蹲防与落地。四人保留隐藏预览，特瑞既有配置和通用战斗规则均未改动。

## 五包结论

| 角色 | guard_crouch | air_guard | landing | 显式空帧 | 缺精灵的帧 | 省略 anim 的入口 | 图集页 |
| --- | --- | --- | --- | ---: | ---: | ---: | ---: |
| 卢卡尔 | 151 | 禁用且缺 9999,0 | 47 | 0 | 13 | 77 | 4 |
| 草薙京 | 151 | 152 | 47 | 5 | 29 | 9 | 3 |
| 古力查力度 | 151 | 152 | 47 | 22 | 121 | 35 | 4 |
| 克隆零 | 151 | 禁用且显式空帧 | 47 | 7 | 17 | 53 | 3 |
| 特瑞 | 151 | 152 可作受防反应 | 47 | 4 | 126 | 92 | 8 |

[逐角色清单](gaps.json)中，`explicitBlanks` 和 `missingSprites` 各行依次记录 AIR 动作号、文件内动作块序号、块内帧序号、组号、图号。两个序号均从 0 起算，保留重号块。前者含负精灵键，后者为非负键但同包 SFF 查无记录。时长 −1 表示保持。另列的 `inheritedEntryStates` 统计 DEF 所引用文件中省略动画头的非负 StateDef 定义，保留重复定义。它只说明入口继承，后续控制器可能在首 tick 就改动画。没有把这些状态号当成缺失的 AIR 动作号。

- 四人原来的 `crouch_guard` 与引擎字面查找名不符。现使用 `guard_crouch`，保留站防。四包 StateDef 52 的 anim 均为 47。落地帧长依表序为 2+3、2+2、4、1+1+1+2。
- 卢卡尔与克隆零都有全局 −2 的无条件 NoAirGuard。两包 StateDef 152 均为 C，首个 ChangeAnim 指向 151。空中 154 直接转 50。AIR 122、132、142、152 在卢卡尔均指向不存在的 9999,0，克隆零均写 −1,0。两包都不绑定 air_guard 或 AirBlockstun。克隆零原有普通下蹲占位保持原样。
- 京和古力查力度的 DEF 均缺 stcommon 依赖。按 150、151、152 的 AIR 防御受击序列验证画面。京的 151 和 152 共用 140,3，但 y 分别为 0 和 −50。古力查力度的空防使用 122,0。两人缺少的公共状态文件没有从其他角色补入。
- 特瑞在 −1 和 −2 的 NoAirGuard 均带条件，StateDef 154 使用 152。表中只记录可生成的视觉反应。既有特瑞用 132 表示空防姿态、152 表示防御受击，保持原配置。

## 重导和逐帧结果

按[五包准备器](../r19-e20-c2/matrix.md)核对五份 ZIP 与 DEF 指纹、四包的 190 个成员及特瑞的 41 个成员 CRC。共解码 6,224 条 SFF 记录、1,852 个 AIR 动作块、12,256 帧。22 页图集的 SHA-256 全部吻合，其中四包 14 页对照 R17 资源清单，特瑞 8 页对照已有 legacy 导入。仅在比对古力查力度 manifest 时，将重复动作 7060 的物理行号 5263 还原为旧收据的 5283，图集逐字节核验。

Godot 4.7.2 .NET 无窗口加载新图集，使用生产 MugenSpriteVisual。逐 tick 核对图集页、区域、SFF 轴心、AIR 偏移与翻转、两侧朝向、招式帧调度、末帧保持或循环。G 的 29+31+31 个 clip 共采样 1,692+1,202+1,498 = 4,392 次，克隆零另验 29 个 clip、1,606 次。合计 120 个 clip、5,998 次。脚底检查记录最低非透明像素相对原点的 y 坐标。按表前四人顺序，落地为 0、0、+3、0，蹲防为 0、+5、0、0。京和古力查力度空防为 −45、−64。保留原始偏移。此探针不测实战输入或发布包。

## 历史断言和矩阵

从 `42c8afd87ffaeb474d3d942f07afb7e06a18c997` 原样读取 R19Q 测试。通过单独的构建 targets 引入 R19QCharacterBindingTests，独立于常规回归。

| 历史子例 | 基线通过 | G2 通过 | G2 未满足 |
| --- | ---: | ---: | --- |
| BasicStateClipsFollowEngineLookupNames | 0/4 | 2/4 | 卢卡尔、克隆零均无 air_guard |
| PresentationMapsEveryBasicLogicStateToAnExistingClip | 0/4 | 2/4 | 同两人无 AirBlockstun |

两条旧断言对这两人均要求蹲防兼作空防。原 Python 套件的 10 个独立用例通过，另一个真实四包审计在同两人的 requiredClips 全真断言失败。失败前的像素、尺寸、原文件、来源及已绑定 clip 检查均通过。新增回归逐项验证所有旧必需键，仅允许这两人缺上述空防项，同时核对禁用与空帧或缺精灵的证据。

按[旧矩阵](../r19-e20-c2/matrix.md)分别运行冻结策略和新策略。两组均实测 14 行，标准 5 行 3,109 个缺口，有序 5 行 4,493 个，中立 4 行 2,728 个。全部 incomplete，完整链接、整角运行时验证和发布验收均为 0。冻结策略仅剔除环境字段 manifestSha256、compilerSha256，逐字段与旧收据相等。新策略只改了四个预览角色的 binding.clips，收据另有对应 policySha256 变化，三层统计与所有其他字段相同。

| 模式 | 保留新策略指纹的规范化收据 SHA-256 |
| --- | --- |
| standard | `218276414f63ff8df3546b13f5eb828114d3c71095b7a95a56500db36a589bd0` |
| ordered | `5e97a8d0b04fe9d7b382ba6aa270731d67118ed1d8117017e63ca07ed0dad925` |
| neutral | `beb848a80de3828d42cd7ddb50f1631fa4832bf04b680ab4d1e4b55b6a06eec8` |

## 常规回归

- BattleCore Release 的 TRX 记录 6,173 项全部通过，含 518 项 R19E 和 4 项新增绑定测试。测试使用本地已授权的历史资源与生成配置。
- MugenImporter 按模块分进程执行，160 个模块 710/710，实际运行 ID 的多重集与全量发现一致。旧资源指纹用例使用同版 Git 对象中的 LF 版策略文件。最终空防别名和不支持的 AIR 行反例单独复跑 6/6。
- 其余 23 个 Python 目录共 213 项，207 通过、6 跳过、0 失败，含 R17 的 17/17。按本机固定参考提交 `5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0` 校验所需 Go 源文件，单独补跑身份、入口动画继承、站立、PalFX 四项均通过。合计 Python 921 项通过，2 项仍跳过。一个要求旧版 `aa8792b` 和对应的私有策略与域文件，另一个需要 Windows 目录符号链接权限。上方原版 R19Q 反例单列。
- 从独立临时目录再次完整重导五包并运行 Godot 探针，输出与 gaps.json 逐字段相同。没有使用原包之外的替代精灵。

## 复跑

通用视觉入口沿用原有 ZIP、调色板和成员选择参数，增加 `--reaction-bindings`。它在新目录输出预览 binding.json 与 reaction-report.json。R17 的 build_profiles.py 也调用同一解析器，使用与 import_characters.py 相同的 `--downloads` 参数。它将逐角色报告留在本地 local-mugen/r17/reactions。通用战斗资源导出会拒绝把 AIR 151 作为空防提交。

以下命令在独立工作树根运行。授权目录包含四包原文件名和 terry.zip，Godot 参数指向 .NET 控制台程序。生成物保留在忽略目录。

```powershell
$env:PYTHONPATH = "$PWD/tools/MugenImporter"
python -m unittest discover -s tools/MugenImporter/tests -p test_reaction_bindings.py
python -m unittest discover -s tools/R17
python tools/R17/recheck_bindings.py --downloads $ZipDir --godot $Godot --evidence build/gaps.json
dotnet test tests/BattleCore.Tests -c Release -p:NuGetAudit=false
```
