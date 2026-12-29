# Q217-K　连续推挤后双方同向移动与重新判距

唯一父提交是 [Q215-K](../integration-q215-k/README.md) 的 `2f83a38dafecc1e6e150c0c1931cb22fd50d82ee`。新增隐藏入口 [ParseGroundSeparationSession](../../core/BattleCore/Combat/SourceActualNeutralProgram.ThirdScan.cs)。在原版 600 落空、追跑者经 101 恢复、双方已经发生场内地面推挤后，允许受方主动后退一次。京随后按实际间距选拳。正式名册、可见性、现代对战、联网参数均未调整。整包最终闭合仍为 **0/5**。

## 原生证据

在私有授权原包上独立运行固定 Ikemen GO `5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0` 的两份既有 Q193 Linux 观察器。两份程序 SHA-256 分别为 `8890c8385b0c91c38aa86094ae825661031f2792eb4e7d46f339109dc08ac0db` 和 `8bc78c438aa043c43710b561287339fe3c55323613f1aaabdaa76fa5f8d94994`。

[采集与独立核算](../../tools/Q217/native_separation.py) 从开场输入物理按键，每组交换席位和朝向。每轮 **16 场、15,040 拍**，两轮归一化的 220,816 行按原顺序一致，SHA-256 为 `ecb92a07d8b0e6cc26d622dbb6f19f63cd0e560d7a153e37d555e11616c63044`。每席的 `split` 整场与 Q215 的 `separate` 一致，其他样本对照至首个输入分歧。下表的拍号从 0 开始，京在 735–749 拍按前，在 800 拍按 X。距离是原生 −1 读取的整数前缘间距。

| 输入组 | 古利查力度首次按后 | 持续拍数 | 距离 | 所选状态 | 最后一拳 | 双方重新可控 0 |
| --- | ---: | ---: | ---: | ---: | --- | ---: |
| early | 748 | 18 | 36 | 200 | 命中 | 824 |
| split | 749 | 20 | 43 | 200 | 落空 | 808 |
| late | 750 | 19 | 43 | 200 | 落空 | 808 |
| near | 749 | 9 | 16 | 205 | 命中 | 824 |
| far | 749 | 10 | 19 | 200 | 命中 | 824 |
| edge | 749 | 15 | 31 | 200 | 命中 | 824 |
| outside | 749 | 17 | 36 | 200 | 命中 | 824 |
| limit | 749 | 18 | 38 | 200 | 落空 | 808 |

### 运动与选择顺序

1. `split` 的 747、748 拍先发生两次推挤。749 拍京按前，古利查力度按后，物理键指向相同世界方向。受方准备和正文入口为 20、前态 0、Time 0、AIR 0、Ctrl 真，正文结束切 AIR 21。双方各自执行地面速度，再用原尺寸和显示元素的 Clsn2 求解。京向前 2.6，受方局部速度 −2.4，世界方向相同。第三次推挤前重叠约 0.2，双方等分。以京在左席为例，中心位置从约 74.918259 / 108.918259 到 77.418259 / 111.418259。交换席位后仍按世界左右顺序计算单精度浮点数。
2. 750 拍京松前，进入 0，前一拍留下的速度使其再移动约 2.21。受方仍后退 2.4，中心距增至约 34.19，推挤终止。受方每拍执行原步行与 0.85 摩擦，保留局部速度约 −2.04。769 拍松后，准备和正文入口为 0、前态 20、Time 0、AIR 21、Ctrl 真。角色自有 0 的 VelSet 在前态为 20 或 21 时清除横速，正文结束切 AIR 0。该拍受方没有额外滑动。
3. 800 拍两人中心约为 79.628258 / 157.018188。中心距扣掉原前宽 16 和 18，取整数得到 43。按源命令顺序，小于 18 才选 205，否则选 200。随后按攻击与受方各自实际 AIR 元素检查 Clsn1 / Clsn2。36 和 38 是本次命中和落空的相邻输入观测，不能用它们代替几何碰撞。
4. 两席合计 2 场 205 命中、8 场 200 命中、6 场 200 落空。命中时 802 拍接触并进入受击 5000，803 拍结算一次，伤害 23、攻方气量增加 16、受方增加 13。落空时无此接触、受击或支付。到 939 拍，命中组京的生命 / 气量为 970 / 57，古利查力度 904 / 205。落空组分别为 970 / 41、927 / 192。

## Core 与拒绝边界

