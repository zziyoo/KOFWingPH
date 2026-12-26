# F3 同机复验

基线 `e9a42a676b6d880361762d7815758580ab3eb172` 和候选分别检出，均在 D 盘。比较器沿用仓库 [R19F 套件](../../../tools/R19F/acceptance_suite.py) 的目录与源行号归一规则。核心失败按测试名、消息和项目栈核对。另查验每个既有核心测试名及结果的出现次数、F2 的 24 个投影测试、Python 完整失败和跳过原因、Godot Release 构建结果与警告类型。新增用例必须通过。

[五包矩阵](matrix.json) 由两次独立编译得出。使用固定历史准备器校验本机授权 ZIP、DEF 和归档成员，在每个检出中使用自己的导入器及策略。标准 5、有序 5、中立 4。两侧完整回执逐项相同，去掉清单和编译器指纹后的其余内容等于仓库发布的 E20 数据。14 行都只达到 incomplete，整包自动链接、整角运行验证、发布通过仍各为 0。KyoOrochiType 的原包没有可选用的单一 0 号源状态，沿用中立模式的原有排除条件。

[全量与回放](summary.json) 中的 F23、25、26、29–33 使用既有回放收据。F10 和 F27 另按仓库既有规则比较。为使 F34、35、36、38–41 也能直接同机比较，在基线以相同参数额外跑七个配置，分别记录运行前后有新增或变化的文件。核对两侧输出文件名集合和这些运行时收据的逐字节内容，摘要不含本机路径。历史回放的通过数不计入 F3 新增用例。

两侧 Godot Release 构建均成功。增量构建可能直接复用 Core，统一使用 `--no-incremental` 后两侧都为 0 错误、1 个相同的既有警告 CS8602，位置在未改动的 `BattleSimulation.SourceObjects.cs` 第 152 行。

## 复跑

在 PowerShell 中将 `$base`、`$live`、`$w` 设为 D 盘两个新检出和新的工作目录，`$zips` 指向本机五包所在的只读目录。需要 Python 3.11、.NET 8 目标框架、Godot.NET.Sdk 4.7.2 和包含准备器提交 `2c7fe75091d15c65c2b991f2fad07c35586ed7b7` 的本地 Git 历史。原包、私有清单、完整控制台日志、TRX 与构建产物留在本机。

```powershell
$env:TMP = "$w/tmp"
$env:TEMP = $env:TMP
$env:DOTNET_CLI_HOME = "$w/dotnet"
$env:PYTHONUTF8 = '1'
$env:PYTHONDONTWRITEBYTECODE = '1'
$env:DOTNET_TieredCompilation = '0'
$env:COMPlus_TieredCompilation = '0'
$env:DOTNET_CLI_UI_LANGUAGE = 'en'
$env:NuGetAudit = 'false'
$t = "$live/tools/R19RootThrowLive/Gates"
New-Item -Type Directory -Force $env:TMP,$env:DOTNET_CLI_HOME | Out-Null
foreach ($dir in 'baseline','candidate') {
    $root = if ($dir -eq 'baseline') { $base } else { $live }
    Set-Location $root
    $env:PYTHONPATH = "$root/tools/MugenImporter"
    $out = "$w/full/$dir"
    New-Item -Type Directory -Force $out | Out-Null
    python tools/R19F/capture_python_tests.py --root . --out "$out/python.json" *> "$out/python-console.log"
    dotnet test tests/BattleCore.Tests -c Release --logger 'trx;LogFileName=core.trx' --results-directory $out *> "$out/core.log"
    dotnet build NewKOF.csproj -c Release --no-incremental *> "$out/godot-clean.log"
    python "$t/matrix.py" audit $zips "$w/matrix/$dir"
    if ($dir -eq 'baseline') { python "$t/old_replays.py" "$w/old" }
}
python "$t/matrix.py" compare "$w/matrix/baseline" "$w/matrix/candidate" docs/r19-root-throw-live/gates/matrix.json
python tools/R19F/acceptance_suite.py --baseline $base --out "$w/full" --reuse-full-tests
python "$t/verify.py" $w $base
```
