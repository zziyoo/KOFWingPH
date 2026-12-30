# Q247-K　用受击时钟和物理命令判定第二次召唤

唯一父提交为 [Q245-K](../integration-q245-k/README.md) 的 `ec69f11d030e0516c784d6be31937554867b3949`。沿用三个隐藏入口和原有存档版本。没有新增合法输入、角色或整包链接，完整角色仍为 **0/5**。

## 哪些条件可以从源码得到

旧宿主以京收招后的固定等待量 `FundingDelay=5` 为中心，在各入口上下浮动 0、1 或 2 拍。现在[发招与恢复检查](../../core/BattleCore/Combat/SourceActualNeutralProgram.HitFunded.cs)已删除这个等待量。收招仍须真实发生，原招耗时和停顿用于复核历史。第二组指令的起点由当前受方状态和命令进度决定。

1. 固定 Ikemen GO `5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0` 的 `src/char.go` 第 5848 行以命中时间小于零判定 hitOver。`data/common1.cns.zss` 第 516 行的 5001 调用第 479 行的受击过程，hitOver 后恢复控制并返回 0。[受击时钟](../../core/BattleCore/Combat/SourceGroundHitContactOwner.cs)先执行控制器再递减，暂停时不推进。处于 5001 且震动已结束时，距离执行退出控制器还隔着 `Hit + 1` 个有效动作。若已回 0，就以站立 Time 的相反数表示已经过的动作。
2. [输入检查](../../core/BattleCore/Combat/SourceActualNeutralProgram.FundingGate.cs)读取已固定 CMD 里的 `~F, B, F, x`。本入口只支持三个连续方向采样和一次松方向按 X。原有释放命令时钟与双前竞争检查仍生效。第一个方向之前还有三个方向采样，按 X 之前剩零个。
3. 用受方离退出动作的有符号距离减去还未采样的方向数，得到两个动作的间隔。未暂停时，受方每执行一拍，已开始的方向序列也前进一拍，因此同一个指令在四个采样点的间隔不变。等待中立时只推进受方。运行时不读取录制结果或未来的退出帧。
4. 前序 Helper 已退场且已付款、普通拳真实碰撞并已结算、角色实际可控、原命令成立、气量足够仍为必要条件。按 X 后，原 −1 选择 2000，SuperPause 在当拍写入缓冲，下一拍才生效。历史记录继续区分 Helper 58、首拳和 Helper 59，只有受方实际完成退出控制器才归档首拳。

| 第一个前方向之前的 Hit | 动作间隔 | 原生样本第二次 X | 实际交接 |
| ---: | ---: | ---: | --- |
| 4 | +2 | F516 | 解冻后继续一次 5001，再退出 |
| 3 | +1 | F517 | 解冻后的第一个动作退出 |
| 2 | 0 | F518 | 发动当拍退出，次拍暂停 |
| 1 | −1 | F519 | 发动前站立 Time 1 |
| 0 | −2 | F520 | 发动前站立 Time 2 |

**证据边界**　跨度仍取自实采。Q245 入口最大间隔为两个有效动作，Q243 为一个，Q241 只允许同拍。源码能解释交接顺序，但没有证明这两个动作是原版的取消上限。不同首拳、不同受方、不同气量、方向延长或间断、超出该范围的重输、第三次召唤、KO 和换局都没有新增支持。原有开场、走位、首拳前缀和 920 拍会话边界保留。

## 红绿和回归

- 先在父提交 Core 上运行新增的[分支测试](../../tools/Q138/SessionCheck/FundingGate.cs)。在同一场、同一时刻，把邻路的后退动画换到前进角色身上，重算双方存档摘要。旧宿主误收，左席报 `Missing rejection walk AIR from adjacent prefix at 515 seat 0`。现在从实际站立年龄重走已消费的方向控制器，检查前态、AIR、动画时间、速度和已有位置校验，拒绝该拼接。
- 每席从同一实际收招状态逐拍尝试开始或继续等待。五个可用分支全部发招。测试还交换同拍两条真实暂停路线的受方和暂停计数，检查丢失首拳或收招、命令缺步、错误方向、对方插键、999 气、伪造气量及 Helper 59 恢复后第三次起手。种子 1、123 各通过 180 次拒绝检查。
- 重新读取已有的两构建、两种子、双席原生记录，含低气对照共 48 场 45,120 拍。[观察器](../../tools/Q219/native_hit_funded.py)独立核对每个物理采样之前的命中时钟、站立年龄和实际退出时跳过的暂停槽。四份归一化摘要与 Q245 一致。没有重新启动原生引擎或录制新角色轨迹。
- Q245 的 18,400 拍、Q243 的 11,040 拍、Q241 的 3,680 拍均通过 BattleSession 逐拍运行与存档恢复，两种子分别对父提交输出执行 `cmp`，合计 33,120 拍全部相同。读档能力只验证了 Core。Q8 通过 82 项。Release 完整编译保留原有的 `BattleSimulation.SourceObjects.cs` 第 152 行 CS8602 警告。
- 默认、Q133、Q137 和旧受击存档四份冻结输出相同。没有重跑 Q239 及更早的完整矩阵、23 份历史产物全集或全仓测试。没有修改现代对战、正式名单或可见性。

## 私有环境复跑

沿用 [Q245 的私有目录及运行库](../integration-q245-k/README.md#红绿和复跑)。P 指向仓库外的既有私有目录，E 指向固定 Ikemen 源码。下列命令复用原生压缩记录。分支测试只向宿主发送物理输入。

```sh
set -eu
umask 077
export PYTHONPATH="$PWD/tools/MugenImporter" PYTHONDONTWRITEBYTECODE=1
export CreateHardLinksForCopyLocalIfPossible=true CreateHardLinksForCopyFilesToOutputDirectoryIfPossible=true
python3 -B tools/Q219/native_hit_funded.py --prior "$P/q239" --out "$P/q243" --adjacent
dotnet build tools/Q138/SessionCheck --artifacts-path "$P/build247" -c Release \
  -p:RunAnalyzers=false -p:NuGetAudit=false -p:DebugType=None -p:UseAppHost=false -p:ProduceReferenceAssembly=false
check="$P/build247/bin/SessionCheck/release/SessionCheck.dll"
set -- "$P/pair0.json" "$P/subject.json" "$P/peer.json" "$P/cast.json" "$P/fall0.json" "$P/session0.json"
for opts in "one-a 1" "native-b 123"
do
  dir=${opts% *}
  seed=${opts#* }
  dotnet "$check" "$@" "$P/q243/$dir" --funding-gate "$P/x0.json" "$P/recast0.json" "$P/q237/push.json" "$seed"
  for mode in --recovery-slots --funded-pause
  do
    dotnet "$check" "$@" "$P/q243/$dir" "$mode" "$P/x0.json" "$P/recast0.json" "$P/q237/push.json" "$seed" "$P/q239/$dir"
  done
  dotnet "$check" "$@" "$P/q239/$dir" --hit-funded "$P/x0.json" "$P/recast0.json" "$P/q237/push.json" "$seed"
done
Q8_IKEMEN="$E" python3 -B -m unittest discover -s tools/Q8
```
