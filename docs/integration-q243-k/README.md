# Q243-K　首拳受击恢复与第二次超杀暂停

唯一父提交为 [Q241-K](../integration-q241-k/README.md) 的 `5ab1825cf1895b8cf1495b8a1332b35cd985a95f`。隐藏入口 [ParseFundedPauseSession](../../core/BattleCore/Combat/SourceActualNeutralProgram.HitFunded.cs) 支持京对古利查力度、首局槽 1、1999 初始气量和已验证的地面拳命中前缀。普通拳收招后，第 4 至第 6 拍可开始新的前、后、前、松方向按 X。方向随席位翻转。旧入口仍只接收中间时机。整包闭合仍为 **0/5**，名单、可见性和现代对战均未修改。

## 从输入到恢复

下表以 F0 为第一拍。实际宿主从物理键、原始命令窗口、控制器和两个角色各自的状态推进。帧号只用于记录样本和断言。

- F198 首次超杀扣气，Helper 58 在 F246 出生、F248 命中、F249 结算、F298 退场。F385 受方恢复，生命 950、气量 150，京余 999。
- 京从 F386 前进 52 拍，对手从 F432 前进 61 拍。F480 京中立，F481 至 F492 后，F493 前，F494 松前按 X，原 −1 选择 200。F496 碰撞，F497 京获得 16 气至 1015，受方扣 23 生命至 927、获 13 气至 163。F507 受方进入 5001，F510 京回 0。
- 第二组方向的最后一次松前使京从 20 制动至 0。x 和 Orochinagi 入缓冲，−1 读取超杀两次，京进入 2000。源第 28 行 SuperPause 扣至 15 气，当拍末写入缓冲 −33。下一次 prepare 才消费缓冲。暂停 32 拍，发动者 movetime 为 32，受方没有执行机会。Helper 59 出生后使用独立的绑定、命中和退出记录，伤害与气量只结算一次。受方生命降至 677、气量升至 313。两次召唤各绑定 21 次，第二次接触后有 8 次身体推挤。

| 第二次 X | 发动当拍结束时的受方 | 受方冻结 | 受方首次回 0 | 59 出生 / 接触 / 支付 / 退场 | 京 / 受方最终恢复 |
| --- | --- | --- | --- | --- | --- |
| F517 | 5001，Time 11，AIR 5005，保留目标 | F518–549 | F550 | 565 / 567 / 568 / 617 | 635 / 704 |
| F518 | 当拍从 5001 回 0，Time 1 | F519–550 | F518 | 566 / 568 / 569 / 618 | 636 / 705 |
| F519 | 已回 0，Time 2 | F520–551 | F518 | 567 / 569 / 570 / 619 | 637 / 706 |

提前一拍时，旧 Core 在左席 F514 的首个前方向报 `Unproved action before funding.`。新入口中京先于 MoveType H 行动，受方仍执行发动当拍的 5001。受方的已付首拳、活跃受击时钟、AIR、位置及双向目标保留至 F549。F550 才由 [受方动作槽](../../core/BattleCore/Combat/SourceActualNeutralProgram.ParentCast.cs) 执行受击终止控制器。F519 的情况不同，最后一次前方向时受方已执行终止控制器，按 X 时两个中立角色按席位先后行动，受方只推进一次站立状态。

[暂停校验](../../core/BattleCore/Combat/SourceActualNeutralProgram.FundedPause.cs) 从编译后的 SuperPause 读取时间。新存档 `Q243/C/FundedPause` 记录受方仍持有普通受击时错过的动作槽数和实际退出帧。归档前伤害由活跃受击记录承担，归档后由首拳收据承担。恢复时从碰撞原点和受击时钟复核位移、控制权与付款，保留 58、首拳、59 各自的凭据。旧存档不序列化空窗口。

## 独立采集与逐拍对照

[原生检查](../../tools/Q219/native_hit_funded.py) 使用固定 Ikemen GO `5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0`，种子 1 和 123，每种子两个独立构建，双方互换。每场 940 拍。本次重新采集 F517、F519、初始 1000 气对照及外侧 F516、F520，共 40 场 37,600 拍。复用 F518 的 8 场 7,520 拍。两构建逐行归一化相等，主组与 Q241 的 217,902 行摘要完全一致。另将旧目录的两组对照文件与新采集直接比对。原生日志仅供断言。

| 种子 | 主组归一化 SHA-256 | 外侧原生对照 SHA-256，每种子 54,244 行 |
| --- | --- | --- |
| 1 | `b257c832050ae6d05d192b6b0d97889217dc6f070db7ad0dc8777863f66201b2` | `74a59b036f0b1509729f73b76f1653b237149970a208b2c59b7a736d9f2a0ab7` |
| 123 | `6728cd077efef430bd83d08d369d29e98e77dc656e59b808c162147627b9eaf3` | `ec3235de888d35d1c27baa393ef25ff9537d4f12d32e9c8c54f6dde1df69cc01` |

[SessionCheck](../../tools/Q138/SessionCheck/HitFunded.cs) 在真实 BattleSession 中执行三个发招时机、两席、两个种子，每场 920 拍。共 12 场、11,040 次 StepExact、11,040 次步前读档复算，36 次独立伤害结算。逐拍核对物理键、随机、状态、前态、控制、AIR 元素与显示、速度、位置、暂停三时钟、目标标志、事件、请求、绑定、生命与气量。重演比较步后存档字节及事件、请求。存档恢复只验证了 Core。

