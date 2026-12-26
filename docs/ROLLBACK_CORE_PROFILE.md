# L2 · 单独测量重演中的 Core 开销

**复现了首招的冷启动尖峰。** 原版 `bed21022a4786cebeaf111be26eba8069a02910b` 的图形默认档、录像档、重复输入档，P2 最慢重演均在第一局输入帧 11，分别为 41.516、20.821、42.735 ms。原始 `replay.csv` 只记录墙钟。旧版 `RollbackSession.ReplayFrom` 的计时范围是一次 `Simulate`，含读取输入、预测、`BattleSimulation.Step` 和写入环形缓存。确认哈希、离线复算、渲染都在计时范围外。旧 CSV 缺少逐帧 JIT 和 GC 计数，因此以下实验只能说明重现条件，无法追溯每次历史停顿的唯一原因。

## 方法

[独立工具](../tools/RollbackCoreProfile/Program.cs) 在 .NET 8.0.18、Windows x64、工作站 GC、Debug 下运行。使用同一份正式默认特瑞数据、星空擂台逻辑边界、双方各 1,000 HP、初始气 0、种子 1337、99 秒、正式受身和 KO 演出。每版分别启动 3 个新进程，每进程先加载本地数据，再跑第 1 局 1,150 帧。随后从每个帧前快照重演 8 遍，每版共 27,600 次热态单步。各进程顺序运行，机器上有其他并发工作，未控制调度或系统负载，不能据此宣称最坏时延改善。

工具先预测 P1 中立，再按旧重复输入档的开场纠错长度，在第 10 至 16 帧依次修正 P1，并用该帧真实输入预测之后的尾部。P2 输入始终来自本地脚本。每次只把纠正后的首帧结果作为下一帧的检查点。原运行中的包到达间隔和渲染没有复现。每版热态另有 672 个预测尾帧样本，单独统计。

- `open` 记录首次初态哈希，包含生成字段访问器。首次调用还可能计入计时器自身的少量启动成本。
- `restore` 只读检查点数组及状态引用，`step` 只执行从该快照推进一帧的模拟，`hash` 对结果执行完整的协议 1 校验。工具不启动 Godot、ENet、`RollbackSession` 或第二个 `MatchSession`。
- `Stopwatch` 记录墙钟，当前线程的 `JitInfo` 和 `GC.GetAllocatedBytesForCurrentThread` 记录编译与托管分配。GC 代数及暂停时长是进程级计数差，跨区间的暂停可能在后一个区间才可见。采样窗口略宽于墙钟区间。未强制回收。没有等待时间、操作系统调度轨迹或后台编译线程的归因数据。
- 计时结束后另跑 4 遍，使用运行时 GCAllocationTick 采样分配类型。采样次数仅用于定位大户，分配字节数来自计时阶段的线程计数器。分位数取排序后向下取整的 `q × (N−1)` 位置。

## 首次执行

下表给出原版 3 个新进程各自的墙钟和当前线程 JIT 时间，单位 ms。F11 为首次 6A，F15 为首次取消至 236A。

| 区间 | 第一次 / JIT | 第二次 / JIT | 第三次 / JIT | 每次新编译方法数 |
| --- | ---: | ---: | ---: | ---: |
| 初态哈希 | 146.662 / 65.811 | 168.285 / 69.569 | 141.426 / 64.789 | 99 |
| F0 | 210.695 / 203.229 | 211.432 / 203.628 | 166.145 / 160.176 | 430 |
| F10 | 9.006 / 8.159 | 6.422 / 5.797 | 6.257 / 5.639 | 37 |
| F11 | 45.418 / 40.898 | 29.278 / 26.290 | 29.722 / 26.933 | 213 |
| F13 | 8.724 / 7.256 | 3.172 / 2.567 | 2.441 / 1.874 | 11 |
| F15 | 31.750 / 28.343 | 14.049 / 11.524 | 11.955 / 9.878 | 89 |

三次 F11 和 F15 均未观测到 GC 暂停。原版热态 F11 的 24 个样本中位数 0.259 ms，最大 0.562 ms。优化后冷态 F11 仍为 75.602、27.833、39.474 ms，分别有 48.200、24.640、36.131 ms 当前线程 JIT。优化后热态 F11 中位数 0.232 ms，最大 0.465 ms。仅提前创建初态或跑空输入不能预热首次出招、击中、投技、取消等路径。应在准备阶段用单独的本地状态按真实输入跑过这些路径，丢弃预热状态和事件。脚本未走到的招式仍可能首次编译。

## 分配热点与改动

原版第一个进程最常见的三类分配采样是 `RecognitionState.TryMatch` 捕获对象（197 次）、`FighterState[]`（151 次）和 `RecognitionState.Advance` 中捕获匹配结果的对象（117 次）。读取该版本程序集的编译器生成类型及字段，确认每条指令即使早期返回或匹配失败也可能创建闭包。

