# L9 终局哈希补核验

唯一父提交 `fd3d6caff745f0317c06b96378994d35b3fd6b38`。范围限于冗余通道的一局已确认终态。wire 3、快照 2、D2/W8、60 Hz、逐帧哈希、128 帧保护、超时和可靠封局条件保持原值。只改 [DuelVerification](../core/BattleCore/Netplay/DuelVerification.cs) 和 [DuelChannels](../core/BattleCore/Netplay/DuelChannels.cs) 两个运行文件。房间、角色、输入、战斗、录像、协议编码及正式包均未改动。

## 缺口和边界

[上次零附加延迟样本](ROLLBACK_L8_TAIL.md)里，第一局双方的可靠 F1134 各被暂扣 950 ms。请求方在确认 F1149 时已有 16 帧缺口。发送方此时只提交到 F1148，所以只能回复 15 份。等到 F1149 已产生，接收方还差 1 帧，达不到再次请求 16 帧的阈值。原件后来按顺序到达，父版也能正常封局。40 ms 双向附加延迟改变了这次竞态的时间顺序。仅暂扣单向 F1149 还暴露了另一处限制，先发 Seal 的一方停止了所有核验答复。

- 原有满批请求仍按 16 帧、至少间隔 100 ms 运行。只对已确认终局、本地连续发完对应哈希、会话无错误且还缺 1 至 15 帧的情况开放短批。预测 KO 不触发。首次直接遇到短缺口先等 100 ms。已经在满批中请求过的缺口复用原冷却时间。
- 从首个尚未连续核验的帧开始，只登记到已确认末帧。每局最多 1 次短批加 2 次重试，间隔至少 100 ms。原件或匹配副本补齐立即停止。尚未生成的帧不会排队等生成，发送方只读已发送哈希的保留槽。未收到答复时由请求方在限额内再试。若原件或副本迟到，仍按既有接收逻辑比较值。
- 不得覆盖任何未核销原件的 128 槽账本。连续核验位置可以由副本推进，可靠位置只能由有序原件推进。副本与本地不同、重复副本相互矛盾或原件与副本不符都失败。房间原有 `TrySeal` 继续要求终局已确认且 `ConfirmedFrame == VerifiedFrame == ReliableHashFrame`。
- 本方已发 Seal、仍在等对方 Seal 时，只在同一轮、上述三者相等且本地末帧已发、无会话错误时答复最后 16 帧以内的请求。沿用答复冷却，每局这一阶段最多 3 个批次，不恢复任何输入、确认、重演或主动请求。收到本轮对方 Seal 即关闭，哪怕同一回调随后切局。新 Open 重建账本。更早的缺口、超出预算、旧端不答或副本丢失时仍等原件，原有超时仍适用。

## 复现和隔离

Linux x64 云端，Godot 4.7.2 Mono Debug 无头双进程，Dummy 音频，.NET SDK 8.0.428。沿用公开 Terry 默认双席、默认场地、无 manifest 回退（受身 28、缓存 11），P2 开独立无预测见证。仅使用原有 `127.0.0.1` 演示和临时端口，没有真实玩家数据。

用例见 [DuelTerminalTests](../tests/BattleCore.Tests/DuelTerminalTests.cs)。先在父版 Release Core 上运行首批 10 项，其中 9 项失败，进行中、预测终局和及时原件的负例保持通过。随后补上槽位回绕、换局和 Seal 跨轮询冷却边界。用模拟毫秒时钟、实际 RollbackSession 和消息编解码核对 99/100 及 199/200 ms、末帧尚未生成、多次重复和逆序到达、矛盾副本、错误原件和单次结算。第 129 帧必须等第 1 份可靠收据释放槽位才可申请副本。

受控时序使用临时工程。无探针的父版零附加延迟这次恰好双席都收到 16 份，故另取同源独立目录应用 [late.diff](../tools/RollbackTerminal/late.diff)，只在指定演示席的 R1 F1149 前等待实际发出 F1148 副本，期间照常轮询、核验和刷新。该演示程序集在父版和候选间逐字节相同。反向加强组额外应用 [retry.diff](../tools/RollbackTerminal/retry.diff)，一直等到第一次 F1149 请求已经进入 Poll，再生成末帧，且两席各自把实际解码的末帧副本再交付一次。重复交付发生在接收端，不增加网络包。两份补丁只用于隔离目录，不编进常规项目。

