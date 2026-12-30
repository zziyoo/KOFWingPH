# Q249-K　Helper 58 退场后的首拳判距

唯一父提交是 [Q247-K](../integration-q247-k/README.md) 的 `c6ee87d25428699c5e4bf0f515037be5f5fb33a4`。京与古利查力度仍走既有隐藏入口，完整角色闭合 **0/5**。

## 约束的变化

旧实现以受方回到 0 为原点，用固定的 50 拍前进加 0、1 或 2 拍区分三种入口。F386 和 F494 是录像中的时刻，原实现没有直接比较这两个绝对帧号。此次移除的是首拳前进长度与入口的固定对应关系。

[FirstApproach](../../core/BattleCore/Combat/SourceActualNeutralProgram.FirstApproach.cs) 为两个朝向分别计算首个能碰到对方的停步点。链接时从已有开局限制和固定来源读取参数，生成只供校验的结果，不给任何战斗状态写入坐标、时间、气量或命中。

1. 首次物理指令沿用已经验证的释放 X 路线。按原主人的前后步长、2010 中 var(5) 为零时的 VelSet、Helper 出生与绑定、2020 首个有攻击框的 AIR 元素和站立摩擦，复算首次接触时的绑定点及父体滑行终点。受方最初静止。由同一套存活倒地控制器执行 5030 至 5120 退回 0，得到位移、有效动作数和恢复游标。
2. 在真正的恢复交接处，核对 Helper 58 的身份、接触原点、付款、退场、有效震动、暂停时长、倒地计数以及双方实际位置和气量。第二次召唤后，沿 Earlier 和 PreviousCursor 回查同一份历史。免疫倒计时仍由原受方时钟验证。
3. 把双方既有移动、京松前时保留的一拍制动、后退与转向，按每步单精度运算还原。取 200 首个攻击元素与对方实际站立年龄对应的受击框，沿前进次数求首次重叠点。已验证的范围是这一点，以及紧邻的两个较短停步点。足额空挥入口只支持较远的空挥，低气空挥入口支持两个，首拳回气入口只支持首次重叠。开始按后还须满足对手的 20 持续时间与旧方向失效条件。
4. [实际输入与存档检查](../../core/BattleCore/Combat/SourceActualNeutralProgram.WhiffRecast.cs)使用同一个判定。每次实际移动仍逐拍执行。首拳是否触及、支付和下一次 −1 选择由实际 AIR、HitDef、付款账本及物理命令决定。没有修改 [Q247 的恢复时钟](../../core/BattleCore/Combat/SourceActualNeutralProgram.FundingGate.cs)或扩大起手范围。

## 原版对照

[只读核对工具](../../tools/Q219/native_first_contact.py)从原生事件定位第一个 Helper、受方起身、两侧走位、第一记 X 和再次输入。复用 48 场已有原生记录和 40 场已有空挥对照，合计 **88 场、82,720 拍**。两个固定构建、两个种子和两席各自保留，按构建配成 44 对，归一化后逐行相同。配对摘要为 `525d83b047fe829a01cd8eaaa053c1f9f5ecc6893ff8fab67f6c8ca9157648aa`。没有新录原生对局。

| 京前进拍数（实测） | 原版整数身体距离 | 首拳 | 首次扣气后 → 首拳结算后 | 原生场数 |
| ---: | ---: | --- | --- | ---: |
| 50 | 42 | 落空 | 0、999、1000 各自不变 | 24 |
| 51 | 39 | 落空 | 0、999 各自不变 | 16 |
| 52 | 36 | 命中 | 999 → 1015 | 40 |
| 52 | 36 | 命中 | 0 → 16 | 8 |

实采 F248 接触、F249 一次付款、F298 退场、F385 起身，随后 F494 按 X。命中组 F496 触及，F497 京获 16 气，受方扣 23 生命并获 13 气。余 999 的命中组此后有资格二次召唤。余 0 的命中组是原生对照，未接入其后续。这里的身体距离只用于核对日志，不能代替 AIR 碰撞。

## 红绿与回归

