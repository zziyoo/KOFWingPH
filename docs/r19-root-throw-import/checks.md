# F5 同机复验

[汇总](acceptance.json)由[比对程序](../../tools/R19RootThrowImport/Gates/acceptance.py)从原始 TRX、Python 结果、构建日志、实测矩阵、回放和 K2 回执生成。两侧完整 Core 使用与 [F4 本机补测](../r19-root-throw-contracts/local-profiles.md)相同的 24 个 ignored JSON。仅复制清单中的本地缺项到两个独立检出，逐文件比对摘要，未覆盖 Git 文件。没有这些本机配置时不能用本次全过数字代表干净检出。

|检查|口径|
|---|---|
|Core|F4 全量 6,204 通过。F5 全量 6,228 通过。对比所有测试名及次数，新增 24 项全部来自 R19ImportedThrowTests|
|Godot|两侧 Release 非增量构建，0 错误。各有一条既有 CS8602，位于 BattleSimulation.SourceObjects.cs 第 152 行|
|MugenImporter|基线 697 项中 650 通过，候选 708 项中 661 通过。两侧均为 0 失败，47 个跳过项及原因相同。另单跑 5 项状态图与 6 项源位点测试，全部通过|
|矩阵|标准 5 行、有序 5 行、中立 4 行。两侧使用同一目录的五个只读 ZIP。新增 Python 模块导致 compilerSha256 变化，除该字段外回执完全相同。再去掉与本地路径有关的 manifestSha256，余下事实摘要与 E20 相同|
|F3/F4|[旧入口](legacy.md)独立复核，使用归档输入与检查点，未重跑 Go 或 Ikemen|
|F5|[10 场共 392 拍](sessions.json)。两组换手、两组不可杀、两组 KO、两组真实位点链接、两组远距空挥。12 次取得、12 笔付款、12 次释放。逐拍检查输入、状态序列化字节和全部事件|
|K2|[独立检出](k2.md)的最终伤害接口，28 条探针结算，另核对 12 笔实际 F5 付款。2 条投技时间线、90 次回滚逐帧比较、10 条拒绝边界|

## 目录与命令

使用全新本地结果目录。准备 `D:/KOF-F5/base` 为精确 F4，`live` 为当前分支，`k2` 为指定 K2。Python 解释器放在 python，Pillow 放在 old/pyuser，nuget/packages 存放依赖。首次完整导入器发现曾因 D 盘 Python 缺少 Pillow 中止，安装本地已有依赖后重新发现全量，首次结果不参与汇总。原包由本机提供，五份只读 ZIP 放在 private/matrix。沿用仓库已有矩阵准备器，需本地包含提交 `2c7fe75091d15c65c2b991f2fad07c35586ed7b7`。

下列命令复现双侧全量及矩阵。脚本以环境中已准备的本机配置为前提。旧回放、片段与 K2 另按[主说明](README.md)和[旧入口复验](legacy.md)执行。实际执行可在不同终端并行，耗时不参与结论。

```powershell
$w = 'D:/KOF-F5'
foreach ($tag in 'base','live') {
    Set-Location "$w/$tag"
    . "$w/live/tools/R19RootThrowImport/environment.ps1"
    $dst = if ($tag -eq 'base') { "$w/old/base" } else { "$w/out" }
    $log = if ($tag -eq 'base') { $dst } else { "$w/logs" }
    New-Item -ItemType Directory -Force $dst | Out-Null
    python tools/R19F/capture_python_tests.py --root . --out "$dst/python.json" *> "$log/python-console.log"
    dotnet test tests/BattleCore.Tests -c Release --logger 'trx;LogFileName=core.trx' --results-directory $dst *> "$log/core.log"
    dotnet build NewKOF.csproj -c Release --no-incremental *> "$log/godot.log"
    python tools/R19RootThrowLive/Gates/matrix.py audit "$w/private/matrix" "$w/out/matrix/$tag"
}
Set-Location "$w/live"
$proj = 'tools/R19RootThrowImport/Replay'
foreach ($mode in 'record','verify') {
    dotnet run --project $proj -c Release -- $mode tools/R19RootThrowImport/fixtures/linked.json docs/r19-root-throw-import/site.json "$w/out/paired"
}
& ./tools/R19RootThrowImport/K2/run.ps1
python tools/R19RootThrowImport/Gates/acceptance.py $w
```

大体积检查点留在本机。回放摘要的指纹来自每拍序列化的输入、事件和状态，与输出目录和行尾无关。公开的数值记录无法替代生成全新原生轨迹所需的原包和固定引擎。