## 双进程实证

使用了[离线门禁](../tools/rollback_l9_terminal.py)，以下均为 R1。表中以对应接收席的首个目标请求为 0，单位为毫秒，来自同一席 `wire.csv` 的 `localUs`。950 ms 从中继首次观察到指定原件开始计算，早于请求时间。Seal 指本席发出，不与另一席的本地时钟相减。

| 条件 | 接收席 | F1149 请求 | 收副本 | 收原件 | Seal |
| --- | --- | ---: | ---: | ---: | ---: |
| P2 先答完 F1148，再提交 F1149 | P1 | 110.494 | 143.640 | 711.876 | 712.396 |
| P1 收到首个末帧请求后才提交 F1149 | P2 | 102.430、218.212 | 234.536 | 667.981 | 668.770 |
| 仅向 P1 暂扣 F1149 | P1 | 0 | 16.467 | 869.558 | 871.468 |
| 仅向 P2 暂扣 F1149 | P2 | 0 | 16.668 | 836.607 | 838.046 |

- 父版 P2 延后组，P2 记录序号 5556 收到 F1134 请求，5572 发 F1148 副本，5575 才发 F1149 原件。P1 只提前收到 15 份，没有末帧请求，5662 收到 F1149 原件，5663 才封局。反向隔离组 P1 为 4759、4775、4777，P2 同样只提前收到 15 份。两次旧目录交给新行为断言都被拒绝。另一次父版反向试验中 P2 在第一批到达前已重发原满批请求，收到了 31 份副本，去重后覆盖 16 帧。这一场单独保留，不用作单帧缺口证据。
- 候选 P2 延后时，P1 先收到 15 份，再单独补到 F1149。反向加强组 P1 序号 5574 收到首次末帧请求时尚不能答复，5577 产生原件，5599 收到重试，5600 才发副本。两席各有一次末帧副本的本地重复交付。两组均为两席各提前核验 16 帧。另一次候选反向试验中 P2 发出两次 F1134 满批请求，再从 F1137 和 F1143 申请剩余部分，最终也提前核验 16 帧。普通工程的双向 F1134 暂扣，父版与候选在本次 0 和 40 ms 附加延迟下均各提前核验 16 帧。
- 单方向组中，先封的一席都在自身 Seal 以后才收到请求并回复。P2 端序号为 4780 发 Seal、4785 收请求、4787 发副本、4815 收对方 Seal。镜像 P1 端为 5019、5026、5028、5053。阻断双方末帧副本时，各有 3 次请求、3 份被拦截、0 份入站。实测两席请求间隔分别为 115.850 / 100.092 和 101.167 / 116.400 ms。其后都等到原件才封局。
- 父版与候选的既有 F48 错误副本对照均报 `6D9614BAB5FBB2AA` 对 `6D9614BAB5FBB2AB`。候选另在 P2 延后组把演示发出的末帧摘要改动一位。P1 序号 4892 补请求，4897 只收到通道 1 的错误副本，在收到可靠末帧前报 `Desync at frame 1149: local 2480D3AF64D7B6C7, peer 2480D3AF64D7B6C6.` 三场均无目标 ACK、无 Seal、无成功报告，主机和来宾各自然退出 2。

## 回归和限制