- [新测试](../../tools/Q138/SessionCheck/FirstContact.cs)用真实开场和物理键运行。在两侧重签快照后，改动受方起飞原点的最低位，父提交的实际 Core 在 F386 误收。候选拒绝该变异，也拒绝第二次召唤后篡改旧起飞游标、丢失付款、错误退场、偷换走位历史和错误松键。
- 单独构建去掉首拳判距中制动位移的变异版。其余源数据、真实物理输入和实际运动保持不变。变异版在 F438 错误放行继续前进，测试报 `Missing rejection over physical stop 438 seat 0`。候选原版通过。每个种子双席共 12 条合法前缀、214 项拒绝，合计 **24 条前缀、428 项拒绝**。前缀分支测试不计作新增完整对局。
- Q247 双种子 360 项拒绝、Q245 的 18,400 拍、Q243 的 11,040 拍及 Q241 的 3,680 拍与父提交输出逐字节相同。另核对 Q239 的 33,600 拍和 Q237 的 11,040 拍。五个回放矩阵合计 **77,760 拍**，含每步 Core 存档复算，矩阵间有重复输入。Q239 以[已发布的存档版本收据](../integration-q239-k/README.md)为准，排除早于存档版本检查的临时日志。
- Q8 通过 82 项。默认、Q133、Q137、旧受击存档四份输出与冻结结果相同。Release 编译保留已有的 `BattleSimulation.SourceObjects.cs` 第 152 行 CS8602 警告。没有运行全仓测试、全部历史产物或原生读档。

## 仍保留的限制

命中前的对手前进从起身后第 47 拍开始、共 61 拍，京按后 12 拍。前进起点与时长的这些限制来自已有输入证据。首拳前的两个空挥档、源包与其哈希、站位和两席顺序都仍受约束。没有接通任意走位、另一种按住 X 的速度分支、额外召唤、KO 或换局。下一步应先实采对手少走或多走一步时实际受击框和指令优先级的变化，不能从这批数据直接放开。既有 700 或 920 拍会话上限及角色可见性不变。

## 私有环境复跑

沿用 [Q247 私有目录](../integration-q247-k/README.md#私有环境复跑)，P 在仓库外，E 为固定的 Ikemen GO `5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0`。需要原有目录和观察器。下列命令只读取既有采样。

```sh
set -eu
umask 077
export PYTHONPATH="$PWD/tools/MugenImporter" PYTHONDONTWRITEBYTECODE=1
export CreateHardLinksForCopyLocalIfPossible=true CreateHardLinksForCopyFilesToOutputDirectoryIfPossible=true
python3 -B tools/Q219/native_first_contact.py --prior "$P/q239" --adjacent-dir "$P/q243"
python3 -B tools/Q219/native_hit_funded.py --prior "$P/q239" --out "$P/q243" --adjacent
dotnet build tools/Q138/SessionCheck --artifacts-path "$P/build249" -c Release \
  -p:RunAnalyzers=false -p:NuGetAudit=false -p:DebugType=None -p:UseAppHost=false -p:ProduceReferenceAssembly=false
check="$P/build249/bin/SessionCheck/release/SessionCheck.dll"
set -- "$P/pair0.json" "$P/subject.json" "$P/peer.json" "$P/cast.json" "$P/fall0.json" "$P/session0.json"
for opts in "one-a 1" "native-b 123"
do
  dir=${opts% *}
  seed=${opts#* }
  for mode in --first-contact --funding-gate
  do
    dotnet "$check" "$@" "$P/q243/$dir" "$mode" "$P/x0.json" "$P/recast0.json" "$P/q237/push.json" "$seed"
  done
  for mode in --recovery-slots --funded-pause
  do
    dotnet "$check" "$@" "$P/q243/$dir" "$mode" "$P/x0.json" "$P/recast0.json" "$P/q237/push.json" "$seed" "$P/q239/$dir"
  done
  for mode in --hit-funded --whiff-fallback
  do
    dotnet "$check" "$@" "$P/q239/$dir" "$mode" "$P/x0.json" "$P/recast0.json" "$P/q237/push.json" "$seed"
  done
  dotnet "$check" "$@" "$P/q237/$dir" --whiff-recast "$P/x0.json" "$P/recast0.json" "$P/q237/push.json" "$seed"
done
Q8_IKEMEN="$E" python3 -B -m unittest discover -s tools/Q8
```
