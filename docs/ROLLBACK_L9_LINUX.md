# L9 的 Linux Release 复验

[主报告](ROLLBACK_L9.md) · [最新独立 Release 复验](ROLLBACK_L9_FINAL.md) · [矩阵命令与前版分位表](ROLLBACK_L9_LINUX_TIMING.md) · [开发宿主分位表](ROLLBACK_L9_TIMING.md) · [复跑准备](ROLLBACK_L9_RUN.md#准备对照工作树)

## 导出与核验

这里从公开 Git 树导出独立的 Linux x86-64 测试程序，每席的 `debugBuild` 必须为 `false`。正式 Windows 预设、安装目录和防火墙均未改动。不在 Git 中保存导出物、素材副本或原始运行记录。两席均使用 Godot 4.7.2 .NET 的官方 Linux 模板、自包含 .NET 8.0.34 和 `ExportRelease` 编译配置。云端 CPU 和文件环境沿用[主报告](ROLLBACK_L9.md#验证范围与版本)。

本次用 [Godot 4.7.2 官方构建](https://github.com/godotengine/godot-builds/releases/tag/4.7.2-stable)的 `Godot_v4.7.2-stable_mono_export_templates.tpz`。归档 SHA-256 为 `92f8681e349ef1f90891b792da95e3b2b0bd1ed610b78018c58feb2d87e15a9d`。导出的 `NewKOF.x86_64` 与归档中 `templates/linux_release.x86_64` 的 SHA-256 都为 `d776f83ae09d82cfa1295fb3d70ad7ab8a77fe66a4cc4f9d42244fae3665d8cc`。按实际加载目录核对两端程序集，另核对打包文件、运行时和受控地址。

先在独立目录按[构建准备](ROLLBACK_L9_RUN.md#准备对照工作树)设置 `ROOT`、`OUT`、`GODOT` 和仅调整 Linux 证据路径的 `L7`。下例不依赖本机已有导出模板。`TPZ` 指向上述文件。`XDG_DATA_HOME` 必须为测试使用的独立目录，有现成 NuGet 环境时可提前在其中复用同一缓存。几组测试使用各自的空目录，避免上一次导出残留。

```bash
export OUT GODOT XDG_DATA_HOME="$OUT/xdg"
export NuGetAudit=false UseSharedCompilation=false DOTNET_CLI_UI_LANGUAGE=en-US
: "${TPZ:?}"
echo "92f8681e349ef1f90891b792da95e3b2b0bd1ed610b78018c58feb2d87e15a9d  $TPZ" | sha256sum -c -
python3 -B - "$TPZ" "$XDG_DATA_HOME" <<'PY'
import sys, zipfile
from pathlib import Path
with zipfile.ZipFile(sys.argv[1]) as z:
    version = z.read('templates/version.txt').decode('utf-8-sig').strip()
    assert version == '4.7.2.stable.mono'
    dst = Path(sys.argv[2])/'godot'/'export_templates'/version
    dst.mkdir(parents=True)
    for item in ('version.txt', 'linux_release.x86_64', 'linux_debug.x86_64'):
        path = dst/item
        path.write_bytes(z.read('templates/'+item))
        if item.startswith('linux_'):
            path.chmod(0o700)
PY
function export_linux_pair_member {
  local label="$1" rev="$2" src="$OUT/release-src-$1" game="$OUT/release-$1"
  mkdir "$src" "$game"
  git archive "$rev" -- NewKOF.csproj NewKOF.sln THIRD_PARTY_NOTICES.txt core/BattleCore \
    data scenes scripts project.godot export_presets.cfg icon.svg icon.svg.import | tar -x -C "$src"
  if [[ "$label" = 7 ]]; then cp "$L7/scripts/Netplay/FriendRoom.Proof.cs" "$src/scripts/Netplay/"; fi
  sed -i 's/"Windows Desktop"/"Linux"/g;s|build/windows/NewKOF.exe|build/linux/NewKOF.x86_64|' \
    "$src/export_presets.cfg"
  dotnet build "$src/NewKOF.csproj" -c Debug -p:NuGetAudit=false -p:UseSharedCompilation=false
  "$GODOT" --headless --path "$src" --import --log-file "$OUT/import-linux-$label.log"
  "$GODOT" --headless --path "$src" --export-release Linux "$game/NewKOF.x86_64" \
    --log-file "$OUT/export-linux-$label.log"
  cmp "$game/NewKOF.x86_64" "$XDG_DATA_HOME/godot/export_templates/4.7.2.stable.mono/linux_release.x86_64"
  local libs="$game/data_NewKOF_linuxbsd_x86_64"
  sha256sum "$libs"/NewKOF*.dll "$game"/NewKOF.{x86_64,pck}
  mkdir -p "$game/.godot/mono/temp/bin"
  ln -s "$libs" "$game/.godot/mono/temp/bin/Debug"
}
export_linux_pair_member 7 1440a3e4d230e152fd40759dde2d8819952efe34
export_linux_pair_member j ca7513a506986aca1edda8746a1b61bdd8dc55dd
export_linux_pair_member m e5403e2c467091123295a5e95cd3630a95feef82
export_linux_pair_member n 6a4bf2dd4c9eca983178accfcba931f5989da8b9
export_linux_pair_member o 05995bcd5c92921dca1957e2358ce421ab156f00
export_linux_pair_member p 22bc3ab55486ec58e3ecd20e8c36a9c4288fc00d
export_linux_pair_member q ec1ca2ef56ef2b6872966dc82c70e782dfb9fcf6
```

上面的符号链接只供现有采样程序定位并计算程序集摘要，指向导出的真实依赖目录。运行时直接启动导出文件，去掉开发宿主专用的 `--path` 和对应参数，保留其余命令行。首次尝试时临时脚本重新载入了开发宿主环境，未产生开局记录，已终止该次尝试。以下方式直接将包装脚本传给采样程序。在 L7 和预热版的首次导入中都见到原有的 `p_position > length` 提示，两次导出均成功。

```bash
cat > "$OUT/export-host" <<'SH'
#!/usr/bin/env bash
set -euo pipefail
args=()
dir=
while [[ $# -gt 0 ]]; do
  if [[ "$1" = --path ]]; then
    test -z "$dir"
    dir=$2
    shift 2
  else
    args+=("$1")
    shift
  fi
done
test -f "$dir/NewKOF.pck"
cd "$dir"
exec ./NewKOF.x86_64 "${args[@]}"
SH
chmod u+x "$OUT/export-host"
for label in 7 j m n o p q; do
  python3 -B tools/rollback_l8_pair.py "$OUT/export-host" "$OUT/release-$label" \
    "$OUT/real$label" --profile clean
  python3 -B tools/rollback_l8_audit.py "$OUT/real$label" > "$OUT/real$label.json"
done
cmp "$OUT/real7/p1/frames.csv" "$OUT/realj/p1/frames.csv"
cmp "$OUT/real7/p1/frames.csv" "$OUT/realm/p1/frames.csv"
cmp "$OUT/real7/p1/frames.csv" "$OUT/realn/p1/frames.csv"
cmp "$OUT/real7/p1/frames.csv" "$OUT/realo/p1/frames.csv"
cmp "$OUT/real7/p1/frames.csv" "$OUT/realp/p1/frames.csv"
cmp "$OUT/real7/p1/frames.csv" "$OUT/realq/p1/frames.csv"
```

## 无显示 D2 直连首场

基线为 L7，预热版 j 为 `ca7513a5`。后续依次为[交错补发版 m](https://github.com/zziyoo/KOFWingPH/commit/e5403e2c467091123295a5e95cd3630a95feef82)、[扫描补发版 n](https://github.com/zziyoo/KOFWingPH/commit/6a4bf2dd4c9eca983178accfcba931f5989da8b9)和[保留优先刷新机会的 o](https://github.com/zziyoo/KOFWingPH/commit/05995bcd5c92921dca1957e2358ce421ab156f00)。见[前两次补发改动](ROLLBACK_L9_STALL.md)和[停步调序](ROLLBACK_L9_PRIORITY.md)。每版各一场，两个席位都开启跟踪，P2 启用独立见证。七套程序的 Core 和游戏 DLL 的 SHA-256 如下。新临时目录重新编译时摘要可能不同，试验内用相同文件，采样前后复核。

实测 o 的独立程序先在 `40511a7a` 的临时目录替换四个运行时文件后导出。`05995bcd` 提交前后均逐字节核对四个文件，`git diff 40511a7a 05995bcd -- core scripts` 可查看全部运行时改动。调序前后两组[逐包对照](ROLLBACK_L9_PRIORITY.md)与后续重跑的 o 复用这一份导出物。

之后的[推进时补发版 p](https://github.com/zziyoo/KOFWingPH/commit/22bc3ab55486ec58e3ecd20e8c36a9c4288fc00d) 和[排队时取交集的 q](https://github.com/zziyoo/KOFWingPH/commit/ec1ca2ef56ef2b6872966dc82c70e782dfb9fcf6)同样先在独立目录测试，再逐字节核对提交的运行时源文件。p 在 `05995bcd` 后只改了 `DuelChannels.cs`、`FriendLink.cs`、`FriendThrottle.cs` 和 `FriendRoom.Trace.cs`。q 在 p 后只改了 `DuelVerification.cs`。两次临时打包的 PCK SHA-256 依次为 `ab9afa47685fd1c8cd9a17bc63ea639e620a6e154d1b5a7bfce96bf1c1598c05` 和 `fad167f6198c57d2c76da2d289ad167729d1812110e2ce8039e97bdded538c7d`。见[推进中的输入缺口](ROLLBACK_L9_RECOVERY.md)和[排队时的覆盖](ROLLBACK_L9_QUEUED.md)。

| 版本 | NewKOF.BattleCore.dll | NewKOF.dll |
| --- | --- | --- |
| L7 | `d2bf75f346ac731192787b1d8eabd8863b29e7e37bde8ec4f027fbd304a3e1d3` | `55206a9e4ef758cc2b778040462a867dd8a52ca732ed5e46ebba60f1d28d8415` |
| 预热版 | `ee5bf41d95df55b5b893db0886176e729773511909b4bcf0a657693185ae6645` | `269acdbd3a9851018e53047106ebea203d8c477c6d45cf0d180d81852d2354ad` |
| 交错补发版 | `0b5042432f36c494bfc1a7a47cae05ca640c47feaf7f3edbdf27f2e3e298e08e` | `50462a1c835ef21320f6c0fb3e70fcd194efb46edf2d60f0a23fa57ef78eeb44` |
| 扫描补发版 | `32d188b10c6b6bae64a6772e2d79103f2bddb41d097736361d15192ccfe9259f` | `e6028834095ba929a266773bc95d59de452c34b752e2094f079480f54dbcb1fd` |
| o | `9c3ccd4b8d3f5fd6ef4cd5f6959fa531066cd30ab93eeceac770b4fa2cedee01` | `72fd9adb5f131eb2ce2622180f3a10b70041013b244f261d98c2b0b86996273f` |
| p | `f5cf05e079771535444ecef997346f5cf544cf15628a8eddb96c95cac5723c91` | `e594f0f2ac1d0190fa41eb73acfce31b620d91232ba9a2108a951552fc8156f5` |
| q | `1f5c43ff1406cf74af117d1da7b4609918c7aabc04eecb61321ff5df671a51b8` | `d27de16a6f58a49741c3fe36991a02497482d8a55d1c693d5959254f4928fcae` |

每席 2300 帧、114 项事件，逐帧文件与[Linux LF 参考](ROLLBACK_L9.md#九组和十连的确定性)相同。时间单位为 ms。七次都是在各自导出完成后的首场检查，运行时间不同。单场受同机调度影响较大，不能据此比较版本快慢。

| 版本 | 席位 | 首次推进 | 同次 JIT | 更新 P99 | 更新最大 |
| --- | --- | ---: | ---: | ---: | ---: |
| L7 | P1 | 49.995 | 39.803 | 18.683 | 195.586 |
| L7 | P2 | 60.476 | 46.981 | 21.352 | 195.637 |
| 预热版 | P1 | 91.811 | 17.302 | 21.330 | 251.323 |
| 预热版 | P2 | 89.035 | 5.390 | 23.761 | 324.743 |
| 交错补发版 | P1 | 6.506 | 1.427 | 17.746 | 265.283 |
| 交错补发版 | P2 | 8.245 | 0.777 | 21.974 | 189.468 |
| 扫描补发版 | P1 | 18.437 | 2.860 | 13.709 | 155.788 |
| 扫描补发版 | P2 | 16.954 | 2.770 | 11.696 | 164.298 |
| o | P1 | 32.854 | 0.533 | 9.194 | 50.742 |
| o | P2 | 19.255 | 0.684 | 8.693 | 83.636 |
| p | P1 | 5.590 | 2.204 | 11.437 | 86.477 |
| p | P2 | 3.083 | 0.731 | 13.556 | 97.401 |
| q | P1 | 5.059 | 2.655 | 9.074 | 168.819 |
| q | P2 | 3.575 | 1.440 | 9.995 | 235.255 |

这组出现了反例。预热版首次推进的 JIT 减少，但两席的完整更新时间都增加。L7 双端最慢更新的入口相距约 0.078 ms，分别为第一回合 next=1120 和 1119。预热版最慢的两次也重合。P2 在第一回合 next=382 推进三步，用时 324.743 ms，其中确认段 309.427、哈希计算 79.548、见证 85.698、已确认表现 89.042 ms。P1 晚 73.332 ms 进入 next=386 的更新，只推进一步，没有任何确认，Poll 和场景段分别为 52.910、93.171 ms，整个 251.323 ms 更新落在 P2 长更新之内。两席 JIT 和 GC 都记录为零，P2 线程 CPU 为 324.371 ms，P1 为 246.582 ms。

以 P2 此次更新入口为零，P2 的 F382 提交回调在 +67.149 ms 开始，写记录从 +234.415 持续到 +280.309 ms，逻辑文件位置前后均为 10240。P1 的 F382 回调在 −1.15 至 −0.82 ms。两席该帧输入为 8 / 0，无事件，摘要 `191ED1F43649B636`。同一脚本用之前的 L7、预热版优化 Core 各重复离线执行 101 遍，F382 单步最大值为 0.661 / 2.087 ms，哈希最大值为 0.362 / 0.426 ms。重复对照未含在线提交、见证和写日志，不能将现场的整段耗时归给单帧模拟或日志写盘。

交错补发版直连首场中，P1 最慢更新从第一回合 next=323 起，P2 晚 26.566 ms 进入同一位置，两席都推进两步。P1 完整更新为 265.283 ms，主线程 CPU 为 242.582 ms，确认段为 212.343 ms。P2 分别为 189.468、184.328、171.259 ms，见证占 120.909 ms。以 P1 入口为零，P1 的 F323 提交回调在 +151.280 至 +233.929 ms，P2 的 F323 提交在 +27.705 至 +28.168 ms，P2 的 F324 提交在 +28.287 至 +198.781 ms。相同帧的提交没有同时卡住。P1 在这两次提交的记录位置均是 9216。两端没有哈希触线，P2 有六次仅因输入满窗停步，合计 224.039 ms。

扫描补发版两个席位的首次推进都略超过预算。两席没有发生实际停等，但都在第一回合 next=626 的同一次推进上出现最大值。P1 比 P2 晚约 0.232 ms 进入更新，P1 / P2 的线程 CPU 为 118.130 / 161.480 ms，Poll 段为 115.852 / 110.896 ms。两席的 GC 和 JIT 均为零。以 P2 入口为零，双方分别至 +110.807 / +68.492 ms 才记下首条入站消息 Hash625。F626 的提交回调从 +135.996 / +139.532 ms 才开始。大部分时间已花在同帧确认之前。

q 首场的两席也在相邻帧同一时间段出现长更新。以 P2 在 R1 next=70 的入口为零，P1 提早约 2.32 ms 进入 next=69。P1 / P2 完整更新 168.819 / 235.255 ms，主线程 CPU 151.255 / 196.138 ms，JIT 2.370 / 9.897 ms，两席 GC 都为零。P1 的 F69 确认回调在 +61.013 至 +144.711 ms，当中的记录操作用时约 8.213 ms。P2 的 F70 回调在 +141.678 至 +170.785 ms，记录操作约 0.287 ms。两帧都没有事件，双方输入都是零。相应的另一席 F69 / F70 回调只有 0.481 / 1.572 ms。两席该段逻辑文件位置均为 1024，直到 F71 才到 2048。两端同时变慢，但本次最长更新与同帧同时写记录不符。

## 定点复跑

以下令 `a` 为 L7，`b` 为候选版，`c` 为只在中继拦截副本、双端仍用相同候选文件的负对照。默认跑 q，设 `L9_TARGET=n` 可复核扫描补发版。每次启动两端与独立中继，首回合测试只干预 P1 发往 P2 的 Hash F2，第 5 回合保留 L7 的 jitter 中继。每项都要求同一配置、逐帧字节相同、两种对照实际达到 128 帧保护线，以及候选版在原件到达前靠请求和副本核对至少 16 帧并实际完成 F130。原件最终仍须按序全部核对。若某次对照没有实际触线，应保留该记录，不能作为重现成功。

```bash
set -euo pipefail
L9_TARGET=${L9_TARGET:-q}
CONTROL="$OUT/control-$L9_TARGET"
mkdir "$CONTROL"
function native_control {
  local phase="$1" order="$2" version tree
  shift 2
  local flags=()
  for ((i=0;i<3;i++)); do
    version=${order:i:1}
    tree="$OUT/release-$L9_TARGET"
    flags=()
    if [[ "$version" = a ]]; then tree="$OUT/release-7"; fi
    if [[ "$version" = c ]]; then flags+=(--drop-copies); fi
    python3 -B tools/rollback_l8_pair.py "$OUT/export-host" "$tree" \
      "$CONTROL/$version-$phase" "$@" "${flags[@]}"
  done
  python3 -B tools/rollback_l8_audit.py "$CONTROL/b-$phase" --baseline "$CONTROL/a-$phase" \
    --without-copies "$CONTROL/c-$phase" --require-thread-cpu --require-waits > "$CONTROL/control-$phase.json"
  python3 -B - "$CONTROL/control-$phase.json" <<'PY'
import json, sys
case = json.load(open(sys.argv[1]))
assert case['recoveryVerified'] and case['baselineBytesMatched']
for result in (case['baseline'], case, case['negativeControl']):
    seat = result['seats']['p2']
    assert all(not s['debug'] for s in result['seats'].values())
    print(result['run'], seat['targetFromOriginalTx'], seat['hashGuards'])
    if seat['waits'] is not None:
        print([w for w in seat['waits'] if w['mask'] & 2])
PY
}
native_control r1a abc
native_control r1b cba
native_control r5m3 abc --matches 3 --hold-ms 2225 --background-jitter --round 5
native_control r5m10 cba --matches 10 --hold-ms 2225 --background-jitter --round 5
native_control r5m10b abc --matches 10 --hold-ms 2225 --background-jitter --round 5
```

计时均为 ms。首请求、首副本和原件均从 P1 首次提交 F2 算起。入口跨度为 P2 从首次到末次以校验受限状态进入更新的轮询结束时间差。纯哈希等待指在本次轮询后仍因单一哈希原因无法推进的实测 TrackWait。L7 没有细分后的等待字段，保留空缺。

`到达前 next` 是 P2 最后一次在原件解码前完成推进后的下一帧。`F130 领先` 是解码时间减去 F130 推进结束时间。正值才表示副本确实帮助 P2 越过了原件所能允许的位置。用 `wire.csv` 中的 RX Hash 与 `advances.csv` 同一回合的 F130 的 `end` 直接做差。表内按实际启动顺序列出。未通过三方条件时命令会退出非零，可保留目录，分别执行 `rollback_l8_audit.py` 查看各自完整时间线。若要继续后面的试验，单独启动还未运行的各组。

## 排除一次没有触线的十连

先用 `L9_TARGET=m` 做前四组。两次首回合、一次三连都通过。十连起初只检查了三方逐帧相同、提前核对和有无触线，发现更早的输入等待后，补查实际推进位置，排除这个例子。以下包括全部 12 对进程、207000 次帧确认和 10260 项事件。

| 组 | 版本 | 首请求 | 首副本 | 原件 | 提前核对 | 拦截副本 | 触线入口 | 入口跨度 | 纯哈希等待 | 到达前 next | F130 领先 |
| --- | --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| r1a | L7 | — | — | 2276.836 | 0 | 0 | 14 | 214.680 | — | 130 | -6.948 |
| r1a | 交错补发版 | 249.633 | 265.257 | 2280.756 | 128 | 0 | 0 | 0 | 0 | 138 | 131.493 |
| r1a | 交错补发版丢副本 | 284.202 | — | 2279.841 | 0 | 288 | 8 | 117.367 | 117.365 | 130 | -6.399 |
| r1b | 交错补发版丢副本 | 238.876 | — | 2277.682 | 0 | 272 | 3 | 33.602 | 33.601 | 130 | -5.577 |
| r1b | 交错补发版 | 265.647 | 299.869 | 2325.811 | 106 | 0 | 0 | 0 | 0 | 138 | 154.215 |
| r1b | L7 | — | — | 2278.914 | 0 | 0 | 11 | 162.766 | — | 130 | -9.778 |
| r5m3 | L7 | — | — | 2275.651 | 0 | 0 | 13 | 200.297 | — | 130 | -1.028 |
| r5m3 | 交错补发版 | 266.659 | 398.668 | 2315.076 | 128 | 0 | 0 | 0 | 0 | 146 | 265.818 |
| r5m3 | 交错补发版丢副本 | 236.219 | — | 2287.316 | 0 | 468 | 13 | 201.798 | 201.793 | 130 | -0.861 |
| r5m10 | 交错补发版丢副本 | 262.135 | — | 2294.900 | 0 | 592 | 13 | 201.349 | 201.345 | 130 | -2.556 |
| r5m10 | 交错补发版 | 710.095 | 803.139 | 2250.122 | 96 | 0 | 0 | 0 | 0 | 114 | -266.899 |
| r5m10 | L7 | — | — | 2259.354 | 0 | 0 | 9 | 134.134 | — | 130 | -1.540 |

在 r5m10 中，允许副本的一组提前核对了 96 帧。P2 在第 5 回合 next=21 和 22 因输入不足各停了 206.809、55.375 ms，合计 262.184 ms。P2 收到原件时尚在 next=114，F130 在原件之后 266.899 ms 才完成。“没有哈希等待”在这里不能证明副本挽回了时间。

排查第一个缺口，以 P1 首次提交 F13 输入为零。P1 在 −244.245 ms 开始从 next=11 到 12 的更新，耗时 254.342 ms，GC 累计暂停时间增加 222.335 ms，线程 CPU 为 244.022 ms。在 +13.622 ms 开始下一次更新，追赶到 next=18，耗时 242.544 ms，线程 CPU 约 242.522 ms，GC 和 JIT 增量均为零。P2 分别在约 +159 和 +310 ms 收到 F13 和 F14。这条时间线同时有发送慢、接收更新慢和 GC 记录，无法都归因于网络。

同一组三方里的 **L7** 在第 11 回合还出现一次未施加定点干预的触线。P1 提交 F536 可靠摘要 `1039FC79F22143C1` 后 2105.694 ms，P2 才解码。P2 在 next=664、verified=535 两次以触线状态进入更新，首次 confirmed=662，下一次 663，轮询结束时间相距 15.328 ms。随后 F536 到 F661 共 126 条原件在约 0.320 ms 内依次进入应用。该回合仍经过 jitter 中继，只有第 5 回合 F2 被主动暂扣。当时未记录逐份数据报，不能仅凭应用时间倒推 F536 的实际丢失次数。

## 扫描补发版定点结果

按上面的顺序跑五组。**两组首回合、两组十连共四组通过严格对照。** 三连的负对照没有触线，保留记录并排除。15 对进程都成功封局，两席共 345000 份帧确认、17100 项事件，同长度的文件在所有版本和席位间逐字节相同。单场和十连的摘要见[确定性表](ROLLBACK_L9.md#九组和十连的确定性)，三连 LF 摘要为 `132c55f5af69554ed06c651ffee782dd8ae1805d1af3f9d5220f46a1d655431a`。

| 组 | 版本 | 首请求 | 首副本 | 原件 | 提前核对 | 拦截副本 | 触线入口 | 入口跨度 | 纯哈希等待 | 到达前 next | F130 领先 |
| --- | --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| r1a | L7 | — | — | 2273.043 | 0 | 0 | 11 | 169.415 | — | 130 | -3.289 |
| r1a | 扫描补发版 | 245.821 | 259.604 | 2279.653 | 124 | 0 | 0 | 0 | 0 | 145 | 235.608 |
| r1a | 扫描补发版丢副本 | 275.198 | — | 2283.366 | 0 | 304 | 9 | 132.248 | 132.245 | 130 | -4.121 |
| r1b | 扫描补发版丢副本 | 278.253 | — | 2269.160 | 0 | 272 | 8 | 118.522 | 118.521 | 130 | -2.952 |
| r1b | 扫描补发版 | 289.564 | 305.099 | 2281.499 | 128 | 0 | 0 | 0 | 0 | 136 | 100.471 |
| r1b | L7 | — | — | 2271.181 | 0 | 0 | 11 | 168.858 | — | 130 | -2.370 |
| r5m3 | L7 | — | — | 2268.566 | 0 | 0 | 11 | 167.737 | — | 130 | -11.201 |
| r5m3 | 扫描补发版 | 281.811 | 360.248 | 2277.314 | 128 | 0 | 0 | 0 | 0 | 140 | 166.682 |
| r5m3 | 扫描补发版丢副本 | 271.017 | — | 2293.339 | 0 | 430 | 0 | 0 | 0 | 126 | -66.975 |
| r5m10 | 扫描补发版丢副本 | 208.587 | — | 2290.422 | 0 | 498 | 13 | 200.984 | 200.980 | 130 | -17.422 |
| r5m10 | 扫描补发版 | 244.283 | 342.060 | 2293.157 | 112 | 0 | 0 | 0 | 0 | 141 | 184.287 |
| r5m10 | L7 | — | — | 2301.361 | 0 | 0 | 13 | 201.404 | — | 130 | -16.172 |
| r5m10b | L7 | — | — | 2298.502 | 0 | 0 | 12 | 185.667 | — | 130 | -3.372 |
| r5m10b | 扫描补发版 | 337.014 | 352.873 | 2270.115 | 115 | 0 | 0 | 0 | 0 | 137 | 115.536 |
| r5m10b | 扫描补发版丢副本 | 256.153 | — | 2309.778 | 0 | 485 | 13 | 199.619 | 199.612 | 130 | -17.833 |

- 两组十连按相反顺序运行。L7 在 next=130、confirmed=129、verified=1 触线，轮询跨度为 201.404 和 185.667 ms。扫描补发版在两次原件到达前都完成了 F130，轮询前后均未触线。拦截目标回合的副本后，纯哈希等待回到 200.980 和 199.612 ms。
- 按[必要副本检查](ROLLBACK_L9_RETRY.md)回溯每次推进。在 r5m10 中，P2 完成 F130–140 前已分别收到 F2–12 的副本，相应原件直到每步完成后 17.924 至 184.287 ms 才收到。r5m10b 的 F130–136 也各需要一条副本。四组通过的试验合计找到 39 次这样的推进，两个对照都是零。这里没有把提前核对的 112 或 115 帧全部算成挽回的步数。
- r5m3 允许副本的一轮有 10 次这样的推进。丢副本的一轮 P2 在 next=45、47、66、67、73、80 六次因输入满窗停步，合计 262.078 ms。收到原件时 next=126，根本没有触线机会。三方条件失败。
- 只看两场十连的 P2，扫描补发版仍有最长 133.767 和 166.446 ms 的其他等待。各次运行的抖动、流量与调度不同，不能将三方的房间总时间直接相减作为收益。
- r5m10 的 L7 还有一次**非定点**触线。第 15 回合 F139 和 F140 的单向应用时长相差很大，分别为 39.186 和 2222.513 ms。P2 在 next=268、confirmed=267、verified=139 时被挡住，7 个入口的轮询跨度为 101.358 ms。F140–266 在 0.922 ms 内被解码。该回合有正常 jitter 中继。下面另以[逐份记录的真实重传](ROLLBACK_L9_RETRY.md)检验这类有序积压。

## 扫描补发版的 19 个边界场次

这批都用上一节的扫描补发版独立 Release。每项单场、每场两回合。双端共 **87400 份确认、4332 项事件**，19 场全部封局。每席文件逐字节等于直连首场。以下时间单位为 ms。需要验证重现时，使用实际门槛、轮询和回包记录，不要求时间与表中数值完全相同。

```bash
L9_TARGET=${L9_TARGET:-q}
export EDGE="$OUT/edge-$L9_TARGET"
mkdir "$EDGE"
function edge_case {
  local label=$1 dir="$EDGE/$1"
  local launch=()
  shift
  if [[ "$label" == key ]]; then
    launch=(env LIBGL_ALWAYS_SOFTWARE=1 LP_NUM_THREADS=1 xvfb-run -a -s '-screen 0 800x600x24 -nolisten tcp')
  fi
  "${launch[@]}" python3 -B tools/rollback_l8_pair.py "$OUT/export-host" "$OUT/release-$L9_TARGET" "$dir" "$@"
  python3 -B tools/rollback_l8_audit.py "$dir" --require-thread-cpu --require-waits > "$dir.json"
  cmp "$dir/p1/frames.csv" "$OUT/real7/p1/frames.csv"
}
edge_case once --profile once
edge_case late --hold-ms 3200 --requests-after 131
edge_case d8 --delay 8 --hold-ms 3200 --requests-after 137
edge_case part --hold-ms 4500 --partial-reply 200
edge_case suffix --hold-ms 5000 --partial-reply 244
for k in 1 2; do edge_case "dual$k" --hold-ms 5500 --to both; done
edge_case longer --hold-ms 4500
edge_case end --hold-ms 950 --frame 1134 --to both
edge_case bilateral --hold-ms 2225 --delay-ms 40 --to both
for k in 1 2 3; do edge_case "burst$k" --profile burst; done
edge_case reliable --profile clean --transport reliable --no-witness
edge_case battle --profile jitter --no-witness
edge_case key --profile jitter --key-probe --delay 4 --virtual-display
for k in step jitter loss; do edge_case "$k" --profile "$k" --record-enet; done
PYTHONPATH=tools python3 -B - "$EDGE" <<'PY'
import json, sys
from pathlib import Path
from rollback_l9_backlog import drained
root = Path(sys.argv[1])
for run in ('dual1','dual2'):
    for seat,r in json.loads((root/(run+'.json')).read_text())['seats'].items():
        print(run,seat,drained(root/run/seat,r))
PY
```

### 回包范围与批量排空

| 试验 | 目标 | 目标首副本 | 目标原件 | 提前核对 | 必要步数 | 单一校验等待及位置 |
| --- | --- | ---: | ---: | ---: | ---: | --- |
| once | R1 F2 只丢首发 | 259.332 | 1108.721 | 60 | 0 | 无 |
| late | D2，在 F131 后放行请求 | 2176.181 | 3207.952 | 128 | 61 | F130，35.676 |
| d8 | D8，在 F137 后放行请求 | 2358.798 | 3208.877 | 128 | 50 | F130，201.069 |
| part | F200 后恢复完整回复 | 269.284 | 4501.722 | 128 | 128 | F258，268.899 |
| suffix | F244 后恢复完整回复 | 324.959 | 5009.068 | 128 | 128 | F243，66.069 和 F258，683.314 |
| longer | 单向暂扣 4500 ms | 280.490 | 4514.790 | 128 | 128 | F258，282.618 |
| bilateral，P1 | 双向暂扣，加单程 40 ms | 344.188 | 2276.969 | 128 | 10 | 无 |
| bilateral，P2 | 同上 | 343.682 | 2276.352 | 128 | 10 | 无 |

- late 与 d8 中，P1 发送 F131、F137 后才收到从 F2 开始的请求。两者分别在 +2167.456、+2346.346 收到，F2 仍在发送环内。延迟档只用于验证环的覆盖范围。默认仍是 D2。
- part 在 +3304.216 恢复回复后，P2 在 +3336.647 收到 F115。suffix 在 +4046.977 恢复时，P1 只剩 F115–244。+4062.647 收到从 F114 开始的重试，实际只回 F115–129，P2 在 +4091.393 收到 F115。没有用复用槽替代 F114，也没有越过末尾。见[旧版与当前逻辑的隔离对照](ROLLBACK_L9_RUN.md#重现停等和延后请求)。
- 两次 dual 中双方都填满 128 个收据，在 next=258、verified=129 等待。每个席位都在四次轮询中分别接收 64 条可靠 Hash，同时收到 128 条可靠输入补发。包括其它消息，单次最多 128 条，未触发 256 事件硬限制。首末入口间隔 47.090–51.685。16 次更新中最大值 26.560，有一次超出 60 Hz 预算。没有以放宽硬限制换取排空。
- end 在**首回合最后 16 帧**同时暂扣两个方向的 F1134。两席均提前核对完整 16 帧。P1、P2 收到 F1149 副本后分别再等 667.538、701.154 才发出 Seal。对最后一条可靠 Hash，两个时间差分别为 1.116、1.142。两边都确实先核对全部原件再封局。

### 输入修复与通道

三次 burst 都重放了 L7 原先的 F769 整报突发丢失。覆盖该帧的前四包均被丢弃，P1 首次恢复均由末尾为 F772 的冗余包完成，分别耗时 207.277、200.207 和 207.611。额外验证两端不启用独立见证的纯可靠直连和冗余 jitter，均封局且匹配。纯可靠模式两端均无 InputBundle 和 HashCopy。

单独的 X11 D4 键盘事件测试，P1 和 P2 各 66、20 个输入变化均按延迟对应到正确的确认输入。能配到画面动作的分别为 40、10 个。事件进入引擎到 PostDraw 的中位附近值按最近秩分别为 100.510、88.326，最大 152.861、304.690。其余 26、10 个没有匹配动作，不能作为零延迟参与。这里只覆盖注入引擎后的路径，不含实体键盘、手柄和显示器。

逐包记录以中继收到为界，位于中继执行丢失之前。六席的 ENet 节流模型检查均通过。下表依次是应用提交数、中继观察到的数，均按命令计。模型和原设置对照见[开发宿主诊断](ROLLBACK_L9_DIAGNOSTICS.md)。

| 条件 | 席 | InputBundle | HashRequest | HashCopy | 节流最低值 | 零值更新 |
| --- | --- | ---: | ---: | ---: | ---: | ---: |
| step | P1 | 3264 / 3257 | 0 / 0 | 0 / 0 | 22 | 0 |
| step | P2 | 3289 / 3280 | 0 / 0 | 0 / 0 | 19 | 0 |
| jitter | P1 | 3559 / 3546 | 33 / 32 | 352 / 352 | 21 | 0 |
| jitter | P2 | 3696 / 3684 | 25 / 23 | 496 / 493 | 26 | 0 |
| loss | P1 | 2383 / 2375 | 0 / 0 | 0 / 0 | 26 | 0 |
| loss | P2 | 3023 / 3016 | 0 / 0 | 0 / 0 | 27 | 0 |

## 反例和形态组合

`6a4bf2dd` 的独立程序与 L7 直接对连时，两席在第一帧前都以 `Incompatible wire version.` 退出。使用同版连接，将 P2 发出的 R1 F48 摘要从 `6D9614BAB5FBB2AA` 改成 `6D9614BAB5FBB2AB`，中继暂扣原件。P1 首次收到此帧的错误副本时报告 F48 首差。两次均没有 Seal 或成功报告。按[故障步骤](ROLLBACK_L9_RUN.md#负例与审计自检)再对已完成记录做 31 项反例，三方对照 4 项、一般时序和内容 10 项、节流 5 项、交错恢复和倒序扫描各 6 项，全部被拒绝。

两张地图、P1 三种形态、P2 三种形态交叉。与 L7 各起 18 对新进程，每组 clean，P2 独立见证。每个程序的 18 个 manifest 摘要互不重复，逐组核对两席和两版。合计每版每席 43212 帧、2136 个事件，均与开发宿主一致。L7 在两席共发生 267 次回滚，补发版为 240 次。回滚次数随调度变化。按地图、P1、P2 顺序串接 18 份逐帧文件，SHA-256 为 `fa16b47359fcc2f6b2ba5fa4ba8f9d712bcdb14bb2a49fcbf32396f1940948f6`。

采用[形态与场地脚本](ROLLBACK_L9_RUN.md#检查不同形态与场地)，宿主改用 `$OUT/export-host`，两处程序目录分别改为 `release-7` 和 `release-n`，另用空目录保存这组实验。首发版本随地图、P1、P2 三个编号之和的奇偶切换。最后加独立程序检查。

```bash
python3 -B tools/rollback_l9_forms.py "$OUT/roster" "$OUT/release-7" "$OUT/release-n" --release
```

## 多版本独立重算

将 [RollbackHistory](ROLLBACK_L9_RUN.md#用不同的战斗内核独立重算) 的内核依次换成实际游戏目录的 DLL，逐一比对正在使用的文件。每个目录先检查双方 `frames.csv` 相同，再从初始状态按帧重算输入、状态摘要和事件。逐目录比较场次、回合、帧数、事件数、整份记录 SHA-256。重算的脚本统一使用公开配置。只允许内核 DLL 自身的 SHA-256 不同。

下表共 229 个目录，357 场，每席 821100 帧、40698 项事件全部相同。main 包含两套配对矩阵、十连、五组三方定点和三份直连。edges 为 19 场边界，station 为交错补发对照，affinity 为单独调度范围对照。这四批均由 7、j、n 重算。sweep 为 12 对 F886，由 7、m、n 重算。这里的数字包含前文的运行，未另算为新增独立样本。18 种形态与场地组合单列，不纳入固定脚本总量。

| 对照 | 目录 | 场次 | 每席帧 | 每席事件 |
| --- | ---: | ---: | ---: | ---: |
| main | 58 | 154 | 354200 | 17556 |
| edges | 19 | 19 | 43700 | 2166 |
| station | 64 | 96 | 220800 | 10944 |
| affinity | 64 | 64 | 147200 | 7296 |
| sweep | 24 | 24 | 55200 | 2736 |

对直连的 n 再做[逐步计时](ROLLBACK_L9_RUN.md#反复执行同一输入的每一步)。按 7、j、n 顺序分别新启进程，使用各自导出内核，各做 101 遍。每遍对齐 2300 帧，首遍保留校验但不列入分位。每行 230000 步。合计只相加同一帧的 Step 和哈希，单位 ms。末五列为第一回合选定位置在 100 遍中的最大合计。

| 内核 | Step P99 | 哈希 P99 | 合计 P50 | P95 | P99 | P99.9 | 最大 | 超预算 | F323 | F324 | F382 | F626 | F973 |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| 7 | 0.5116 | 0.1255 | 0.0303 | 0.1418 | 0.7345 | 2.9277 | 64.8254 | 4 | 1.6990 | 0.4669 | 0.7779 | 3.3440 | 0.9396 |
| j | 0.7760 | 0.2744 | 0.0307 | 0.2573 | 0.9853 | 2.9758 | 61.2148 | 8 | 1.5596 | 1.2969 | 0.4006 | 0.2844 | 0.5153 |
| n | 0.3857 | 0.1216 | 0.0298 | 0.1436 | 0.5227 | 2.0467 | 19.9584 | 1 | 0.8756 | 1.1790 | 0.5547 | 2.6481 | 0.3120 |

[独立计算对照](ROLLBACK_L9_CLOCK.md#两个反差明显的时间段)的 F973 在一次在线更新中有 168 ms 落在见证等确认工作上。各版本离线执行该帧和计算摘要合计都小于 1 ms。离线复算排除了网络、双端见证和画面，不能用来推算整次在线更新的速度。三版的模拟代码相同，按固定顺序顺次运行的时间差也不构成内核提速的证据。