- 旧入口对 16 场全部拒绝。最早分歧分别为 748 拍两场、749 拍十二场和 750 拍两场。新入口在 [BattleSimulation](../../core/BattleCore/Simulation/BattleSimulation.ActualNeutral.cs) 核完上拍记录后，先[采样物理边沿](../../core/BattleCore/Combat/SourceActualNeutralProgram.GroundSeparation.cs)，再选招并运行双方原动作。实际位置来自各自的源控制器、运动和共同推挤。运行时不读取原生观察数据。
- [方向历史](../../core/BattleCore/Combat/SourceActualNeutralProgram.AirIntercept.cs) 保留早先双前和刹车的记录，只用新的按后区间更新后方向。双方都须选用相同能力，存档标识为 `Q217/C/GroundSeparation`。旧路径省略默认字段。[复算](../../core/BattleCore/Combat/SourceActualNeutralProgram.ThirdScan.cs) 从已验证的双方起点和边沿重建速度、动画、状态时间、每次重叠和选招前位置。判距使用已分离的双方位置。
- 限一次连续按后，须有上一拍有效推挤，双方同向按键重合 0–2 拍，受方持续 9–20 拍。该区间是此入口的验证边界，表中列出的 8 组输入有双席直接实测。保持原有接近时长、松键稳定期、双前窗口、扫描和刹车限制。拒绝提前竞争、短按、第 21 拍、重复后方向、未停稳时出拳、错配的会话、篡改的能力、按键边沿、推挤记录和 AIR 时钟。
- 仍限每场 940 拍、6 次接触、2 次 BB。未开放异重、交叉推挤、转向、KO、换局或其他角色。复核了 Q215 的两份板边采集，778–922 拍每席 145 次推挤，靠墙一侧停在 ±600，另一侧到 ±566。此时需要按剩余空间分配位移，且 939 拍前未完整恢复。此分支保留拒绝。下一步要独立校验受限位移和板边恢复。

## 逐拍复算

