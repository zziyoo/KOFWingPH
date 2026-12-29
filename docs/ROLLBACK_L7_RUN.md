# L7 本机复验

在独立 D 盘工作树操作，所有命令从项目根目录执行。使用 PowerShell 7、Godot 4.7.2 Mono Windows Desktop 的自包含 Release 导出、.NET 8.0.33 运行时和项目既有 SDK。本机 `D:\KOF-L4\env.ps1` 设置工具路径与所有缓存，其他机器用仓库的 `tools\rollback_l4_env.ps1` 并自行指定 Godot。私有正式特瑞绑定、manifest、音频、图集以及冻结档需来自原有授权输入。请勿推送导出包和这些数据，勿指向正式安装目录。

## 串行与空闲定义

每次用新的 Tag，输出在 D:\KOF-L4\proof 下。低于 3 GiB 暂停，留足额外写入空间。空闲测试关闭其他重任务，每阶段至少 8 个样本，背景占用均值 ≤15%、P95 ≤20%，没有其他 Godot、NewKOF 或 .NET 测试进程。预检失败时等待，运行中失败则保留整个目录、换新 Tag 重测。控制试验、故障注入与空闲基准分开记录。所有联机试验仅使用 127.0.0.1，主机、客户端和代理端口在本机，不改防火墙。

```powershell
$ErrorActionPreference = 'Stop'
. .\tools\rollback_l4_env.ps1
$exe = 'D:\KOF-L4\out\l7-final\NewKOF.exe'
$tag = "l7-$(Get-Date -Format yyyyMMdd-HHmmss)"
if ((Get-PSDrive D).Free -lt (3GB+128MB)) { throw 'Reserve' }
dotnet build .\tests\BattleCore.Tests\BattleCore.Tests.csproj -c Release -p:UseSharedCompilation=false -p:NuGetAudit=false
if ($LASTEXITCODE) { throw 'Release build' }
.\tools\run_rollback_regression.ps1 -Tag "$tag-reg" -Compact -RequireIdle -MatrixOnly
.\tools\run_rollback_l5.ps1 -Candidate $exe -Tag "$tag-strict" -Suite Baseline -Port 29776 -WaitMinutes 45
$base = "$root\proof\$tag-strict"
$pairs = @(Get-Content "$base\accepted.txt")
if ($pairs.Count -ne 10) { throw 'Incomplete suite' }
python -B tools/rollback_l4_summary.py --require-idle --require-post --out "$base\strict" @pairs
if ($LASTEXITCODE) { throw 'Frame audit' }
python -B tools/rollback_l5_clocks.py --out "$base\clocks.json" @pairs
if ($LASTEXITCODE) { throw 'Clock audit' }
python -B tools/rollback_l7_spans.py --out "$base\spans.json" @pairs
if ($LASTEXITCODE) { throw 'Span audit' }
python -B tools/rollback_l7_tables.py $base --out "$base\tables"
if ($LASTEXITCODE) { throw 'Table audit' }
python -B tools/rollback_l7_windows.py --out "$base\tables\WINDOWS.csv" @pairs
if ($LASTEXITCODE) { throw 'Round audit' }
```

矩阵测试独立于 main 的导入器子进程。六批全量测试按 main Q7 的过滤清单另跑。Q7 额外测试使用 `tools/Q7/Q7.targets` 和 `python -B -m unittest discover -s tools/Q7 -p 'test_*.py' -v`。若历史编译器固定提交不在本地对象库，先用 `git cat-file -t ae5f12f0718ee05d8f3e398becb83dd914bf4e8f` 验证，在当前检查进程只读引用已验证的 Git 对象库。本机为 `D:\KOF-Q\repo.git\objects`，不跳过固定提交检查。

## 空闲、并发与丢包

```powershell
.\tools\run_rollback_l7_control.ps1 -Candidate $exe -Mode Idle -Tag "$tag-solo"
.\tools\run_rollback_l7_control.ps1 -Candidate $exe -Mode Load -Tag "$tag-load"
.\tools\run_rollback_l7_control.ps1 -Candidate $exe -Mode Burst -Tag "$tag-burst"
```

每次一场图形双进程，D2/W8，双端追踪和窗口观察。Idle 使用严格门槛。Load 额外并发一个进程，在每 20 ms 中使用约 10 ms CPU，最多 130 秒，实际占空比用 worker.csv 末行 cpuSeconds / elapsedSeconds 复核。目录带 intentional-load 标志，即使整机 CPU 很低也排除出空闲统计。Burst 是机制对照，核查 pair/datagrams.csv 丢了哪些整包以及可靠修复何时释放。重建旧组时，在新的 D 盘测试目录使用 `5e796532` 的导出和 Core 源码，仅将 DuelChannels.cs 取为合并点 `dba66175` 的版本，重新编译 ExportRelease Core 到独立输出。两组均使用新版工具，按旧、新、新、旧的顺序执行。逐次核对构建指纹、输入 F769 所在包和收到的消息类型。切勿复用已写出的目录。

