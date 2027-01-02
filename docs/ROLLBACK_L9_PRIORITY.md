# 节流期间保留优先刷新

[总览](ROLLBACK_L9.md) · [前一版压力组](ROLLBACK_L9_STALL.md#固定游戏程序集复测-f200-与-f1074) · [三处自然缺口](ROLLBACK_L9_STALL.md#另外三处停步时首个优先包被节流) · [Linux 导出](ROLLBACK_L9_LINUX.md#导出与核验) · [传输规则](ROLLBACK_CHANNELS.md)

## 哪个机会被消耗了

前一版 n 为 [`6a4bf2dd`](https://github.com/zziyoo/KOFWingPH/commit/6a4bf2dd4c9eca983178accfcba931f5989da8b9)，后续 o 为 [`05995bcd`](https://github.com/zziyoo/KOFWingPH/commit/05995bcd5c92921dca1957e2358ce421ab156f00)。两版每次停步最多借用一次已到期的交错刷新或倒序扫描，优先补一处输入缺口。实测有一种失败，在 n 的 15 Hz 压力组以及无定点干预的 X11 抖动局都出现了。应用提交优先包后，本地 ENet 因节流舍弃它，后面的普通包又排在缺口之前。对端还在等输入。

[好友房适配器](../scripts/Netplay/FriendLink.cs)只在停步后确实要借用这一次刷新时读取节流值和计数器。[放行估计](../scripts/Netplay/FriendThrottle.cs)按 Godot 4.7.2 ENet 的[实际发送规则](https://github.com/godotengine/godot/blob/4.7.2-stable/thirdparty/enet/protocol.c#L1382-L1413)逐条考虑当前 Flush 中已入队的无序命令，包含之前的哈希请求及副本。本房间消息不分片。在第一个被本地舍弃的同序号命令之后，即使最后一条单独计算能通过，也不能当成能送达。未知计数或不符合预期的队列长度回到原优先顺序。升级引擎后应重新执行[中继入口核对](ROLLBACK_L9_DIAGNOSTICS.md#输入冗余在发送端消失)。

若预测本次会舍弃，[DuelChannels](../core/BattleCore/Netplay/DuelChannels.cs)仍照常提交到期的历史包，照常推进交错或扫描游标。只有优先机会保留到下一次仍满足条件的刷新。没有额外发包，当次正常包也可能被底层舍弃。实际 ACK 可以在下次刷新前消除缺口。估计值不确认输入，不推进模拟，也不为副本或可靠原件签收。即使估错，按原有路径继续扫描和可靠补发。节流参数、25 ms 空闲间隔、66 ms 重发间隔、D2/W8、60 Hz 和 128 帧校验线都不改。

## 固定时序

在原连接代码上先跑[回归用例](../tests/BattleCore.Tests/DuelChannelsTests.cs)。R1 F1074 的前六次覆盖分别以 F1074、1075、1076、1077、1075、1077 结尾。五次更新各前进四帧。两边都停步后，第一次刷新前计数器为 23，限值 24。刷新后计数器为 30，本地舍弃。下一次限值恢复到 32，计数器到 5。旧版断言失败，第一次提交 F1077，第二次提交 F1081。现在把旧顺序也作为正对照保留。以下相对时刻为测试用的整数毫秒，参照现场间隔取整，首个 F1074 样本在测试时钟 200 ms。

| 相对时刻 | 当次通过 | n 包末帧 | o 包末帧 |
| ---: | --- | ---: | ---: |
| 344 | 否 | 1077 | 1081 |
| 398 | 是 | 1081 | 1077 |
| 465、531、598、665 | 是 | 1083、1085、1087、1089 | 1083、1085、1087、1089 |
| 734、798、872、931 | 是 | 1093、1089、1085、1081 | 1093、1089、1085、1081 |
| 998 | 是 | 1077 | 1077 |

两种策略的第一个**能过本地节流**的停步覆盖从 +998 提前到 +398 ms。11 次刷新和通道 0 依次补发的 F1074–1093 不变。600 ms 只描述这一固定的发送时序，无法由此得出具体的远端到达时间。测试逐项比对包内四个掩码，值用帧号低八位。F484 另按实测计数模拟连续四次限值为零，仍从 F503 扫到 F487，计数器恰好为 2 时可以通过限值 2。F886 另测推迟之后有无真实 ACK、下一次空闲刷新在 24 / 25 ms 的边界。

```bash
dotnet test tests/BattleCore.Tests/BattleCore.Tests.csproj -c Release \
  -p:UseSharedCompilation=false -p:NuGetAudit=false \
  --filter 'FullyQualifiedName~.DuelChannelsTests.RetiredRefresh|FullyQualifiedName~.DuelChannelsTests.DeferredSweep|FullyQualifiedName~.DuelChannelsTests.QueueHint'
```

## 配对方法

先按[独立程序方法](ROLLBACK_L9_LINUX.md#导出与核验)准备 n、o（两份都使用各自的游戏和 Core 程序集）。所有测试均只用云端回环，P2 保留独立见证。这里的 12、15 指发方引擎的更新次数上限，只在合成压力试验里设置。两边每次最多仍追六步。定点拦截条件和计时起点与[上一组](ROLLBACK_L9_STALL.md#复验步骤)相同。按编号逐对运行，各组每四对都以 n、o、o、n 为先，F200 顺序相反。每次重新启动进程。

```bash
set -euo pipefail
: "${OUT:?}"
mkdir "$OUT/pressure"
for i in {1..24}; do
  case $((i % 4)) in 0|1) order=(n o);; *) order=(o n);; esac
  groups=(slow)
  if (( i <= 8 )); then groups+=(slow0 sweep); fi
  if (( i <= 4 )); then groups+=(quick0 quick); fi
  for g in "${groups[@]}"; do
    seq=("${order[@]}")
    case "$g" in
      slow)   opts=(--frame 1074 --to 2 --delay 2 --stall-input 15);;
      quick)  opts=(--frame 1074 --to 2 --delay 2 --stall-input 60);;
      slow0)  opts=(--frame 200 --to 1 --delay 0 --stall-input 12);;
      quick0) opts=(--frame 200 --to 1 --delay 0 --stall-input 60);;
      sweep)  opts=(--frame 886 --to 1 --delay 2 --sweep-input);;
    esac
    if [[ "$g" == *0 ]]; then seq=("${order[1]}" "${order[0]}"); fi
    for lane in "${seq[@]}"; do
      dest=$(printf '%s/pressure/%s-%02d-%s' "$OUT" "$g" "$i" "$lane")
      python3 -B tools/rollback_l8_pair.py "$OUT/export-host" "$OUT/release-$lane" "$dest" \
        "${opts[@]}" --hold-ms 1000 --delay-ms 10
      python3 -B tools/rollback_l8_audit.py "$dest" --require-thread-cpu --require-waits > "$dest.json"
      cmp "$dest/p1/frames.csv" "$dest/p2/frames.csv"
    done
  done
done
```

`ticks.csv` 的 `deferredRetryEnd` 为本次保留优先机会的目标包末帧，无此操作为 −1。测量时另用 [Python](../tools/rollback_l9_route.py) 按应用提交顺序、Flush 后实际统计和中继入口组号交叉检查。存在该标记时必须是没有前进的更新，最后一份为原本应发的、更靠后的历史输入，且确实处于会被 ENet 舍弃的队列后缀。通道 1 经过本地节流后仍可能丢失。`--stall-input` 的中继只核对目标帧覆盖，`--sweep-input` 还核对到期标记。全连接的每个组号另用 `--record-enet` 检查。

## 96 场定点复跑的结果

48 对程序、两席共 441600 帧和 21888 项事件。L7、n、o 逐场独立重算一致。两版均未触发 128 帧保护线。**这轮没能再次复现“恰好本地舍弃停步优先刷新”的条件。** o 在这 48 场里没有推迟一次优先发送。即使观察到时间差，也不能把它归到此次调序。

标记齐指 F200、F1074 的最初六条提交都到达中继，或 F886 的第一条 F905 命令到达中继。首次停步覆盖被舍弃只检查发方在预定停步点第一次提交的目标覆盖。目标推迟统计试验中真正推迟过目标优先权的场次。首解码、收发方等待分别列中位和最大值，单位 ms。两端的等候时间只计针对指定缺口的 W8，整场可能还在其他位置停步。

| 条件 | 构建 | 场 | 标记齐 | 停步且有刷新 | 首次停步覆盖被舍弃 | 目标推迟 | 冗余先到 | 首解码 | 最大 | 收方等 | 最大 | 发方等 | 最大 |
| --- | --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| F1074，15 | n | 24 | 23 | 23 | 0 | 0 | 23 | 351.569 | 1221.248 | 218.165 | 342.854 | 67.621 | 111.849 |
| F1074，15 | o | 24 | 24 | 24 | 0 | 0 | 24 | 356.602 | 577.710 | 224.543 | 342.000 | 67.353 | 98.486 |
| F200，12 | n | 8 | 7 | 8 | 0 | 0 | 7 | 353.481 | 1163.491 | 225.536 | 975.122 | 84.500 | 924.055 |
| F200，12 | o | 8 | 6 | 8 | 0 | 0 | 8 | 357.617 | 936.610 | 230.180 | 769.751 | 84.861 | 674.331 |
| F886，60 | n | 8 | 8 | 8 | 0 | 0 | 8 | 366.059 | 401.415 | 226.829 | 317.327 | 68.140 | 85.732 |
| F886，60 | o | 8 | 8 | 8 | 0 | 0 | 8 | 375.001 | 404.973 | 226.149 | 270.357 | 76.549 | 100.544 |
| F1074，60 | n | 4 | 3 | 1 | 0 | 0 | 4 | 179.635 | 249.113 | 17.354 | 137.814 | 0.000 | 34.934 |
| F1074，60 | o | 4 | 4 | 0 | 0 | 0 | 4 | 151.277 | 155.944 | 0.000 | 34.390 | 0.000 | 0 |
| F200，60 | n | 4 | 3 | 0 | 0 | 0 | 4 | 157.186 | 204.393 | 35.669 | 105.347 | 0.000 | 0 |
| F200，60 | o | 4 | 4 | 0 | 0 | 0 | 4 | 153.593 | 154.651 | 44.909 | 52.530 | 0.000 | 0 |

各对计算 o 减 n。全部运行和两侧标记都齐的子集并列。

| 条件 | 指标 | 对数 | 变短 | 最小差 | 差中位 | 最大差 | 标记齐对数 | 变短 | 该差中位 |
| --- | --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| F1074，15 | 首解码 | 24 | 10 | -798.352 | 1.672 | 134.520 | 23 | 9 | 1.800 |
| F1074，15 | 收方等 | 24 | 10 | -189.508 | 16.178 | 305.974 | 23 | 10 | 15.705 |
| F1074，15 | 发方等 | 24 | 10 | -45.150 | 0.428 | 66.660 | 23 | 10 | 0.407 |
| F200，12 | 首解码 | 8 | 3 | -803.811 | 4.787 | 627.339 | 5 | 2 | 2.881 |
| F200，12 | 收方等 | 8 | 3 | -724.226 | 41.175 | 536.296 | 5 | 2 | 30.750 |
| F200，12 | 发方等 | 8 | 3 | -840.177 | 0.361 | 591.275 | 5 | 2 | 0.135 |
| F886，60 | 首解码 | 8 | 3 | -30.989 | 14.640 | 39.289 | 8 | 3 | 14.640 |
| F886，60 | 收方等 | 8 | 4 | -117.039 | 0.126 | 101.433 | 8 | 4 | 0.126 |
| F886，60 | 发方等 | 8 | 4 | -18.336 | 8.862 | 49.774 | 8 | 4 | 8.862 |
| F1074，60 | 首解码 | 4 | 4 | -93.170 | -28.358 | -3.368 | 3 | 3 | -4.389 |
| F1074，60 | 收方等 | 4 | 2 | -137.814 | -17.354 | 34.390 | 3 | 1 | 0 |
| F1074，60 | 发方等 | 4 | 1 | -34.934 | 0.000 | 0 | 3 | 0 | 0 |
| F200，60 | 首解码 | 4 | 2 | -54.214 | -3.108 | 4.984 | 3 | 1 | 4.055 |
| F200，60 | 收方等 | 4 | 1 | -54.678 | 0.161 | 20.019 | 3 | 1 | 0 |
| F200，60 | 发方等 | 4 | 0 | 0 | 0.000 | 0 | 3 | 0 | 0 |

- F1074 压力第 20 对的 n 在 +1221.248 ms 首次通过可靠输入补到 F1074。发方和收方针对指定位置的等候都是零，实际两席分别早两帧停在 next=1090 和 1080，等了 865.935 和 953.895 ms。收方缺的是 F1072，未单独进入等待 F1074 的状态。
- F200 压力第 6、7 对的 o 前六条覆盖中只有五条到达中继，第七次应用提交的优先包成为中继故意移除的第六条覆盖。具体为第 238 组没到、第 241 组被拦、第 248 组放行，以及第 216 组没到、第 228 组被拦、第 235 组放行。可靠通道与正常历史扫描继续。这里没有额外的优先补发用来绕过人为丢包。
- 两端更新上限都是 60 时，每个点各四对。F200 的收方等待配对差中位为 +0.161 ms，F1074 为 −17.354 ms。样本很小且没有触发新逻辑，不作一般性能结论。


## 两端实际收到的优先包

这组只打开 `--record-enet`，观察从应用发送到本机中继入口的每个无序组。没有定点拦截。X11 软件渲染，D2/W8，两个进程均保持原更新配置，独立重启。先运行 16 对普通 jitter，后运行 8 对 step。后者在连接第 11 秒起将单程从 10 ms 改为 50 ms，既不丢包也不重复或改写数据。每四对按 n 先、o 先、o 先、n 先的次序运行。

```bash
set -euo pipefail
export NATURAL="$OUT/natural"
mkdir "$NATURAL"
for profile in jitter step; do
  count=16
  if [[ "$profile" == step ]]; then count=8; fi
  for ((i=1; i<=count; ++i)); do
    case $((i%4)) in 0|1) order=(n o);; *) order=(o n);; esac
    for tag in "${order[@]}"; do
      dir=$(printf '%s/%s-%02d-%s' "$NATURAL" "$profile" "$i" "$tag")
      LIBGL_ALWAYS_SOFTWARE=1 LP_NUM_THREADS=1 xvfb-run -a -s '-screen 0 800x600x24 -nolisten tcp' \
        python3 -B tools/rollback_l8_pair.py "$OUT/export-host" "$OUT/release-$tag" "$dir" \
        --profile "$profile" --virtual-display --record-enet
      python3 -B tools/rollback_l8_audit.py "$dir" --require-thread-cpu --require-waits > "$dir.json"
      cmp "$dir/p1/frames.csv" "$dir/p2/frames.csv"
      cmp "$OUT/real7/p1/frames.csv" "$dir/p1/frames.csv"
    done
  done
done
```

两席共 220800 帧、10944 项事件，L7、n、o 独立重算一致。检查应用提交的通道 1 组号是否全部能由本地节流计数器解释，和每个中继入站命令的操作码、回合、帧和值逐一对齐。接着，逐次读取发方的 `deferredRetryEnd`。以下把同次连接同方向、同回合、发方同一 next、同一目标帧的多次保留合为一处缺口，按首次统计。**缺口表示发方推算值**。收方可能已经收到了输入，确认还没返回。

- 零值更新指节流值为零的更新。尚未收到指首次保留时，收方还没解码覆盖该帧的输入。唯一匹配要求首个解码来自冗余包，按操作、回合、末帧和整个掩码值，只能匹配到保留之后的一次转发。提前到达、原件先到和多种可能一律不计。n 没有保留逻辑，四个保留相关计数均为 0。
- 满窗总时长取两席所有单纯因输入满窗而停步的时长之和，包括与优先包无关的等待。每席 B/s 取双方各自 `txBytesSec` 的算术均值再按场平均。校验触线统计进入更新时已抵达 128 帧保护线的段数。

| 条件 | 版本 | 场 | 通道 1 提交 | 中继收到 | 零值更新 | 保留次数 | 缺口数 | 尚未收到 | 唯一匹配 | 满窗总 ms | 单段最大 ms | 每席 B/s | 校验触线 |
| --- | --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| jitter | n | 16 | 122323 | 119017 | 0 | 0 | 0 | 0 | 0 | 23800.520 | 440.670 | 3964.870 | 0 |
| jitter | o | 16 | 122390 | 118964 | 0 | 5 | 5 | 4 | 2 | 23590.353 | 432.950 | 3967.632 | 0 |
| step | n | 8 | 54149 | 52401 | 0 | 0 | 0 | 0 | 0 | 8313.250 | 359.012 | 3711.389 | 0 |
| step | o | 8 | 54609 | 52927 | 0 | 14 | 12 | 7 | 2 | 9289.019 | 421.059 | 3723.526 | 0 |

两组共 353471 条提交，343309 条到中继。353471 条的放行或舍弃都与计数器模型一致。o 中 17 处推定缺口有 11 处首次保留时对端仍未收到，4 处由紧接着的一组冗余包首次提供。step 第 1 对 P1 的 R1 F616 由第 803 组 F619 补齐，第 3 对 P2 的 R2 F563 由第 2550 组 F566 补齐。从上一次常规提交到这两次发送分别是 29.4103 和 60.4615 ms，至解码分别为 110.7066 和 153.9306 ms。

**没有稳定的整场提速证据。** 按同轮 o 减 n，jitter 双席总等待有 7/16 对缩短，配对差中位 +67.284 ms，最长单段有 10/16 对缩短，差中位 −41.900 ms。step 两项都是 5/8 对缩短，差中位分别为 −306.418 和 −15.642 ms。但 step 的全部等待合计增加 975.769 ms，单组差值范围 −1267.310 到 +2924.779 ms。一次真实丢失、一次长更新或对端慢一轮都可以改变后续的时序，组间差不能直接归因给少数几次调序。

**普通抖动第 7 对，两个方向都观察到一次唯一匹配。** 以放弃优先顺序、仍按原游标提交的那组为零点。下面的组号分别从各自发方启动时计 1，时刻为 ms。每个缺口之前都已提交六个覆盖包，这些包和零点的常规包均未到中继。

| 发方 | 回合和缺口 | 零点组号与末帧 | 计数器 | 限值 | 下组与末帧 | 提交 | 入中继 | 出中继 | 首解码 | 收方满窗累计 |
| --- | --- | --- | --- | ---: | --- | ---: | ---: | ---: | ---: | ---: |
| P2 | R1 F168 | 261，F177 | 23 → 30 | 13 | 262，F171 | 39.4583 | 40.7112 | 72.9641 | 81.6936 | 325.274 |
| P1 | R2 F1034 | 3604，F1041 | 22 → 29 | 9 | 3605，F1037 | 38.9920 | 39.1841 | 82.6763 | 186.0298 | 432.950 |

P2 对 F168 的六次提交为 237、238、239、240、249、256，第一次在 −283.5466 ms。收方 P1 的通道 0 中没有 F168 可靠重发。P1 对 F1034 的六次提交为 3581、3582、3583、3584、3593、3600，第一次在 −493.2027 ms。收方 P2 在 +186.0526 ms 还解码了可靠输入，仅晚 0.0228 ms。这两处记录证明本地保留的优先机会能在下一次刷新时送达输入。无法由旧版另一次连接推断这两处各省了多少时间。

同样的信号并不一定产生可用副本。第 6 对 P1 在零点对 F635 保留优先机会时，收方在 −27.1243 ms 已从第 952 组获得它。另一次对 F639 保留优先机会，收方在 +31.0922 ms 由可靠通道先补齐。第 13 对 P2 的 F435 在 +24.2401 ms 才解码，但匹配的是之前已到中继的第 2614 组。

### 逐个检查保留的刷新

在上一步审计通过后执行。输出每个推定缺口的首次保留组、常规包末帧、解码来源、相对时刻及可匹配的转发组号。时间以同一台 Linux 主机的纳秒单调时钟对齐。记录到的转发时间是中继调用结束时刻。

```bash
python3 -B - "$NATURAL" <<'PY'
import csv, sys
from bisect import bisect_left
from pathlib import Path

def rows(path):
    with path.open() as stream:
        return list(csv.DictReader(stream))

def key(r):
    return tuple(r[k] for k in ('round', 'op', 'frame', 'value'))

for p in sorted(Path(sys.argv[1]).glob('*-??-o')):
    for src, dst in [('1', '2'), ('2', '1')]:
        sent = {int(r['group']): r for r in rows(p/'unsequenced.csv')
                if r['sender'] == src and r['sentNs']}
        tx = [r for r in rows(p/('p'+src)/'wire.csv') if r['dir'] == 'tx' and r['channel'] == '1']
        times = [int(r['qpc']) for r in tx]
        assert times == sorted(times)
        rx = [r for r in rows(p/('p'+dst)/'wire.csv') if r['dir'] == 'rx']
        ticks = rows(p/('p'+src)/'ticks.csv')
        seen = set()
        for i, t in enumerate(ticks):
            end = int(t['deferredRetryEnd'])
            if end < 0:
                continue
            f = end - 3
            when = (t['round'], t['entryNext'], f)
            if when in seen:
                continue
            seen.add(when)
            g = bisect_left(times, int(ticks[i+1]['qpc'])) if i+1 < len(ticks) else len(tx)
            assert g and g not in sent and int(t['qpc']) <= times[g-1]
            r = next((x for x in rx if x['round'] == t['round'] and
                      ((x['op'] == 'InputBundle' and f <= int(x['frame']) <= end) or
                       (x['op'] == 'Input' and int(x['frame']) == f))), None)
            dt = (int(r['qpc']) - times[g-1])/1e6 if r else None
            matches = [n for n in sent if r and key(tx[n-1]) == key(r)
                       and times[n-1] < int(r['qpc'])]
            unique = bool(r and dt > 0 and len(matches) == 1 and matches[0] > g)
            print(p.name, src, when, g, tx[g-1]['frame'], r and r['op'], round(dt,4) if r else None, matches, unique)
PY
```
