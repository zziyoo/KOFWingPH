# NewKOF L5 严格空闲复测

使用 L4 的 [双端定义、输入与故障条件](ROLLBACK_L4_RUN.md) 和 [按键口径](ROLLBACK_L4_KEYS.md)。从干净的 `57955c97d84cf26e1c10cd5589a1df344d73b5ea` 新建候选分支。使用 Windows、PowerShell 7、已有的 D 盘 SDK 缓存、导出与测试 DLL。所有命令从下列目录执行。工作目录只使用独立的试验副本。禁止并行测试或构建。

```powershell
Set-Location D:\KOF-L4\src
. .\tools\rollback_l4_env.ps1
git status -sb
(Get-PSDrive D).Free / 1GB
foreach ($f in Import-Csv "$root\proof\spaced-build.csv") {
    if ((Get-FileHash $f.Path).Hash -ne $f.Hash) { throw "Build changed" }
}
$tag = "l5-$(Get-Date -Format yyyyMMdd-HHmmss)"
```

## 先做无附加探针的基准

```powershell
.\tools\run_rollback_l5.ps1 -Suite Baseline -Compact -Tag $tag
$accepted = @(Get-Content "$root\proof\$tag\accepted.txt")
if ($accepted.Count -ne 10) { throw 'Incomplete baseline' }
python -B tools\rollback_l4_summary.py --out "$root\proof\$tag\result" --require-idle --require-post @accepted
python -B tools\rollback_l5_clocks.py --out "$root\proof\$tag\clocks.json" @accepted
```

- 九组各一场，顺序与 L4 相同。之后为 jitter D2/W8 同一连接十场。只有 ENet 回环，60 Hz、每帧真实状态哈希、事件去重和默认冗余通道不变。每次只启动一对图形进程，不截图、不录屏。
- 先等其他 Godot、NewKOF、dotnet、testhost 退出，再按原门槛连续采样。启动前和运行中分别至少 8 点，背景 CPU 均值 ≤15%、P95 ≤20%，两个阶段均须零其他相关进程。预检失败后等待再测。任何运行期拒收都会保留，单独验证，不混入合格池。均值与 P95 不能跨场拼接。
- `-Compact` 只对新证据目录启用 NTFS 无损压缩。普通模式在剩余不足 3 GiB 加 64 MiB 时停止，压缩模式保留 1 GiB 加 64 MiB 启动余量。低空间不重新导出。按需要每次使用不同标签，禁止覆盖或清理旧证据。
- `progress.log` 记录尝试与拒收。只按 `accepted.txt` 枚举通过项，不要用通配符把不同尝试合并。每组最长等待由 `-WaitMinutes` 指定，超时中止，已完成的样本保留。仅复跑单项可用 `Grid` 或 `Soak`。汇总时核对九组网况和延迟没有重复或遗漏。
- `python -B tools\rollback_l5_load.py --out "$root\proof\$tag\load-index.csv"` 枚举 L5 各目录的原始 `load.csv`。缺失阶段记 0 个样本，指标为空。时序复核与负载索引要求输出文件尚不存在。

## 分开计时

`ticks.csv` 按同机 QPC 配对。计算同一局相邻两次更新的入口差，以及上次入口加实测 PostDraw 到这次入口的间隔。前者包括上次更新，后者可能含限帧、输入处理、外部调度、图形驱动或交换缓冲。按两席区间交集定位共同长间隔。每个 ≥33.333 ms 的交集附局号、入口、窗口状态及 JIT / GC 增量。分位数按原始样本向上取整。定时器抖动可让正常 60 Hz 的入口间隔略超 16.67 ms，和 CPU 更新超预算单列。

`wire.csv` 统计每个真实输入第一次提交给 ENet 至对面首次解码到该输入的时间，覆盖顶帧、历史槽及可靠补发。按两端逻辑帧和输入位核对，排除双方约定的中立延迟前缀与局末以后的输入。此差值含排队、在途、轮询和可能的补发。无法由应用日志测网卡到达时刻。确认与核对对方哈希分列。满窗沿用 L4 的入口间隔求和与轮询后 TrackWait 两种口径。

```powershell
# 人在电脑前并准备好以后再执行 Hands，P1 按 Enter 准备，P2 自动操作
.\tools\run_rollback_l5.ps1 -Suite Hands -Compact -ObserveWindows -Tag "$tag-hands"
$human = Get-Content "$root\proof\$tag-hands\accepted.txt"
Get-Content "$human\clocks.json"
# 独立的视口注入对照，不能算真人按键
.\tools\run_rollback_l5.ps1 -Suite Probe -Compact -ObserveWindows -Tag "$tag-probe"
```