| 种子 | 随机调用 | 拒绝检查 | 步后存档串联 SHA-256 |
| --- | ---: | ---: | --- |
| 1 | 143,238 | 677 | `9FC9AFDABA86397B1BE85056558570622C34765DAC1D6B282458EAFE9AF9E1F9` |
| 123 | 143,356 | 677 | `48685D90162C96D9346043D76559A8FE1B1E479924B6FDC4863F0398EB6B8D19` |

拒绝测试覆盖新旧入口与标签混配、提前或漏按、受方插键、错气、旧付款挪拍、首拳与 59 重复支付、暂停缓冲与 movetime 错拍、活跃时钟偷跑、提前清除目标、伪造回 0、坐标最低位篡改、错改退出拍和终局丢失首拳。篡改后重算双方摘要。两席旧入口继续拒绝 F514 提前按前或 F515 保持中立。

## 尚未接入

- 原生 F516 发动时受方为 5001、Time 10。F549 解冻仍是 5001、Time 11，F550 才回 0。原生 F520 发动时受方已是 0、Time 3，F553 进入 Time 4。这两个外侧样本均实际命中并付款。Core 对更早的 F513 首个方向和直到 F516 仍未开始的新命令明确拒绝。后续应先处理解冻后仍需继续受击的多个动作槽。
- 初始 1000 气的相同命中前缀在首拳结算后仅有 16 气，第二组指令仍选 200。这里只核对原生。保留旧空挥、低气回退及提前 F494 超杀边界。未增加后续任意操控、第三次召唤、其他角色、KO 或换局。Core 沿用本路径的 920 拍上限。

## 私有环境复跑

使用 [Q241 的私有复跑环境](../integration-q241-k/README.md#私有环境复跑)，包括 Q239 的四个原生目录、授权角色、固定公共数据、观察器、运行库和源产品。P 为仓库外私有绝对路径，E 指向已核验的干净 Ikemen。首次采集使用新的输出目录。复核既有完整记录时去掉 `--capture`，只检查旧 Q241 原生目录时再去掉 `--adjacent`。

```sh
set -eu
umask 077
export PYTHONPATH="$PWD/tools/MugenImporter" PYTHONDONTWRITEBYTECODE=1
export CreateHardLinksForCopyLocalIfPossible=true CreateHardLinksForCopyFilesToOutputDirectoryIfPossible=true
python3 -B tools/Q219/native_hit_funded.py --prior "$P/q239" --out "$P/q243" --capture --adjacent
dotnet build tools/Q138/SessionCheck --artifacts-path "$P/build243" -c Release \
  -p:RunAnalyzers=false -p:NuGetAudit=false -p:DebugType=None -p:UseAppHost=false -p:ProduceReferenceAssembly=false
check="$P/build243/bin/SessionCheck/release/SessionCheck.dll"
set -- "$P/pair0.json" "$P/subject.json" "$P/peer.json" "$P/cast.json" "$P/fall0.json" "$P/session0.json"
for opts in "one-a 1" "native-b 123"
do
  dir=${opts% *}
  seed=${opts#* }
  dotnet "$check" "$@" "$P/q243/$dir" --funded-pause "$P/x0.json" "$P/recast0.json" "$P/q237/push.json" "$seed" "$P/q239/$dir"
  dotnet "$check" "$@" "$P/q239/$dir" --hit-funded "$P/x0.json" "$P/recast0.json" "$P/q237/push.json" "$seed"
  dotnet "$check" "$@" "$P/q239/$dir" --whiff-fallback "$P/x0.json" "$P/recast0.json" "$P/q237/push.json" "$seed"
  dotnet "$check" "$@" "$P/q237/$dir" --whiff-recast "$P/x0.json" "$P/recast0.json" "$P/q237/push.json" "$seed"
done
Q8_IKEMEN="$E" python3 -B -m unittest discover -s tools/Q8
```

更早的回归使用各阶段已冻结的检查器及原有参数，在私有目录加载相同的 Release Core，逐份执行 `cmp`。私有产品、素材、运行日志和二进制不随候选提交。

## 历史回归结果

Q241 的 3,680 拍、Q239 的 33,600 拍、Q237 的 11,040 拍均按两种子分别逐字节匹配原输出。Q235、Q233、Q231 合计 46,760 拍完整路线及 6,146 拍拒绝前缀也逐字节相同。默认 1,280 拍、Q133、Q137、旧受击存档、Q169、Q170 及 Q170 存档共七份输出一致，默认摘要仍为 `6B70C53CBC6D6DFB7A58B8AE90119C11CD189B154DCFC1E7EAC4B42760323406`。Q8 通过 82 项，工具树仍为 `a7595340493dc4fcea52ae92be17837ee5c3fead`。

Release 构建成功，保留既有的 `BattleSimulation.SourceObjects.cs` 第 152 行 CS8602 警告。未重跑 23 份历史产物全集、Q175 至 Q229 全部旧样本、旧源码变异套件或全仓测试。
