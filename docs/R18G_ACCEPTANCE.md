# R18-G 功能验收补齐

基线 `23a79d0`，独立分支 `codex/r18-g-acceptance`，不包含 R18-P2。main 未合并，正式安装目录及玩家设置未覆盖。独立候选替换旧 R18-F 候选，保留正式稳定版本。

## 实际修正

挑衅已有真实第 33 tick 控制权恢复，而出招表将完整 53 帧动画作为收招显示。本轮由 `MoveFrameData` 从同一个 `ControlReturnsAt` 推导收招：现在显示 33，仍保留动作/动画总长 53，不改变战斗状态机或角色 JSON。原 R18-F 该行的旧显示断言相应修正，并补充保留 53 帧总长的断言；其余原测试保留。三模式新增用例同时核对动态出招表和正式加载器。

Windows 验收入口新增 `--source-project` / `--vulkan`，可验证当前源码而不复制或覆盖安装包。首次运行因 Python 按 GBK 读取 Godot UTF-8 日志失败；修复三处日志读取编码后重新完整运行。失败日志保留，没有将解析失败当作通过。

真实动作导入实测还发现研究 HUD 未处理 START，会在显示空字符串时抛异常。补齐 START 与未知输入的安全显示；双席各完整执行 53 帧挑衅，新增 Vulkan 回归 **2/2**，无引擎错误。该修正只影响输入文字显示。

## 本轮实跑

- BattleCore Release：**4252/4252**，0 失败、0 跳过；不是沿用旧 4249。保留既有 CS8600/xUnit2029 编译警告。
- 当前源码 Windows Vulkan Forward+：RB2/练习 19、暂停四页出招表与冻结 1、既有 Dunk 12，全部通过；三模式/双席/强弱/41236、426、错误 26 矩阵 **36/36**，研究 HUD 双席挑衅 **2/2**。合计 **70/70**。固定步长用于行为验证，不作为 FPS 成绩。
- 三色超杀闪光与整包资源门禁通过；既有 R18-F 候选仍为 1284 项 PCK 条目、7 个角色配置。资源门禁负例 **10/10**。该候选是旧 R18-F 导出，不声称已含本轮显示修正。
- 核心、图形构建和原始日志位于 `build/r19bc-20261218/`；Godot Debug 构建 0 错误、0 警告。

## 最新候选

`build/windows-r18g-candidate/NewKOF.exe` 为源码 `0d167af` 的独立 Windows x64 Release 候选，仅包含 R18-F/G。首次导出保存完成后进程未退出，保留原日志并终止该任务进程；同一暂存目录显式 `--quit` 重导出，退出 0。导出脚本也补上 `--quit`，未复制新的一整套目录。

对这次导出重新执行安装前资源门禁：**1290 项 PCK 条目、7 个角色配置**，全部条目校验和、引用、三色超杀闪光、授权音效/字体/纹理/动画/地图以及源码配置和 ExportRelease 程序集一致性通过。既有原生 AIR5060 缺省继续 AIR5050 的三条约定仍明确列在报告，不伪称源动画存在。导入阶段出现既有重复 UID 警告；未当作资源缺失忽略，最终 PCK 门禁及实际启动均通过。候选包另跑双席 Vulkan 挑衅 **2/2**，无错误。上述 70 项为源码验证，未伪称整个矩阵又在导出包上重跑。

[候选指纹](r18g/candidate.json)包含 EXE、PCK、游戏与核心 DLL 的 SHA-256；原始资源报告和导出日志在候选目录。旧 R18-F 候选仅在指纹确认后移除 EXE/PCK（约 265 MiB），保留必要证据及运行库缓存；没有递归清缓存。正式稳定包四项指纹与轮前一致，未安装候选。

## Stage32 原八项跳过

这些文件在隔离目录中缺失，但原工作区仍有原始证据；将 `NEWKOF_TERRY_AUDIT` 显式指向原授权根目录后，**13/13 审计全部通过，0 跳过**。审计复核原始踪迹的完成标记、元数据与 SHA，不是本轮重新采集 IKEMEN。

| 原跳过项 | 原原因 | 本轮证据 / 结果 |
|---|---|---|
| 强指令写入、递减和过期 | 隔离目录无扩展 Helper 踪迹 | `stage32-native-helper-probe-r1`，通过 |
| 持续按住强指令降至零 | 同上 | 同目录 held， 通过 |
| 弱强 Helper 独立 | 同上 | 同目录 weak-only，通过 |
| 过期后重写强指令 | 同上 | 同目录 expiry，通过 |
| hitpause 中 Helper 递减与根命令保留 | 同上 | 同目录 hitpause，通过 |
| 延迟接触保留先前 HitDef | 无原 late-contact 文件 | `stage32-native-latch-contact-r1`，通过 |
| 同帧轻重按键竞争 | 无 competition-xy 文件 | `stage32-native-competition-r1`，通过 |
| 晚出 310 无法反转强升龙 | 无 reversal-miss 文件 | `stage32-native-reversal-miss-probe-r1` 两组，通过 |

原历史像素/KO 图形报告仍为历史材料，未冒充本轮人工验收。

## 未测试与性能

人工试听、像素级原引擎 A/B、操作手感均为 **NOT TESTED**。音频调用和资源完整性不等于人工试听。R18-P3 暂停，没有重跑大规模性能矩阵，也没有降低画质、改变 60 Hz 或纳入性能实验。

## 独立合并方案

功能合并范围为 `main 80861b3` → `codex/r18-g-acceptance`（包含 R18-F 与本轮验收修正）。不从 R18-P2 合并，不带导入器实验或私有资源二进制。获得用户明确合并授权后，重新核对 main/目标 HEAD，以指定 head SHA 执行合并；若远端有新提交，先同步并重新验证，不强推。包安装仍是单独动作。

```powershell
$env:NEWKOF_TERRY_AUDIT='<原授权工作区根目录>'
python -m unittest discover -s tools/Stage32Validation -p 'test_*.py' -v
dotnet test tests/BattleCore.Tests/BattleCore.Tests.csproj -c Release
dotnet build NewKOF.csproj -c Debug
python -X utf8 tools/R18F/windows_acceptance.py --source-project . --godot <Godot-Mono-console.exe> --output <新证据目录>
python -X utf8 tools/R18F/windows_426_acceptance.py <Godot-Mono-console.exe> <另一新目录> --vulkan
```