- Release 相关集 1,039/1,039 通过。按原报告名称和出现次数逐项核对，完整覆盖先前 1,026 项，新增 13 项。沿用既有筛选，缺生成配置的 `Stage33Mode2WaveTests` 未纳入，不主张全 Core 通过。独立 TRX 对比回滚矩阵 104,824 次检查、5,184 个事件、3,762 批、11,968 个重演步及每局摘要完全一致，另外核对 14 个命中组及飞行道具用例。
- 在来宾加已有的 `--net-fault=duplicate`，主机序号 6314、6315 实际连续收到相同 R1 F1149 输入包。所有带音效探针的成功组每场每席按确认事件逐项对齐 28 次命中、6 次防御和 2 次 KO，未重复结算。这里核对的是音效节点创建顺序。
- 运行 Core SHA-256 为父版 `441e2a2630f2c3213f272d51bccf617360609f58c57301bd120dc13a6ec73bd1`，候选 `d5feef9b0a145b1c180a2a46575eb5d46df9a6e70f2b265a36ac9a4aec72fcca`。前后对照的 late 演示程序集 SHA-256 同为 `ad19557edaf1bc492d029b46544c266dfdd210935bdf4073290b716cd01d0f00`。附加 retry 的演示程序集为 `6f967cdab78f6085d3bd829e062a96252c728d5d7ac1f5db04a1798968a1756c`，Core 与候选完全相同。
- 直连两局两席都没有核验请求或副本。R1 单向暂扣 F2 可靠原件 2,265 ms 时，候选 P2 在原始发送后 286.3697 ms 请求，296.8418 ms 收到副本，2,267.4382 ms 收到可靠原件，提前核验 125 帧，未卡在保护线。对应阻断组拦截 272 份副本，P2 在下一帧 F130、已确认 F129、已核验 F1 进入 128 帧保护，14 条更新记录跨 221.2668 ms，恢复后正常完成。
- 本次父版 5 场、候选 12 场完整对局和保留的 5 场历史目录，双席 `frames.csv` 全部逐字节相同，SHA-256 为 `568d9816fd3171aa55f3bebc9b0e69cd51d9968c1b74502a3a91050821806d26`。每席 2,300 帧、114 个事件，两局分别在 F1149 各产生一次 Knockout 和 RoundEnded，末帧哈希 `2480D3AF64D7B6C7`、`94CEDB0CF3978D16`。其中 14 场本次完整对局启用了音效探针。
- L7 Linux 证据路径版、原 L8、父版、候选的独立 RollbackHistory 各核对上述 22 场，事先将工具与房间加载的 Core 逐字节比较。保留目录含 L7 basecontrol、L8 repeathold 和上一轮两场零附加延迟及一场 40 ms 对照。总计 88 次，202,400 帧，10,032 个事件，全量一致。仅证明此公开脚本的无段历史，L7 用于离线对照。既有 L8 三方 F2 门禁也通过。
- **16.67 ms 硬预算未过。** 即使单独运行的候选 P2 延后组，也有 31 / 4,680 次完整更新超出预算，最大 66.4828 ms。若干其他功能组与编译、测试或另一对进程有重叠，未开展空闲筛选或性能调优。没有检验 Windows 导出、实体屏幕、音响、真实局域网、公网或异版本在线互联。没有修改防火墙、固定对外端口或联网默认值。仅保留汇总，原始日志和对局文件不入库。

## 复测

使用仓库外全新的绝对路径 `OUT`、已导入公开项目的父版副本 `BASE`、当前检出 `NEW`、Godot 绝对路径 `GD`。导出新鲜隔离副本 `OLDLATE`、`NEWLATE` 和 `RETRY`，前者出自父版，后两者出自候选。使用隔离 HOME 与 XDG 目录，不使用私人配置。仅在临时目录应用夹具。下列为 Bash，运行前指定并导出这些变量及空闲的本机临时端口 `PORT`，其下一端口也须空闲。

```bash
set -eu
cd "$NEW"
export NEWKOF_ROLLBACK_TRACE=1
dotnet test tests/BattleCore.Tests -c Release --filter 'FullyQualifiedName~.DuelTerminalTests.'
for d in "$OLDLATE" "$NEWLATE" "$RETRY"; do
    git -C "$d" apply "$NEW/tools/RollbackTerminal/late.diff"
done
git -C "$RETRY" apply "$NEW/tools/RollbackTerminal/retry.diff"
for d in "$BASE" "$NEW" "$OLDLATE" "$NEWLATE" "$RETRY"; do
    (cd "$d" && dotnet build NewKOF.csproj -c Debug)
done
```

实测为隔离编译差异，给已编译的同一个 late 演示分别配上父版和候选各自的 Core。执行下列脚本前在 `OUT` 下准备仅供本机演示的临时启动器 `peer` 并加执行权限。它只给来宾添加既有故障选项。错误场由主机包装层短暂等待来宾自然退出，避免测试器提前终止另一个进程。

