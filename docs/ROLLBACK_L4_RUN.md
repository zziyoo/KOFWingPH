# L4 复测手册

本机 Windows x64，PowerShell 7，Godot 4.7.2 stable mono，.NET 8 目标，CPython 3.11 标准库。只运行 127.0.0.1 上的好友房和回环转发器。沿用 [L3 的设备、导出模板和授权本地数据说明](ROLLBACK_L3_RUN.md)，根目录改为 `D:\KOF-L4`。用独立的 `src` 检出 L4，把自包含 Godot 放到 `bin\Godot`，Python 放到 `bin\python`。本地数据和工具都不入库。不要改防火墙或将转发器绑定到外网。

## 准备候选

在新的专用目录运行。已有输出时使用另一个干净副本或为旧证据留档。不要对已部署的正式包操作。

```powershell
Set-Location D:\KOF-L4\src
. .\tools\rollback_l4_env.ps1
pwsh -NoProfile -File .\tools\export_rollback_l3.ps1 -Kind candidate -L4
dotnet build tests\BattleCore.Tests\BattleCore.Tests.csproj -c Release -p:UseSharedCompilation=false
```

本次试验使用相同 L3 导出宿主和 PCK，单独发布每一版的自包含托管程序集。这样能保持场景、资源和引擎文件一致。复核此做法时，将已核对的 L3 导出副本放入 `out\original`。诊断版使用提交 `b317251` 的源码，第一版使用 `0f11e35`，最终候选使用 `eb30dd1` 的应用和核心源码，运行与审计工具使用当前分支。每版发布到全新子目录。只在全程未改资源、脚本路径或导出设置，且 PCK 与 L3 报告一致时复用旧宿主。以下入口和上面的完整导出二选一。本机保留第一版 `out\candidate` 与最终版 `out\spaced`。手册用全新根目录，将最终版放到 `out\candidate`。在本机复测现存的最终版时，为 Grid、Soak 和人工入口加 `-Candidate D:\KOF-L4\out\spaced\NewKOF.exe`，单场入口相应替换 `-Godot`。

```powershell
$name = 'candidate'  # 诊断版在相应的独立检出中使用 diagnostic
$dest = "$root\out\$name"
if (Test-Path $dest) { throw 'Keep the existing build' }
if ((Get-FileHash "$root\out\original\NewKOF.pck").Hash -ne '84620F9E28081ADEEC6E5CF5FB625211C3B05FEE881ECC42D3D9437424D09929') { throw 'L3 PCK mismatch' }
dotnet publish NewKOF.csproj -c ExportRelease -r win-x64 --self-contained true -p:UseSharedCompilation=false -o "$dest\data_NewKOF_windows_x86_64"
if ($LASTEXITCODE) { throw 'Publish failed' }
Copy-Item "$root\out\original\NewKOF.exe","$root\out\original\NewKOF.pck" -Destination $dest
Get-FileHash "$dest\NewKOF.exe","$dest\NewKOF.pck","$dest\data_NewKOF_windows_x86_64\NewKOF*.dll"
```

## 逐项复跑

所有实验串行。每次选择新标签。正常自动场两席正式特瑞、默认形态、地图 0、可靠控制加冗余输入、60 Hz、默认 D2 W8。双进程图形模式采用 1280×720、OpenGL Compatibility、60 FPS 上限、VSync 关、Dummy 音频，不截屏。建议先运行一次离线矩阵，再测受控缺口，最后做常规网况和连续十场。

```powershell
Set-Location D:\KOF-L4\src
. .\tools\rollback_l4_env.ps1
$tag = Get-Date -Format yyyyMMdd-HHmmss
.\tools\run_rollback_regression.ps1 -Tag "$tag-regression" -RequireIdle
foreach ($build in 'diagnostic','candidate') {
    $dir = "$root\proof\$tag-gap-$build"
    .\tools\run_rollback_pair.ps1 -Godot "$root\out\$build\NewKOF.exe" -Exported -Evidence $dir -Network gap -Trace -NoShots -RequireIdle
    python -B tools\rollback_l4_gap.py $dir --round 1 --seat 1 --frame 553 --sample 560
}
.\tools\run_rollback_l3.ps1 -L4 -Suite Grid -Tag $tag -RequireIdle
.\tools\run_rollback_l3.ps1 -L4 -Suite Soak -Matches 10 -Tag $tag -RequireIdle
python -B tools\rollback_l4_summary.py --out "$root\proof\$tag-summary" --require-idle --require-post --matrix "$root\proof\$tag-regression\release.trx" "$root\proof\$tag-Grid-*-none" "$root\proof\$tag-Soak-jitter-2-none"
```

