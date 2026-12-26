# L3 本机 Release 复跑

[双机设备验收](ROLLBACK_L3_LAN.md) · [输入匹配](ROLLBACK_L3_FEEDBACK.md) · [通道计数](ROLLBACK_L3_CHANNELS.md)

## 环境与导出

在 Windows x64 使用 PowerShell 7。只在 `D:\KOF-L3` 操作。把 L3 候选独立检出到 `src`，为原版 L2 留一个分离工作树 `base`。首次复跑在空目录下准备，已有的导出和证据不覆盖。此脚本只在本次 PowerShell 会话内重定向运行目录，不改用户或机器设置。建议在专用终端运行。

- 本地 Godot 4.7.2 stable mono 编辑器及配套 GodotSharp 在 `bin\Godot`，同目录有 `_sc_`，x86_64 Release 模板位于其 `editor_data\export_templates\4.7.2.stable.mono`。使用本机已安装的 .NET SDK 和 .NET 8 目标包，NuGet 缓存为 `nuget`。
- 在 `bin\python` 放可用的 Windows CPython 3.11，含标准库和 DLLs，无第三方 Python 依赖。丢包和抖动工具只绑定回环地址。不要使用局域网主机作为转发目标。
- 两个工作树使用相同的本地正式特瑞数据和依赖。旧回归还需要 [L 版记录](ROLLBACK_REPORT.md) 所列的 Stage32/33 等本地数据。只补齐被忽略的本地目录，不覆盖已跟踪文件。资产、导入缓存、程序包和日志不得提交。
- 在机器没有其他任务时运行。普通组使用窗口 8，输入延迟在开局握手时固定，默认冗余通道。Godot 图形双进程，OpenGL Compatibility 1280×720，上限 60，关闭垂直同步，Dummy 音频。自动对战通过脚本按合法输入驱动正式默认特瑞，不依赖物理设备。

```powershell
Set-Location D:\KOF-L3\src
. .\tools\rollback_l3_env.ps1
git worktree add --detach D:\KOF-L3\base 338caaad3128935817ea2b2597fe750ad1aa7d56
# 两棵树补齐相同的授权数据后，在两个独立 PowerShell 进程导出。
pwsh -NoProfile -File .\tools\export_rollback_l3.ps1 -Kind baseline
pwsh -NoProfile -File .\tools\export_rollback_l3.ps1 -Kind candidate
$env:NEWKOF_ROLLBACK_TRACE = '1'
dotnet test tests\BattleCore.Tests\BattleCore.Tests.csproj -c Release -p:UseSharedCompilation=false --results-directory D:\KOF-L3\proof --logger "trx;LogFileName=l3.trx"
```

导出工具中的普通 build 供编辑器导入，后续 `--export-release` 才是测量对象。核对实际导出目录里的 BattleCore 程序集调试标志和配置。基线保留原有导出设置，候选须为 ExportRelease 且不含 DisableOptimizations。关闭构建任务后开始测量。

## 各组串行运行

```powershell
. .\tools\rollback_l3_env.ps1
.\tools\run_rollback_l3.ps1 -Suite Baseline -RequireIdle
.\tools\run_rollback_l3.ps1 -Suite Parity -RequireIdle
.\tools\run_rollback_l3.ps1 -Suite Grid -RequireIdle
.\tools\run_rollback_l3.ps1 -Suite Cold -RequireIdle
.\tools\run_rollback_l3.ps1 -Suite Soak -Matches 10 -RequireIdle
.\tools\run_rollback_l3.ps1 -Suite Audit
```

- Baseline 和 Parity 用 L2 原始观测配置，有截图、无逐更新明细，比较时必须同时注明工作负载。Grid 无截图、有追踪，按 clean 2/0/4、loss 4/2/0、jitter 0/4/2 的顺序各一场。Cold 在 clean D2 跳过主动预热，保留自然发生的加载、房间握手、Barrier 和 JIT。Soak 在同一连接连续对局。Audit 运行独立无预测见证者和六个异常场景。每组默认生成新标签。若一项失败，保留日志并继续其他试验，最终返回失败。
- 空闲门槛为一项可复查的本机实验定义。每组先采 8 次，再每秒左右采一次。Windows GetSystemTimes 得出整机忙碌百分比，运行期间扣除两个游戏进程累计 CPU 时间差，占全部逻辑处理器的比例。两段各至少 8 个样本，均值不高于 15%，P95 不高于 20%，没有其他 Godot/NewKOF、dotnet 或 testhost 进程。预采不满足时不启动游戏，运行期间不满足则保留原始数据并拒收为空闲样本。该方法不能排除 GPU、散热、后台瞬时竞争。去掉 `-RequireIdle` 可单独做争用实验。
- clean 为直连回环，loss 为双向各 14 ms、每 47 个报文丢 1 个，jitter 为各 9–76 ms、同样的周期丢包加每 1,250 个报文连续丢 7 个、每 29 个复制 1 个并额外延迟 95 ms。各方向前 30 个报文不丢。序号包括 ENet ACK、重传和聚合，详见 [本机转发器](../tools/rollback_loopback.py)。每次实际报文数和 RTT 会随调度改变。
- 新开 PowerShell 单跑一组时可直接使用下列入口。请给每次测试使用新目录。不要在同一时间运行两个组。若现有安全策略阻止执行，保留原日志，不修改防火墙。

