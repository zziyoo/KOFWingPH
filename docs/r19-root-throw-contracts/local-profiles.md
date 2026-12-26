# 本机 Core 补测

[同机门禁](gates/README.md)保留干净检出的原始结果。基线 6,148 项中 6,048 通过，候选 6,204 项中 6,104 通过。两侧缺少本地生成配置的 100 项失败相同。为隔离数据差异，在另外两个独立检出中补入相同的 24 个本机生成 JSON，使用各自干净测试的 Release 产物再跑全量。两侧独立复跑，允许的并发数分别为基线 8 和候选 2，不比较用时。校验[补测结果](local-profiles.json)时核对两侧文件集摘要、各自两份程序集字节和完整测试名及次数。原始文件未提交。

以下以 `$root` 表示私有 D 盘目录，内含 `base`、`live` 两个干净检出及上述验收输出 `gates`。`$cache` 为已生成 Terry 测试配置的本地只读 data 目录。使用全新的 `profiles` 子目录。

```powershell
Set-Location "$root/live"
$pr = "$root/profiles"
$dirs = @('characters/terry98-mvp-d-default', 'characters/terry98-mvp-d-mode2',
  'characters/terry98-stage32-default', 'imported-characters/terry98-mvp-d-throws-r1',
  'imported-characters/terry98-stage32-tackle-r1', 'imported-characters/terry98-stage33-wave-r1')
foreach ($tag in 'candidate','baseline') {
    $env:DOTNET_PROCESSOR_COUNT = if ($tag -eq 'candidate') { '2' } else { '8' }
    $src = if ($tag -eq 'candidate') { "$root/live" } else { "$root/base" }
    $ref = if ($tag -eq 'candidate') { '7b0163e' } else { '5d502a0' }
    $dst = "$pr/$tag"
    git worktree add --detach $dst $ref
    foreach ($dir in $dirs) {
        New-Item -ItemType Directory -Force "$dst/data/$dir" | Out-Null
        foreach ($file in Get-ChildItem "$cache/$dir" -File -Filter '*.json') {
            $to = "$dst/data/$dir/$($file.Name)"
            if (!(Test-Path -LiteralPath $to)) { Copy-Item -LiteralPath $file.FullName -Destination $to }
        }
    }
    $bin = 'tests/BattleCore.Tests/bin/Release'
    New-Item -ItemType Directory -Force "$dst/$bin","$pr/$tag-results" | Out-Null
    Copy-Item -LiteralPath "$src/$bin/net8.0" -Destination "$dst/$bin/net8.0" -Recurse
    $env:PYTHONPATH = "$dst/tools/MugenImporter"
    Push-Location $dst
    dotnet vstest "$bin/net8.0/BattleCore.Tests.dll" '--Logger:trx;LogFileName=core.trx' "--ResultsDirectory:$pr/$tag-results"
    Pop-Location
}
python tools/R19RootThrowContracts/compare_profiles.py $root
```
