# R18-F 功能收尾验收

本轮从远端 `80861b353eb0a20c9a23e275defeef081b9fec89` 建立 `codex/r18-f-closeout`。开始时本地开发分支为 `4ff3ab7`，仅有一份未跟踪的开场性能交接文档；该分支和文件保持原状。性能分支远端为 `d50d105`。独立 worktree 与正式包分别核对，没有用较旧工作区导出覆盖现装版本。

## 源码、配置与安装状态

现装 `build/windows` 已包含默认/RB2/模式 2，共 **54/53/56** 个 MoveDefinition，以及已安装的 426 别名。本轮找回 `build/astra-windows-vfy-20261217/source` 的对应源码、生成器、测试、名册与表现配置，三份战斗 JSON 与现装包逐对象相等。公开默认 53 招、模式 2 的 55 招、所有旧指令和根规则逐项保持；两套仅增加挑衅与各六个显式半圆别名。RB2 的独立入口、下方向族蓄力、打击绑定及定时还权按原验收源码恢复，CPU 旧两套互为对手的映射保留。

第三模式配置与对应生成器一起提交；不提交原 ZIP、SFF、图集、语音、地图、用户设置或运行包。普通拳脚 11 帧、已确认特殊攻击 5 帧、未填预输入关闭及现有玩家设置保持。四名隐藏预览角色仍为 hidden。详见 [源码/安装审计](r18f/source-and-install-audit.json) 与 [初始四文件指纹](r18f/initial-inventory.json)。

现装包的三色超杀闪光检查通过。原 `windows-rollback` 缺蓝紫/红/金三张纹理的导入资源，不能称为资源完整的稳定回退；其指纹和缺项保留在初始审计。保留现装 `build/windows` 作为上一稳定包，本轮最新候选为 `build/windows-r18f-candidate/NewKOF.exe`。未把性能实验升级为正式版。

## 导出与资源门禁

`tools/export_windows_candidate.ps1` 先要求已授权三张 PNG，执行 Godot 导入/Release 导出，然后调用 `tools/check_windows_package.py`；后者复用 `tools/check_windows_super_sparks.py`，在安装前验证真实 PCK，不按源码目录存在性放行。

本候选 **1284 项 PCK 条目**全部通过校验和，389 个资源引用闭合，7 个角色的名册/人物 ID、表现配置、招式/道具绑定、AIR、帧索引、贴图页和声音/地图等资源均核对。JSON 与对应源码逐字节一致，两份程序集与 ExportRelease Windows x64 构建一致。**509 份同名纹理、音频、字体等有效载荷与现装包逐字节指纹一致**；目录差异仅构建缓存元数据，未以默认特效或素材降级替代。AIR 5060 原素材缺省时沿用已有 SelfAnimExist 合同继续 5050，单独列明，不把它伪报为新资源丢失。

首次空缓存导入在字体阶段非正常退出，候选未放行；复用同版本已授权导入产物后，重新导入和正式导出退出 0，包内校验通过。保留失败日志，未把失败导出当作成功。候选四文件 SHA-256 见 [包内资源和程序集报告](r18f/candidate-resources.json)，资源对照见 [有效载荷比较](r18f/asset-payload-comparison.json)。

## 本次测试

- 最终 BattleCore Release **4249/4249**，0 失败、0 跳过；其中新增 426 核心 78 项，覆盖三模式、双席、强弱、缺方向、错误方向、双踢不回落为单踢。
- 同候选 Windows Vulkan：RB2 出招/练习 **19/19**，四页暂停出招表及暂停冻结 **1/1**，既有 Power Dunk 双席/刹车/特效 **12/12**；426/41236/错误 26 矩阵 **36/36**。合计 **68/68** 功能场景，固定 60 Hz 用于功能验证，不作为 FPS 证据。
- Python：原 MugenImporter 143、R18-B 8、R18-C 10、R18-D 2、R18-F 3、R17 15、资源门禁 10 均通过。Stage31 先有 2 项缺本地历史参考文件错误，指定原工作区已有真实参考后 **8/8**；未伪造文件或放宽检查。Stage32 为 **5 通过、8 既有跳过**，这些跳过仍需原扩展 Helper 时钟/晚期接触等探针，未计为通过。
- Godot ExportRelease 构建 0 错误、0 警告。核心测试编译仍有既有 CS8600、xUnit2029 警告；导入保留 UID 重复警告。

Windows 11、i7-12700H、RTX 3060 Laptop、Godot 4.7.2 Mono、Vulkan Forward+；完整日志、TRX、参数和临时配置在 `build/r18-closeout/`。证据 SHA 与命令见 [验证记录](r18f/validation-runs.json)。

## 尚未完成

不把资源与播放调用验证等同于人工音频设备试听；未做逐像素原引擎 A/B 或人工对战手感验收。Stage32 的 8 个扩展原版探针仍未执行。开场性能未通过，另见独立性能分支；通用导入器仍有明确缺项，另见独立 R19-A 分支。候选保存为可审查导出，原正式目录未被本轮实验覆盖。

复跑入口：

```powershell
python tools/R18F/closeout_audit.py --baseline-ref 80861b353eb0a20c9a23e275defeef081b9fec89 --installed-dir <现装目录> --output <审计.json>
dotnet test tests/BattleCore.Tests/BattleCore.Tests.csproj -c Release
python -m unittest discover -s tools -p test_check_windows_package.py
./tools/export_windows_candidate.ps1 -Godot <Godot-Mono-console.exe> -OutputDirectory <新暂存目录>
python tools/R18F/windows_acceptance.py --package-dir <候选> --output <新证据目录>
python tools/R18F/windows_426_acceptance.py <候选/NewKOF.exe> <新证据目录> --export
```

本轮留档后移除 38 个已验证的旧 EXE/PCK 文件，保留两套可运行包及原始证据，磁盘可用约 8.8 GiB。批量递归目录清理被自动审批拒绝（仅返回 `blocked by policy`），因此运行时与临时 profile 目录保留，未声称已完全清空缓存。删除清单和空间变化见 [保留策略回执](r18f/retention-receipt.json)。
