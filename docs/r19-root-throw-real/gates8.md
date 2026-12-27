# F8 同机回归核验

基线固定为 `ae5f12f0718ee05d8f3e398becb83dd914bf4e8f`。基线使用该机已有的 F7 TRX、导入器逐项结果、两份 C# 构建日志、三份编译矩阵收据与原始对局记录。先用[已发表的 F7 摘要](../r19-root-throw-recovery-bind-schedule/windows.json)核对 Core 测试名及出现次数、Python 测试名及结果、跳过原因。候选使用同一套 24 个已忽略的本地 Terry 配置，按 [F4 清单](../r19-root-throw-contracts/local-profiles.json)核验路径和内容的组合摘要。

## 历史输入与受限结论

- F7 的 136 对普通及读档记录通过严格复核。每流 77,630 拍，检查了读档后双方根、输入、属性门、几何重叠、取得归属及 910 个 NT 绑定结果。保留站立 tick 372、首个免投失效 tick 375 的标准追击边界。本组使用旧引擎记录，新增原生样本单列。
- 旧快照独立按字节校验，F3 的 5,584 拍逐个核对 State 摘要，F4 的 24,068 拍及 F5 的 392 拍逐场核对原始行摘要。三组合计 30,044 拍。F4 原生存档每流另有 46 拍 KO 尾部。F6 使用与 F4 同一批输入的带程序链接版本，单独计数。F7 步行组使用 38 场，逐场与既有 25,232 拍的快照及事件摘要比对。
- 三个回放宿主均核对实际加载目录的 Core 程序集与全量测试所用程序集逐字节一致。F6 的付款、转态、归还各 58 次，暂停请求 312 次。F7 步行组共 52 次取得，其中重复取得 14 次，核对 1,612 个起身槽位采样。早期图测试另从归档输入重新生成，42 例、3,166 个读档帧及 11 份补充运行时输出与原记录一致。
- 五包按 5 个 standard、5 个 ordered、4 个 neutral 重新编译。除编译器摘要外，核对 F7 全收据。再移除本机清单摘要，核对 E20 对应编译事实。14 行均为 `incomplete`，无整包链接、运行时验证或发布许可。单招隐藏入口不影响以上判定。

## 测试范围

| 检查 | F7 同机记录 | F8 最终候选 |
|---|---|---|
| Core 全量 | 6,260 通过 | 6,277 通过，新增 17，零失败、零跳过 |
| Python 导入器 | 717 项，670 通过 | 721 项，674 通过，新增 4，零失败 |
| Python 导入器跳过 | 47 项 | 同名同原因 47 项 |
| Godot C# Debug 和 Release | 每次 0 错误、1 警告 | 每次 0 错误、1 警告 |
| 五包矩阵 | 14 行未闭合 | 14 行未闭合 |

Core 全量构建的 11 条诊断逐文件、行列与警告编号均与 F7 一致，新增 0 条。

F7 口径为完整 BattleCore.Tests 和 MugenImporter/tests。另行执行 R19C、R19E、R19F 共 19 个工具测试模块，123 项中 109 项通过，14 项跳过，零失败。旧观察器另有 8 项通过。这些独立计数没有并入导入器。Godot 的 Debug 与 Release 各执行一次 C# 非增量构建。两份日志均无错误，仅保留 `BattleSimulation.SourceObjects.cs(152,75)` 的 CS8602。本项没有启动游戏或导出发布包。

首轮导入器执行暴露原 1500 CLI 拒绝消息回归。两种单开关组合仍退出且未生成文件，但旧用例还要求消息保留 `requires both`。修正消息后，按模块续跑未完成的清单并重跑全部五个 `test_root_throw*` 模块，24 项全过。最后重新发现全部 163 个模块，并逐一核对用例全名、模块日志、历史结果和跳过原因。编译器摘要变化后重新跑完 14 行矩阵。

第一版 Core 全量通过 6,273 项。原生对照暴露板边位置和借库首拍按键差异，修正后通过 6,275 项。随后检查发现临近 600 拍上限时可能来不及完成结算，因此停止对中间版本的后续构建，单独验收加入入场门禁的候选。结果表仅统计最终候选。启动时 `084e619` 检出已经包含本地门禁修正。提交后再次核对，源码与 `ed1f3cc` 一致。源码摘要按 `core`、`tests`、`scripts` 与 `NewKOF.csproj` 的 546 个 C# 和工程文件路径、换行归一后的内容摘要汇总，排除已忽略文件。

## 本机复跑

使用私有 D 盘环境。需要 .NET SDK 10.0.403、net8.0 测试运行时、Godot C# SDK、Python 3.11 与 Pillow。将临时路径、主目录、Python 缓存、NuGet 和 .NET 缓存置于 D 盘。归档根目录下保留 `private/site/input.zip`、`private/matrix`、`old` 各轮存档及 `out/linked`、`out/f7` 的完整同机记录。F7 的 `real.json`、`normal.json` 分别是 1500 程序和七段绑定表。环境变量 `R19_NORMAL_PROGRAM` 另指向本轮 800 程序。使用新的私有输出目录，在候选检出根目录执行下列命令。每轮矩阵还需空闲的 `build/private-f3-matrix-f8-final` 目录位置。

```powershell
$env:R19_NORMAL_PROGRAM = "$work/out/normal.json"
foreach ($phase in 'baseline','python','tools','matrix','core','history','graphs','godot','summary') {
    python -B tools/R19RootThrowReal/verify_f8.py $phase "$work/out/gates" --archive $archive
    if ($LASTEXITCODE -ne 0) { throw "Failed $phase" }
}
```

完整日志、测试名、归档、回放、生成物与引擎均留在私有目录。共享结果仅保留[脱敏计数和摘要](gates8.json)。
