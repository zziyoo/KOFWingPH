# Q245-K　超杀暂停前后的受击与站立动作

唯一父提交为 [Q243-K](../integration-q243-k/README.md) 的 `67dabbd15836d3fdd202ae116a1debb5d1a3878f`。隐藏入口 [ParseRecoverySlotSession](../../core/BattleCore/Combat/SourceActualNeutralProgram.FundedPause.cs) 仅扩展京对古利查力度首局、槽 1、开局 1999 气的已证命中路线。旧入口继续限制为原来的输入时机。整包完整链接仍为 **0/5**。

## 两个不同的交接

京与受方沿用 Q241 的实际开场和行走输入。第一次超杀在 F198 消耗 1000 气，Helper 58 在 F246 出生、F248 命中、F249 结算、F298 退场。F385 受方恢复。京前进 52 拍，对手前进 61 拍，F480 京中立。F494 远拳起手，F496 命中。F497 京获 16 气至 1015，受方失去 23 生命并获 13 气，剩余 927 生命、163 气。京 F510 收招。

新的前、后、前、松方向按 X 从收招后第 3 至第 7 拍开始。左右席按物理方向翻转。原始命令窗口、−1 控制器和 2000 的 SuperPause 继续负责选招与扣气。发动当拍写入缓冲，京气量降至 15。受方仍执行当拍的动作。下一次 prepare 开始暂停，京有 32 拍 movetime。表内的绝对帧号只用于定位原生样本和测试。

| 第二次 X | 发动拍末受方 | 受方暂停 | 首个解冻动作 | 59 出生 / 接触 / 结算 / 退场 | 京 / 受方最终恢复 |
| --- | --- | --- | --- | --- | --- |
| F516 | 5001，Time 10 | F517–548 | F549 仍为 5001，Time 11 | 564 / 566 / 567 / 616 | 634 / 703 |
| F517 | 5001，Time 11 | F518–549 | F550 回 0，Time 1 | 565 / 567 / 568 / 617 | 635 / 704 |
| F518 | 0，Time 1 | F519–550 | F551 站立，Time 2 | 566 / 568 / 569 / 618 | 636 / 705 |
| F519 | 0，Time 2 | F520–551 | F552 站立，Time 3 | 567 / 569 / 570 / 619 | 637 / 706 |
| F520 | 0，Time 3 | F521–552 | F553 站立，Time 4 | 568 / 570 / 571 / 620 | 638 / 707 |

- **F516** 的受方在暂停期间保留 AIR 5005、受击时钟、已付凭据和双方目标。F549 原 5001 动作继续执行，命中时钟从 0 变成 −1。F550 京进入 2010，受方在自己的行动机会执行终止控制器，回 0 并清除目标。[动作队列](../../core/BattleCore/Combat/SourceActualNeutralProgram.ParentCast.cs) 只在暂停挡住受方时计入跳过的动作数。解冻后再按实际控制器决定继续或退出。
- **F520** 的受方在 F518 已从 5001 回 0。F519 京完成最后一次前方向，受方推进站立到 Time 2。[普通技账本](../../core/BattleCore/Combat/SourceActualNeutralProgram.HitFunded.cs) 由双方共享同一笔已付命中。F520 中立双方按席位顺序行动，受方推进到 Time 3。京发动超杀后，这笔收据随第一次召唤凭据一起归档。此前的 16 气、13 气和 23 伤害均只计一次。
- 每场三次独立伤害结算。第二次召唤保留 59 身份、21 次绑定和一次退场。支付后受方剩余 677 生命、313 气。所有位置、攻击框、付款与随机调用在宿主内计算。原生记录只供核对。

## 红绿和复跑

旧 Q243 入口在两个席位、两个种子都拒绝 F513 提前按前和 F516 仍中立。新入口另用 `Q245/C/RecoverySlots` 存档标签，旧存档省略新增标志。检查器逐拍从步前存档重演，比较步后字节、事件、命令、请求、随机、双方状态和前态、AIR 元素与显示、控制权、位置速度、目标、绑定、碰撞与付款。恢复能力只在 Core 验证。