常规 loss 配置单向 14 ms，jitter 为 9–76 ms。两者在每方向第 30 包之后按带方向偏移的序号每 47 包丢一次。jitter 另在每 1250 个序号中连续丢弃 7 个，并每 29 包加一份晚 95 ms 的副本，具体以 `tools/rollback_loopback.py` 为准。测试作用在含合包和 ACK 的整个 UDP 数据报，桌面调度、包数量和实际 RTT 会变化。

## 真人、设备和独立对照

```powershell
.\tools\run_rollback_hands.ps1 -Tag "$tag-keys" -Candidate $exe -Delay 2 -DeviceAudio -RequireIdle -ObserveWindows -Compact
$human = "$root\proof\$tag-keys"
python -B tools/rollback_l5_clocks.py --require-windows --out "$human\clocks.json" $human
python -B tools/rollback_l7_spans.py --out "$human\spans.json" $human
```

P1 窗口按 Enter 准备，使用默认按键走动、跳跃、攻击、尝试取消，打至比赛结束。P2 使用固定脚本和 Dummy 音频。保留 host.out 的设备协商、操作人听感、feedback.csv 中未匹配边沿及两端 frames.csv。窗口无人准备超时要另记。实测手柄需有可用物理设备且能独立记录手柄事件。现有键盘统计不能替代。双机操作参照[双机 LAN 指南](ROLLBACK_L3_LAN.md)，需两台授权机器和相同构建。跨机不直接相减 QPC，也不开放公网端口。

```powershell
$bin = Join-Path (Split-Path $exe) data_NewKOF_windows_x86_64
$rt = "$root\proof\$tag-history"
dotnet publish tools\RollbackHistory\RollbackHistory.csproj -c Release -r win-x64 --self-contained true -p:UseSharedCompilation=false -p:NuGetAudit=false -p:RuntimeFrameworkVersion=8.0.33 -p:RollbackCore="$bin\NewKOF.BattleCore.dll" -o $rt
if ($LASTEXITCODE) { throw 'History build' }
foreach ($file in 'NewKOF.BattleCore.dll','System.Private.CoreLib.dll','coreclr.dll') {
    if ((Get-FileHash "$rt\$file").Hash -ne (Get-FileHash "$bin\$file").Hash) { throw $file }
}
& "$rt\RollbackHistory.exe" --project-l2 (Get-Content "$root\proof\l6-strict\accepted.txt" -First 1)
if ($LASTEXITCODE) { throw 'Projection' }
& "$rt\RollbackHistory.exe" $human @pairs
if ($LASTEXITCODE) { throw 'Offline replay' }
```

工具针对双默认特瑞、默认玩家配置、星空擂台，必须具备同版本绑定与 AIR 数据。原始 L2 投影仅接受固定摘要，检查原始事件和结算。核对 L7 时，逐帧对比双方 CSV 和离线重演，首差直接失败。定位本机第二场的操作为 `RollbackHistory.exe --inspect 2 369 372 D:\KOF-L4\proof\l7-keys3`。对照 `bc680839` 的老工具可复现首差。不能以实际联机输出替换参考值。

## 冻结回放

在同一棵工作树预先导入资源，编译 Debug。不得与性能采样重叠。复用 L6 的冻结数据及相同历史输入开关。保留所有比较列，分别运行 sprite 和 plain，核对每阶段汇总、退出码和失败日志。本次本机外层调度脚本 `D:\KOF-L4\l7-serial.py` 还在前后核对 362 项本地输入 SHA-256，并在每次启动子进程前检查空间和占用。独立复跑时可直接使用仓库工具，保持下面的参数。

```powershell
$stages = @(foreach ($n in 14..26) { '--stage'; "$n" })
$archive = 'C:\Users\32360\Desktop\NewKOF\local-mugen\mvp-a-frozen-archive'
$dest = "local-mugen\$tag-frozen"
python -B tools/Stage27Validation/frozen_replay.py --archive $archive --godot $gd --headless-authority --unthrottled-headless --pruned-archive-images --strip-command-audit-dirs --output $dest @stages
if ($LASTEXITCODE) { throw 'Frozen replay' }
```

## 第二次关机后补齐两组

在本机复用 `proof/l7-final-strict/accepted.txt` 的八条合格记录。先核对在用文件与 `proof/l7/final-build.csv`，不重新导出。以下两组顺序执行。预检或运行中空闲门槛失败时留下原目录，待空闲后换新 Tag 重跑失败项。遇到哈希或功能检查失败时保留首差并先定位。完整十项写到新清单，不覆盖第一轮、八组清单或任何失败记录。

