# L6 复跑步骤

使用 [L5 的环境和门槛](ROLLBACK_L5_RUN.md)。下列命令从 D 盘独立候选运行。保留原始证据，每轮用新标签。没有涉及主分支、正式包、端口映射或防火墙设置。所有网络步骤仅限本机回环。

```powershell
Set-Location D:\KOF-L4\src
. .\tools\rollback_l4_env.ps1
. .\tools\rollback_l3_load.ps1
$ErrorActionPreference = 'Stop'
$tag = "l6-$(Get-Date -Format yyyyMMdd-HHmmss)"
$proof = "$root\proof\$tag"
if ((Get-PSDrive D).Free -lt 3GB) { throw 'Pause for disk space' }
New-Item -ItemType Directory $proof
function Wait-L6Idle {
    do {
        if ((Get-PSDrive D).Free -lt 3GB) { throw 'Pause for disk space' }
        if (Get-Process dotnet,testhost*,NewKOF,Godot* -ErrorAction SilentlyContinue) {
            Start-Sleep -Seconds 12
            continue
        }
        $gate = "$proof\idle-$(Get-Date -Format yyyyMMdd-HHmmss-fff)"
        New-Item -ItemType Directory $gate | Out-Null
        Start-RollbackSampling $gate
        if (Test-RollbackIdle $gate pre) { return }
        Start-Sleep -Seconds 12
    } while ($true)
}
```

## 固定输入归档