```bash
#!/bin/bash
set -eu
[[ " $* " = *" --net-ip=127.0.0.1 "* && " $* " = *" --net-auto "* ]]
role=host
if [[ " $* " = *" --net-role=join "* ]]; then
    role=join
    case "${EXTRA:-}" in
        hash|duplicate) set -- "$@" "--net-fault=$EXTRA" ;;
    esac
fi
code=0
"$GD" "$@" || code=$?
echo "$code" > "$RUN/$role.exit"
if [[ "$role" = host && $code -ne 0 ]]; then
    for n in {1..350}; do
        test ! -e "$RUN/join.exit" || break
        sleep 0.1
    done
fi
exit "$code"
```

每场使用新目录，以下按顺序运行。真实进程即使无附加延迟也会有调度和交付差异。若额外的完整请求、丢失的部分副本或迟到的整批答复掩盖目标顺序，脚本会拒绝把该样本当作单帧缺口的证据。

```bash
pair() {
    export RUN="$OUT/$1"
    local project=$2
    shift 2
    python3 -B tools/rollback_l8_pair.py "$OUT/peer" "$project" "$RUN" --port "$PORT" "$@"
}
end=(--to both --frame 1134 --hold-ms 950 --sound-probe)
last=(--frame 1149 --hold-ms 950 --sound-probe)
pair old0 "$BASE" "${end[@]}"
pair old40 "$BASE" "${end[@]}" --delay-ms 40
EXTRA=hash pair bad48 "$BASE" --frame 48 --to 1 && exit 1
L9_LATE_SEAT=0 pair oldP1 "$OLDLATE" "${end[@]}"
L9_LATE_SEAT=1 pair oldP2 "$OLDLATE" "${end[@]}"
L9_LATE_SEAT=1 pair newP2 "$NEWLATE" "${end[@]}"
L9_LATE_SEAT=0 L9_DOUBLE_RECEIPT=1 pair retryP1 "$RETRY" "${end[@]}"
L9_LATE_SEAT=1 L9_BAD_END_SEAT=1 pair badEnd "$NEWLATE" --to both --frame 1134 --hold-ms 950 && exit 1
EXTRA=hash pair new48 "$NEW" --frame 48 --to 1 && exit 1
pair to1 "$NEW" "${last[@]}" --to 1
pair to2 "$NEW" "${last[@]}" --to 2
pair drop "$NEW" "${last[@]}" --to both --drop-copies
pair new0 "$NEW" "${end[@]}"
pair new40 "$NEW" "${end[@]}" --delay-ms 40
EXTRA=duplicate pair dup "$NEW" "${end[@]}"
pair clean "$NEW" --profile clean
pair hold "$NEW"
pair negative "$NEW" --drop-copies
python3 -B tools/rollback_l9_terminal.py \
    --before "$OUT/oldP1" "$OUT/oldP2" --after "$OUT/retryP1" "$OUT/newP2" \
    --one "$OUT/to1" "$OUT/to2" --delayed "$OUT/old40" "$OUT/new40" \
    --drop "$OUT/drop" --duplicate "$OUT/dup" --bad "$OUT/bad48" "$OUT/new48" "$OUT/badEnd"
```

沿用 [L8 联合回归的筛选与逐帧门禁](ROLLBACK_L8_PROJECTILE.md#复测方法)取得独立基线及候选 TRX。将 `newP2` 作为 `rollback_contact_gate.py --projectiles --terminal` 的终局目录，其余完整对局作位置参数。保留 L7 同一 F2 控制目录时运行下列额外对照。

```bash
python3 -B tools/rollback_l8_audit.py "$OUT/hold" --baseline "$L7_CONTROL" --without-copies "$OUT/negative"
```

各版本用自身的 [RollbackHistory](../tools/RollbackHistory) 绑定对应的房间 Core，按 [L8 离线核对步骤](ROLLBACK_L8_RUN.md)比对程序集后，从对应的公开工程根目录以 `--no-manifest` 读取完整双席证据目录。
