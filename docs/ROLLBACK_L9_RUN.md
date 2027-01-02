# L9 复跑方法

[结果与适用范围](ROLLBACK_L9.md) · [独立 Release 复验](ROLLBACK_L9_FINAL.md) · [故障定位](ROLLBACK_L9_DIAGNOSTICS.md) · [满窗补发](ROLLBACK_L9_STALL.md) · [临时导出](ROLLBACK_L9_LINUX.md) · [线协议](ROLLBACK_PROTOCOL.md) · [通道](ROLLBACK_CHANNELS.md)

所有示例均从本分支根目录执行。云端使用 Linux x64、Godot 4.7.2 .NET、.NET SDK 8.0.428、Python 3.12。仅绑定 `127.0.0.1`。默认端口 27863 和相邻中继端口 27864 需空闲。叠加 jitter 时额外使用 27865。不要并行运行两组，也不要在采样期间编译、导入或跑其它回归。证据目录只存本地。每次对局使用新目录，保留中止和不合格记录。

## 快速定位

**只需 .NET 的 F2 复跑**用真实回滚会话、确认与传输层，网络在同一进程里按 60 Hz 固定节拍交付。跳过 Godot 和外部网络。下面的命令仅筛选六个 `HeldReliableSuffix` 用例。

```bash
dotnet test tests/BattleCore.Tests/BattleCore.Tests.csproj -c Release \
  -p:UseSharedCompilation=false -p:NuGetAudit=false \
  --filter 'FullyQualifiedName~DuelVerificationTests.HeldReliableSuffix' \
  --logger 'console;verbosity=detailed'
```