```powershell
. .\tools\rollback_l3_env.ps1
$ev = "$root\proof\trial-$(Get-Date -Format yyyyMMdd-HHmmss-fff)"
.\tools\run_rollback_pair.ps1 -Godot "$root\out\candidate\NewKOF.exe" -Exported -Evidence $ev -Trace -MeasureLoad -NoShots -Delay 2 -Window 8 -Network jitter -Matches 1
python -B tools\rollback_l3_summary.py $ev
python -B tools\rollback_l3_table.py $ev > "$ev\row.csv"
```

## 判定与计时

聚合器专用于默认双方、地图 0 的自动场。按连接内单调局号核对，再逐场只归一化为 1、2 局。两席的 CSV 原始字节必须相同，每场输入、哈希、事件 ID 与类型的规范化 SHA-256 必须等于 `C8406B04CDF7E3EF6D2EFD5FF81B4726DC34728164CA7BE5A01844B6F9BBD5F3`。每席每场应有 2,300 次确认、114 条不重复事件。追踪模式还核对每更新确认数之和、两个席位的边沿数量、目标帧、确认时间和已显示动作最终修正状态。任何未完成场不得计为通过。手动局的输入不同，需用双机指南核对。

| 位置 | 读数 |
| --- | --- |
| `report.json` | 每席预热、进程 GC、分配、工作集、CPU、RTT、带宽、确认数、见证者、修正、补发、停等和事件计数。warmup.simulationMs 包含逐步模拟，hashMs 为单次预热哈希，pipelineMs 为隔离回滚准备。jitMs、gcMs 是这些区间内的增量。 |
| `ticks.csv` | 一行是一次主线程更新，可以执行零步或多步。next/confirmed/verified 分别为下一输入帧、本地确认尾、双方已核对尾。首行 periodMs 为 0，其他为两次更新入口的实时间隔。 |
| updateMs | 从轮询前至 ENet Flush 后，包括输入、纠错、确认、脚本音效调用、场景与 HUD 提交及追踪开销。pollApplyMs 包含收到的消息处理和它触发的重演及确认。flushMs 包含可靠补发检查。 |
| confirmMs | 同次更新所有确认步骤的总耗时，含 hashMs、核对现有对端摘要、确认订阅回调和发送哈希。confirmedViewMs 为其中确认表现提交，witnessMs 为独立复算。 |
| sceneMs、renderMs、postMs | 预测场景与 HUD 更新、FramePreDraw 至 FramePostDraw、主线程更新开始至 FramePostDraw。未观察到绘制信号时留空。都不含物理显示器出光证明。 |
| jitMs、gcMs、mainBytes | 当前线程 JIT 编译时间增量、进程 GC 暂停时间增量、当前线程分配。between 两列覆盖两次更新之间的间隔。Windows threadCpuMs 为内核与用户运行时间差，系统记账很粗，只辅助判断长尾，零值不等于该步未使用 CPU。 |
| blocked | 入口处窗口耗尽、哈希保护上限、预测终局或已确认终局等末尾哈希。按此分类累加前一个间隔，反映可能被挡的时间，和实际暂停采样的 `profile.totalWaitMs` 口径有差异。后者按轮询后仍无法推进的片段计时，不含末尾哈希屏障。 |
| `batches.csv` | ms 是纯重演批次，repairMs 是处理收到的一批输入到完成本地纠错提交的时间，和网络重传 RTT 无关。相同逻辑帧比较世界坐标和动作，前后帧数不同的单列。 |

同一更新内的各计时可能嵌套，不能相加。分位按原始样本合池后取向上取整排名。额外日志、取时与 CSV 输出本身有成本，CPU 与内存数字包括该成本。使用 `tools/rollback_l3_table.py` 时可以依次传入多个完整场目录，输出成功样本的可移植 CSV。失败记录、预期拒绝和空闲筛选失败应另列。