沿用 [Q243 的私有环境和采集命令](../integration-q243-k/README.md#私有环境复跑)。P 为仓库外既有私有目录，E 为固定的干净 Ikemen 源码目录。已有 `--adjacent` 样本时以下命令只读原生数据。

```sh
set -eu
umask 077
export PYTHONPATH="$PWD/tools/MugenImporter" PYTHONDONTWRITEBYTECODE=1
export CreateHardLinksForCopyLocalIfPossible=true CreateHardLinksForCopyFilesToOutputDirectoryIfPossible=true
python3 -B tools/Q219/native_hit_funded.py --prior "$P/q239" --out "$P/q243" --adjacent
dotnet build tools/Q138/SessionCheck --artifacts-path "$P/build245" -c Release \
  -p:RunAnalyzers=false -p:NuGetAudit=false -p:DebugType=None -p:UseAppHost=false -p:ProduceReferenceAssembly=false
check="$P/build245/bin/SessionCheck/release/SessionCheck.dll"
set -- "$P/pair0.json" "$P/subject.json" "$P/peer.json" "$P/cast.json" "$P/fall0.json" "$P/session0.json"
for opts in "one-a 1" "native-b 123"
do
  dir=${opts% *}
  seed=${opts#* }
  for mode in --recovery-slots --funded-pause
  do
    dotnet "$check" "$@" "$P/q243/$dir" "$mode" "$P/x0.json" "$P/recast0.json" "$P/q237/push.json" "$seed" "$P/q239/$dir"
  done
  dotnet "$check" "$@" "$P/q239/$dir" --hit-funded "$P/x0.json" "$P/recast0.json" "$P/q237/push.json" "$seed"
done
Q8_IKEMEN="$E" python3 -B -m unittest discover -s tools/Q8
```

## 验收与边界

重新读取固定 Ikemen GO `5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0` 的两构建、两种子、两席原生记录。五个时机及低气对照共 48 场 45,120 拍，四个归一化摘要与 Q243 逐字节一致。本轮未重新启动原生引擎，未复制原始记录。

[实际 BattleSession](../../tools/Q138/SessionCheck/Program.cs) 对五个时机执行 20 场，每场 920 拍，共 18,400 次 StepExact 和 18,400 次读档复算，60 次独立伤害结算。两个新增时机占 8 场 7,360 拍。每个种子通过 1,241 次拒绝检查，覆盖错误暂停缓冲、漏冻或多冻一拍、提前回 0、受击时钟偷跑、目标消失、站立账本重复或丢失、移位、错气、错帧支付和存档版本混配。状态篡改后重算双方摘要。

| 种子 | 随机调用 | 步后存档串联 SHA-256 |
| --- | ---: | --- |
| 1 | 238,730 | `37AF6CB09838A88622F3C5739E1413EF9A9C28E8C16CBBE177DBD3F4F4632137` |
| 123 | 238,948 | `4E6F4E5E109BADB04D2190D39B50C53760828861C04ABE99CE17257F416379F3` |

Q243 的 11,040 拍及 Q241 的 3,680 拍按种子分别与旧输出逐字节相同。默认、Q133、Q137 和旧受击存档四份冻结检查输出一致。Q8 通过 82 项。Release 构建成功，完整编译保留已有的 `BattleSimulation.SourceObjects.cs` 第 152 行 CS8602 警告。

更早或更晚的重输命令、其他气量和走位、暂停中新增操作、第三次召唤、KO 与换局均未接入新入口。对 F512 已开始前进和 F517 仍未开始新指令的物理输入保留拒绝，未推断这两个外侧输入的原生后继。低气仅复核既有原生对照，未重跑 Q239 及更早的全部 Core 矩阵、23 份历史产物全集或全仓测试。角色名单与正式可见性不变。
