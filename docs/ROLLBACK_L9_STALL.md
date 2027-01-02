# 两边同时停步时的输入补发

[验收报告](ROLLBACK_L9.md) · [两次自然缺口](ROLLBACK_L9_DIAGNOSTICS.md#双方都满窗后的输入刷新) · [通道约定](ROLLBACK_CHANNELS.md) · [Linux 独立程序](ROLLBACK_L9_LINUX.md)

## 为什么已有 F769 修复还会等很久

L7 已经修复采样继续时的冗余遗漏。正常进度下，连发四份和交错副本都丢失以后，只要出现一个空闲刷新机会就可以重发最早尚无确认的输入。这个策略保留。

在预热版的 X11 抖动矩阵中，P1 等 F200 达 583.083 ms，另一场 P2 等 F1074 达 765.924 ms。发方连续几次更新都要批量追帧，每次只刷新一个历史包。收到的最新可用确认仍指向缺口前一帧。等两边都满 W8，发方已经没有新样本触发旧的补发条件。交错游标已经越过缺口，后面还有四、五个旧包待发。它们发完后，倒序扫描又从最新输入开始。两场最终都是可靠补发先解开等待。发送时间线能说明两次补发相隔多久，无法证明早先几份是在哪一层丢失的。

## 调整

[DuelChannels.Refresh](../core/BattleCore/Netplay/DuelChannels.cs) 只在一次停步中借用第一个合适的交错刷新机会。设 u 为最早尚未确认的输入。

- 本次轮询没有新采样，距最后一次采样已满 25 ms。至少已有 u+8，且 u 没有被环形缓冲覆盖。
- 有到期的交错刷新，但包尾至少是 u+4。该包和后续交错包都不会包含 u。
- 继续使用原有的间隔限制。最早输入的两次优先补发至少相隔 `1000 × 4 / 60` 整除所得的 66 ms。

此时用原有的一个发送机会发 u 至 u+3。下一次继续原来的交错队列，倒序扫描照旧。只有采样推进或重新开局才允许下一次停步优先。发送副本本身不产生 ACK，不移动可靠补发游标。每次 Flush 仍最多增加一个历史输入包和八次到期的可靠输入补发。若没有交错队列、最早输入已经被覆盖、原有交错包已经覆盖 u，按原规则处理。没有改变 W8、128 帧保护线、逻辑节拍或输入延迟。

## 精确复现与反例

[固定节拍测试](../tests/BattleCore.Tests/DuelChannelsTests.cs) 按原来观测到的批次与相对时刻采样。F200 先走 5、5、6 帧。F1074 先走 4、3、4、5、4 帧。丢最初所有六次覆盖，确认只到缺口之前。断言下一次可用刷新、包内四帧的原始输入、后续队列与可靠补发。相同测试也覆盖 D4 和 D8。

| 测试 | 优先补发前 | 修改后 |
| --- | --- | --- |
| D0 F200 | 首次停步刷新到 F205，最早覆盖 F202 | 刷新到 F203，包含 F200 |
| D2、D4、D8 F1074 | 刷新到 F1081，最早覆盖 F1078 | 刷新到 F1077，包含 F1074 |
| 共享发送预算与两种游标 | 期望 F3 时收到 F7 | 逐次检查交错、限频、ACK、恢复、扫描和 26 个可靠补发均通过 |
| 环内起点和两种奇偶位置 | 第一轮期望 F3 时收到 F5 | 四种 D 各走 136 个起点，每轮前进 13 个样本，逐槽比对四个输入 |
| 最早样本已经被覆盖 | 通过 | 通过 |

最后一项单独驱动传输层，刻意越过真实房间会停止采样的位置。最初写测试时把预期包尾误算成 F7，重算后修正为 F9。完整 136 槽历史从 F3 才能读出四个样本，此后是 F5、F7、F9。优先补发前运行七项有六项失败，最后一项已通过。[第一版补发](https://github.com/zziyoo/KOFWingPH/commit/8c112cdd057074beabc56075dcfc07a4c04e3f47)七项均通过。

### 恢复到 60 Hz 轮询

第一版从上次进度或交错刷新开始计 25 ms。若慢更新后立即恢复每隔 16 或 17 ms 轮询，普通交错刷新会一直往后推这个时间。按 0、90、180 ms 分别采样 6、5、5 帧，恢复轮询后第一次刷新到 F5，第二次仍发 F7，不能补 F0。另一个边界是借用刷新后立刻收到 ACK，若没有更新倒序扫描时间，24 ms 就又发了一包。

交错补发版分别使用最后一次采样时间和倒序扫描时间。第二次轮询发 F3，第三次恢复到 F7。ACK 后满 25 ms 才继续倒序扫描。两种轮询间隔和 ACK 用例在第一版均失败。第一次分开计时后，绕环用例显示提前多发一次 F3，原因是它将所有样本的时刻设为 0，150 ms 后才开始轮询。现在分开核对刚采样和已停步的顺序，前者是 F3、F5、F7、F9，后者是 F3、F3、F5、F7，并逐次比对包内四个输入。第二次提交 F3 发生在 F0 被覆盖之前。这十项在分开计时后全部通过。另有五项倒序扫描测试见下文。

```bash
set -euo pipefail
: "${OUT:?}"
test_src=tests/BattleCore.Tests/DuelChannelsTests.cs
test_proj=tests/BattleCore.Tests/BattleCore.Tests.csproj
filter='FullyQualifiedName~.DuelChannelsTests.FirstStationaryRefresh|FullyQualifiedName~.DuelChannelsTests.StationaryRetry'
first=8c112cdd057074beabc56075dcfc07a4c04e3f47
git worktree add --detach "$OUT/before-input" "$first^"
git worktree add --detach "$OUT/first-input" "$first"
git show "$first:$test_src" > "$OUT/before-input/$test_src"
git show "6a4bf2dd:$test_src" > "$OUT/first-input/$test_src"
function check_failure {
  local result=0
  dotnet test "$OUT/$1/$test_proj" -c Release --filter "$2" \
    -p:UseSharedCompilation=false -p:NuGetAudit=false || result=$?
  test "$result" -eq 1
}
check_failure before-input "$filter"
check_failure first-input 'FullyQualifiedName~.StationaryRetryStillRunsWhenPollingReturnsToSixtyHz|FullyQualifiedName~.StationaryRetryPreservesTheSweepDeadlineAfterAnAck'
dotnet test "$test_proj" -c Release --filter "$filter" -p:UseSharedCompilation=false -p:NuGetAudit=false
```

## 双端试验

选择上述两个缺口位置。第一回合只在指定方向拦截能覆盖目标的前六条 InputBundle 命令，可靠 Hash 同帧暂扣 1000 ms，两个方向另加固定 10 ms。保留包内其余命令、反向确认及真实的可靠重传。这样可以检验在可靠输入补发排在未到原件后面时，交错刷新能否解开 W8。这是对缺口机制的定点试验，原现场没有这些人为干预。

两端模拟始终为 60 Hz，单次最多追六步。只在压力组把发方的 Godot 更新上限设成 12 或 15，促使它每次更新批量采样。收方仍为 60。另用两端都为 60 的对照检查正常进度。没有在游戏里加入降低绘制频率的逻辑。这些样本不进入常规矩阵的分位表。

### 开发宿主的探索试验

固定优化版游戏程序集 `1068d72c…`，只更换 Core。修改前为 `abe24850…`，修改后为第一版补发 `7840a189…`，尚未分开计时。先跑双方均为 60 的 F1074，再按每条件八轮反向交错比较压力组。每次都重开两端。单位为 ms。第七次提交、收方首解码均从发方首次提交覆盖目标的输入起算。等待取收方下一帧为目标加 8 以及发方下一帧为目标加 16+D 时、只因输入满窗而实际停步的区间。每列用中位数，偶数个样本取两个中间值平均。首解码和收方等待另列最大值。

| 条件 | 版本 | 场数 | 第七次提交 | 首解码 / 最大 | 收方等待 / 最大 | 发方等待 | 冗余先到 |
| --- | --- | ---: | ---: | ---: | ---: | ---: | ---: |
| F200 D0，发方 12 | 原 | 8 | 827.9 | 985.8 / 1138.0 | 843.2 / 1121.4 | 671.9 | 4 |
| F200 D0，发方 12 | 新 | 8 | 330.1 | 353.1 / 359.4 | 251.6 / 324.5 | 85.1 | 8 |
| F1074 D2，发方 15 | 原 | 8 | 930.1 | 991.8 / 1098.3 | 798.8 / 901.4 | 657.3 | 6 |
| F1074 D2，发方 15 | 新 | 8 | 398.2 | 417.7 / 1149.4 | 228.4 / 892.7 | 67.0 | 7 |
| F1074 D2，双方 60 | 原 | 1 | 134.4 | 158.5 | 37.4 | 0 | 1 |
| F1074 D2，双方 60 | 新 | 1 | 133.8 | 160.5 | 61.2 | 0 | 1 |

F200 的 8/8 对、F1074 的 7/8 对在收方更早补齐且等待更短。两种压力组的逐对收齐时间差中位数分别为 −635.6 和 −602.8 ms。正常更新的对照里，发送方没有在这个位置停步。

**保留一场未按预期拦满六次的记录。** F1074 修改后第二轮，应用层提交八次，只有五次到达中继。第七次提交已经提前到 397.208 ms，但这份补发也落在中继拦截范围内。最后依赖可靠补发，首次解码在 1149.442 ms，收方实际等待 892.749 ms。初版检查要求一定拦满六次，因而报错。保留这场，按实际拦截数、首解码来源重新统计全部预定场次。修改后 F1074 的首解码最大值反而更高。

共 34 对进程。所有逐帧文件与同长度 L7 参考一致，另用 L7、调整前和调整后的三套优化内核分别独立重算，输出一致。探索中继只记录到达时间、包尾帧、数据报号和是否丢弃。事后用发送计数推演覆盖包的序列，逐次核对相同包尾及时间顺序。下面的复验直接在中继入口读取组号和掩码，避免将推演得到的组号当作实测值。

### 复验步骤

先完成 [Linux 临时导出](ROLLBACK_L9_LINUX.md#导出与核验)，在新目录做单变量比较。`j` 和 `n` 分别对应预热版和扫描补发版内核，使用相同的预热版宿主、依赖、游戏程序集和 PCK。`--stall-input` 只供单场、单向的回环诊断，不能与其他定点干预混用。将下列调用的最后一个参数换成 60 即可做对照。

```bash
set -euo pipefail
libs=data_NewKOF_linuxbsd_x86_64
export FIXED="$OUT/isolated-n"
test ! -e "$FIXED"
cp -a "$OUT/release-j" "$FIXED"
cp "$OUT/release-n/$libs/NewKOF.BattleCore.dll" "$FIXED/$libs/"
if test -f "$FIXED/$libs/NewKOF.BattleCore.pdb"; then
  cp "$OUT/release-n/$libs/NewKOF.BattleCore.pdb" "$FIXED/$libs/"
fi
ln -sfn "$FIXED/$libs" "$FIXED/.godot/mono/temp/bin/Debug"
cmp "$OUT/release-j/NewKOF.pck" "$FIXED/NewKOF.pck"
cmp "$OUT/release-j/$libs/NewKOF.dll" "$FIXED/$libs/NewKOF.dll"
cmp "$OUT/release-n/$libs/NewKOF.BattleCore.dll" "$FIXED/.godot/mono/temp/bin/Debug/NewKOF.BattleCore.dll"
function measure_input_recovery {
  local name="$1" tree="$2" to="$3" frame="$4" delay="$5" fps="$6"
  python3 -B tools/rollback_l8_pair.py "$OUT/export-host" "$tree" "$OUT/$name" \
    --to "$to" --frame "$frame" --delay "$delay" --stall-input "$fps" --hold-ms 1000 --delay-ms 10
  python3 -B tools/rollback_l8_audit.py "$OUT/$name" --require-thread-cpu --require-waits > "$OUT/$name.json"
  python3 -B - "$OUT/$name.json" <<'PY'
import json, sys
proof = json.load(open(sys.argv[1]))
assert all(not s['debug'] for s in proof['seats'].values())
print(proof['stallInput'])
PY
}
measure_input_recovery before-1074 "$OUT/release-j" 2 1074 2 15
measure_input_recovery after-1074  "$FIXED"        2 1074 2 15
measure_input_recovery after-200   "$FIXED"        1 200  0 12
measure_input_recovery before-200  "$OUT/release-j" 1 200 0 12
```

复验每轮按这个顺序或反序切换两版，每次更换名称。F1074 八轮中先跑的版本依次是原、新、新、原、原、新、新、原，F200 相反。双方都为 60 时各做前四轮。另在相同两套独立程序上做八轮 D2、X11、`--profile jitter --matches 3`，不用定点干预和慢更新设置，顺序同 F1074。每次重启 Xvfb 并关闭 TCP，具体参数见[显示矩阵](ROLLBACK_L9_RUN.md#优化程序集九组矩阵与十连)。

[审计](../tools/rollback_l9_stall.py)先检查发送、接收、补发的每个输入掩码和每帧记录，再用中继入口的 ENet 组号逐条查发送帧、值、方向和时间。用实际计数和节流值推算应到的组号集合，检查每次到达及是否被拦截。`dropped` 是实际拦到的条数。`firstSixAtRelay` 为真才表示最初六次应用提交都到了中继。第七次提交仍可能在到达前丢失。`via` 和 `inputEnd` 标明实际最先解码的消息。`receiverWaitMs` 和 `senderWaitMs` 分别只统计上述指定位置的纯 W8 停步，不代表整场总等待。无观测字段时输出空值。

## 交错队列已空时的 F886

[独立 Release](ROLLBACK_L9_LINUX.md) 中另有一个实际缺口。第一版分开计时的三连没有哈希触线，但第四回合 P1 因 F886 缺失，停在 next=894 达 233.126 ms。P2 也在 next=904 等了 192.152 ms。这是 F2 定点干预之前的回合。P2 是发送 F886 的一方，双方 D2/W8，均以 60 Hz 运行。以 P2 第一次提交 F886 为零，单位为 ms。

| 时刻 | 记录 |
| ---: | --- |
| 0–0.6 | P2 连续提交 F886–889，四个包都覆盖 F886。 |
| 68.2 / 87.7 | 两个交错包分别以 F887 / F889 结尾。P1 没有收到前六个覆盖包。 |
| 153.5 | P2 只核对到 F877，优先补发 F878–881。 |
| 233.3–233.4 | P2 本次更新采样到 F905，发完以 F901 结尾的交错刷新。 |
| 249.5 | P2 首次在 next=904 满窗，尚未到倒序刷新时间。 |
| 268.0 | P2 已核对到 F885，交错队列没有待发包，倒序刷新到 F905。 |
| 301.2 / 333.0 / 366.4 | 继续倒序刷新到 F901、F897、F893。 |
| 349.7 / 391.8 | P2 交给可靠通道的补发先抵达 P1。 |
| 399.7 / 425.1 | 倒序刷新才覆盖 F886 并在 P1 解码。 |

### 哪些输入仍可能是缺口

设本端已采样 N 次，输入延迟为 D，双方使用相同窗口 W。要抵达这个位置，本端必须收到对方到 N−W−1 的输入，所以对方至少采了 N−W−D 次。对方要抵达它的位置，也需要本端至 N−2W−D−1 的输入。本端下一次发送的目标帧是 N+D，代入后可以直接计算最早可能仍缺的输入。

```text
gap = N − 2W − D = nextInput − 2 × (W + D)
```

本例是 `906 − 2 × (8 + 2) = 886`。这条关系**只用于选一份历史包**。两端不使用估计值完成确认、移动可靠补发游标、忽略哈希、前进或跳步。若对端在等待别的输入，这个下界不保证就是实际缺口。

没有交错刷新到期时，若倒序刷新时间已到、gap 尚未确认、当前倒序块的包尾至少到 gap+7，就把一个机会借给 gap 到 gap+3。交错与倒序两条路径合计每次停步只借一次，沿用 66 ms 的最小间隔。下一次回到原先的倒序游标。代价是原计划发送的部分较新样本可能晚一个机会。若确认已覆盖 gap，或将要发送的块已经足够靠近，则沿用原顺序。

### 倒序扫描的精确测试

把相同测试先置于分开计时版 `e5403e2c`。五项中四项失败，ACK 已到 F886 时维持原顺序的用例通过。ACK 只有 F885 或 F877 时，旧版第一次仍发到 F905，覆盖 F902–905。修复后两种情况都发到 F889，下一次回到 F905。另两项覆盖 6 种窗口与 5 种延迟的组合，以及首次到期还受 66 ms 限制的情形。修复后五项全过。

```bash
set -euo pipefail
test_src=tests/BattleCore.Tests/DuelChannelsTests.cs
test_proj=tests/BattleCore.Tests/BattleCore.Tests.csproj
filter='FullyQualifiedName~.DuelChannelsTests.StoppedSweep'
git worktree add --detach "$OUT/before-sweep" e5403e2c467091123295a5e95cd3630a95feef82
git show "6a4bf2dd:$test_src" > "$OUT/before-sweep/$test_src"
rc=0
dotnet test "$OUT/before-sweep/$test_proj" -c Release --filter "$filter" \
  -p:UseSharedCompilation=false -p:NuGetAudit=false || rc=$?
test "$rc" -eq 1
dotnet test "$test_proj" -c Release --filter "$filter" \
  -p:UseSharedCompilation=false -p:NuGetAudit=false
```

### F886 受控双进程

用上面的 `isolated-n` 步骤再做一份 `isolated-m`，将其中的 `release-n` 改为 `release-m`。两套宿主、PCK、游戏程序集和依赖一致，只切换 BattleCore。R1 D2/W8，双方均为 60，双向各加 10 ms。向 P1 暂扣 F886 的原件 Hash 1000 ms，使可靠补发不至于提前结束试验。从 P2 的第一个覆盖包到中继首次看到以 F905 结尾的包为止，丢弃所有覆盖 F886 的 InputBundle，包含 F905 所在数据报里的同类命令。其余不拦截。F905 之前到底有多少份副本，取决于实际轮询和节流。这项试验只模拟两个窗口同时耗尽的条件，不要求重放时钟和丢包数量与发现时相同。

```bash
function check_sweep {
  local run="$OUT/sweep-$1-$2"
  python3 -B tools/rollback_l8_pair.py "$OUT/export-host" "$OUT/isolated-$1" "$run" \
    --sweep-input --frame 886 --to 1 --hold-ms 1000 --delay-ms 10
  python3 -B tools/rollback_l8_audit.py "$run" --require-thread-cpu --require-waits > "$run.json"
  python3 -B - "$run.json" <<'PY'
import json, sys
proof = json.load(open(sys.argv[1]))
assert all(not s['debug'] for s in proof['seats'].values())
print(proof['stallInput'])
PY
}
for i in {1..12}; do
  case $i in
    1|4|5|8|10|11) check_sweep m "$i" ; check_sweep n "$i" ;;
    *) check_sweep n "$i" ; check_sweep m "$i" ;;
  esac
done
```

`firstMarkerAtRelay` 仅在第一次提交的 F905 真到了中继时为真。以 P2 首次提交覆盖包为零，`firstInputMs` 是 P1 首次解码能够填补该输入的消息的时间。`receiverWaitMs` 和 `senderWaitMs` 分别取 P1 在 next=894、P2 在 next=904 的纯输入等待。按配对编号计算差值，新版减旧版，保留全部启动。

### F886 结果

**12 对中 12 对的首解码、收方停步和发方停步都缩短。** 24 场均在中继看到了第一次提交的 F905，分别拦截 9 条覆盖 F886 的命令。P1 后来均从末尾为 F889 的 InputBundle 恢复。每席 2300 帧、114 项事件，48 个文件与 L7 参考逐字节相同。全程无校验触线。

旧内核为交错补发版 `e5403e2c`，新内核为 `6a4bf2dd`。相同的游戏程序集、相同的 D2/W8。单位为 ms。到 F905 指首次提交 F886 到首次提交 F905 的间隔。重发指首次提交 F905 到下一次提交覆盖 F886 的包。首解码指从首次提交 F886 到 P1 真正解码的间隔。负的配对差表示新内核更短。各列的中位数均取两个中间值的平均。

| 指标 | 旧中位 | 旧最大 | 新中位 | 新最大 | 对数 | 新较短 | 最小差 | 差中位 | 最大差 |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| 到 F905 | 316.158 | 333.920 | 316.273 | 321.341 | 12 | 3 | -21.070 | 0.901 | 6.017 |
| F905 后重发 | 166.511 | 169.639 | 33.179 | 67.651 | 12 | 12 | -136.023 | -133.349 | -99.646 |
| 首解码 | 499.679 | 521.458 | 368.094 | 409.308 | 12 | 12 | -154.221 | -127.914 | -90.863 |
| 收方等待 | 349.081 | 380.698 | 233.950 | 300.211 | 12 | 12 | -218.382 | -83.158 | -14.800 |
| 发方等待 | 200.192 | 215.288 | 67.763 | 102.598 | 12 | 12 | -136.974 | -119.683 | -99.215 |

在 P2 因输入满窗停步的更新内，旧内核每轮都依次发出 F905、901、897、893、889。新内核第一轮刷新就发 F889 的有九对，其余三对先发 F905，第二次再发 F889。两种顺序都不会把重发当成确认。

同样中继首先看到 F905 时，扫描补发版内核在第一对和第二对的行为不同。以 P2 首次提交 F905 的本地时刻为零。第一对上次发出末尾为 F889 的包在 −47.4 ms，下一次到期刷新在 +33.2 ms，已相隔约 80.6 ms，可以先补 F886–889。第二对上次提交在 −16.6 ms，+33.0 ms 的首次刷新离上次仅约 49.6 ms，仍按原顺序发 F905，+66.6 ms 才借用下一次刷新发 F889。这与原来同类补发最少相隔 66 ms 的限制相符。不能把“第一次刷新一定补到”作为保证。

| 轮 | 旧重发 | 新重发 | 旧首解码 | 新首解码 | 旧收方等 | 新收方等 | 旧发方等 | 新发方等 |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| 1 | 168.441 | 33.175 | 495.134 | 375.795 | 300.636 | 234.119 | 200.707 | 66.825 |
| 2 | 166.278 | 66.632 | 499.868 | 409.006 | 368.663 | 300.211 | 200.942 | 101.727 |
| 3 | 165.179 | 33.298 | 516.086 | 361.865 | 380.698 | 217.862 | 204.359 | 67.385 |
| 4 | 165.403 | 29.380 | 492.580 | 367.002 | 250.638 | 235.838 | 183.301 | 54.418 |
| 5 | 166.522 | 33.188 | 504.309 | 362.471 | 349.102 | 250.495 | 202.274 | 67.567 |
| 6 | 166.431 | 33.183 | 497.016 | 371.499 | 317.620 | 233.781 | 185.072 | 67.491 |
| 7 | 166.749 | 64.604 | 501.986 | 409.308 | 351.268 | 268.791 | 201.221 | 101.728 |
| 8 | 167.567 | 32.709 | 499.436 | 369.186 | 350.990 | 167.034 | 184.499 | 67.587 |
| 9 | 166.434 | 30.645 | 499.490 | 365.524 | 352.003 | 133.621 | 190.480 | 70.501 |
| 10 | 166.604 | 33.117 | 499.483 | 360.370 | 349.060 | 200.568 | 187.800 | 68.414 |
| 11 | 169.639 | 67.651 | 521.458 | 401.717 | 317.722 | 237.924 | 215.288 | 102.598 |
| 12 | 166.500 | 33.136 | 502.906 | 362.068 | 251.296 | 200.736 | 199.678 | 67.938 |

此处能区分时间节约出现在哪一段。两版从 F886 到 F905 的中位数只相差约 0.1 ms。时间差主要出现在 F905 之后的覆盖包顺序。每轮发出 F905 之前都故意拦截所有覆盖包，因此不能把这些差值推广为普通网络下每次按键的收益。

## 固定游戏程序集复测 F200 与 F1074

按[上述顺序](#复验步骤)运行 64 对进程。只更换预热版 `ca7513a5` 和补发版 `6a4bf2dd` 的内核。游戏程序集均为预热版 `269acdbd…`，两种内核分别为 `ee5bf41d…` 和 `32d188b1…`。下表前四列区分条件、版本和第一个丢失阶段。停步列统计发方在指定位置出现纯输入满窗的场数。首轮重发指发方第一次停在这个位置的更新就提交了覆盖包。该包是否真的发送由组号另查。

发方限制为 12 或 15 次更新每秒时，单次有进度的更新通常分别采集 5 或 4 帧。逻辑仍为 60 Hz。各项时间取组内中位数，单位 ms，另列对应最大值。首解码从发方第一次应用提交算起，包含之前六次被拦截的时间。第七次提交只在确实存在该提交时计时。

| 条件 | 内核 | 场数 | 最初六条到中继 | 冗余先到 | 停步 | 首轮重发 | 第七次提交 | 首解码 | 最大 | 收方等 | 最大 | 发方等 | 最大 |
| --- | --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| F200，60 Hz | 预热 | 4 | 4 | 4 | 0 | 0 | 133.096 | 152.437 | 179.559 | 35.182 | 65.062 | 0.000 | 0 |
| F200，60 Hz | 补发 | 4 | 4 | 4 | 0 | 0 | 133.548 | 157.635 | 162.021 | 11.031 | 22.229 | 0.000 | 0 |
| F1074，60 Hz | 预热 | 4 | 4 | 4 | 0 | 0 | 135.030 | 151.275 | 161.756 | 0.000 | 0 | 0.000 | 0 |
| F1074，60 Hz | 补发 | 4 | 4 | 4 | 0 | 0 | 131.897 | 152.018 | 154.381 | 0.000 | 34.892 | 0.000 | 0 |
| F200，12 Hz | 预热 | 8 | 7 | 7 | 8 | 1 | 828.571 | 845.916 | 1174.808 | 761.445 | 933.487 | 585.011 | 917.689 |
| F200，12 Hz | 补发 | 8 | 8 | 8 | 8 | 8 | 330.602 | 350.518 | 356.061 | 243.109 | 283.999 | 85.678 | 95.969 |
| F1074，15 Hz | 预热 | 8 | 8 | 8 | 8 | 0 | 866.591 | 888.569 | 1013.173 | 762.244 | 824.536 | 600.394 | 733.619 |
| F1074，15 Hz | 补发 | 8 | 8 | 8 | 8 | 8 | 333.166 | 355.844 | 1019.380 | 218.835 | 760.175 | 67.248 | 724.355 |

两端更新上限均为 60 时，发方没有一次在目标位置停步，首解码差在两处都是四对中两对较短。进入慢更新条件后，F200 的首解码八对全部缩短，F1074 缩短七对。收方在缺口处的等待两处均八对全部缩短。下列差值为同一轮补发版减预热版。最右侧只保留两次运行中首六次提交都抵达中继的配对。中位数按配对差计算。

| 条件 | 指标 | 对数 | 新较短 | 最小差 | 差中位 | 最大差 | 六条齐对数 | 新较短 | 该差中位 |
| --- | --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| F200，60 Hz | 首解码 | 4 | 2 | -17.539 | -3.601 | 6.836 | 4 | 2 | -3.601 |
| F200，60 Hz | 收方等待 | 4 | 3 | -65.062 | -24.067 | 4.449 | 4 | 3 | -24.067 |
| F200，60 Hz | 发方等待 | 4 | 0 | 0 | 0.000 | 0 | 4 | 0 | 0.000 |
| F1074，60 Hz | 首解码 | 4 | 2 | -8.366 | -2.223 | 3.474 | 4 | 2 | -2.223 |
| F1074，60 Hz | 收方等待 | 4 | 0 | 0 | 0.000 | 34.892 | 4 | 0 | 0.000 |
| F1074，60 Hz | 发方等待 | 4 | 0 | 0 | 0.000 | 0 | 4 | 0 | 0.000 |
| F200，12 Hz | 首解码 | 8 | 8 | -829.788 | -496.661 | -479.206 | 7 | 7 | -495.697 |
| F200，12 Hz | 收方等待 | 8 | 8 | -649.488 | -519.667 | -431.246 | 7 | 7 | -519.105 |
| F200，12 Hz | 发方等待 | 8 | 8 | -821.720 | -499.560 | -486.402 | 7 | 7 | -499.235 |
| F1074，15 Hz | 首解码 | 8 | 7 | -655.529 | -523.186 | 124.066 | 8 | 7 | -523.186 |
| F1074，15 Hz | 收方等待 | 8 | 8 | -673.275 | -537.909 | -25.876 | 8 | 8 | -537.909 |
| F1074，15 Hz | 发方等待 | 8 | 7 | -666.504 | -532.759 | 190.852 | 8 | 7 | -532.759 |
| 无定点 | 输入满窗合计 | 8 | 4 | -3542.007 | -320.870 | 3196.918 | — | — | — |
| 无定点 | 输入满窗最长 | 8 | 5 | -264.176 | -47.168 | 221.124 | — | — | — |
| 无定点 | 全部等待合计 | 8 | 5 | -3525.990 | -513.597 | 3129.444 | — | — | — |
| 无定点 | 全部等待最长 | 8 | 5 | -264.176 | -47.168 | 221.124 | — | — | — |

有两处需要单独说明。

- F200 压力第一轮，预热版发方提交了七个覆盖包。中继实际只见第 209、210、211、227 组，全被拦截。最终靠可靠输入，首解码 1174.808 ms。该轮保留在总表，只从最右侧的六条齐子集排除。
- F1074 压力第六轮，首六次两版都齐，补发版提交第七次较早，首解码反而慢了 124.066 ms。P1 在 `next=1092`、`verified=1073` 停步，第一轮刷新于 +343.536 ms 提交 F1077。它是当次唯一的无序命令。计数器从 23 到 30，超过限值 24。中继没有第 1285 组。下次刷新时限值已回到 32，但唯一的优先机会已经用完。后面依次发 F1081、1083、1085、1087、1089、1093、1089、1085、1081。直到 +998.488 ms，第 1295 组才再次发出 F1077 并抵达中继。P2 在 +1019.380 ms 解码，等了 760.175 ms，P1 等了 724.355 ms。预热版当轮首解码 895.314 ms，P2 等了 786.051 ms。收方等候起点不同，两个指标的变化方向可以相反。

## 普通 X11 抖动对照

不定点丢包的八对三连也使用完全相同的预热版游戏程序集，只换内核。每个三连的两席各 6900 帧、342 项事件。时间为两席各自停等之和，重叠时两边各算一次。最长取单席单段。输入满窗只计位掩码为 1 的等待。发送速率取各席报告的平均值。

| 内核 | 满窗合计 ms | 单段最长 ms | 全部等待 ms | 通道 1 输入包 | 可靠补发 | 每席 B/s | 哈希触线 |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| 预热 | 31444.525 | 502.117 | 33280.000 | 168317 | 5928 | 4291.8 | 0 |
| 补发 | 30569.411 | 577.517 | 31989.461 | 167610 | 5450 | 4265.4 | 0 |

只有四对的满窗总量下降，五对的单段最长下降。预热版第一轮 P2 的 R3 F920–926 连续七帧，副本核对后分别让 F1048–1054 在原件解码前推进，领先 18.479–115.577 ms。补发版八轮均没有必须使用副本才能推进的帧。两组都开启了副本，缺失的包不一定相同。

### 追踪最长等待

补发版第三轮，P1 在 R3 的 `next=440` 因 F432 缺失停在 W8，16 次更新实等 577.517 ms。P2 随后也停在 `next=450`，等待 421.015 ms。以 P2 首次提交 F432 为零。由每次更新的发送顺序、节流值和计数器复算，+0 至 +140.832 ms 覆盖 F432 的前六个无序命令都在本地舍弃范围内。已逐更新核对计数器。P2 在 +393.386 ms 首次停步刷新就补了 F435，同次也提交了可靠 F432。+661.621 ms 再次发 F435，P1 到 +772.720 ms 首次解码 F435，+802.818 ms 收到可靠 F432。两个后续 F435 均符合本地放行条件。此组只记录了中继的总量，没有单独记录组号，无法断定 P1 解码的是哪一个 F435，也不能判定未解码的另一个丢在哪里。

### 另外三处停步时首个优先包被节流

使用相同的复算方法。下表在发方首次提交缺口输入后计时。首包指停步后的第一份覆盖包，下一机会只表示后续历史刷新中第一个符合放行条件的通道 1 命令。计数器和限值取发方刷新后的值。各时间均以 ms 计。

| 轮和位置 | 发方 | 收方等待 | 首包末帧 | 提交 | 计数器 / 限值 | 下一机会所发末帧 | 该更新入口 | 计数器 / 限值 | 实际先解码 | 首解码 |
| --- | --- | ---: | ---: | ---: | --- | ---: | ---: | --- | --- | ---: |
| 1，R4 F976 | P2 | 414.804 | 979 | 327.504 | 26 / 21 | 987 | 368.231 | 1 / 21 | 可靠 | 590.052 |
| 3，R3 F950 | P1 | 468.567 | 953 | 257.882 | 31 / 22 | 957 | 303.372 | 6 / 22 | 可靠 | 561.151 |
| 8，R1 F484 | P2 | 532.142 | 487 | 352.161 | 6 / 0 | 491 | 488.571 | 2 / 2 | 可靠 | 665.049 |

前两处是交错队列仍有积压。末处的倒序扫描在发 F487 后依次发 F503、499、495、491、487，只有 F491 符合放行条件。节流为零时也必须继续正常刷新，才能继续更新计数器。只根据下一次预计放行的时间推算节省量会漏掉再次丢包和解码所需的时间，这里不做这样的推断。

### 从双方记录定位一次缺口

以下例子接收四个参数，分别为两席记录的父目录、回合、缺少的输入帧、收方。`PAIR` 指向上文第三轮补发版的三连记录，另两处可替换为各自参数。先完整审计，后查单一时间线。`eligible` 只表示预计可通过 ENet 发送端节流，本组没有逐包中继证据。

```bash
set -euo pipefail
: "${PAIR:?}"
python3 -B tools/rollback_l8_audit.py "$PAIR" --require-thread-cpu --require-waits > /dev/null
PYTHONPATH=tools python3 -B - "$PAIR" 3 432 p1 <<'PY'
from pathlib import Path
from bisect import bisect_right
import sys
from rollback_l3_summary import rows
from rollback_l9_route import predicted_groups
raw, rd, f, receiver = sys.argv[1:]
root, f = Path(raw), int(f)
sender = root / {'p1':'p2', 'p2':'p1'}[receiver]
def covers(row):
    return row['round'] == rd and (
        row['op'] == 'InputBundle' and f <= int(row['frame']) < f + 4 or
        row['op'] == 'Input' and int(row['frame']) == f)
sent = [r for r in rows(sender/'wire.csv') if r['dir'] == 'tx']
tx = [r for r in sent if r['channel'] == '1']
ticks = list(rows(sender/'ticks.csv'))
eligible = predicted_groups(sender, ticks, tx)
times = [int(t['qpc']) for t in ticks]
start = int(next(r for r in sent if covers(r))['qpc'])
def ms(row):
    return round((int(row['qpc']) - start) / 1e6, 4)
for i, row in enumerate(tx, 1):
    t = ticks[bisect_right(times, int(row['qpc'])) - 1]
    if covers(row) or t['waitMask'] == '1' and row['round'] == rd and 0 <= ms(row) <= 1000:
        print(ms(row), i, row['op'], row['frame'], t['entryNext'], ms(t),
              t['enetCounter'], t['enetThrottle'], 'eligible', i in eligible,
              'deferred', t.get('deferredRetryEnd'))
for row in sent:
    if row['op'] == 'Input' and covers(row):
        print('repair', ms(row))
for row in rows(root/receiver/'wire.csv'):
    if row['dir'] == 'rx' and covers(row):
        print('decoded', ms(row), row['op'], row['frame'])
PY
```

## 慢更新后恢复正常轮询

上文的固定节拍测试可以直接控制每次轮询的时间。为了在双端也产生相似的采样积压，另用一份**临时开发宿主**，只在第一回合、指定发送席、指定更新结束后阻塞几次。D2 F1074 用 65 ms，D0 F200 用 81 ms。到达 next=1092 或 next=216 后不再阻塞。两端均按 60 Hz 运行，保持每次最多六步。这个人为停顿发生在记录本次更新之后，不计入任何常规性能表。没有改动项目中的游戏脚本。

分别采用预热版 j、首次停步补发版 k 和分开计时版 m 的内核。三个版本只切换内核文件，共用完全相同的游戏程序集。先完成[开发宿主准备](ROLLBACK_L9_RUN.md#准备对照工作树)。下例的工作树、导入缓存和输出均为临时目录。

```bash
set -euo pipefail
export TEMP_SERIES="$OUT/transient"
mkdir "$TEMP_SERIES"
for t in j k m; do
  case "$t" in
    j) rev=ca7513a506986aca1edda8746a1b61bdd8dc55dd ;;
    k) rev=8c112cdd057074beabc56075dcfc07a4c04e3f47 ;;
    m) rev=e5403e2c467091123295a5e95cd3630a95feef82 ;;
  esac
  s="$TEMP_SERIES/src-$t"
  mkdir "$s"
  git archive "$rev" -- NewKOF.csproj project.godot core/BattleCore data scenes scripts \
    icon.svg icon.svg.import THIRD_PARTY_NOTICES.txt | tar -x -C "$s"
  dotnet build "$s/NewKOF.csproj" -c ExportRelease -p:UseSharedCompilation=false -p:NuGetAudit=false
done
bin=.godot/mono/temp/bin
j="$TEMP_SERIES/src-j"
mkdir "$TEMP_SERIES/game"
git archive ca7513a5 -- NewKOF.csproj project.godot data scenes scripts icon.svg icon.svg.import \
  THIRD_PARTY_NOTICES.txt | tar -x -C "$TEMP_SERIES/game"
python3 -B - "$TEMP_SERIES/game" "$j/$bin/ExportRelease/NewKOF.BattleCore.dll" <<'PY'
from pathlib import Path
import sys
g, dll = map(Path,sys.argv[1:])
p = g/'NewKOF.csproj'
src = p.read_text()
line, = (x for x in src.splitlines() if 'ProjectReference Include' in x)
p.write_text(src.replace(line,f'    <Reference Include="NewKOF.BattleCore"><HintPath>{dll}</HintPath></Reference>'))
p = g/'scripts/Netplay/FriendRoom.cs'
s = p.read_text()
anchor = '            UpdateReport();\n            CaptureMovie();'
assert s.count(anchor)==1
p.write_text(s.replace(anchor,anchor+'''
            // Temporary diagnostic fixture, after the measured tick only.
            if (canPlay && Demo && _round == 1)
            {
                if (Seat == 0 && _local.Delay == 2 && _session.NextFrame is >= 1071 and < 1092)
                    System.Threading.Thread.Sleep(65);
                if (Seat == 1 && _local.Delay == 0 && _session.NextFrame is >= 199 and < 216)
                    System.Threading.Thread.Sleep(81);
            }'''))
PY
dotnet build "$TEMP_SERIES/game/NewKOF.csproj" -c ExportRelease -p:UseSharedCompilation=false -p:NuGetAudit=false
for t in j k m; do
  target="$TEMP_SERIES/test-$t"
  mkdir -p "$target/$bin"
  for item in project.godot scripts scenes data NewKOF.csproj icon.svg icon.svg.import THIRD_PARTY_NOTICES.txt; do
    ln -s "$TEMP_SERIES/game/$item" "$target/$item"
  done
  for item in imported global_script_class_cache.cfg uid_cache.bin .gdignore; do
    ln -s "$L7/.godot/$item" "$target/.godot/$item"
  done
  cp -a "$TEMP_SERIES/game/$bin/ExportRelease" "$target/$bin/Debug"
  cp "$TEMP_SERIES/src-$t/$bin/ExportRelease/"NewKOF.BattleCore.{dll,pdb} "$target/$bin/Debug/"
  sha256sum "$target/$bin/Debug/"NewKOF*.dll
done
orders=(jkm kmj mjk mkj kjm jmk)
for i in {1..6}; do
  order=${orders[$((i-1))]}
  for f in 1074 200; do
    if [[ $f == 1074 ]]; then d=2; receiver=2; ids=(0 1 2); else d=0; receiver=1; ids=(2 1 0); fi
    for j in "${ids[@]}"; do
      t=${order:$j:1}
      p="$TEMP_SERIES/transient-$t-$f-$i"
      python3 -B tools/rollback_l8_pair.py "$GODOT" "$TEMP_SERIES/test-$t" "$p" --frame "$f" \
        --to "$receiver" --delay "$d" --stall-input 60 --hold-ms 1000 --delay-ms 10
      python3 -B tools/rollback_l8_audit.py "$p" --require-thread-cpu --require-waits > "$p.json"
      cmp "$TEMP_SERIES/transient-j-1074-1/p1/frames.csv" "$p/p2/frames.csv"
    done
  done
done
```

每个位置各做六轮，三个版本的六种顺序各出现一次。收方在 next=F+8，发方在 next=F+16+D。发方在这一位置进入和退出更新的 next 相同且等待掩码为 1，才算一次停步轮询。将本次开始至更新结束之间提交的 InputBundle 末帧落在 F 至 F+3 的算作覆盖。首六份是否全部到达中继、收方实际先解码的消息、首解码及双方等待见[审计输出](../tools/rollback_l9_stall.py)。

### 慢更新复测结果

共 36 场、每席 82800 帧、4104 项事件。两个目标、三个内核的双端文件逐字节相同，四套内核离线重算的报告也相同。临时宿主 `NewKOF.dll` 的 SHA-256 为 `0e3fb85196a71246afb0520ed18a588c3c4de202238dc43a5a5ca1ad29dac453`。

下表每行六场。停步列统计发方遇到上述轮询的场数。首次 V=F−1 表示发方首次停步轮询结束时，连续核对前缀恰好停在目标前一帧。“前六均到”只在覆盖目标的前六次应用层提交都到达中继时计入。中继丢弃实际看到的前六束，不保证发方提交的前六束都能进入中继。首覆盖轮询按六轮分别列出，序号从 1 起。“束先到”指接收方先解码包含目标的输入束，其余均先收到可靠单帧修复。首解码从发方首次提交覆盖目标的束算起，等待时间只计对应 next 的纯输入等待。单位 ms。

| 目标 | 版 | 停步 | 首次 V=F−1 | 前六均到 | 首覆盖轮询 | 束先到 | 首解码中位 | 首解码最大 | 收方等待中位 | 收方等待最大 | 发方等待中位 |
| --- | --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| F1074 | j | 6 | 6 | 1 | 13 / 14 / 14 / 14 / 13 / 14 | 6 | 820.074 | 1060.948 | 678.350 | 943.824 | 508.161 |
| F1074 | k | 6 | 6 | 0 | 13 / 14 / 14 / 14 / 14 / 13 | 3 | 1076.867 | 1095.879 | 927.810 | 984.544 | 731.047 |
| F1074 | m | 6 | 6 | 2 | 3 / 3 / 3 / 3 / 3 / 3 | 4 | 756.529 | 1096.818 | 642.963 | 938.009 | 440.576 |
| F200 | j | 6 | 5 | 0 | 11 / 11 / 11 / 11 / — / 11 | 4 | 920.586 | 1027.737 | 725.537 | 942.307 | 537.684 |
| F200 | k | 6 | 6 | 0 | 11 / 12 / 11 / 11 / 11 / 12 | 4 | 987.926 | 1018.399 | 877.896 | 968.385 | 754.394 |
| F200 | m | 6 | 6 | 0 | 3 / 3 / 3 / 3 / 3 / 3 | 5 | 875.705 | 1018.433 | 761.694 | 951.963 | 632.961 |

- m 以最后一次采样为基准，12 次都在第 3 次停步轮询提交覆盖。j 和 k 未分开采样与空闲扫描时钟，能观察到的首次覆盖分别落在第 11–14 次。j 的 F200 第 5 轮，在 next=216 的一次停步轮询中 V 已经到 207，F200 的可靠修复已到，收方在 next=208 没有纯输入等待。保留这一轮，不能将它视作同样的缺口。
- 第 1 轮 F1074 中，m 首三次停步轮询按顺序提交末帧 F1083、F1085、F1077。此前六次覆盖都进入中继并被丢弃。第七次覆盖在 +368.203 提交，收方 +382.390 解码。j、k 在首三次都提交 F1085、F1087、F1089。j 的首解码在 +890.746，k 在 +1081.172 先收到可靠修复。
- 只有 3/36 场的前六次提交全部抵达中继，各轮也没有三版同时满足这个条件的配对。m 首次提交更早，但 F200 收方等待中位数仍比 j 高。实测支持分开计时能提前覆盖，不支持它能稳定缩短接收等待。后续对[节流时的调序](ROLLBACK_L9_PRIORITY.md)和[推进中的恢复](ROLLBACK_L9_RECOVERY.md)另按逐包记录验证。