[RouteCheck](../../tools/Q175/RouteCheck/Program.cs) 由 [C# 物理键](../../tools/Q175/RouteCheck/ContactCase.cs) 生成独立输入，运行 BattleSession，核对双方原生输入、阶段顺序、状态、动画、坐标、速度、朝向、Ctrl、碰撞、生命、气量与共享随机。另一个 Core 实例每拍读取拍前存档重新步进，核对状态字节、事件、请求和写入。存档恢复只在 Core 执行。

使用种子 0、123 对应的源产品和两轮各自的原生结果。每轮 15,040 次步进和 15,040 次存档复算，全场累计 58 次伤害支付、16 次防御、48 次推挤、397,030 次随机抽取、2,096 次阶段检查、4,160 次按键检查、2,048 次双后检查和 7,173 次预期拒绝。原 7000 第 12 个元素的 16 次缺图请求保留。两份输出逐字节一致，SHA-256 为 `c39cca66058857b93e06c6fadf25754ff546cf571fb2f80250f3da90f5b6b15d`。

[单项变异](../../tools/Q217/separation_mutants.py) 在独立临时目录逐一编译，先检查旧入口仍在原拍拒绝，再检查改错的版本在指定样本首次失败。五项均已检出。

| 引入的错误 | 样本 | 首次失败拍 |
| --- | --- | ---: |
| 首次推挤前就允许受方后退 | split | 747 |
| 复算遗漏受方主动位移 | split | 750 |
| 松后时未清除受方横速 | split | 770 |
| 第 21 拍持后仍放行 | split | 769 |
| 将近拳判距增加 2 | near | 800 |

## 历史门禁

使用本次 Release Core，冻结 Q215 的 RouteCheck 重跑 Q175 至 Q213 的 23 组输入，共 **574 场、539,560 拍**。新 RouteCheck 用 `--push-recheck` 再跑 Q215 的 **32 场、30,080 拍**，输出 SHA-256 为 `d3939f25194314efcc5c7fdf4c18ecf99afad6929f89ee02c31980229d96d09e`。合计 **606 场、569,640 拍**旧结果逐字节一致。加上新增 16 场共 622 场、584,680 拍，第二轮未重复计入。Q211、Q213、Q215 的两份既有原生采集重新归一化，复核结果与冻结版本一致。三组原有变异共 15 项仍在原检查点失败。

其余 23 份历史产物逐字节一致，包含 1,280 拍默认摘要 `6B70C53CBC6D6DFB7A58B8AE90119C11CD189B154DCFC1E7EAC4B42760323406`。Q8 的 82 项通过，树为 `a7595340493dc4fcea52ae92be17837ee5c3fead`。未执行全仓测试。Release 编译仍有原 `BattleSimulation.SourceObjects.cs` 第 152 行 CS8602 警告。

## 私有环境复跑

按 [Q215 私有环境说明](../integration-q215-k/README.md#私有环境复跑) 准备私有目录 P、授权 ZIP 目录 A、固定引擎 E、两份独立观察器、原有动作产品及冻结结果。下述命令从仓库根运行。变异脚本使用 Linux 临时目录，需可用的 .NET 8 SDK。输出目录必须是新路径。若已有两份采集，可省略 `--source` 和其后的两个目录进行复核。

```sh
set -eu
umask 077
export PYTHONPATH="$PWD/tools/MugenImporter" PYTHONDONTWRITEBYTECODE=1
set -- "$P/pair0.json" "$P/subject.json" "$P/peer.json" "$P/cast.json" "$P/fall0.json" "$P/session0.json"
set -- "$@" "$P/x0.json" "$P/recast0.json" "$P/close0.json" "$P/release0.json" "$P/launch0.json" "$P/route0.json"
export CreateHardLinksForCopyLocalIfPossible=true CreateHardLinksForCopyFilesToOutputDirectoryIfPossible=true
dotnet build tools/Q175/RouteCheck -c Release -p:NuGetAudit=false -p:RunAnalyzers=false
check=tools/Q175/RouteCheck/bin/Release/net8.0/RouteCheck.dll
python3 tools/Q217/native_separation.py --close "$P/close0.json" --peer "$P/peer.json" --archives "$A" --engine "$E" \
  --prior "$P/native215-0" "$P/native215-123" \
  --source "$P/native193-0" "$P/native193-123" --out "$P/native217-0" --repeat "$P/native217-123"
for seed in 0 123
do
  dotnet "$check" "$@" "$P/exit0.json" "$P/low$seed.json" --ground-separation "$P/retreat190-$seed.json" \
    "$P/air190-$seed.json" "$P/variant192-$seed.json" "$P/reply193-$seed.json" \
    "$P/intercept195-$seed.json" "$E/data/system.zss" "$P/native217-$seed" > "$P/q217-$seed.txt"
  tail -1 "$P/q217-$seed.txt"
done
cmp "$P/q217-0.txt" "$P/q217-123.txt"
sha256sum "$P/q217-0.txt"
dotnet "$check" "$@" "$P/exit0.json" "$P/low0.json" --push-recheck "$P/retreat190-0.json" \
  "$P/air190-0.json" "$P/variant192-0.json" "$P/reply193-0.json" "$P/intercept195-0.json" \
  "$E/data/system.zss" "$P/native215-0" > "$P/q215-on217.txt"
cmp "$P/q215-on217.txt" "$P/q215-0.txt"
python3 tools/Q217/separation_mutants.py "$@" "$P/exit0.json" "$P/low0.json" --ground-separation "$P/retreat190-0.json" \
  "$P/air190-0.json" "$P/variant192-0.json" "$P/reply193-0.json" "$P/intercept195-0.json" \
  "$E/data/system.zss" "$P/native217-0"
python3 tools/Q215/native_push_recheck.py --close "$P/close0.json" --peer "$P/peer.json" \
  --archives "$A" --engine "$E" --out "$P/native215-0" --repeat "$P/native215-123"
python3 tools/Q215/push_mutants.py "$@" "$P/exit0.json" "$P/low0.json" --push-recheck "$P/retreat190-0.json" \
  "$P/air190-0.json" "$P/variant192-0.json" "$P/reply193-0.json" "$P/intercept195-0.json" \
  "$E/data/system.zss" "$P/native215-0"
python3 tools/Q213/native_run_brake.py --close "$P/close0.json" --peer "$P/peer.json" \
  --archives "$A" --engine "$E" --out "$P/native213-0" --repeat "$P/native213-123"
python3 tools/Q211/native_active_intercept.py --close "$P/close0.json" --peer "$P/peer.json" \
  --archives "$A" --engine "$E" --out "$P/native211-0" --repeat "$P/native211-123"
python3 tools/Q213/run_brake_mutants.py "$@" "$P/exit0.json" "$P/low0.json" --run-brake "$P/retreat190-0.json" \
  "$P/air190-0.json" "$P/variant192-0.json" "$P/reply193-0.json" "$P/intercept195-0.json" \
  "$E/data/system.zss" "$P/native213-0"
python3 tools/Q211/kill_mutants.py "$@" "$P/exit0.json" "$P/low0.json" --active-intercept "$P/retreat190-0.json" \
  "$P/air190-0.json" "$P/variant192-0.json" "$P/reply193-0.json" "$P/intercept195-0.json" \
  "$E/data/system.zss" "$P/native211-0"
Q8_IKEMEN="$E" python3 -B -m unittest discover -s tools/Q8
```

更早的冻结入口按 [Q215 回放命令](../integration-q215-k/README.md#私有环境复跑) 和[历史门禁](../integration-q205-k/README.md#历史门禁)里的对应命令复核，使用本提交构建的 Release Core。
