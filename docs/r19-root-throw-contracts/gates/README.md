# F4 同机验收

基线为 F3 的 `5d502a0f89764ec1386a726a113fbcb8151d9657`。在 D 盘两个干净检出中分别运行。原包、清单、生成资源、原始日志、TRX 和可执行文件均留在本机。只记录数值、指纹与复验步骤。

## 核对范围

[五包编译矩阵](matrix.json) 复用 F3 的私有准备流程，核对授权 ZIP 和 DEF、Terry 的成员 CRC 以及其余四份 R17 成员清单。两个检出分别准备策略并调用各自的编译器。标准 5 行、有序 5 行、中立 4 行，完整回执相同。KyoOrochiType 缺少可选的单一 0 号源状态，沿用中立模式排除条件。去掉清单与编译器指纹后，全部观测与 E20 对应的公开回执一致。14 行均为 incomplete，完整链接、整角运行验证和发布验收均为 0。

[全量与旧回放结果](summary.json) 对比每个历史核心测试的名称、结果及出现次数。错误消息和项目调用栈沿用 R19F 规则，统一检出目录和源代码行号，附加统计完整栈匹配数。MugenImporter 直接核对完整结果对象，包括跳过原因。Godot 使用 Release 非增量构建，记录错误、警告数量及类型。保留 F2 的 24 个投影测试和 F3 的 23 个实时结算测试。

F23、25、26、29–33 使用仓库 R19F 原有双侧回放收据检查，另核对 F10 输出、F27 收据和归档 ZIP 重导。F34、35、36、38–41 对应原有套件的额外完整配置。在基线独立运行这些配置，比较生成目录的文件集合和运行时写入文件的逐字节内容。这些结果只计入既有路径的回归范围。

## 同机结果

核心以 `7b0163ee3ecbc466edd1856289ea2461ac77804c` 对应的代码运行。基线 6,148 项中 6,048 通过，候选 6,204 项中 6,104 通过。既有 100 项失败的测试名、消息、归一化完整调用栈均相同。新增根契约 33 项、独立投技判定框 23 项和原有投技专项 47 项合计 103 项全部通过。两个 Godot 非增量构建均成功，未改动的 `BattleSimulation.SourceObjects.cs` 第 152 行各有一个 CS8602 警告。

两侧导入器全量各 697 项，650 通过、47 跳过、0 失败。R19F 核心专项通过 979/979，R19E 工具通过 7/7，R19F 工具 16 通过、1 跳过。8 组归档 ZIP 重导产物逐字节相同。

F23、25、26、29–33 双侧收据相同，合计 42 个用例、3,166 个恢复帧。F10 结果和 F27 收据相同。F34–41 七种扩展配置的 11 份运行时收据逐字节相同。F41 的 36 个战斗用例及 8 条跨阶段链均通过。

## 复跑

需要 Python 3.11、可构建目标 net8.0 的 SDK、Godot.NET.Sdk 4.7.2 和包含私有准备器提交 `2c7fe75091d15c65c2b991f2fad07c35586ed7b7` 的本地 Git 历史。PowerShell 变量 `$base` 和 `$live` 为基线和候选两个检出的绝对路径，`$w` 为新的结果目录，均在 D 盘。`$zips` 指向本机五份只读 ZIP 的目录。

```powershell
$env:TMP = "$w/tmp"
$env:TEMP = $env:TMP
$env:DOTNET_CLI_HOME = "$w/dotnet"
$env:NUGET_HTTP_CACHE_PATH = "$w/http-cache"
$env:NUGET_SCRATCH = $env:TMP
$env:PYTHONUTF8 = '1'
$env:PYTHONDONTWRITEBYTECODE = '1'
$env:DOTNET_TieredCompilation = '0'
$env:COMPlus_TieredCompilation = '0'
$env:DOTNET_CLI_UI_LANGUAGE = 'en'
$env:NuGetAudit = 'false'
$env:R19_LIVE_OUTPUT = $null
New-Item -Type Directory -Force $env:TMP,$env:DOTNET_CLI_HOME | Out-Null
foreach ($tag in 'baseline','candidate') {
    $root = if ($tag -eq 'baseline') { $base } else { $live }
    Set-Location $root
    $env:PYTHONPATH = "$root/tools/MugenImporter"
    $out = "$w/full/$tag"
    New-Item -Type Directory -Force $out | Out-Null
    python -m compileall -q tools/MugenImporter/mugen_importer
    python tools/R19F/capture_python_tests.py --root . --out "$out/python.json" *> "$out/python-console.log"
    dotnet test tests/BattleCore.Tests -c Release --logger 'trx;LogFileName=core.trx' --results-directory $out *> "$out/core.log"
    dotnet build NewKOF.csproj -c Release --no-incremental *> "$out/godot-clean.log"
    python tools/R19RootThrowLive/Gates/matrix.py audit $zips "$w/matrix/$tag"
}
$checks = 'tools/R19RootThrowContracts/Gates/checks.py'
python $checks matrix $w $base
python $checks old $w $base
python tools/R19F/acceptance_suite.py --baseline $base --out "$w/full" --reuse-full-tests
python $checks final $w $base
```