1. [RecognitionState](../core/BattleCore/Commands/RecognitionState.cs) 将热循环中的捕获谓词改为保持原查找顺序和条件的循环。保留按键边沿、组合去重、426 前缀及原有动作优先级。
2. [BattleSimulation](../core/BattleCore/Simulation/BattleSimulation.cs) 在场上没有投射物且双方均非 Active 时直接返回空投射物结果，沿用已有 ID 计数器。只有 Active 能生成新实体。任一方可能生成实体或场上已有实体时，完整执行原碰撞和出生帧流程。不可变快照的所有权与复制约定保持不变。

## 热态结果

| 操作与版本 | 平均 ms | 中位 ms | P95 ms | P99 ms | 最大 ms | 超过 1/60 秒 | B/次 |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| 原版 Step | 0.23675 | 0.1440 | 0.4040 | 1.4400 | 80.336 | 20 | 20,348.54 |
| 优化 Step | 0.21777 | 0.1156 | 0.3637 | 1.3789 | 209.205 | 27 | 10,691.55 |
| 原版预测尾帧 | 0.17705 | 0.1443 | 0.3459 | 0.7815 | 1.888 | 0 | 20,830.00 |
| 优化预测尾帧 | 0.20008 | 0.1111 | 0.3586 | 1.3381 | 19.780 | 1 | 10,547.71 |
| 原版完整哈希 | 0.05524 | 0.0367 | 0.0711 | 0.2058 | 53.349 | 2 | 32.89 |
| 优化版完整哈希 | 0.05541 | 0.0307 | 0.0669 | 0.2046 | 208.416 | 3 | 37.06 |
| 原版取状态 | 0.00020 | 0.0002 | 0.0004 | 0.0006 | 0.272 | 0 | 0 |
| 优化版取状态 | 0.00022 | 0.0001 | 0.0003 | 0.0005 | 0.613 | 0 | 0 |

每次 Step 分配下降 **47.46%**。Step 区间累计 Gen0/1/2 次数由 48/3/3 变为 24/5/3，进程级暂停增量合计由 118.990 ms 变为 179.522 ms。原版 20 个超预算 Step 中有 2 个伴随 GC 暂停，优化后 27 个中有 5 个。两组超预算 Step 都没有当前线程 JIT 增量。优化版最慢 Step 位于第 2 次运行热态第 6 遍 F957，最慢哈希位于第 3 次运行热态第 2 遍 F273，两者均未记录 GC 暂停或当前线程 JIT。**这些数据没有证明长尾消失，也不足以判定调度原因。** 计时器频率 10 MHz，取状态的典型值已接近计时分辨率。

普通玩家仍需计算每个确认帧的完整哈希并与对端比较。一次独立复算至少再付出一次 Step 和哈希的成本，还会增加分配。独立复算适合保留给验收，能发现双方共享的集成错误。两端哈希仅能检出不同步，无法发现双方同时产生的同一错误。

六次运行分别输出的 1,150 个哈希全部逐项等于原始 Godot 双进程 `final-duplicate/p2/frames.csv` 第一局。末帧 `A1B2097E203A1385`。六个 `hashes.csv` 文件 SHA-256 都为 `BCC616D75C82DDF81F8592AAFA345D7EB558A6BAA804379DFB0A88696D023EEE`。每次热重演也逐项断言与首遍一致。

## 复跑

在 D 盘工作树根目录、已设置 D 盘 .NET / NuGet / 临时目录的 PowerShell 中执行。需本地正式 `data/characters/terry98-mvp-d-default/default.fighter.json`，工具不分发素材。本次证据位于 `D:\KOF-L\l2-core\base-Debug-1..3` 与 `candidate-Debug-1..3`，下例使用新目录。

```powershell
$root = "D:\KOF-L\l2-core\rerun-$(Get-Date -Format yyyyMMdd-HHmmss)"
New-Item -ItemType Directory -Path $root | Out-Null
git archive --format=zip -o "$root\bed21022.zip" bed21022 core/BattleCore
Expand-Archive "$root\bed21022.zip" "$root\base"
foreach ($mode in 'base','candidate') {
    $art = "$root\${mode}build"
    $opts = @()
    if ($mode -eq 'base') {
        $opts = @("-p:ProfileCore=$root\base\core\BattleCore\BattleCore.csproj")
    }
    dotnet build tools/RollbackCoreProfile/RollbackCoreProfile.csproj -c Debug --artifacts-path $art -p:UseSharedCompilation=false -p:NuGetAudit=false @opts
    if ($LASTEXITCODE) { throw "build failed" }
    foreach ($trial in 1..3) {
        $out = "$root\$mode-Debug-$trial"
        dotnet "$art\bin\RollbackCoreProfile\debug\RollbackCoreProfile.dll" $out 8 | Tee-Object -FilePath "$out.log"
        if ($LASTEXITCODE) { throw "profile failed" }
    }
}
```

`samples.csv` 保留每次操作的帧号、墙钟、当前线程分配和 JIT、进程 GC 计数及暂停。首遍为 `pass=0`。另有 `hashes.csv` 和 `allocations.csv`，日志给出每个进程的摘要。