先核对本地只读归档、角色历史 JSON、导入缓存和固定绑定。完整资产要求见 [L5 冻结回放](ROLLBACK_L5_RUN.md#冻结回放)。`$archive` 指向 `mvp-a-frozen-archive` 目录，14–18 另需工作树中原有的 `local-mugen\stage26-freeze`。本机保留的 L6 包装脚本位于 `D:\KOF-L4\l6-serial.py`，逐个子进程等待其他相关任务退出，检查磁盘，并在首尾复核 L5 资源指纹。它调用的就是下列仓库入口。长队列在本机用该包装脚本替换下面的 Python 入口。其他机器可用验证器已有的 `--hold-file` 在下一个子进程前暂停。

```powershell
Wait-L6Idle
dotnet build NewKOF.csproj -c Debug -p:UseSharedCompilation=false -p:NuGetAudit=false
if ($LASTEXITCODE) { throw 'Debug build failed' }
$folder = "$root\src\local-mugen\$tag"
New-Item -ItemType Directory $folder
compact.exe /C $folder
if ($LASTEXITCODE) { throw 'Compression unavailable' }
$stages = @(foreach ($i in 14..26) { '--stage'; "$i" })
Wait-L6Idle
python -B tools\Stage27Validation\frozen_replay.py --godot $gd --archive "$archive" --headless-authority --unthrottled-headless --pruned-archive-images --strip-command-audit-dirs --output "$folder\all" @stages > "$folder\all.log"
if ($LASTEXITCODE) { throw 'Historical mismatch' }
Select-String -Path "$folder\all.log" -Pattern '^Matched Stage'
```

只跑 Stage 24 时把 `@stages` 换成 `--stage 24`，使用独立输出目录。历史入口为该时期显式选择 `--frozen-stage26-inputs` 和 `--frozen-default-bindings`。禁止从其他构建或其他规则复用结果。不要重写归档、修改帧号或筛掉首差。固定输入和模拟保持 60 Hz，无头模式只解除渲染限速。新旧构建的首次不同记录见 [报告](ROLLBACK_L6.md#三个精确首差)。本机 `l6-focus-small.py` 对这三对逐变体调用相同的 replay_headless，保留全部不匹配并以非零退出。

同构建反向对照先保留 L6 的编译结果，再只使用 `c4c8999` 的 `tools/Stage27Validation/frozen_replay.py` 驱动上述三对输入。使用独立目录，核对调用参数除了新的规则开关和输出路径外完全相同。此对照预期在第 172、275、718 行失败，保留非零退出码。实际使用的本机脚本为 `D:\KOF-L4\l6-control.py`，原验证器副本和 modern 日志已经存在，重复执行要选新文件名。执行 Stage 13C 对照时仍使用独立 ZIP 做校验，复跑命令见 [L5 的 13C 入口](ROLLBACK_L5_RUN.md#冻结回放)。

## 现代规则与 Release 回归

```powershell
Wait-L6Idle
dotnet test tests\BattleCore.Tests\BattleCore.Tests.csproj -c Release -p:UseSharedCompilation=false -p:NuGetAudit=false --filter "FullyQualifiedName~FrozenReplayInputTests|FullyQualifiedName~CdChordRegressionTests|FullyQualifiedName~R17RecoveryTests" --results-directory "$proof\unit" --logger "trx;LogFileName=focused.trx"
if ($LASTEXITCODE) { throw 'Focused tests failed' }
Wait-L6Idle
.\tools\run_rollback_regression.ps1 -Tag "$tag-regression" -RequireIdle -Compact
```

遇到空闲门槛拒收，保留目录和退出码，先检查 TRX 是否有功能失败。仅在负载恢复后用新的标签重试。不得将没有运行期样本的预检或无性能资格的通过项算入空闲分位。

## 本机双进程

复用 L5 已核实的 EXE 和 PCK，重新独立发布托管程序。为发布和连打预留足够空间，遇到低空间停止，禁止删除历史记录。

```powershell
Wait-L6Idle
foreach ($file in Import-Csv "$root\proof\spaced-build.csv") {
    if ((Get-FileHash $file.Path).Hash -ne $file.Hash) { throw 'L5 export changed' }
}
$dest = "$root\out\$tag"
New-Item -ItemType Directory $dest
$bin = "$dest\data_NewKOF_windows_x86_64"
dotnet publish NewKOF.csproj -c ExportRelease -r win-x64 --self-contained true -p:UseSharedCompilation=false -p:NuGetAudit=false -p:RuntimeFrameworkVersion=8.0.33 -o $bin
if ($LASTEXITCODE) { throw 'Publish failed' }
Copy-Item "$root\out\spaced\NewKOF.exe","$root\out\spaced\NewKOF.pck" -Destination $dest
.\tools\run_rollback_l5.ps1 -Suite Baseline -Tag "$tag-strict" -Candidate "$dest\NewKOF.exe" -WaitMinutes 120
$accepted = @(Get-Content "$root\proof\$tag-strict\accepted.txt")
if ($accepted.Count -ne 10) { throw 'Incomplete trial list' }
python -B tools\rollback_l4_summary.py --require-idle --require-post --out "$proof\strict" @accepted
if ($LASTEXITCODE) { throw 'Frame audit failed' }
python -B tools\rollback_l5_clocks.py --out "$proof\clocks.json" @accepted
if ($LASTEXITCODE) { throw 'Clock audit failed' }
```

复核此次连打的脚本长尾可以对本机保留日志运行以下命令。其他场次的最长缺口和动作不一定发生在同一帧。

```powershell
$soak = Get-Content "$root\proof\l6-strict\accepted.txt" -Tail 1
python -B tools\rollback_l4_gap.py $soak --round 6 --seat 1 --frame 769 --sample 776
```

## 真人场的同一输入重放与独立写入对照

先确认原始 L5 真人场的完整性。本轮离线工具要引用 L6 的 Core。若使用已经完成的本机候选，将 `$bin` 设为 `D:\KOF-L4\out\l6\data_NewKOF_windows_x86_64`。

```powershell
Wait-L6Idle
$pair = "$root\proof\l5-live1-human-1"
python -B tools\rollback_l4_summary.py --require-idle --require-post --out "$proof\human" $pair
if ($LASTEXITCODE) { throw 'Human pair incomplete' }
dotnet publish tools\RollbackHistory\RollbackHistory.csproj -c Release -r win-x64 --self-contained true -p:UseSharedCompilation=false -p:NuGetAudit=false -p:RuntimeFrameworkVersion=8.0.33 -p:RestoreSources="$root\nuget" -p:RollbackCore="$bin\NewKOF.BattleCore.dll" -o "$proof\runtime"
if ($LASTEXITCODE) { throw 'Offline build failed' }
foreach ($file in 'System.Private.CoreLib.dll','coreclr.dll','NewKOF.BattleCore.dll') {
    if ((Get-FileHash "$proof\runtime\$file").Hash -ne (Get-FileHash "$bin\$file").Hash) { throw "Changed $file" }
}
$rt = "$proof\runtime\RollbackHistory.exe"
& $rt "$root\proof\hands2" "$root\proof\hands-spaced-d2-1412" "$root\proof\cursor-Grid-clean-2-none" "$root\proof\cursor-Soak-jitter-2-none" $pair @accepted > "$proof\results.txt"
if ($LASTEXITCODE) { throw 'Replay mismatch' }
& $rt --inspect 2 1104 1121 $pair > "$proof\landing.log"
if ($LASTEXITCODE) { throw 'Inspection failed' }
New-Item -ItemType Directory "$proof\compressed"
compact.exe /C "$proof\compressed"
if ($LASTEXITCODE) { throw 'Compression unavailable' }
$growth = @()
foreach ($sub in 'compressed\first','raw\1','compressed\1','raw\2','compressed\2','raw\3','compressed\3','raw\4','compressed\4') {
    & $rt --probe-frame-writes $pair "$proof\$sub" >> "$proof\probes.txt"
    if ($LASTEXITCODE) { throw 'Write probe failed' }
    $growth += @('--growth', "$proof\$sub\growth.csv")
}
python -B tools\rollback_l6_timing.py $pair --round 1 --sample 173 @growth --out "$proof\timing.json"
if ($LASTEXITCODE) { throw 'Timeline mismatch' }
```

计时脚本适用于同一主机 P1 键盘样本，要求目标更新从该帧进入且只确认该帧。输出中的时间点以该次入口为 0，sampleToConfirmationMs 等间隔为直接差值。没有匹配动作的 matchedActionPostMs 为 null。独立写入对照验证原始帧文件的完整字节和首次增长位置，不能用于推断原始进程的写入耗时。