```powershell
$ErrorActionPreference = 'Stop'
. .\tools\rollback_l4_env.ps1
$exe = "$root\out\l7-final\NewKOF.exe"
foreach ($item in (Import-Csv "$root\proof\l7\final-build.csv")) {
    if ((Get-FileHash $item.Path).Hash -ne $item.Hash) { throw 'Candidate mismatch' }
}
$tag = "l7-resume-$(Get-Date -Format yyyyMMdd-HHmmss)"
$single = "$root\proof\$tag-Grid-jitter-2-none"
if ((Get-PSDrive D).Free -lt (3GB+128MB)) { throw 'Reserve' }
.\tools\run_rollback_pair.ps1 -Godot $exe -Exported -Evidence $single -Delay 2 -Window 8 -Transport redundant -Matches 1 -Port 29776 -Network jitter -Trace -NoShots -RequireIdle
python -B tools/rollback_l4_summary.py --out "$single\summary" --require-idle --require-post $single
if ($LASTEXITCODE) { throw 'Jitter audit' }
.\tools\run_rollback_l5.ps1 -Suite Soak -Tag "$tag-soak" -Candidate $exe -Port 29776 -WaitMinutes 45
$base = "$root\proof\$tag-all"
New-Item -ItemType Directory $base | Out-Null
$pairs = @(Get-Content "$root\proof\l7-final-strict\accepted.txt") + @($single) + @(Get-Content "$root\proof\$tag-soak\accepted.txt")
if ($pairs.Count -ne 10) { throw 'Incomplete' }
$pairs | Set-Content "$base\accepted.txt" -Encoding utf8
```

接着运行本文第一节的三个 Python 汇总命令及制表命令，再用最终 Core 独立复算十项。若单场已通过，连打需要重试，只重开 Soak 并使用成功的清单。不要将受控负载纳入清单。

## 已完成的最终清单与停等复核

最终实测清单为 `D:\KOF-L4\proof\l7-resume-1805-all\accepted.txt`。它按原顺序列出八组旧目录、复测的 D2 抖动单场和第二次十连。命令中的 Tag 可换成另一个全新目录名，不能覆盖留档。首次十连虽完成且离线核对成功，运行中负载超限，不在清单里。复算使用 `D:\KOF-L4\proof\l7\air-final\RollbackHistory.exe`，从项目根目录执行。

```powershell
$ErrorActionPreference = 'Stop'
. .\tools\rollback_l4_env.ps1
$accepted = @(Get-Content "$root\proof\l7-resume-1805-all\accepted.txt")
$check = "$root\proof\l7-check-$(Get-Date -Format yyyyMMdd-HHmmss)"
if ((Get-PSDrive D).Free -lt (3GB+128MB)) { throw 'Reserve' }
New-Item -ItemType Directory $check | Out-Null
& "$root\proof\l7\air-final\RollbackHistory.exe" @accepted
if ($LASTEXITCODE) { throw 'History' }
python -B tools/rollback_l4_summary.py --require-idle --require-post --out "$check\strict" @accepted
if ($LASTEXITCODE) { throw 'Frame audit' }
python -B tools/rollback_l5_clocks.py --out "$check\clocks.json" @accepted
if ($LASTEXITCODE) { throw 'Clock audit' }
python -B tools/rollback_l7_spans.py --out "$check\spans.json" @accepted
if ($LASTEXITCODE) { throw 'Span audit' }
python -B tools/rollback_l7_tables.py $check --out "$check\tables"
if ($LASTEXITCODE) { throw 'Table audit' }
python -B tools/rollback_l7_windows.py --out "$check\tables\WINDOWS.csv" @accepted
if ($LASTEXITCODE) { throw 'Round audit' }
```

RUNS、SAMPLES 与 WINDOWS 对应 docs 下 `ROLLBACK_L7_FINAL_*.csv`。在 Windows 上比较工作树副本时允许文本行尾规范化，数字和行序须逐项匹配。

WINDOWS 只用于同机双方共享 QPC 的记录，先完成 L4 原始帧校验。每行对应一个接收席和一个全局回合。openTransitMs 从对席提交 Open 到本席解码。openRxMinusPeerMs 和 firstTxMinusPeerMs 均用本席减对席，正数表示本席较晚。hashMaxMs 等分位反映对席提交哈希至本席解码的时间，不能当作整段停步。工具逐条核对本席及对席的哈希序号和内容。

inputs、hashes、predictionEnd 分别表示输入满窗、等待对方哈希和预测终局待确认。Groups 是各原因的连续段数，其余列取该原因下 entryNext 不变且入口周期间隔之和最大的段。EntryMs 包含解除等待的那次轮询。首尾 QPC 入口时间加各自 pollApplyMs 之差记为 PollEndSpanMs，仅在末次轮询观察到解除时填写。该值近似轮询后的停等区间，全场实测以 RUNS 的 TrackWait 为准。