查看 `before release tick=139`。两组 D2、单向阻塞、传输一拍的用例中，P2 都只收到 F1 为止的可靠原件。允许副本时应读到 `next=139` 和 `guardTicks=0`。屏蔽副本时应读到 `next=130 confirmed=129 verified=1 reliable=1 guardTicks=9`。两种情况之后都要恢复、确认并逐帧比对到 F311。九拍对应理想时钟下的 150 ms，物理网络和云端进程实际用时请看[定点三方复验](ROLLBACK_L9_FINAL.md#第五回合-f2-的三方对照)。

**只查代码边界**时，在候选分支执行以下命令即可覆盖延后与截短补发、环绕、收据、轮询硬限制和原有联机矩阵。固定节拍测试可脱离 Godot 运行。中继自检在内存里检查分包。

```bash
dotnet test tests/BattleCore.Tests/BattleCore.Tests.csproj -c Release \
  -p:UseSharedCompilation=false -p:NuGetAudit=false \
  --filter 'FullyQualifiedName~.Duel|FullyQualifiedName~.Rollback|FullyQualifiedName~.FrozenReplayInput'
python3 -B tools/rollback_l8_relay.py --self-test
```

**只重现一次实际停等**时，在同一 Bash 中完成[构建准备](#准备对照工作树)，然后从[定点阻塞](#重现停等和延后请求)的第一个代码块取 `run_pair` 函数、`a1`、`b1`、`c1` 三条命令。依次使用 L7、候选、同一候选只丢副本。三场都结束后运行以下审计。要确认复现了同一个问题，核对 P2 的 next=130、verified=1，不能仅比较最大时间。

```bash
python3 -B tools/rollback_l8_audit.py "$OUT/b1" --baseline "$OUT/a1" --without-copies "$OUT/c1" \
  --require-thread-cpu --require-waits > "$OUT/control1.json"
grep '"recoveryVerified": true' "$OUT/control1.json"
```

**复验当前程序**可从下节取 L7 路径补丁，然后做[独立 Release 导出与三方对照](ROLLBACK_L9_LINUX.md)、[九组与十连](ROLLBACK_L9_LINUX_TIMING.md)、[节流时调序](ROLLBACK_L9_PRIORITY.md)、[连打对照](ROLLBACK_L9_REPEAT.md)和[关闭跟踪与见证后的四种条件](ROLLBACK_L9_REPEAT.md#无跟踪的四种运行条件)。当前运行时 q 对应 `ec1ca2ef`，[排队时的哈希范围](ROLLBACK_L9_QUEUED.md)在 p（`22bc3ab5`）的[推进时刷新](ROLLBACK_L9_RECOVERY.md)基础上修复。o 对应 `05995bcd`。前一版 n 用于[真实重传](ROLLBACK_L9_RETRY.md)、[输入缺口](ROLLBACK_L9_STALL.md)和[独立时钟对照](ROLLBACK_L9_CLOCK.md)。

**开发宿主与中间版本**另有[优化组和显示矩阵](#优化程序集九组矩阵与十连)、[第 5 回合故障](#在第-5-回合叠加抖动)、[中继入口](#在中继入口检查-enet-发送)、[首次调用](#定位长尾)和[独立复算](#用不同的战斗内核独立重算)。以下各节的预期失败命令应分开执行，避免 `set -e` 提前退出，也不要在多个步骤中重复使用对局目录。

## 准备对照工作树

`GODOT` 指向官方 Linux Mono 可执行文件，`OUT` 指向仓库外全新的绝对路径。以下指令只对临时 L7 对照放开 Linux 的绝对证据目录，Windows 继续检查 D 盘。保留两个版本原有的计时和所有战斗代码。

本页主矩阵固定到增加停步刷新**之前**的预热版，`GAME_J` 的运行时代码与 `ca7513a5` 相同。工作目录保留在当前分支，审计工具使用当前版本，`ROOT` 仅指定对照游戏和 C# 测试源目录。完整的新旧停步刷新对照和最新独立导出分别见[输入补发](ROLLBACK_L9_STALL.md)和[Linux Release](ROLLBACK_L9_LINUX.md)。

```bash
set -euo pipefail
export DOTNET_PROCESSOR_COUNT=3 NEWKOF_ROLLBACK_TRACE=1 PYTHONDONTWRITEBYTECODE=1
: "${GODOT:?}" "${OUT:?}"
mkdir "$OUT"
export GAME_J=b7452182a02320734d6b89c9a5fb8b095bc7d929 ROOT=$OUT/prepared
git worktree add --detach "$ROOT" "$GAME_J"
export L7=$OUT/src7 L8=$OUT/src8 BEFORE=$OUT/before-tail OVERLAP=$OUT/before-suffix
export OLD_POLL=$OUT/old-poll OLD_GAME=$OUT/old-game
git worktree add --detach "$L7" 1440a3e4d230e152fd40759dde2d8819952efe34
git fetch --no-tags --depth=1 origin a087f2828712a55f4645e0fc7c44c93d7164d246
git worktree add --detach "$L8" a087f2828712a55f4645e0fc7c44c93d7164d246
git worktree add --detach "$BEFORE" a28044dd526b87c99448e23c3b55fd8ff4942870
git worktree add --detach "$OVERLAP" 78081846b3dab52dfbeeaafbb3b2d254ecd8c6df
git worktree add --detach "$OLD_POLL" ddbba714bfc48b481e195ce40069e921d310f870
git worktree add --detach "$OLD_GAME" 02b8da8fc3ef5b3d9a1ec45966f96a8422e78468
python3 -B - "$L7/scripts/Netplay/FriendRoom.Proof.cs" <<'PY'
from pathlib import Path
import sys
p = Path(sys.argv[1])
s = p.read_text()
old = next(r for r in s.splitlines() if 'if (!Path.IsPathFullyQualified(path)' in r)
new = old.replace('|| !path.StartsWith', '||\n            (OperatingSystem.IsWindows() && !path.StartsWith') + ')'
assert new != old and s.count(old) == 1
p.write_text(s.replace(old, new).replace('Use an absolute D drive evidence path.',
                                         'Use an absolute evidence path (D drive on Windows).'))
PY
git -C "$L7" diff --stat
for tree in "$L7" "$L8" "$BEFORE" "$OVERLAP" "$OLD_GAME" "$ROOT"; do
  dotnet build "$tree/NewKOF.csproj" -c Debug -p:UseSharedCompilation=false -p:NuGetAudit=false
done
for tree in "$L7" "$ROOT"; do
  dotnet build "$tree/NewKOF.csproj" -c ExportRelease -p:UseSharedCompilation=false -p:NuGetAudit=false
done
# 一棵临时树导入已有公开资源。其余工作树只复用导入缓存，保留各自程序集。
"$GODOT" --headless --path "$L7" --import --log-file "$OUT/import.log"
for tree in "$L8" "$BEFORE" "$OVERLAP" "$OLD_GAME" "$ROOT"; do
  for item in imported global_script_class_cache.cfg uid_cache.bin .gdignore; do
    if [ ! -e "$tree/.godot/$item" ]; then
      cp -a "$L7/.godot/$item" "$tree/.godot/$item"
    fi
  done
done
```

本次对照从无私有角色 manifest 的公开检出开始。若工作树中已有不同角色文件或导入缓存，应使用新的独立工作树。L7 初次导入的既有 seek 提示应与实际启动、握手、完整校验分开记录。

### 用于主要对照的程序集

下表为本次运行使用的 SHA-256。分批排空版的运行时代码是 [`f010fde8`](https://github.com/zziyoo/KOFWingPH/commit/f010fde830491a5ccbebe852935800d046c817ac)。路径、编译器和版本元数据均可能影响二进制。末轮只重编适配器，用 `dotnet build NewKOF.csproj -c 构建配置 --no-dependencies` 保留相同配置下已构建的 Core。另见[加观测但尚未调节 ENet 的提交](https://github.com/zziyoo/KOFWingPH/commit/e0df9f89162a73a6410da88ab5e8a0eef0a48bca)。复跑时同一轮必须固定构建，且所有字节比较应以实际加载的文件为准。表中不包含二进制或游戏数据。

| 版本 | NewKOF.dll | NewKOF.BattleCore.dll |
| --- | --- | --- |
| L7 Debug | `52e4d757d2111c69f7ff46fc753aea5897b882c93d4444d1c813ca35e1df9838` | `dd5bb847e9e297712d2673d697c2a2bf83d28e2ae5b9fc92e40029ee086ce663` |
| L8 Debug | `ed0469eca5f876143d154cd57c935e8320a5031fb9c9fe6c0dd72826f1a496f5` | `ff833c0cf76a2db187ff77285030b2d95e2397537f7ec1190e554bd752f56ed2` |
| 分批排空版 Debug | `1b88e6bff9e166289955ffcb90b530e563432126c22e5c1aa4185e73c53cb3e1` | `ef48aec2e5cc4cfae65eaeaa6e1af86727260e26ef7b9b9d21f59eca6545725c` |
| 节流调整后，事件预热前 Debug | `938026e83d5d2cfe86758bc6bf9f6ffc9c6a9d8e59e79991090a0c14b54be530` | `ef48aec2e5cc4cfae65eaeaa6e1af86727260e26ef7b9b9d21f59eca6545725c` |
| 事件预热后 Debug | `17c05d43803abb6d9846327fd915bb5ab302a3a6f3855052843ec460cff5bd4c` | `ef48aec2e5cc4cfae65eaeaa6e1af86727260e26ef7b9b9d21f59eca6545725c` |
| L9 Debug | `2d7f64eec0f2bf6cbb376e83630bc989ce364c43513fb114d92f1f7cdfda9376` | `ef48aec2e5cc4cfae65eaeaa6e1af86727260e26ef7b9b9d21f59eca6545725c` |
| 调整轮询前 Debug | `d3c229eb22438b5d0d23d386807aa55611c2c0f407e3dcc1d708bf1f80e62655` | `6c46eeb802057ba89db662529a39e7b552732e9c9a64d9180b51ffde44be4500` |
| L9 Debug 对照，未加重叠请求 | 同轮 L9 Debug 游戏程序集 | `9342799de27392c9fb5cf3fcba26b9a6b26ec1bdcbee1814f65a2dec5b5de075` |
| L9 Debug 对照，尚未截取请求后缀 | 同轮 L9 Debug 游戏程序集 | `28d7be2eb1fb151e86a2f676696aea6cff737c6301701e7461fb7c4a4fbf80d4` |
| L7 ExportRelease | `f39e5ecb6bc5a2a1ffde442dd03c8676ddd0077c761742ebd6df546560b1c8b2` | `047344b5a2cb79203d2629e4a3e1845e4f888f3338598eefd05e2c0da3a2ab07` |
| 分批排空版 ExportRelease | `7d066cf603ae1432f8e172da27d22b2668ee5c1a0f31d71054846c48c7fe242c` | `abe248501e8ea3e1d0b17247fd7f142aad2c90ba3143c225959559a5410fda42` |
| 仅观测节流的对照 ExportRelease | `8b12431d17c001c2c31c8549bacf360ed222c9c17f584409f84a283756b70531` | `abe248501e8ea3e1d0b17247fd7f142aad2c90ba3143c225959559a5410fda42` |
| 节流调整后，事件预热前 ExportRelease | `c5a66f0a95548c962dbf52fe38612f04b5f19e93b535011755ce6aa332efcf08` | `abe248501e8ea3e1d0b17247fd7f142aad2c90ba3143c225959559a5410fda42` |
| 事件预热后 ExportRelease | `7bc61602472bee6fba50a8d4636471839c9969e3bf9ffeb9a0592f3ecb5ed139` | `abe248501e8ea3e1d0b17247fd7f142aad2c90ba3143c225959559a5410fda42` |
| L9 ExportRelease | `1068d72c1083d22c75300eb2407630b7971bde021ee32421eaffa1eac677868b` | `abe248501e8ea3e1d0b17247fd7f142aad2c90ba3143c225959559a5410fda42` |
| 预热版回退节流对照 ExportRelease | `1b84281c09c1954828c2c14c9b88f96a572c8ee6aa6a3ce268a4672a067b9a32` | `abe248501e8ea3e1d0b17247fd7f142aad2c90ba3143c225959559a5410fda42` |
| 启动流程对照 A ExportRelease | `3e715445192954ee26fa6cc5e656499b713b60ab708784e2ec192f44bb8b4540` | `abe248501e8ea3e1d0b17247fd7f142aad2c90ba3143c225959559a5410fda42` |

## 固定节拍与全量回归

预热版使用上面的 `ROOT`。要对当前分支复验联机专项和完整清单，另选一个新证据目录，保留同一 `L7`，在子 Shell 中把 `ROOT` 临时设为 `$PWD`，只重跑本节的专项和完整清单。中间各组预期失败的旧版对照只需做一次。停步刷新另有[交错和恢复轮询十项测试](ROLLBACK_L9_STALL.md#精确复现与反例)和[倒序扫描五项测试](ROLLBACK_L9_STALL.md#倒序扫描的精确测试)。

```bash
T=tests/BattleCore.Tests/BattleCore.Tests.csproj
filter='FullyQualifiedName~.Duel|FullyQualifiedName~.Rollback|FullyQualifiedName~.FrozenReplayInput'
for lane in base candidate; do
  tree="$ROOT"
  if [ "$lane" = base ]; then tree="$L7"; fi
  dotnet test "$tree/$T" -c Release -p:UseSharedCompilation=false -p:NuGetAudit=false \
    --filter "$filter" --logger "trx;LogFileName=$lane.trx" --results-directory "$OUT"
done
PYTHONPATH=tools python3 -B - "$OUT" <<'PY'
from pathlib import Path
import sys
from rollback_l4_summary import matrix
a, b = (matrix(Path(sys.argv[1])/name) for name in ('base.trx','candidate.trx'))
assert a['cases'] == b['cases'] and a['totals'] == b['totals']
print(a['totals'], a['batchMs'], b['batchMs'])
PY
```

`RequestAfterTheGuardStillFindsTheOldestConfirmedHash` 固定在第 145 个节拍才放行请求，另丢第一个副本，第 180 个节拍才交付原件。`DelayedSenderRetainsExactlyTheReachableSuffixAcrossWraps` 覆盖 D0 至 D8，先经过两次以上环绕，再核查刚好可达、排队后过期、已过期、相邻有效与末尾不足一批的请求。要在原 L8 上复现红例，只在临时 L8 工作树用本分支同名测试替换测试文件，保留其 Core 原样。

```bash
cp tests/BattleCore.Tests/DuelVerificationTests.cs "$L8/tests/BattleCore.Tests/"
# 此命令预期 11 失败、2 通过。单独执行并保留退出码。
dotnet test "$L8/$T" -c Release -p:UseSharedCompilation=false -p:NuGetAudit=false \
  --filter 'FullyQualifiedName~RequestAfterTheGuardStillFinds|FullyQualifiedName~DelayedSenderRetains' \
  --logger 'trx;LogFileName=old-sender.trx' --results-directory "$OUT"
```

第二组回归在 F2 原件延迟至第 252 个节拍时截短末批应答。三种丢失后缀从 F115、F128、F129 开始，均在第 200 个节拍恢复副本。另逐一测试末批已经交付 1 至 15 帧后的逆序重送、重复、越界和收齐原件。可在临时工作树上复现修复前状态，预期 18 项失败。

```bash
cp tests/BattleCore.Tests/DuelVerificationTests.cs "$BEFORE/tests/BattleCore.Tests/"
dotnet test "$BEFORE/$T" -c Release -p:UseSharedCompilation=false -p:NuGetAudit=false \
  --filter 'FullyQualifiedName~TruncatedLastReply|FullyQualifiedName~RetryOverlapsOnly' \
  --logger 'trx;LogFileName=old-receiver.trx' --results-directory "$OUT"
```

第三组把副本恢复再推迟至第 270 个节拍，此时 F114 已被淘汰。第 310 个节拍交付可靠原件。另外覆盖 1–15 个被淘汰的槽、乱序请求及应答上界。仅加入重叠请求的中间版本预期 8 项失败。

```bash
cp tests/BattleCore.Tests/DuelVerificationTests.cs "$OVERLAP/tests/BattleCore.Tests/"
dotnet test "$OVERLAP/$T" -c Release -p:UseSharedCompilation=false -p:NuGetAudit=false \
  --filter 'FullyQualifiedName~OverlappingRequestAfterTheGuard|FullyQualifiedName~LiveSuffixCannot' \
  --logger 'trx;LogFileName=old-suffix.trx' --results-directory "$OUT"
```

第四组测试使用从旧版好友房原样提取的轮询计数。三个混合队列应报 `Packet budget exceeded.`，另有一项未在第 255 个事件后让出。核对四项预期失败和五项通过，不能把编译错误当作复现。

```bash
cp tests/BattleCore.Tests/DuelVerificationTests.Poll.cs "$OLD_POLL/tests/BattleCore.Tests/"
dotnet test "$OLD_POLL/$T" -c Release -p:UseSharedCompilation=false -p:NuGetAudit=false \
  --filter 'FullyQualifiedName~MatchedReliableBacklog|FullyQualifiedName~PollLimitWins|FullyQualifiedName~MismatchAtSlice|FullyQualifiedName~RepeatedMatchingCopies' \
  --logger 'trx;LogFileName=old-poll.trx' --results-directory "$OUT"
```

全量测试另需 Python、Pillow、仓库历史对象及私有输入。依照 [Q 集成说明](integration-q/README.md)，本次仅将两个已有的测试图放入 Git 忽略目录。还需要固定提交 `fd902324` 供测试内部读取。两边都用相同输入运行，完整测试不加过滤器，保留失败、跳过及原始原因。首次缺少夹具的运行不能混入正式比较。

```bash
git fetch --no-tags --depth=1 origin 5bc102c386b900cfa2777f630bafb5b89cc414d2
git fetch --no-tags --depth=1 origin fd902324d49f0dffdced7578800fca804f4efe2c
git fetch --no-tags --depth=1 origin ae5f12f0718ee05d8f3e398becb83dd914bf4e8f
for tree in "$L7" "$ROOT"; do
  (cd "$tree" && python3 -B -m unittest discover -s tools/Q7 -p 'test_pins.py' -v)
  mkdir -p "$tree/tools/R19F/art"
  for file in LanternPilot.svg atlas-000.png; do
    path=tools/R19F/art/$file
    git -C "$tree" check-ignore -q "$path"
    if [ ! -e "$tree/$path" ]; then git show "5bc102c:$path" > "$tree/$path"; fi
    git show "5bc102c:$path" | cmp - "$tree/$path"
  done
done
for lane in base candidate; do
  tree="$ROOT"
  if [ "$lane" = base ]; then tree="$L7"; fi
  rc=0
  dotnet test "$tree/$T" -c Release -p:UseSharedCompilation=false -p:NuGetAudit=false \
    --logger "trx;LogFileName=full-$lane.trx" --results-directory "$OUT" || rc=$?
  printf '%s exit=%d\n' "$lane" "$rc"
done
```

下面的比较只检查两份清单之间的差异。保留重名的次数，只对齐 WireTwo 改名和不同工作树的路径前缀。即使比较通过，只要任一侧有失败或跳过，整套测试仍未全绿。

```bash
python3 -B - "$OUT" "$L7" "$ROOT" <<'PY'
from collections import Counter
from pathlib import Path
from xml.etree import ElementTree as ET
import re, sys
out, left, right = sys.argv[1:]
def inventory(lane, root):
    tests = Counter()
    for row in ET.parse(Path(out)/('full-'+lane+'.trx')).find('{*}Results'):
        name = row.get('testName').removeprefix('NewKOF.BattleCore.Tests.')
        if lane == 'base' and name == 'DuelPacketTests.WireTwoUsesExactLittleEndianVectorsAndCopiesDigests':
            name = name.replace('WireTwo','WireThree')
        reason = row.findtext('{*}Output/{*}ErrorInfo/{*}Message','').strip().split('\n')[0]
        tests[name, row.get('outcome'), reason.replace(root+'/', '')] += 1
    print(lane, Counter(s for _,s,_ in tests.elements()))
    return tests
a, b = inventory('base',left), inventory('candidate',right)
assert a and not (a-b), (a-b).most_common(5)
checks = Path(right)/'tests/BattleCore.Tests/DuelVerificationTests.cs'
expected = 64 if 'PendingOverlapSurvivesExpiryBetweenReceiveAndFlush' in checks.read_text() else 61
additions = {('DuelVerificationTests','Passed'):expected, ('DuelPacketTests','Passed'):2}
channels = Path(right)/'tests/BattleCore.Tests/DuelChannelsTests.cs'
if 'FirstStationaryRefreshCanRecoverTheHoleBehindABusyInterleave' in channels.read_text():
    additions['DuelChannelsTests','Passed'] = (
        28 if 'RetiredWhileAdvancingAtF256' in channels.read_text() else
        21 if 'RetiredRefreshLeavesTheNextStationaryTurnAvailableAtF1074' in channels.read_text() else
        15 if 'StoppedSweepCanReachF886BeforeReliableFallback' in channels.read_text() else
        10 if 'StationaryRetryStillRunsWhenPollingReturnsToSixtyHz' in channels.read_text() else 7)
assert Counter((name.split('.')[0],s) for name,s,_ in (b-a).elements()) == additions
for name, status, reason in sorted(b.elements()):
    if status != 'Passed':
        print(status,name,reason)
# 只统计当前公开环境下未展开的用例，不把它们记成通过。
for root, inv in ((left,a), (right,b)):
    cs = [p.read_text() for p in (Path(root)/'tests/BattleCore.Tests').glob('*.cs')]
    counts = Counter()
    for name,status,_ in inv.elements():
        if status != 'NotExecuted':
            continue
        cls, method = name.split('.')
        source, = [s for s in cs if cls in s and re.search(r'\b'+re.escape(method)+r'\s*\(', s)]
        prior = source[:source.index(method)]
        attrs = prior[max(prior.rfind('}'),prior.rfind(';'))+1:]
        n = attrs.count('InlineData')
        assert n or '[PrivateImageFact]' in attrs
        counts[cls] += n or 1
    print(root, counts, counts.total())
PY
```

冻结回放的原始归档、授权资产和导入缓存要求见 [L7 的 Stage 14–26 流程](ROLLBACK_L7_RUN.md#冻结回放)。只有归档原件、每对全部列和总数都匹配才可重报 542/542。

## 重现停等和延后请求

```bash
python3 -B tools/rollback_l8_relay.py --self-test
run_pair() {
  local name=$1 tree=$2
  shift 2
  python3 -B tools/rollback_l8_pair.py "$GODOT" "$tree" "$OUT/$name" "$@"
  python3 -B tools/rollback_l8_audit.py "$OUT/$name" > "$OUT/$name.json"
}
run_pair a1 "$L7"
run_pair b1 "$ROOT"
run_pair c1 "$ROOT" --drop-copies
run_pair c2 "$ROOT" --drop-copies
run_pair b2 "$ROOT"
run_pair a2 "$L7"
for n in 1 2; do
  python3 -B tools/rollback_l8_audit.py "$OUT/b$n" --baseline "$OUT/a$n" \
    --without-copies "$OUT/c$n" --require-thread-cpu --require-waits > "$OUT/control$n.json"
done
run_pair gate8 "$L8" --hold-ms 3200 --requests-after 131
run_pair gate9 "$ROOT" --hold-ms 3200 --requests-after 131
python3 -B tools/rollback_l8_audit.py "$OUT/gate9" --late-control "$OUT/gate8" \
  --require-thread-cpu --require-waits > "$OUT/late.json"
```

默认只暂扣第一回合 P1→P2 的 F2 可靠 Hash 2265 ms。中继按本夹具的 ENet 命令边界处理未压缩、无校验和数据报，分离同行命令，保留 ACK 和输入。重试取最新的同一序号同一摘要命令，超时后按原时间戳发出。负对照只拦截 HashCopy，后续仍须收到全部原件。

`--baseline` 和 `--without-copies` 组成的三方审计要求 P2 在原件解码前实际完成 F130，`nextBeforeOriginal > 130` 且 `guardAdvanceLeadMs > 0`。后者为解码时间减 F130 完成时间。两份对照都应当停在 130，领先量为负，并且丢副本组需要有实际的单一哈希等待。若提前收到副本但输入满窗或更新过慢导致 F130 完成时原件已到，保留这次运行，不能作为副本解除保护线的成功证据。`--late-control` 单独验证延后请求的效果，允许先触线再恢复。

延后请求夹具在 P1 的 F131 可靠 Hash 到达中继前，仅丢弃 P2 反向的 HashRequest。审计要求请求确实被拦截，闸门开启、首个请求交付、发出副本、退出等待和原件到达顺序成立。原 L8 对照必须停到原件抵达，候选须在原件之前恢复并连续核对至少一批。若调度差异使注入未命中，保留失败现场，另取新目录说明原因。

```bash
run_pair longer "$ROOT" --hold-ms 4500
run_pair singleLoss "$ROOT" --profile once
run_pair bilateral "$ROOT" --hold-ms 2225 --delay-ms 40 --to both
run_pair endHold "$ROOT" --frame 1134 --hold-ms 950 --to both
run_pair f769 "$ROOT" --profile burst
run_pair plainReliable "$ROOT" --profile clean --transport reliable --no-witness
run_pair liveSeats "$ROOT" --profile jitter --no-witness
run_pair gateD8 "$ROOT" --hold-ms 3200 --requests-after 137 --delay 8
# 将两套 Core 分别配给相同的预热版游戏程序集，只在新建临时目录操作。
isolated="$OUT/old-core"
mkdir -p "$isolated/.godot/mono/temp/bin"
for path in project.godot scenes data scripts icon.svg icon.svg.import NewKOF.csproj THIRD_PARTY_NOTICES.txt \
    .godot/imported .godot/global_script_class_cache.cfg .godot/uid_cache.bin .godot/.gdignore; do
  ln -s "$ROOT/$path" "$isolated/$path"
done
bin=.godot/mono/temp/bin/Debug
cp -a "$ROOT/$bin" "$isolated/$bin"
for ext in dll pdb; do
  cp "$BEFORE/$bin/NewKOF.BattleCore.$ext" "$isolated/$bin/"
done
cmp "$ROOT/$bin/NewKOF.dll" "$isolated/$bin/NewKOF.dll"
cmp "$BEFORE/$bin/NewKOF.BattleCore.dll" "$isolated/$bin/NewKOF.BattleCore.dll"
run_pair partial0 "$isolated" --hold-ms 4500 --partial-reply
run_pair partial1 "$ROOT" --hold-ms 4500 --partial-reply
python3 -B tools/rollback_l8_audit.py "$OUT/partial1" --partial-control "$OUT/partial0" \
  --require-thread-cpu --require-waits > "$OUT/partial.json"
run_pair partial2 "$ROOT" --hold-ms 4500 --partial-reply
run_pair partial3 "$isolated" --hold-ms 4500 --partial-reply
python3 -B tools/rollback_l8_audit.py "$OUT/partial2" --partial-control "$OUT/partial3" \
  --require-thread-cpu --require-waits > "$OUT/partial-reverse.json"
# 同样的宿主，只将对照端 Core 换到已有重叠请求但未补发剩余段的版本。
isolated2="$OUT/old-suffix"
cp -a "$isolated" "$isolated2"
for ext in dll pdb; do
  cp "$OVERLAP/$bin/NewKOF.BattleCore.$ext" "$isolated2/$bin/"
done
cmp "$ROOT/$bin/NewKOF.dll" "$isolated2/$bin/NewKOF.dll"
cmp "$OVERLAP/$bin/NewKOF.BattleCore.dll" "$isolated2/$bin/NewKOF.BattleCore.dll"
run_pair suffix0 "$isolated2" --hold-ms 5000 --partial-reply 244
run_pair suffix1 "$ROOT" --hold-ms 5000 --partial-reply 244
run_pair suffix2 "$ROOT" --hold-ms 5000 --partial-reply 244
run_pair suffix3 "$isolated2" --hold-ms 5000 --partial-reply 244
python3 -B tools/rollback_l8_audit.py "$OUT/suffix1" --partial-control "$OUT/suffix0" \
  --require-thread-cpu --require-waits > "$OUT/suffix1-control.json"
python3 -B tools/rollback_l8_audit.py "$OUT/suffix2" --partial-control "$OUT/suffix3" \
  --require-thread-cpu --require-waits > "$OUT/suffix2-control.json"
```

`--profile burst` 沿用 L7 整个数据报的 F769 注入，记录同包附带损失。其余定点故障仅针对指定命令。`--no-witness` 让两端都从已纠正的本地会话发布，仍逐帧对比哈希。默认验收使用 P2 的独立无预测复算。

`--partial-reply` 让 P1→P2 的副本只交付至 F114，观察到 P1 可靠通道发送 F200 后恢复。中继仍保留 F2 原件直至 4500 ms 到期。对照要看到旧版卡在 verified=114、next=243，新版可核对至 F129、卡在 next=258。两个差值扣除当前索引均为 128。两者都必须等原件恢复才能继续。

`--partial-reply 244` 延至发现 P1 的 F244 才放行，F2 暂扣 5000 ms。此时 D2 下 P1 仅保留 F115–244，P2 已触线。审计要求 P1 在发出 F244 后确实收到从 F114 开始的重试。对照端不再答复，修复版按顺序只补 F115–129，仍必须等到 F2 原件到达才可越过 next=258。

## 双向积压触发断线

用同一个 Core，切换好友房接收逻辑。两个方向同时暂扣 R1 F2 原件 5500 ms。双方的副本账本都会填满，未得到核对的输入也会通过可靠通道补发。原件恢复时检查 256 个事件的上限。这里通过自然积压复现，不向游戏伪造任何消息。

```bash
old="$OUT/old-adapter"
cp -a "$isolated" "$old"
for ext in dll pdb; do
  cp "$ROOT/$bin/NewKOF.BattleCore.$ext" "$old/$bin/"
  cp "$OLD_GAME/$bin/NewKOF.$ext" "$old/$bin/"
done
cmp "$ROOT/$bin/NewKOF.BattleCore.dll" "$old/$bin/NewKOF.BattleCore.dll"
if python3 -B tools/rollback_l8_pair.py "$GODOT" "$old" "$OUT/drainOld" --to both --hold-ms 5500; then
  echo '旧版未触发断线，保留现场'
  exit 1
fi
run_pair drainNew "$ROOT" --to both --hold-ms 5500
python3 -B tools/rollback_l9_backlog.py "$OUT/drainOld" "$OUT/drainNew"
```

审计会查失败端最后一个完整更新之后的 256 条入站记录及实际报错，核对中断前两席各 258 帧与成功记录的前缀。成功端要通过全场审计，还要逐席核对 F2–257 原件在各次更新中的分布和 F130–257 的可靠输入补发。若调度或包边界改变导致未命中，保留记录，用新的目录名复跑。调度无关的验证见上面的第四组测试。

## 负例与审计自检

故障只加在临时 join 进程。第一组让握手跨线版本，第二组在 join 本地确认 F48 时翻转发出的摘要最低位，扣住该原件，以便先送达错误副本。两次都预期命令非零退出、没有成功报告也没有 Seal。中继未等到释放或 ACK 即随房间退出是预期现象。仍要检查精确失败原因，不能只看退出码。

```bash
export GODOT L7
cat > "$OUT/fault-peer" <<'SH'
#!/usr/bin/env bash
set -euo pipefail
args=("$@")
if [[ "$*" == *"--net-role=join"* ]]; then
  if [[ "$MODE" == old ]]; then
    for ((i=1; i<${#args[@]}; i++)); do
      if [[ ${args[i-1]} == --path ]]; then args[i]=$L7; fi
    done
  else
    args+=("--net-fault=hash")
  fi
fi
exec "$GODOT" "${args[@]}"
SH
chmod +x "$OUT/fault-peer"
if MODE=old python3 -B tools/rollback_l8_pair.py "$OUT/fault-peer" "$ROOT" "$OUT/mixed" --profile clean; then exit 1; fi
if MODE=hash python3 -B tools/rollback_l8_pair.py "$OUT/fault-peer" "$ROOT" "$OUT/bad" --to 1 --frame 48; then exit 1; fi
python3 -B tools/rollback_l9_checks.py "$OUT/b1" "$OUT/bad" "$OUT/mixed" --controls "$OUT/control1.json"
```

审计自检需要一份出现早到副本且有重演批次的成功记录。如果 b1 没有重演，可改用 b2 或 gate9。工具在临时副本上逐项篡改副本值、请求起点、输入、原件、推进、确认、记录位置、反馈、等待原因和重演，要求十次都因预期原因拒收，随后恢复并重新验收。请求起点改为末帧时，该帧自身存在，但不能再向后请求 15 帧。指定 `--controls` 还会用不同程序集、错误网络配置、缺少等待证据以及收到原件前尚未跨过保护线四种变体挑战三方审计。

对每个发出的 HashRequest，审计器会检查该批第 16 帧在本端已经确认并已发出可靠 Hash。被测帧也可能出现在更早请求的回复中。目标帧的 `requestMs` 仍只记录从它开始的请求。`coveringRequests` 列出首份副本发出前对端收到过的覆盖请求及各起点首次收发时间，`copyTxMs` 是副本首次发出的时刻。见[第 11 回合实测](ROLLBACK_L9_RETRY.md)。

## 优化程序集、九组矩阵与十连

此处使用 Godot .NET 开发宿主。它按 `Debug` 路径加载程序集。为了只切换编译配置，在全新临时目录中复用项目文件和导入缓存，将 `ExportRelease` 整个依赖目录按字节复制到临时宿主搜索路径，逐一核对关键程序集。源工作树、正式包和用户目录不作替换。报告中的 `debug` 仍反映宿主。复跑时应记录 DLL 哈希、平台、CPU 配额、运行时版本和是否启用探针。

```bash
export R7=$OUT/optimized7 R9=$OUT/optimized9
python3 -B - "$L7" "$R7" "$ROOT" "$R9" <<'PY'
import shutil, sys
from pathlib import Path
for src, dst in (sys.argv[1:3], sys.argv[3:5]):
    src, dst = Path(src), Path(dst)
    dst.mkdir()
    (dst/'.godot').mkdir()
    for name in ('project.godot','scenes','data','scripts','icon.svg','icon.svg.import',
                 'NewKOF.csproj','THIRD_PARTY_NOTICES.txt','.godot/imported',
                 '.godot/global_script_class_cache.cfg','.godot/uid_cache.bin','.godot/.gdignore'):
        (dst/name).symlink_to(src/name, target_is_directory=(src/name).is_dir())
    root = '.godot/mono/temp/bin'
    shutil.copytree(src/root/'ExportRelease', dst/root/'Debug')
    for dll in ('NewKOF.dll','NewKOF.BattleCore.dll'):
        assert (src/root/'ExportRelease'/dll).read_bytes() == (dst/root/'Debug'/dll).read_bytes()
PY
python3 -B tools/rollback_l9_grid.py "$GODOT" "$R7" "$R9" "$OUT/grid-headless"
LIBGL_ALWAYS_SOFTWARE=1 LP_NUM_THREADS=1 xvfb-run -a -s '-screen 0 800x600x24 -nolisten tcp' \
  python3 -B tools/rollback_l9_grid.py "$GODOT" "$R7" "$R9" "$OUT/grid-x11" --virtual-display
```

每组都按 D0、D2、D4 × clean、loss、jitter，再跑 D2 jitter 十连，每个条件交替先跑 L7 或候选。clean 直连。loss 单程 14 ms，jitter 单程 9–76 ms，二者按方向错开，每 47 个数据报丢一个，前 30 个免丢。jitter 另有每 1250 个序号中连续丢失 7 个、每 29 个序号中对未丢失的目标包在 95 ms 后重复发送的规则。注入基于包序，不保证不同进程看到相同包边界、RTT 或重演次数。Xvfb 仅限本机，480×270，OpenGL 兼容渲染，进程上限 60 FPS，音频 Dummy。传入 `--disable-vsync`，但主矩阵的 40 个 X11 进程均报告驱动不支持改变垂直同步模式，不能确认设置生效。实测为 Mesa 25.0.7、llvmpipe 软件绘制。

任务中断后用同样参数追加 `--resume`，只跳过重新审计通过且程序集和启动参数匹配的记录。对失败或证据不完整的子目录应保留原件并另行说明。可单独复核整组，汇总目录必须尚不存在。

```bash
for display in headless x11; do
  python3 -B tools/rollback_l9_summary.py "$OUT/again-$display" "$OUT/grid-$display"/v*-* --grid
  for csv in samples runs tails; do
    cmp "$OUT/again-$display/$csv.csv" "$OUT/grid-$display/summary/$csv.csv"
  done
done
python3 -B tools/rollback_l9_summary.py "$OUT/controls" "$OUT"/{a1,b1,c1,c2,b2,a2,gate8,gate9}
LIBGL_ALWAYS_SOFTWARE=1 LP_NUM_THREADS=1 xvfb-run -a -s '-screen 0 800x600x24 -nolisten tcp' \
  python3 -B tools/rollback_l8_pair.py "$GODOT" "$R9" "$OUT/key9" \
    --profile jitter --delay 4 --virtual-display --key-probe
python3 -B tools/rollback_l8_audit.py "$OUT/key9" --require-thread-cpu --require-waits
```

报告中主表的 F2 三路对照也用这两组优化程序集。第 1 回合的定点调试复跑与优化组分开保留。若只跑优化组，可在准备好 `R7` 和 `R9` 后直接执行以下命令。边界组同理将 `run_pair` 第二个参数换成 `"$R9"` 并使用新目录。

```bash
run_pair fa1 "$R7"
run_pair fb1 "$R9"
run_pair fc1 "$R9" --drop-copies
run_pair fc2 "$R9" --drop-copies
run_pair fb2 "$R9"
run_pair fa2 "$R7"
for n in 1 2; do
  python3 -B tools/rollback_l8_audit.py "$OUT/fb$n" --baseline "$OUT/fa$n" \
    --without-copies "$OUT/fc$n" --require-thread-cpu --require-waits > "$OUT/optimized-control$n.json"
done
python3 -B tools/rollback_l9_summary.py "$OUT/optimized-holds" "$OUT"/{fa1,fb1,fc1,fc2,fb2,fa2}
```

## 在第 5 回合叠加抖动

P1、定点中继、L7 原版丢包与抖动中继、P2 依次串联。第一层只暂扣指定可靠命令 2225 ms，第二层按数据报施加双向丢失、抖动、乱序和重复。每个中继单独留存计数和退出码。以原件实际发送至接收时间为准。三场连打已覆盖第 5 回合及之后的封局。再以逆序跑十连。只按第 5 回合的提前核对帧数、F2 是否提前核对及实际停等判定恢复，防止其他回合恰好收到副本而误判。

```bash
opts=(--matches 3 --round 5 --hold-ms 2225 --background-jitter)
run_pair r5a "$R7" "${opts[@]}"
run_pair r5b "$R9" "${opts[@]}"
run_pair r5c "$R9" "${opts[@]}" --drop-copies
python3 -B tools/rollback_l8_audit.py "$OUT/r5b" --baseline "$OUT/r5a" --without-copies "$OUT/r5c" \
  --require-thread-cpu --require-waits > "$OUT/r5.json"
opts=(--matches 10 --round 5 --hold-ms 2225 --background-jitter)
run_pair r5c10 "$R9" "${opts[@]}" --drop-copies
run_pair r5b10 "$R9" "${opts[@]}"
run_pair r5a10 "$R7" "${opts[@]}"
python3 -B tools/rollback_l8_audit.py "$OUT/r5b10" --baseline "$OUT/r5a10" --without-copies "$OUT/r5c10" \
  --require-thread-cpu --require-waits > "$OUT/r5-10.json"
python3 -B tools/rollback_l9_summary.py "$OUT/r5-summary" "$OUT"/r5{a,b,c}{,10}
```

## 在中继入口检查 ENet 发送

先按上文生成优化目录 R9。两份独立适配器使用完全相同的启动准备、跟踪字段和 R9 战斗内核，脚本只差 `FriendLink.cs` 的七行。默认周期对照未调用 ThrottleConfigure，实验组收到实际配置时还会检查调整步长。两组都在增加事件预热之前。

```bash
export OBS=$OUT/old-throttle TUNED=$OUT/new-throttle
git worktree add --detach "$OBS" e0df9f89162a73a6410da88ab5e8a0eef0a48bca
git worktree add --detach "$TUNED" 1e2a4d8960db540b1d64794ae60ecf69cd09360b
git diff --exit-code e0df9f89 "$GAME_J" -- core/BattleCore
git diff --stat e0df9f89 1e2a4d89 -- scripts
export PATH_OLD=$OUT/optimized-observer PATH_NEW=$OUT/optimized-tuned
bin=.godot/mono/temp/bin
for src in "$OBS" "$TUNED"; do
  dst="$PATH_OLD"
  if [[ "$src" == "$TUNED" ]]; then dst="$PATH_NEW"; fi
  dotnet build "$src/NewKOF.csproj" -c ExportRelease -p:UseSharedCompilation=false -p:NuGetAudit=false
  cp -a "$R9" "$dst"
  for ext in dll pdb; do
    cp "$src/$bin/ExportRelease/NewKOF.$ext" "$dst/$bin/Debug/"
  done
  cmp "$dst/$bin/Debug/NewKOF.BattleCore.dll" "$R9/$bin/Debug/NewKOF.BattleCore.dll"
  sha256sum "$dst/$bin/Debug"/NewKOF*.dll
done
observe() {
  local prefix=$1 profile=$2 label tree
  shift 2
  for label in "$@"; do
    tree="$PATH_NEW"
    if [[ "$label" = Old* ]]; then tree="$PATH_OLD"; fi
    run_pair "$prefix$label" "$tree" --profile "$profile" --record-enet
    python3 -B tools/rollback_l9_route.py "$OUT/$prefix$label" > "$OUT/$prefix$label-route.json"
  done
}
observe path step OldA NewA NewB OldB NewC OldC OldD NewD OldE NewE NewF OldF
python3 -B tools/rollback_l9_route.py "$OUT"/pathNew{A..F} --baseline "$OUT"/pathOld{A..F} > "$OUT/path-proof.json"
observe cap jitter NewA OldA OldB NewB OldC NewC NewD OldD
observe loss loss OldA NewA NewB OldB
python3 -B tools/rollback_l9_checks.py "$OUT/r5b" "$OUT/bad" "$OUT/mixed" \
  --controls "$OUT/optimized-control1.json" --route "$OUT/pathNewA"
```

上面最后一条放在第五回合对照、第一回合优化组和故障对照全部完成后运行。也可按上一节使用含重演的 b1 和对应 control1。额外五个变体分别改动节流计数器、组号、转发时刻、协商步长和单边配置，审计必须逐项拒收。

- `step` 仅在本机延时，两个方向从 10 ms 单程在收到第一个数据报 11 秒后同时升到 50 ms。不主动丢弃、重排、重复或改写。此模式自动记录入口。`loss` 和 `jitter` 可加 `--record-enet`，只支持冗余模式单场。主矩阵禁用此项。
- 记录期间在内存保存到达时间和本进程接收的数据。对战结束后仅在证据目录写入 `unsequenced.csv` 和 `route.json`，核对组号、载荷、时间、更新内发送次数和实际节流计数。前提是 Godot 4.7.2、Linux 同机纳秒时钟、每端按序入队并在每次更新结束 Flush 一次、无分片和压缩、无组号回绕。任一条件不满足应保留差异，不据此归因。
- 逐方向查看 `before` 和 `after` 五秒窗口及 `full` 整场的 `queued`、`relay`、`missing`。以条数求和后再计算比例。`receiverWaits` 指该发送者对应的对端等待，`noBundleAtRelay` 指所有覆盖提交都未抵达中继且最先收到的是可靠补发。
- `--baseline` 要求两组各一场或多场，场数相等，均为 D2/W8、相同 Core、组间不同适配器、相同逐帧记录。不得重复使用同一记录。对照组至少一场须实际出现节流值归零和无冗余到达的纯输入停等。实验组必须同时降低变化后五秒的输入包未达比例和整场这类等待总时长。比较合并全部预定的场次，并输出每场结果。旧场没有触发时也计入分母。单组比较通过不保证每一对都改善。
- 参数扫描使用同一 Core，在临时源码树改变 `ThrottleConfigure` 第一个实参，分别测试 5000、1000、500 和 250 ms。显式配置 5000 ms 和不调用配置分开记录。另在 250、500 ms 两个周期交叉测试下调步长 1 和 2，保持上调步长 2。只替换临时目录里的适配器和调试符号，构建与核对方法同上。

### 在最终预热流程下独立复跑

首批 4 对 jitter 的总等待没有随输入包未达比例一起降低。固定末版预热后，另跑 12 对 jitter、6 对 step 和 4 对 loss。每对只还原 `FriendLink.cs` 的默认节流参数。沿用上文的 `observe` 和 `run_pair`，在子 Shell 内切换目录，保留 `PATH_NEW` 供启动预热对照使用。

```bash
(
  src="$OUT/default-link"
  git worktree add --detach "$src" "$GAME_J"
  file=scripts/Netplay/FriendLink.cs
  git diff --exit-code 1e2a4d89 "$GAME_J" -- "$file"
  git show "e0df9f89:$file" > "$src/$file"
  git -C "$src" diff --stat
  dotnet build "$src/NewKOF.csproj" -c ExportRelease -p:UseSharedCompilation=false -p:NuGetAudit=false
  PATH_OLD="$OUT/optimized-default-link"
  PATH_NEW="$R9"
  cp -a "$R9" "$PATH_OLD"
  bin=.godot/mono/temp/bin
  for ext in dll pdb; do
    cp "$src/$bin/ExportRelease/NewKOF.$ext" "$PATH_OLD/$bin/Debug/"
  done
  cmp "$PATH_OLD/$bin/Debug/NewKOF.BattleCore.dll" "$R9/$bin/Debug/NewKOF.BattleCore.dll"
  sha256sum "$PATH_OLD/$bin/Debug"/NewKOF*.dll "$R9/$bin/Debug"/NewKOF*.dll
  observe ijitter jitter NewA OldA OldB NewB OldC NewC NewD OldD NewE OldE OldF NewF \
    OldG NewG NewH OldH NewI OldI OldJ NewJ OldK NewK NewL OldL
  observe istep step OldA NewA NewB OldB NewC OldC OldD NewD OldE NewE NewF OldF
  observe iloss loss OldA NewA NewB OldB NewC OldC OldD NewD
  python3 -B tools/rollback_l9_route.py "$OUT"/istepNew{A..F} --baseline "$OUT"/istepOld{A..F} > "$OUT/step-final.json"
  python3 -B tools/rollback_l9_summary.py "$OUT/final-links" "$OUT"/ijitter{New,Old}{A..L} \
    "$OUT"/istep{New,Old}{A..F} "$OUT"/iloss{New,Old}{A..D}
)
```

## 定位长尾

```bash
run_pair jit7 "$L7" --profile clean --jit-dump
run_pair jit9 "$ROOT" --profile clean --jit-dump
python3 -B tools/rollback_l9_jit.py "$OUT/jit7"
python3 -B tools/rollback_l9_jit.py "$OUT/jit9" --check --events --trace
run_pair probe7a "$R7" --profile clean --sample-ms 5
run_pair probe9a "$R9" --profile clean --sample-ms 5
run_pair probe9b "$R9" --profile jitter --sample-ms 5
run_pair probe7b "$R7" --profile jitter --sample-ms 5
python3 -B tools/rollback_l9_summary.py "$OUT/probes" "$OUT"/{probe7a,probe9a,probe9b,probe7b}
```

- `--jit-dump` 只用于 Linux x64 .NET 8 诊断。按 PID、主线程和时钟区间统计首个有推进的更新及下一次更新内的代码装载，包含运行时桩。加 `--verbose` 查看名称。主线程装载记录必须覆盖被测时段的前后，避免截短的文件因没有晚到记录而误判。`--check` 要求抽查的确认、见证、角色、投射物与记录方法已在第一次推进之前装载，且这两次更新内没有再装载同名方法。只有见证端需要 StepExact。JIT 耗时以引擎的主线程增量为准。
- `--trace` 将首次读取的四个修复计数器和七个跟踪、反馈方法加入前两次推进更新的装载检查。
- `--events` 另查首回合 MoveStarted、ProjectileBlocked、ThrowHit 三种事件。用 `entryConfirmed < F ≤ confirmed` 对齐实际确认的更新，即使该次更新合并了多帧。检查要求八个指定方法在首个推进前已有主线程装载，直到这些事件均已发生的更新结束都没有新的同名装载。不含后台线程的重新编译。仅用于这个 Terry 脚本和运行时。变更角色、事件或内联方式后应重新核查。
- `runs.csv` 中 `firstMoveStarted`、`firstProjectileBlocked`、`firstThrowHit` 前缀下的 `Frame` 为首回合第一次出现的帧号，`Ms` 和 `JitMs` 分别为所在完整更新和主线程 JIT。`CallbackMs` 只含对应帧的 Commit 回调，`ViewMs` 从该回调入口至写记录前，包含可选见证，`RecordMs` 只计写记录区间。三类事件不强求落在三个不同更新。
- `firstStepMs` 取本进程第一次推进的整次更新，`firstJitMs` 是同一更新内的主线程 JIT，`firstCommitTickMs` 取首次产生确认的整次更新。D0 时两次更新可能不同。`warmupMs` 是 Ready 前顺序执行的独立模拟（预热版起含事件预热）、哈希和确认流程三段墙钟之和，最后一段为 `setupPipelineMs`。三段内的 JIT 已含在各段耗时中，`setupJitMs` 另列。
- `--sample-ms 5` 另开观测窗口。父进程读取自己两个子进程主线程的 Linux schedstat 和可见 cgroup 的 CPU 节流计数。每次还单独测量 `sum(range(4096))` 的墙钟和线程 CPU 时间，再休眠 5 ms。只在诊断组启用。线程运行、就绪等待和组节流的差值来自覆盖更新前后的两个采样点，窗口大于更新本身。固定工作只取与该次更新确有重叠的最慢一次，同时列出重叠时长。节流可能来自同组其它任务，观测器自身的间隙也不能独立证明宿主挂起。
- `samples.csv` 中的 `overlapWorkCpuMs` 与 `otherWorkCpuMs` 按求和开始时刻分类。只看同一回合两端从第一条到最后一条更新记录的共同区间。若此刻任一端正处于超预算更新，归入前者，否则归入后者。双端重叠也只算一次。这套计数独立于按单次更新取极值的 `tails.csv`。
- `runs.csv` 每端一行，`samples.csv` 对同组两端实际样本合并排序，采用最近秩 `ceil(n × p)`，严格大于 `1000/60` ms 计超预算。无样本时分位留空。`tails.csv` 保留超预算更新及其阶段，未超预算时不生成。各阶段可能嵌套，不相加。`peerOverrunOverlapMs` 是本次更新与对端所有超预算更新在同机时钟上的交集总时长，`peerEntry` 指重叠最长的对端更新入口。
- `updateMs` 是战斗更新，`periodMs` 是连续更新入口之差。渲染、PostDraw、输入边沿到反馈和跨多次更新的保护等待另列。headless 不作真实呈现验收。X11 必须有终局 PostDraw。键盘探针仅向引擎注入按键。
- `commitCallbackMs` 取每帧进入 Commit 到提交完可靠 Hash 的时间。按 `commits.csv` 中 FileStream 逻辑位置是否增加，将写记录区间分成 `recordWithGrowthMs` 与 `recordWithoutGrowthMs`，再取每进程第一次越过 4096 字节的那笔 `firstRecordPast4KiBMs`。文件偏移无法说明物理写入完成的时间。各进程位置不得倒退，也不能超过最终文件大小。`sameFrameCommitOverlapMs` 和 `sameFrameRecordOverlapMs` 将两席相同回合、帧号的回调或写记录区间取交集，同一帧只算一次，未重叠取零。
- `reliableTransitMs` 从原件发出到对端解码可靠原件。`firstHashTransitMs` 同一起点，到对端首次解码原件或匹配的副本。`localHashToVerifiedEndMs` 从本端发送原件到首次观察到这帧进入连续核对前缀的更新结束时刻，是本地等待上界。上述三项每帧每席各一个样本。`unverifiedConfirmedFrames` 为每次更新结束时的 confirmed−verified，`historyUsedFrames` 为 next−1−verified。
- `hashGuardPollSpanMs` 从首次触线所在 Poll 结束到恢复所在 Poll 结束。L7、L8 可以从入口状态重建这个跨度。候选还用轮询后 `waitMask` 区分输入、哈希、预测终局三种原因，对应位 1、2、4。连续等待结算时长与房间实测相互核对。同次 Poll 即释放时不能仅据入口状态宣称实际停等。

### 两端是否同时变慢

先用 `rollback_l9_overlap.py` 分析上文原有的三连，无额外探针。再独立启动 8 组三连。7 和 9 代表版本，y 和 n 分别打开和关闭 P2 见证复算。见证关闭时两个进程也都必须完成全部逐帧确认。这里保留实际记录的首尾，只有用于时间错开的统计量取回合中段。

```bash
python3 -B tools/rollback_l9_overlap.py "$OUT/r5b" > "$OUT/r5b-overlap.json"
for tag in 7y1 9y1 9n1 7n1 7n2 9n2 9y2 7y2; do
  tree="$R7"
  if [[ "$tag" = 9* ]]; then tree="$R9"; fi
  flags=(--matches 3 --round 5 --hold-ms 2225 --background-jitter --sample-ms 5)
  if [[ "$tag" = *n* ]]; then flags+=(--no-witness); fi
  run_pair "parallel$tag" "$tree" "${flags[@]}"
  cmp "$OUT/parallel$tag/p2/frames.csv" "$OUT/r5b/p2/frames.csv"
done
for group in 7y 9y 9n 7n; do
  python3 -B tools/rollback_l9_overlap.py "$OUT/parallel${group}1" "$OUT/parallel${group}2" \
    > "$OUT/overlap-$group.json"
done
python3 -B tools/rollback_l9_summary.py "$OUT/overlap-runs" "$OUT"/parallel{7,9}{y,n}{1,2}
```

- 按完整更新时长筛选严格超过 1000/60、50、100、200 ms 的更新。分别求各回合双端共同在场的时间范围，再从首尾各裁去一秒，避免开场和结算影响对局中段的对照。交集以两边更新的实际起止时刻计算，下界计入，上界不计，同一纳秒至多计一次。
- `jointMs` 为原始时间轴上两端同时处于相应长更新的总时长。`shiftedMs` 保持 P1 不动，将 P2 的长更新在每个回合的共同中段内循环移位，每次取该段长度的 k/41，k 从 1 到 40。跨过终点的部分接到起点。每个 k 对所有回合求总交集，再取分位。它保留每端的长更新总量与聚集性，破坏两端的实时对齐。两端共用引擎帧率、确定性输入和相互收发的数据，移位结果只供比较，不作为统计显著性或因果证明。
- `sumCpuMsByActiveSeats` 的三个位置依次为独立求和开始时有 0、1、2 个进程正在执行相应长更新的样本。每次求和只归入一项。探针可能影响结果。`tails.csv` 里按席位各记的调度时间、节流与固定任务覆盖区间也可能超过更新本身，不能相加。

### 两端是否共用绘制服务

先直接检查虚拟显示主矩阵的 D2 loss。再跑四轮各四组，每组 D2 loss 三连，额外开 5 ms 调度观测。A、B 分别为 L7 和 L9，两端连接同一私有显示。C、D 依次使用相同两个版本，但 P2 连接第二个私有显示。始终同时启动两个 Xvfb 服务，均关闭 TCP。包装脚本最后 `exec` 直接启动 Godot，记录的 PID 必须与父进程观察的 PID 相同。复跑要求本机提供 `xvfb-run` 及相应依赖。

```bash
python3 -B tools/rollback_l9_overlap.py --cross-draw "$OUT/grid-x11/v3-d2-loss-m1" > "$OUT/draw-primary.json"
export GODOT OUT
cat > "$OUT/display-peer" <<'SH'
#!/usr/bin/env bash
set -euo pipefail
seat=p1
if [[ " $* " == *" --net-role=join "* ]]; then seat=p2; fi
if [[ "$seat" = p1 || "$SPLIT" = 0 ]]; then export DISPLAY="$LEFT" XAUTHORITY="$LEFT_AUTH"; fi
printf '%s %s %s\n' "$seat" "$$" "$DISPLAY" > "$PAIR_DIR/$seat-display.txt"
exec "$GODOT" "$@"
SH
cat > "$OUT/display-test" <<'SH'
#!/usr/bin/env bash
set -euo pipefail
if [[ $# = 0 ]]; then
  export LEFT="$DISPLAY" LEFT_AUTH="$XAUTHORITY"
  exec xvfb-run -a -s '-screen 0 800x600x24 -nolisten tcp' "$0" secondary
fi
test "$LEFT" != "$DISPLAY"
export PAIR_DIR SPLIT
for tag in A1 B1 D1 C1 B2 C2 A2 D2 C3 D3 B3 A3 D4 A4 C4 B4; do
  case "$tag" in
    A*) SPLIT=0; tree="$R7";;
    B*) SPLIT=0; tree="$R9";;
    C*) SPLIT=1; tree="$R7";;
    D*) SPLIT=1; tree="$R9";;
  esac
  PAIR_DIR="$OUT/display$tag"
  python3 -B tools/rollback_l8_pair.py "$OUT/display-peer" "$tree" "$PAIR_DIR" \
    --profile loss --virtual-display --matches 3 --sample-ms 5
  python3 -B tools/rollback_l8_audit.py "$PAIR_DIR" > "$PAIR_DIR.json"
done
SH
chmod u+x "$OUT/display-peer" "$OUT/display-test"
LIBGL_ALWAYS_SOFTWARE=1 LP_NUM_THREADS=1 xvfb-run -a -s '-screen 0 800x600x24 -nolisten tcp' "$OUT/display-test"
python3 -B tools/rollback_l9_summary.py "$OUT/displays" "$OUT"/display{A,B,C,D}{1..4}
for group in A B C D; do
  python3 -B tools/rollback_l9_overlap.py --cross-draw "$OUT"/display"$group"{1..4} > "$OUT/draw-$group.json"
done
```

`p1UpdateP2Draw` 将 P1 的更新与 P2 的绘制段对齐。反向看 `p2UpdateP1Draw`。用 `qpc + round(postMs × 10⁶)` 重建同机单调时钟的 PostDraw 纳秒数，减去 `round(renderMs × 10⁶)` 得到绘制起点。两个方向各自裁掉共同区间首尾的一秒。双方都必须超过相同阈值才计入交集。`displays` 是标记里不同显示的数量，主矩阵未用包装脚本所以为空。调度样本中的两项活动分别指本端更新和对端绘制。

### 对照跟踪器的影响

用同样的优化程序集、D2 jitter 和 60 FPS 上限。两端都关闭独立见证，均保留逐帧证据与房间报告。A、B 分别用 L7 和 L9，去掉 `--net-trace`，C、D 使用相同两个版本开启跟踪。每组八场，次序与预热对照一致。无跟踪组没有 `ticks.csv`，不使用需要该文件的逐条审计。逐席核对逐帧记录、可靠原件进度、结算、配置和报告，再用[独立复算](#用不同的战斗内核独立重算)复核原始输入。

```bash
export GODOT
mkdir "$OUT/pressure"
cat > "$OUT/no-trace" <<'SH'
#!/usr/bin/env bash
set -euo pipefail
keep=()
trace=0
for arg in "$@"; do
  if [[ "$arg" = --net-trace ]]; then trace=$((trace + 1)); else keep+=("$arg"); fi
done
test "$trace" = 1
exec "$GODOT" "${keep[@]}"
SH
chmod u+x "$OUT/no-trace"
for tag in A1 B1 D1 C1 B2 C2 A2 D2 C3 D3 B3 A3 D4 A4 C4 B4 D5 A5 C5 B5 C6 D6 B6 A6 B7 C7 A7 D7 A8 B8 D8 C8; do
  app="$GODOT"
  tree="$R7"
  if [[ "$tag" = [AB]* ]]; then app="$OUT/no-trace"; fi
  if [[ "$tag" = [BD]* ]]; then tree="$R9"; fi
  pair="$OUT/pressure/$tag"
  python3 -B tools/rollback_l8_pair.py "$app" "$tree" "$pair" --profile jitter --no-witness
  cmp "$pair/p1/frames.csv" "$pair/p2/frames.csv"
  cmp "$pair/p1/frames.csv" "$OUT/fb1/p1/frames.csv"
  if [[ "$tag" = [CD]* ]]; then python3 -B tools/rollback_l8_audit.py "$pair" > "$pair.json"; fi
done
PYTHONPATH=tools python3 -B - "$OUT/pressure" <<'PY'
from pathlib import Path
from statistics import median
import json, sys
from rollback_l8_audit import check_network
def read(path):
    return json.loads(path.read_text(encoding='utf-8-sig'))
for group in 'ABCD':
    samples = []
    for n in range(1, 9):
        pair = Path(sys.argv[1]) / f'{group}{n}'
        check_network(read(pair/'shaper.json'), 'jitter')
        for seat in ('p1', 'p2'):
            t = read(pair/seat/'report.json')
            assert t['trace'] == (group in 'CD') and not t['witness']
            assert t['Delay'] == 2 and t['Window'] == 8 and t['transport'] == 'Redundant'
            assert t.get('wireVersion', 2) == (3 if group in 'BD' else 2)
            assert t['confirmed'] == t['profile']['hashMs']['count'] == 2300 and t['events'] == 114
            assert [r['hash'] for r in t['rounds']] == ['2480D3AF64D7B6C7', '94CEDB0CF3978D16']
            assert all(r['verified'] == r.get('reliable', 1150) == 1150 for r in t['rounds'])
            samples.append(t['profile']['updateMs'])
    print(group, sum(s['count'] for s in samples), sum(s['overBudget'] for s in samples),
          median(s['p99'] for s in samples), max(s['max'] for s in samples))
PY
```

汇报每组的更新数、超预算数、进程 P99 的中位数与最大更新。P99 中位数与[主矩阵](ROLLBACK_L9_TIMING.md)按原始样本池化的 P99 口径不同。

### 只替换启动预热的对照

分四组，同一线协议、节流、战斗内核和跟踪字段，运行目录的 Core 按字节沿用 R9。先执行上节中生成 PATH_NEW 的步骤。各版都保留原有的整场脚本模拟和一次哈希。不能用 `--net-cold` 代替这个对照。

- A 用预热版临时副本，仅回退两处预热方法及模拟循环。D 用预热版的 R9。两组比较全部预热改动，记录逻辑相同。
- B 用 `1e2a4d89`，仅加首帧流程预热。C 用 `f658d6fe`，在 B 基础上增加事件预热。两版之间比较这项新增工作。
- D 比 C 还提前触发了跟踪器计数、回调和带内容的见证比较。D 将计数器读取和重演格式化提为共享方法，因此这两组的差别还包含这项重构。

```bash
export EVENT_SRC="$OUT/event-preparation" RC="$OUT/preparation-c"
git worktree add --detach "$EVENT_SRC" f658d6fe61f7bc7f85e03ca24f2d7da076baadb9
dotnet build "$EVENT_SRC/NewKOF.csproj" -c ExportRelease -p:UseSharedCompilation=false -p:NuGetAudit=false
cp -a "$R9" "$RC"
bin=.godot/mono/temp/bin
for ext in dll pdb; do
  cp "$EVENT_SRC/$bin/ExportRelease/NewKOF.$ext" "$RC/$bin/Debug/"
done
cmp "$RC/$bin/Debug/NewKOF.BattleCore.dll" "$R9/$bin/Debug/NewKOF.BattleCore.dll"

export COLD_SRC="$OUT/old-preparation" R0="$OUT/preparation-control"
git worktree add --detach "$COLD_SRC" "$GAME_J"
python3 -B - "$COLD_SRC" <<'PY'
from pathlib import Path
import subprocess, sys
for name, start, end in [
    ('FriendRoom.Proof.cs','    private void WarmPipeline(', '    private void PreDraw('),
    ('BattleScene.Network.cs','    internal void PrepareNetworkPresentation(', '    internal void CenterNetworkCamera(')]:
    name = 'scripts/Netplay/'+name
    file = Path(sys.argv[1])/name
    current = file.read_text()
    old = subprocess.check_output(['git','show','51cde9a6:'+name],text=True)
    control = current[:current.index(start)] + old[old.index(start):old.index(end)] + current[current.index(end):]
    if name.endswith('FriendRoom.Proof.cs'):
        start, end = '        var state = _scene.CurrentBattleState!;', '        _warmMs = Elapsed(start);'
        control = control[:control.index(start)] + old[old.index(start):old.index(end)] + control[control.index(end):]
    file.write_text(control)
PY
git -C "$COLD_SRC" diff --stat
dotnet build "$COLD_SRC/NewKOF.csproj" -c ExportRelease -p:UseSharedCompilation=false -p:NuGetAudit=false
cp -a "$R9" "$R0"
bin=.godot/mono/temp/bin
for ext in dll pdb; do
  cp "$COLD_SRC/$bin/ExportRelease/NewKOF.$ext" "$R0/$bin/Debug/"
done
cmp "$R0/$bin/Debug/NewKOF.BattleCore.dll" "$R9/$bin/Debug/NewKOF.BattleCore.dll"
for label in A1 B1 D1 C1 B2 C2 A2 D2 C3 D3 B3 A3 D4 A4 C4 B4 D5 A5 C5 B5 C6 D6 B6 A6 B7 C7 A7 D7 A8 B8 D8 C8; do
  tree="$R9"
  if [[ "$label" = A* ]]; then tree="$R0"; fi
  if [[ "$label" = B* ]]; then tree="$PATH_NEW"; fi
  if [[ "$label" = C* ]]; then tree="$RC"; fi
  run_pair "warm$label" "$tree" --profile clean
done
run_pair warmjitA "$R0" --profile clean --jit-dump
run_pair warmjitB "$PATH_NEW" --profile clean --jit-dump
run_pair warmjitC "$RC" --profile clean --jit-dump
run_pair warmjitD "$R9" --profile clean --jit-dump
python3 -B tools/rollback_l9_jit.py "$OUT/warmjitA" --events
python3 -B tools/rollback_l9_jit.py "$OUT/warmjitB" --events
python3 -B tools/rollback_l9_jit.py "$OUT/warmjitB" --check
python3 -B tools/rollback_l9_jit.py "$OUT/warmjitC" --check --events
python3 -B tools/rollback_l9_jit.py "$OUT/warmjitD" --check --events --trace
python3 -B tools/rollback_l9_summary.py "$OUT/preparation" "$OUT"/warm{A,B,C,D}{1..8} "$OUT"/warmjit{A,B,C,D}
```

同编号和席位组成配对。用 `runs.csv` 的 `firstMs`、`firstJitMs`、`setupPipelineMs` 和 `warmupMs` 分别看首次推进和进房开销，再按上述三个事件前缀统计耗时。带 jitdump 的四场独立检查，不混入 32 场计时组。八个编号内，每个版本在四个先后位置各出现两次。

### 检查不同形态与场地

脚本预热读取进房时选择的角色配置。另用默认、模式 2 和 RB2 两两组合，再换两张地图，分别从 L7 和预热版启动全新进程。P2 保留独立的无预测见证。下列包装只添加原本支持的本地命令行选项。通用矩阵审计限定默认形态、第一张地图及固定参考哈希，因此这里单独核对实际组合、逐行输入、事件、摘要、屏障和两端记录。

```bash
export GODOT P1_FORM P2_FORM ARENA
cat > "$OUT/forms" <<'SH'
#!/usr/bin/env bash
set -euo pipefail
form=$P1_FORM
if [[ "$*" == *"--net-role=join"* ]]; then form=$P2_FORM; fi
exec "$GODOT" "$@" "--net-form=$form" "--net-arena=$ARENA"
SH
chmod +x "$OUT/forms"
mkdir "$OUT/roster"
for ARENA in 0 1; do for P1_FORM in 0 1 2; do for P2_FORM in 0 1 2; do
  label="$ARENA$P1_FORM$P2_FORM"
  cases=(7 9)
  if (( (ARENA+P1_FORM+P2_FORM)%2 )); then cases=(9 7); fi
  for version in "${cases[@]}"; do
    game="$R7"
    if [[ "$version" = 9 ]]; then game="$R9"; fi
    d="$OUT/roster/v$version-$label"
    python3 -B tools/rollback_l8_pair.py "$OUT/forms" "$game" "$d" --profile clean
    cmp "$d/p1/frames.csv" "$d/p2/frames.csv"
  done
  cmp "$OUT/roster/v7-$label/p1/frames.csv" "$OUT/roster/v9-$label/p1/frames.csv"
done; done; done
python3 -B tools/rollback_l9_forms.py "$OUT/roster" "$R7" "$R9"
```

每个目录都查看 host 和 join 的 manifest，核对双方形态、地图和两端 Hello。P1 为 RB2 时每局 1301 帧，其余为 1150 帧，两局均以 P1 KO 获胜。在 `frames.csv` 按回合连续计帧，检查事件键 `(round, eventId)` 不重复。以该目录的实际摘要为 `expected[(round, frame)]`，从 `wire.csv` 取第一次收到各 `(op, round, frame, value)` 的 `qpc` 作为 `received`。对每席执行 `rollback_l8_audit.timing(base, expected, received, 10**9, rounds, None)` 和 `waits(base, report)`，其中 `rounds` 是回合号到上述局长的映射。核对 report 中各回合的 verified、可靠前缀、末帧哈希、事件数和比分。改变形态会改变事件和动作次数，不能套用默认脚本每席的按键统计。

### 空载观察

不运行游戏、编译或测试时，可用相同的解释器和 cgroup 单独记录 45 秒的求和时间。线程 CPU 计时包含两次单调时钟调用。这份对照只说明同机波动，不用来扣除游戏耗时。

```bash
python3 -B - <<'PY'
from pathlib import Path
import math, time
def group():
    return dict((k, int(x)) for k, x in (r.split() for r in Path('/sys/fs/cgroup/cpu.stat').read_text().splitlines()))
items, samples = range(4096), []
expected, initial = sum(items), group()
end = time.monotonic_ns() + 45 * 10**9
while time.monotonic_ns() < end:
    a = time.thread_time_ns()
    b = time.monotonic_ns()
    value = sum(items)
    c = time.monotonic_ns()
    d = time.thread_time_ns()
    assert value == expected
    samples.append((c-b, d-a))
    time.sleep(.005)
final = group()
print(len(samples), {k:final[k]-initial[k] for k in ('nr_throttled','throttled_usec')})
for column in zip(*samples):
    data = sorted(column)
    print([data[math.ceil(len(data)*p/1000)-1]/1e6 for p in (500,950,990,999,1000)])
PY
```

## 用不同的战斗内核独立重算

```bash
history() {
  local lane=$1 tree=$2
  shift 2
  local core=$tree/.godot/mono/temp/bin/Debug/NewKOF.BattleCore.dll
  local dest=$OUT/history-$lane
  dotnet build tools/RollbackHistory/RollbackHistory.csproj -c Release -p:UseSharedCompilation=false \
    -p:NuGetAudit=false -p:RollbackCore="$core" -p:ArtifactsPath="$dest"
  local bin=$dest/bin/RollbackHistory/release
  cmp "$core" "$bin/NewKOF.BattleCore.dll"
  dotnet "$bin/RollbackHistory.dll" --no-manifest "$@" > "$OUT/history-$lane.txt"
}
runs=("$OUT/grid-headless"/v*-* "$OUT/grid-x11"/v*-*)
history r7 "$R7" "${runs[@]}"
history r9 "$R9" "${runs[@]}"
diff -u <(tail -n+2 "$OUT/history-r7.txt") <(tail -n+2 "$OUT/history-r9.txt")
```

第一行打印实际加载内核的 SHA-256。其余输出须完全一致。先核对两端 CSV 字节和线协议，再用 P1 的逐帧输入从初态重算哈希、事件及去重、回合结果、胜场、Seal 和全场计数。同法可把 `$L7`、`$L8`、`$ROOT` 的 Debug 程序集分别用于定点对照。`--no-manifest` 仅用于公开检出且目录确实无角色 manifest 的情况，有 manifest 时该开关会报错。勿使用改写哈希的投影模式替代一致性校验。

## 反复执行同一输入的每一步

可选的 `--time-steps` 接受 1 至 101 次和一个单场或连打目录。每遍都重新从第一场开始，按实际换局和换场边界执行完整输入、逐帧检查和结算。只计从输入准备完毕到 Step 结束和随后的原始哈希计算，输出格式化、事件比对和网络时钟不在这两项中。比较通过后才新建 CSV。开始前按总确认数一次预留空间，最多 250 万个计时样本，覆盖 23000 帧的十连跑 101 遍。同一对局在实际网络更新中可能包含多个推进、重演或表现操作，耗时不能直接等同。

```bash
history d7 "$L7" "$OUT/gate9"
history d9 "$ROOT" "$OUT/gate9"
for lane in d7 d9 r9 r7; do
  dotnet "$OUT/history-$lane/bin/RollbackHistory/release/RollbackHistory.dll" \
      --no-manifest --time-steps 101 "$OUT/steps-$lane.csv" "$OUT/gate9" > "$OUT/steps-$lane.log"
done
python3 -B - "$OUT" <<'PY'
from pathlib import Path
import csv, math, sys
for lane in ('d7','d9','r9','r7'):
    here, all_steps = [], []
    with (Path(sys.argv[1])/('steps-'+lane+'.csv')).open() as f:
        for i, row in enumerate(csv.DictReader(f)):
            p,r,n,hz,a,b = map(int, row.values())
            assert (p,r,n) == (1+i//2300, 1+(i%2300)//1150, i%1150)
            if p == 1:
                continue
            t = (1000*a/hz,1000*b/hz,1000*(a+b)/hz)
            all_steps.append(t)
            if (r,n) == (2,209):
                here.append(t)
    assert len(here) == 100 and len(all_steps) == 230000
    for group in (here,all_steps):
        for name,series in zip(('step','hash','both'), zip(*group)):
            x = sorted(series)
            print(lane,len(x),name,[x[math.ceil(len(x)*q/1000)-1] for q in (500,950,990,999,1000)])
PY
```

用三场连打的原始文件复测同时出现的两端尖峰，不切开原文件，不重编号。首遍计入完整性检查，单独排除在后 100 遍的分位数之外。

```bash
for lane in r7 r9; do
  app="$OUT/history-$lane/bin/RollbackHistory/release/RollbackHistory.dll"
  dotnet "$app" --no-manifest --inspect 3 347 347 "$OUT/r5b"
  dotnet "$app" --no-manifest --inspect 5 854 854 "$OUT/r5b"
  dotnet "$app" --no-manifest --time-steps 101 "$OUT/series-$lane.csv" "$OUT/r5b" > "$OUT/series-$lane.log"
done
python3 -B - "$OUT" <<'PY'
import csv, math, sys
from pathlib import Path
root = Path(sys.argv[1])
for lane in ('r7','r9'):
    selected = {(3,347): [], (5,854): []}
    with (root/f'series-{lane}.csv').open() as f:
        for i,row in enumerate(csv.DictReader(f)):
            p,r,n,hz,a,b = map(int,row.values())
            assert (p,r,n) == (1+i//6900, 1+(i%6900)//1150, i%1150)
            if p > 1 and (r,n) in selected:
                selected[r,n].append((1000*a/hz,1000*b/hz,1000*(a+b)/hz))
    assert i+1 == 101*6900
    for key, group in selected.items():
        assert len(group) == 100
        for label, values in zip(('step','hash','both'), zip(*group)):
            xs = sorted(values)
            print(lane, key, label, [xs[math.ceil(len(xs)*q/100)-1] for q in (50,95,99,100)])
PY
```
