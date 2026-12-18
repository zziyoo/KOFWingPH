# R18-G 功能验收补齐

基线 `23a79d0`，独立分支 `codex/r18-g-acceptance`，不包含 R18-P2。main 未合并，正式安装目录及玩家设置未覆盖；未重新导出另一套完整包。

## 实际修正

挑衅已有真实第 33 tick 控制权恢复，而出招表将完整 53 帧动画作为收招显示。本轮由 `MoveFrameData` 从同一个 `ControlReturnsAt` 推导收招：现在显示 33，仍保留动作/动画总长 53，不改变战斗状态机或角色 JSON。原 R18-F 该行的旧显示断言相应修正，并补充保留 53 帧总长的断言；其余原测试保留。三模式新增用例同时核对动态出招表和正式加载器。

Windows 验收入口新增 `--source-project` / `--vulkan`，可验证当前源码而不复制或覆盖安装包。首次运行因 Python 按 GBK 读取 Godot UTF-8 日志失败；修复三处日志读取编码后重新完整运行。失败日志保留，没有将解析失败当作通过。

真实动作导入实测还发现研究 HUD 未处理 START，会在显示空字符串时抛异常。补齐 START 与未知输入的安全显示；双席各完整执行 53 帧挑衅，新增 Vulkan 回归 **2/2**，无引擎错误。该修正只影响输入文字显示。

## 本轮实跑

- BattleCore Release：**4252/4252**，0 失败、0 跳过；不是沿用旧 4249。保留既有 CS8600/xUnit2029 编译警告。
- 当前源码 Windows Vulkan Forward+：RB2/练习 19、暂停四页出招表与冻结 1、既有 Dunk 12，全部通过；三模式/双席/强弱/41236、426、错误 26 矩阵 **36/36**，研究 HUD 双席挑衅 **2/2**。合计 **70/70**。固定步长用于行为验证，不作为 FPS 成绩。
- 三色超杀闪光与整包资源门禁通过；既有 R18-F 候选仍为 1284 项 PCK 条目、7 个角色配置。资源门禁负例 **10/10**。该候选是旧 R18-F 导出，不声称已含本轮显示修正。
- 核心、图形构建和原始日志位于 `build/r19bc-20261218/`；Godot Debug 构建 0 错误、0 警告。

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
