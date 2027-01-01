# L8 云端复验

[判定和结果](ROLLBACK_L8.md) · [汇总](ROLLBACK_L8_RUNS.csv)

## 构建与对照

Linux x64，.NET SDK 8.0.428，Godot 4.7.2 Mono 官方 Linux 版，Python 3。下文从 L8 根目录执行，`GODOT` 为引擎绝对路径，`OUT` 为工作树外新的绝对路径，`BASE` 为另一份 L7 工作树。先准备好本项目的 NuGet 依赖和公开 Godot 导入缓存。云端试验使用与基线相同的公开资源导入缓存。仅在回环地址启动进程，两个相邻端口需空闲。每次运行使用新的输出子目录。

```bash
set -eu
export DOTNET_PROCESSOR_COUNT=3
mkdir -p "$OUT"
git worktree add --detach "$BASE" 1440a3e4d230e152fd40759dde2d8819952efe34
# 仅移植允许 Linux 绝对证据路径的第一个差异块
git diff 1440a3e4 5de1e483 -- scripts/Netplay/FriendRoom.Proof.cs |
  awk '/^@@/ {if (++n==2) exit} {print}' | git -C "$BASE" apply -
git -C "$BASE" diff --stat
dotnet build "$BASE/NewKOF.csproj" -c Debug -p:UseSharedCompilation=false -p:NuGetAudit=false
dotnet build NewKOF.csproj -c Debug -p:UseSharedCompilation=false -p:NuGetAudit=false
dotnet build NewKOF.csproj -c ExportRelease -p:UseSharedCompilation=false -p:NuGetAudit=false
export NEWKOF_ROLLBACK_TRACE=1
T=tests/BattleCore.Tests/BattleCore.Tests.csproj
dotnet test "$BASE/$T" -c Release -p:UseSharedCompilation=false -p:NuGetAudit=false \
  --filter 'FullyQualifiedName~.RollbackMatrixTests|FullyQualifiedName~.DuelChannelsTests' \
  --logger 'trx;LogFileName=base.trx' --results-directory "$OUT"
dotnet test "$T" -c Release -p:UseSharedCompilation=false -p:NuGetAudit=false \
  --filter 'FullyQualifiedName~.Duel|FullyQualifiedName~.Rollback|FullyQualifiedName~.FrozenReplayInput' \
  --logger 'trx;LogFileName=full.trx' --results-directory "$OUT"
PYTHONPATH=tools python3 -B - "$OUT" <<'PY'
from pathlib import Path
import sys
from rollback_l4_summary import matrix
a,b = (matrix(Path(sys.argv[1])/name) for name in ("base.trx","full.trx"))
assert a["cases"] == b["cases"]
print(b["totals"], b["batchMs"])
PY
```

快照、判定、事件和回滚实现均用各工作树原件。L7 路径差异仅在 Linux 接受绝对输出目录，Windows 仍限 D 盘。L7 的旧虚拟时钟对照另从 L8 测试文件取 `HeldReliableSuffix` 和它依赖的 Open 辅助方法，改用 `link.Send(Open(), 0)`、以整数 10/11 判别新类型，去掉两个 L7 不存在的 ReliableHashFrame 读数断言。不得把这个预期为红的用例记入上述基线通过数。

## 同机双进程

```bash
function run_l8_pair() {
  local name=$1
  shift
  python3 -B tools/rollback_l8_pair.py "$GODOT" "$PWD" "$OUT/$name" "$@"
  python3 -B tools/rollback_l8_audit.py "$OUT/$name" --baseline "$OUT/base2265" > "$OUT/$name.json"
}
python3 -B tools/rollback_l8_relay.py --self-test
python3 -B tools/rollback_l8_pair.py "$GODOT" "$BASE" "$OUT/base2265"
python3 -B tools/rollback_l8_pair.py "$GODOT" "$BASE" "$OUT/repeatbase"
run_l8_pair longGreen --hold-ms 4500
run_l8_pair final2265
run_l8_pair onceGreen --profile once
run_l8_pair finalNegative --drop-copies
run_l8_pair finalClean --profile clean
run_l8_pair finalBoth --to both --hold-ms 2225 --delay-ms 40
run_l8_pair finalBurst --profile burst
run_l8_pair finalTerminal --to both --frame 1134 --hold-ms 950
python3 -B tools/rollback_l8_audit.py "$OUT/final2265" --baseline "$OUT/base2265" \
  --without-copies "$OUT/finalNegative" > "$OUT/causal.json"
```

双进程均从项目真实 `--netplay --net-auto` 入口启动。主机 P1，来宾 P2 加 `--net-witness`。默认 Redundant、D2、W8、60 Hz，`--net-trace --net-no-shots`，音频 Dummy。实际运行 Debug 程序集，ExportRelease 仅做编译检查。每组 2 局，R1 F2 指第一局从 0 起数的第 3 帧。通常不并行跑两组。