`-ObserveWindows` 在启动前加载外部采样器，在同一启动脚本内按约 10 ms 的等待间隔读取两端主窗口所属线程的状态、等待原因与累计 CPU 时钟。记录每次读取的起止 QPC、线程 ID 和实际采样间隔，查询失败、无窗口和漏采不能视为线程没运行。CPU 增量为粗粒度值。只比较同线程且完全落在交集内的样本。Ready、Running、Wait 的抽样频数无法重建完整上下文切换。该诊断的开销包含在背景 CPU 中，不能混入原始基准。

[微软的 DWM 计时接口](https://learn.microsoft.com/en-us/windows/win32/api/dwmapi/nf-dwmapi-dwmgetcompositiontiminginfo) 在当前 Windows 上使用空窗口句柄。[桌面时序字段](https://learn.microsoft.com/en-us/windows/win32/api/dwmapi/ns-dwmapi-dwm_timing_info) 的 Present 计数变化与合成时钟只作为背景参考。相邻观测间可能经过多次呈现。游戏逐次 Present 调用、驱动阻塞、物理按键接点和屏幕出光均须独立证据。缺少授权的上下文切换或 Present 轨迹时保留未知项。

### 区分入口间隔和更新本身

`rollback_l5_clocks.py` 在 shared 中保留两端各自上次 PostDraw 至下次更新入口重叠至少 33.333 ms 的片段。slowUpdates 按席列出 ≥16.67 ms 的更新，sharedUpdates 只取这些更新互相重叠也达到 16.67 ms 的片段。两种交集都给窗口查询留出起止边界。slowestInput 标记发送方、帧号、应用序号、覆盖槽位和首次收发 QPC 转换的毫秒时点。必须先通过 `rollback_l4_summary.py` 的状态、负载和绘制检查，旧争用对照单列。

复核本机保留的真人场时用以下命令。只在 D 盘足够且已通过空闲检查时单独运行。示例使用与候选相同的 8.0.33 运行时，从已有 NuGet 取包，发布的是离线工具。需先完成上面开头的变量初始化。

```powershell
$pair = "$root\proof\l5-live1-human-1"
$diag = "$root\proof\$tag-diag"
if ((Get-PSDrive D).Free -lt 3GB) { throw 'Wait for adequate space' }
New-Item -ItemType Directory -Path $diag -ErrorAction Stop
. .\tools\rollback_l3_load.ps1
Start-RollbackSampling $diag
if (!(Test-RollbackIdle $diag pre)) { throw 'Wait, retain preflight and retry with a new tag' }
python -B tools\rollback_l4_summary.py --require-idle --require-post --out "$diag\summary" $pair
if ($LASTEXITCODE) { throw 'Audit failed' }
python -B tools\rollback_l5_clocks.py --require-windows --out "$diag\clocks.json" $pair
if ($LASTEXITCODE) { throw 'Clock check failed' }
dotnet publish tools\RollbackHistory\RollbackHistory.csproj -c Release -r win-x64 --self-contained true -p:UseSharedCompilation=false -p:NuGetAudit=false -p:RuntimeFrameworkVersion=8.0.33 -p:RestoreSources="$root\nuget" -o "$diag\runtime"
if ($LASTEXITCODE) { throw 'Publish failed' }
foreach ($file in 'System.Private.CoreLib.dll','coreclr.dll','NewKOF.BattleCore.dll') {
    $original = "$root\out\spaced\data_NewKOF_windows_x86_64\$file"
    if ((Get-FileHash "$diag\runtime\$file").Hash -ne (Get-FileHash $original).Hash) { throw "Changed $file" }
}
$rt = "$diag\runtime\RollbackHistory.exe"
& $rt --inspect 2 1104 1121 $pair > "$diag\state.log"
if ($LASTEXITCODE) { throw 'Offline replay mismatch' }
New-Item -ItemType Directory "$diag\compressed"
compact.exe /C "$diag\compressed"
if ($LASTEXITCODE) { throw 'Compression failed' }
foreach ($destination in 'compressed\first','raw\1','compressed\1','raw\2','compressed\2','raw\3','compressed\3','raw\4','compressed\4') {
    & $rt --probe-frame-writes $pair "$diag\$destination" >> "$diag\trials.txt"
    if ($LASTEXITCODE) { throw 'Writer probe failed' }
}
```

`--inspect` 输出指定局和帧范围内的两席状态，并对整场做离线复算。`--probe-frame-writes` 只复核证据缓冲边界和字节，源、目标必须分离。growth.csv 记录每次可见长度增长或单行写入超预算的位置，不含结束时的 Dispose。不要上传重写的帧记录。将 growth.csv 的 round、frame 关联到原场同局的 `entryConfirmed < frame <= confirmed`，取该次 confirmMs。这是对应批次的总确认时间，包含其他确认工作，不能作为原始写盘时间。

## 回归、旧联机输入与异常

```powershell
.\tools\run_rollback_regression.ps1 -Tag "$tag-regression" -RequireIdle -Compact
foreach ($s in 'Gap','Witness','Duplicate','Reject') {
    .\tools\run_rollback_l5.ps1 -Suite $s -Compact -Tag "$tag-$s"
}
```

回归使用已有 Release 测试程序集，必须逐项通过，矩阵计数从 TRX 提取。Gap 为 F553 定点缺包，Witness 增加独立离线复算，Duplicate 重复输入，Reject 依次验证哈希、版本、配置、越界、主动离开和断进程。短负例退出早于 8 个采样点时，即使拒绝行为正确也仅列入 `functional-only.txt`，没有空闲性能资格。

历史联机回放使用单独的离线工具，直接引用现有导出的 Core。仅在空闲且磁盘空间充足时串行执行。读取原始双方输入，重新推进初态、跨局能量和比分，核对每帧哈希、去重事件 ID、类型及终局，禁止使用接收的预测状态。它只接受正式默认特瑞和原标准地图。Stage 14–26 的历史角色图形验证属于另一套 Godot 归档，不能以这些联机回放代替。

```powershell
$history = "$root\proof\$tag-history"
New-Item -ItemType Directory $history
. .\tools\rollback_l3_load.ps1
Start-RollbackSampling $history
if (!(Test-RollbackIdle $history pre) -or (Get-PSDrive D).Free -lt 3GB) { throw 'Wait for idle and adequate space' }
dotnet build tools\RollbackHistory\RollbackHistory.csproj -c Release -p:UseSharedCompilation=false -p:NuGetAudit=false
if ($LASTEXITCODE) { throw 'History build failed' }
dotnet tools\RollbackHistory\bin\Release\net8.0\RollbackHistory.dll "$root\proof\hands2" "$root\proof\hands-spaced-d2-1412" "$root\proof\cursor-Grid-clean-2-none" "$root\proof\cursor-Soak-jitter-2-none" > "$history\result.txt"
if ($LASTEXITCODE) { throw 'History mismatch' }
```

## 冻结回放

另行使用同一候选的 Godot Debug 历史入口。先检查空闲和 D 盘，用已授权的本地只读归档、对应角色 JSON 与贴图和引擎导入缓存。需要旧的 `local-mugen\stage26-freeze` 中各段原始 duel.log 和 duel.args.txt。只在 D 盘试验树内准备副本。历史参考不可用当前构建生成。图形与无头验证分别执行，不计入 Release 表格。

按实际路径设置 $archiveRoot，指向保留原始 local-mugen 的项目根。下面是本次采用的仓库入口，使用 [MVP-E 固定构建检验](../tools/MvpEValidation/run_r11_locked_gates.py) 的同一组参数，所有场景单进程串行。用新的未占用输出目录。外部任务恢复时应等到再次空闲再启动后续场次。

```powershell
dotnet build NewKOF.csproj -c Debug -p:UseSharedCompilation=false -p:NuGetAudit=false
if ($LASTEXITCODE) { throw 'Debug build failed' }
$historyOutput = "local-mugen\$tag-legacy"
New-Item -ItemType Directory $historyOutput
compact.exe /C $historyOutput
$arc = "$archiveRoot\local-mugen\mvp-a-frozen-archive"
python -B tools\Stage14Validation\frozen_authority.py --archive "$archiveRoot\local-mugen\releases\stage-13c-dbf000e\evidence.zip" --godot "$gd" --output "$historyOutput\13C"
if ($LASTEXITCODE) { throw '13C replay failed' }
$stages = @(foreach ($i in 14..26) { '--stage'; "$i" })
python -B tools\Stage27Validation\frozen_replay.py --godot "$gd" --archive "$arc" --headless-authority --unthrottled-headless --pruned-archive-images --strip-command-audit-dirs --output "$historyOutput\stages" @stages > "$historyOutput\stages.log"
if ($LASTEXITCODE) { throw 'Replay failed' }
```

无头模式继续使用固定 60 Hz 输入和模拟。沿用仓库已有的 CommandAudit 兼容选项，只移除较新诊断输出才有的方向历史字段 dirs。原始输入、战斗字段、条数与配对比对全部保留。13C 使用原有 Vulkan 入口。所有素材、日志、编译结果与截图仅留在本机。

标准回放入口在首个差异处停止。其余阶段可在新目录分别选 `--stage 25`、`--stage 26` 单独执行。保留首个失败及退出码。本机 `D:\KOF-L4\l5-replay-lane.py` 在每个子进程前等待其他相关任务退出，`D:\KOF-L4\l5-cases.py` 另行逐项执行 24–26，在每个变体调用相同的 replay_headless、物理输入核对和 require_same。失败逐条打印并汇总，任一不符以非零退出。该脚本为本机指定了归档和输出路径，复跑前使用新目录，已有证据不覆盖。没有把本机绝对私有源路径、原始日志或角色资源纳入分支。