- `-RequireIdle` 按原门槛检查两段，每段至少 8 点，背景均值 ≤15%、P95 ≤20%，不允许并行 Godot、NewKOF、dotnet 或 testhost。预检失败不启动，运行中失败保留记录。去掉该开关只用于另记争用样本，单独调用 pair 时加 `-MeasureLoad`。未采负载不得通过空闲验收。负载数据不能排除 GPU 或短时调度竞争。
- `Grid` 依次运行 clean D2/0/4、loss D4/2/0、jitter D0/4/2。loss 各向 14 ms，每 47 个数据报丢一个。jitter 各向 9–76 ms，加同样的周期丢失、每 1,250 个报文连续丢 7 个、每 29 个复制一次并额外延迟 95 ms。前 30 个报文保护，方向偏移和实际调度见 [转发器](../tools/rollback_loopback.py)。`Soak` 同一条 jitter 连接 D2 连打，局号递增。
- `gap` 是定点对照。双向 40 ms，转发器识别回环中已有 v2 消息前缀，只在 R1 P2→P1 丢掉首次携带顶帧 F553–557 的数据报。识别到的可靠 Hash F553（含重传）最早在首次丢弃后 640 ms 放行。整个数据报可能还含其他消息。需查看 `shaper.json` 确认掉包集合和实际拦截记录。若前缀因聚合被一次丢掉多个，单次日志与期望不同须单列。它复现短突发丢失和可靠有序等待，不能还原历史 UDP 包序。
- `--require-post` 检查全部更新和已经匹配的动作。L3 和诊断版有已知缺样，分析修复前样本时不加此项。脚本另检查每轮最后一次更新确实处理了 Seal，同一次轮询已收到下一局 Open 的情形也核对。最后一次更新到下一次 `_Process` 之间的绘制信号才可配对。没有信号时留空。
- `rollback_l4_summary.py` 校验双席文件、每场 L2 参考、确认帧和事件、双方可靠 Hash 收发、输入边沿、修正结果及回滚步数。它会合池传入的同类原始行。使用不同标签分别统计预热自动场、人工场、按键探针和诊断场。不能合并空闲与争用数据宣称通过。诊断和负例可以另用 `-L4 -Suite Audit`。物理键盘和 Godot 注入事件见 [按键手册](ROLLBACK_L4_KEYS.md)。

## 时间对齐

`wire.csv` 记录进程内递增序号、Stopwatch 时间戳、Godot 本地微秒、方向、通道、局号、消息类型、帧号和数值。应用发送时刻在调用 ENet Send 之前，接收时刻在取包解码之后。序号与 UDP 数据报、ENet 内部重传分开。Bundle 顶帧为输入目标号，从低至高每 16 位对应顶帧、前一、前二、前三帧。相同重发包不能仅凭帧号一一配对。

`ticks.csv` 追加入口时钟和频率、入口 next/confirmed/verified、轮询后 confirmed、窗口是否解除、封局摘要核对、记录和转换时间及退出阶段。入口 `blocked=inputs` 且 next=561、confirmed=552 表示缺 F553。按同一入口 next 连续累加 periodMs 包含可能解除堵塞的那次轮询，和轮询后仍暂停的 TrackWait 分开。当可靠哈希保护导致发送端尚未采样时，工具会打印缺失哈希的发送和接收时刻及等待区间。更新和绘制采用 [L3 时间边界](ROLLBACK_L3_RUN.md)，包括停等和零步更新。

`rollback_l4_gap.py` 仅用于同一台 Windows 的两进程。用共享 QPC 排序，把两边各自的 Godot 时间用该局观测的中位偏移映射到相对轴，输出残差。不能直接相减两个进程的本地开机时间。跨设备必须另行同步并记录误差。默认定位随后首条匹配边沿，`--sample` 可指定同一席的采样帧。
