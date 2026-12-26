# F6 同机回归与旧快照

基线为 F5 的 `fe06ff43c0ddc1232997a043577973b9e77e3759`。验收的候选 Core、测试及导入器版本为 `a21d37d6f2506d337ac2f89d1d3dffc2da5326c1`。两侧按相同目录结构、SDK、Python 和私有输入运行。公开 [数值收据](gates.json) 只含汇总、校验值和用例名。私有 ZIP、编译程序、Terry 配置、运行日志、逐帧存档、TRX 与二进制均留在本机。

## 运行结果

| 检查 | 基线 | F6 候选 |
|---|---:|---:|
| Core Release | 6,228 通过 | 6,249 通过，原有名称及出现次数全部保留，新增 21 |
| 导入器启动时发现的整套测试 | 708 项，661 通过 | 709 项，662 通过 |
| 导入器最终用例合并去重 | 708 项，661 通过 | 714 项，667 通过 |
| Godot C# Release 非增量构建 | 0 错误，1 警告 | 0 错误，1 警告 |
| 固定五包三种编译模式 | 14 项均 incomplete | 14 项均 incomplete |

Python 两侧均无失败，47 个跳过项的名字和原因相同。候选全量启动时只发现了首个 F6 测试。其余五项在运行期间加入。最终按用例名差集独立执行全部六项，包括两个真实归档测试，六项均通过且无跳过。合并总数仅对首次发现以后的五项去重补计。Godot 的唯一警告仍来自 `BattleSimulation.SourceObjects.cs(152,75)` 的 CS8602。这里检查 C# 构建，不含游戏窗口运行。

基线与候选分别加载同一套 24 个已忽略的本机 Terry JSON。脚本核对其文件名、逐文件摘要组成的集合与 F4 记录。另将两侧受控文件与各自的 Release 测试输出分别放到空目录，保持两份程序集的字节与各自配对运行时相同，单独观测不提供本机配置的结果。基线 6,228 项中 6,128 通过，候选 6,249 项中 6,149 通过。两侧各有 100 项失败。逐项核对测试名和报错引用的缺件路径，所有配对一致，候选新增失败为 0。失败涉及 8 个不同路径，角色配置和导入配置各对应 50 项。补齐 24 个文件后全部通过，此对照未测定可用的最小文件集。

五包按 standard 5、ordered 5、neutral 4 行分别编译。逐行检查归档摘要、缺失输入、失败阶段和缺口计数。两侧收据仅编译器摘要不同，扣除本机清单摘要后与 E20 历史事实摘要相同。整包链接、运行时验证和发布接受数均为 0。

## 旧快照与原生证据

两侧均用归档时保存的原始输入和快照复验。所有历史收据保持原样。本轮另有[独立启动固定 Ikemen 的 38 场双流采集](native.md)和[由授权 ZIP 生成整条受限路径的 Core 对照](replay.json)。

- F3 的 14 场共 5,584 帧，逐帧读取旧输入和状态并核对事件、连续模拟与恢复，另走 F4 的 legacy 投影。直接从旧 JSONL 提取状态原文字节核对 F3 每帧的 SHA-256。
- F4 的 38 场共 24,068 个旧快照，含 15,734 个执行帧。原有 `verify` 命令不传 `--image`，逐帧比较写回字节、连续轨迹、恢复后的事件和场次摘要。入口新增可选参数，因此源码检查锁定工程文件和 `LegacyProjection.cs`。旧日志按每场原始行去掉行终止符后连续计算摘要，与旧收据一致。
- F4 的原生证据通过 `--published` 在两侧复验，普通与恢复投影各 24,114 帧，含模拟器回放范围外的 46 个 KO 后原生帧。本项使用固定引擎的既有数值记录，未重启 Ikemen。
- F5 的 10 场共 392 帧，取得、扣血、释放各 12 次。两侧重新编译 F5 原创夹具并核对旧链接结果，验证输入、快照、事件和每场原始行摘要。F5 路线仍只代表该历史范围。

## 本地复跑

在同一 D 盘工作目录准备 `base` 和 `live` 两个检出。两侧的 `data` 放入 F4 [本地配置摘要](../r19-root-throw-contracts/local-profiles.json) 对应的已忽略文件。需要私有目录 `private/matrix` 的五包和 `private/site/input.zip`，以及由 F6 隐藏入口生成的 `out/real.json`。将存档集复制到 `old/final-checkpoints`、`old/final38` 和 `old/paired`，保留原目录中的收据。使用空的 `out/gates`，首次复跑时留空两个诊断目录 `old/diagnostic`、`old/diagnostic-live`。候选的临时副本对两份诊断中内容相同的只读静态资源使用硬链接，其余文件和程序集分别复制。本机使用 Python 3.11.9、Pillow 12.3.0、.NET SDK 10.0.403 及 net8.0 测试运行时。下方使用 [项目环境脚本](../../tools/R19RootThrowReal/environment.ps1) 复现本机环境，指定 `$w`、D 盘依赖和所有临时目录，设置 Python UTF-8、.NET 英文日志并关闭 NuGet 审计网络查询。

依次在 `base`、`live` 各执行下面一组命令，每步成功后再进行下一步。

```powershell
. D:/KOF-F6/live/tools/R19RootThrowReal/environment.ps1
$tag = (Get-Item .).Name
$out = "$w/out/gates/$tag"
$gates = "$w/live/tools/R19RootThrowReal/Gates"
New-Item -ItemType Directory -Force $out | Out-Null
$env:PYTHONPATH = "$pwd/tools/MugenImporter"
$env:R19_LIVE_OUTPUT = $null
$env:R19_ROOT_THROW_ARCHIVE = $null
$env:R19_REAL_PROGRAM = $null
if ($tag -eq "live") {
    $env:R19_ROOT_THROW_ARCHIVE = "$w/private/site/input.zip"
    $env:R19_REAL_PROGRAM = "$w/out/real.json"
    $env:DOTNET_PROCESSOR_COUNT = "4"
}
python "$gates/check.py" inventory $out
python tools/R19F/capture_python_tests.py --root . --out "$out/python.json"
dotnet test tests/BattleCore.Tests -c Release --logger "trx;LogFileName=core.trx" --results-directory $out
if ($tag -eq "live") { $env:DOTNET_PROCESSOR_COUNT = "2" }
dotnet build NewKOF.csproj -c Release --no-incremental *> "$out/godot-clean.log"
if ($tag -eq "base") { python "$gates/missing.py" "$w/old/diagnostic" }
python tools/R19RootThrowLive/Gates/matrix.py audit "$w/private/matrix" "$out/matrix"
python "$gates/preserved.py" "$w/old" $out
if ($tag -eq "live") {
    $env:DOTNET_PROCESSOR_COUNT = "4"
    python "$gates/missing.py" "$w/old/diagnostic-live"
    python "$gates/supplement.py" "$w/out/gates"
    python "$gates/check.py" check $w
}
```

从最终检出重跑时，Python 首次发现的清单会直接覆盖最终 714 项，补充六项全部与完整运行重叠。汇总中的启动计数、增补计数将相应变化，去重覆盖量应相同。独立缺件诊断允许 VSTest 报告失败，最终检查逐项要求其指向已核验的本地配置。