- 默认中继只隔离 P1→P2 的 R1 F2 可靠 Hash。仅支持本夹具未压缩、无校验和的 ENet 数据报。按命令边界拆分，保留其它命令。保留最后一次截获的目标命令并在首见后 2,265 ms 放行。`once` 丢第一份，之后由 ENet 自然重传。`--drop-copies` 仅过滤目标方向当局 ch1 类型 11。分别记录尝试、聚合内容、ACK、发送与应用解码。双向组的 40 ms 延迟加在每个方向上。
- `burst` 沿用 L7 整报文夹具，R1 P2→P1，阻断覆盖 F769 的输入并延迟相应的有序消息，保留 40 ms 单向延迟。它允许同报文连带受损。不要用这组判断单个哈希延迟的因果。
- 审计核对两席原始字节、固定历史摘要、每一帧对应的确认回调及可靠 Hash 发送和接收、每个副本来源、逻辑时钟连续性、终止帧、事件唯一性和回合结果。只有在本次更新结束前收到副本而尚未解码对应可靠原件，才计入 verifiedBeforeReliableRx。接收双方的时钟必须属于同一台 Linux 主机。`--without-copies` 还要求两个红例确有非零保护停等，绿例先请求并收到副本，提前验证且未进入哈希保护。主机调度使红例未触线时，此门禁会拒绝该对照。
- [受控数据](ROLLBACK_L8_RUNS.csv) 每席一行，空值表示不适用或未采样。target 的时延从原件应用发送时刻起算。guard 是入口命中验证保护的记录，guardPollSpanMs 是同组首尾 Poll 结束差。TrackWait 为应用实测停等，包含其他原因。update 统计来自 ticks，不含后续显示。所有时长为 ms，除非列明确标出其它单位。
- 更长积压红例可在临时工作树保留全部 L8 逻辑，只撤掉 FriendLink.Poll 中对已核对原件的主动让出，重新编译 Debug 并运行 `--hold-ms 4500`。检查 P2 日志及未完成的 wire 记录。正常门禁应拒绝断局样本。

## 虚拟显示

安装 Xvfb、xauth、Mesa llvmpipe 的 Linux 环境可追加。每次使用独立 X server，禁用 TCP，Godot 以 X11、OpenGL 兼容模式、480×270 运行。没有截屏和录制。驱动提示不支持切换 VSync，仍由引擎限制最高帧率。这里核验 FramePostDraw 回调，不测实体屏幕或到眼延迟。

```bash
function run_l8_xvfb() {
  LIBGL_ALWAYS_SOFTWARE=1 LP_NUM_THREADS=1 xvfb-run -a -s '-screen 0 800x600x24 -nolisten tcp' \
    python3 -B tools/rollback_l8_pair.py "$GODOT" "$1" "$OUT/$2" --virtual-display
}
run_l8_xvfb "$BASE" drawBase
run_l8_xvfb "$PWD" draw
python3 -B tools/rollback_l8_audit.py "$OUT/draw" --baseline "$OUT/drawBase" > "$OUT/draw.json"
```

## 双版本离线核对

只在实际缺少默认特瑞 `manifest.json` 且房间走公开数据回退路径时显式指定 `--no-manifest`。两版在此环境取到 airTech=28、buffer=11。若文件存在，工具拒绝此参数。私有档投影仍需原始数据并保持 `--project-l2` 的原校验，不能和此参数混用。

```bash
for lane in L7 L8; do
  root=$PWD
  if [ "$lane" = L7 ]; then root=$BASE; fi
  dll="$root/.godot/mono/temp/bin/Debug/NewKOF.BattleCore.dll"
  dest="$OUT/offline-$lane"
  dotnet build tools/RollbackHistory/RollbackHistory.csproj -c Release \
    -p:RollbackCore="$dll" -p:ArtifactsPath="$dest" -p:NuGetAudit=false -p:UseSharedCompilation=false
  cmp "$dll" "$dest/bin/RollbackHistory/release/NewKOF.BattleCore.dll"
  dotnet "$dest/bin/RollbackHistory/release/RollbackHistory.dll" --no-manifest \
    "$OUT"/{base2265,repeatbase,drawBase,draw,final2265,finalNegative,finalClean,onceGreen,longGreen,finalBoth,finalBurst,finalTerminal}
done
```

两端输入、哈希、事件、KO 与比分必须逐帧通过。历史 L7 固定值通过换行归一化核验，离线重演使用本轮双进程实际采集的输入。原始证据和构建产物均留在工作树外。

## 错值中止检查

追加单独的负向试验。复用房间已有的 `--net-fault=hash`，仅来宾在 F48 发送时翻转最低一位，主机方向的可靠原件仍被中继暂扣。

```bash
export GODOT
cat > "$OUT/test-peer" <<'SH'
#!/bin/bash
if [[ "$*" == *"--net-role=join"* ]]; then set -- "$@" --net-fault=hash; fi
exec "$GODOT" "$@"
SH
chmod +x "$OUT/test-peer"
if python3 -B tools/rollback_l8_pair.py "$OUT/test-peer" "$PWD" "$OUT/badHash" --frame 48 --to 1; then
  exit 1
fi
python3 -B - "$OUT/badHash" <<'PY'
import csv, sys
from pathlib import Path
p = Path(sys.argv[1])
wire = list(csv.DictReader((p/"p1/wire.csv").open()))
incoming = [t for t in wire if t["dir"] == "rx" and t["frame"] == "48" and t["op"] in ("Hash","HashCopy")]
assert [(t["op"],t["channel"]) for t in incoming] == [("HashCopy","1")]
assert not any(t["op"] == "Seal" for t in wire)
local = next(t["value"] for t in wire if t["op"] == "Hash" and t["frame"] == "48" and t["dir"] == "tx")
peer = incoming[0]["value"]
assert int(local,16) ^ int(peer,16) == 1
assert f"Desync at frame 48: local {local}, peer {peer}." in (p/"host.txt").read_text()
assert not (p/"p1/report.json").exists()
PY
```

此处预期失败退出。只接受指定帧、指定通道、指定错值的中止，不能用任意非零退出代替。断局时原件没有 ACK，不能计入完整双进程通过数。
