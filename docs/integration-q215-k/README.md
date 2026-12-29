# Q215-K　恢复后连续推挤与重新判距

唯一父提交为 [Q213-K](../integration-q213-k/README.md) 的 `e03eb968b3f6cc64e17c7f3ee6b16d62c8be7b73`。新增隐藏入口 [ParsePushRecheckSession](../../core/BattleCore/Combat/SourceActualNeutralProgram.ThirdScan.cs)。在京和古利查力度已经恢复控制、京单向步行、另一侧保持中立的条件下，双方位移都进入后续的原版判距。原 Q213 入口仍在首次地面推挤时拒绝。整包最终闭合仍为 **0/5**。

## 原生顺序

使用两份授权原包及固定 Ikemen GO `5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0`。重新运行两份既有独立 Q193 Linux 原生观察器，程序 SHA-256 为 `8890c8385b0c91c38aa86094ae825661031f2792eb4e7d46f339109dc08ac0db` 和 `8bc78c438aa043c43710b561287339fe3c55323613f1aaabdaa76fa5f8d94994`。每轮 22 组物理键交换两席，**44 场、41,360 拍**。两轮按 [采集脚本](../../tools/Q215/native_push_recheck.py) 中的事件类别和原始顺序逐行比较。

| 每轮范围 | 场数 | 归一化记录 | SHA-256 |
| --- | ---: | ---: | --- |
| 16 组对照及 4 组相邻输入 | 40 | 552,207 | `16c5ac781d00864df464c0299fd8baf787ce7d0c6f80edb057e34e8077f013bc` |
| 板边 | 2 | 27,872 | `8dd72859bf41c4e6b8a666a8121bb580dace592c2bf7586046a6500c7e553e12` |
| 推挤后对手主动拉开 | 2 | 27,586 | `0ae11cde4b840791a87fd95d93ee0049736bd6d38e9bcf00499614ad0c0ecdf9` |

1. 沿用 Q213 的首局开场、Helper、站防、后撤、200 对空和京 5040 → 600。古利查力度在 689 或 690 拍以前后两个物理前方向边沿选中 100。600 实际命中或空挥，双方分别完成受击或刹车、落地。京从 735 拍开始步行，另一侧保持静止。下文拍号从 0 起算，只标记实测样本。
2. 观察器依次调用 action、charUpdate、globalCollision、globalTick。固定引擎 `src/char.go` 第 14524–14801、14910–14940 行先按优先级及角色 ID 处理身体推挤，再判攻击。场内两侧均为正面相向、等权重 100、相同推挤系数、同一比例。每拍先各自执行动作与运动，再检查尺寸和当前显示元素的 Clsn2。使用单精度世界坐标，分别舍入左侧的右边和右侧的左边，正重叠量由双方各承担一半。镜像时改变席位与朝向，几何计算仍按世界左右顺序。
3. `crowd` 中京前进 13 拍。747 拍在 20、Time 13、AIR 20 第 3 元素、Ctrl 真时第一次推挤。748 拍松前，准备阶段切到 0，正文仍读到上一动作的 AIR 20，随后切 AIR 0。原速度 2.6 经 0.85 摩擦留下约 2.21 的位移，引发第二次推挤。古利查力度这两拍是 0、Time 45/46、AIR 0 第 5 元素、Ctrl 真。以京在左席为例，双方横坐标约从 71.142685 / 107.493835，经 73.618256 / 107.618256 到 74.723251 / 108.723251。749 拍归零，中心距 34。
4. 800 拍 X 依次观察到准备、判距、选择、执行及正文结束。按原 −1 中近拳优先于远拳的顺序，中心距减原尺寸 16 和 18 后的整数距离小于 18 才选近拳。该样本读到 0，选 205。802 拍发生真实接触，803 拍才结算 23 伤害、攻方 16 气及受方 13 气。824 拍双方均回到可控 0。对应 12 拍步行的 `edge` 中心距约 34.141151，无推挤也会选 205。
5. `slide` 仅在松键当拍推挤。另一组 `three` 在 600 真命中并完整恢复后，于 762–765 拍连续推挤。最后一拍双方速度均为零，前一拍分别舍入后的正重叠仍为 `0x37800000`（约 0.00001526）。再次求解后中心距约 34.000015，两席一致。把中心距强制设成 34 或在速度清零时跳过碰撞都会改变证据。

## 宿主与反例

- [实时运动](../../core/BattleCore/Combat/SourceActualNeutralProgram.Mixed.cs) 沿用两位角色各自的源正文、AIR、物理和 [ResolvePush](../../core/BattleCore/Combat/SourceActualNeutralProgram.Close.cs)。[恢复检查](../../core/BattleCore/Combat/SourceActualNeutralProgram.ThirdScan.cs) 从各自已验证的返回姿态重算步行和松键，双方各自推进动画时钟。每次推挤都保留双方的新坐标，继续用于下一拍。当前位移记录、时钟、速度和两侧位置在后继 Step 校验，首次 X 之后用留存的物理输入边沿重算选择原点。没有为某个招式写入目标坐标或结果。
- [选择器](../../core/BattleCore/Combat/SourceActualNeutralProgram.Reselect.cs) 在下一次 X 重新走原始距离条件。新能力绑定两侧程序和 `Q215/C/PushRecheck` 存档标记。旧能力默认不写入新字段。拒绝新旧程序或存档混用、错误推挤前坐标、改动重叠量、丢失推挤记录、伪造动画时钟和选招收据、尚未收速时的 X、再次起步或竞争输入。
- 此入口只增加一次连续前行及完整收速后的选择，本轮最长实测 34 个前方向采样。该上限与身体宽度无关。原有 940 拍、六次接触、两次 BB、双前 10 有效及 11 过期继续生效。第七次扫描、连续前 12 拍的追跑和超出已证刹车时机的动作仍拒绝。
- 每轮 32 场接入真实 BattleSession。其中 **24 场**在父入口首次推挤时拒绝，分布在 745、746、747、748、750、762、763 拍。另 **8 场**父入口已能完成。新增入口的 24 场合计 **118 次**地面推挤，单场 1–11 次。30 场地面 X 选 205 并命中，含上述全部推挤场。`clear` 双席的 600 命中后，恢复步行距离不足，地面 X 时中心距约 74.831345，原判距 40，选择 200 落空无支付。808 拍回 0，对手 860 拍再按 X，862 拍命中，863 拍结算 30 伤害，888 拍双方均恢复。

## 明确排除的实测路径

- 两席的 `separate` 与 `hold` 到 748 拍末逐行相同，已经发生两次推挤。749 拍京继续按前，古利查力度同时按后，转入 20 / AIR 21，发生第三次推挤。随后京停步，对方继续后退到 768 拍。800 拍读到 43，选择 200，逐个攻击框均未触及，808 拍回 0。**此分支只有原生证据**。Core 在 749 拍拒绝这组竞争输入。下一步需要将受方独立的后方向历史、20 / 21 运动及返回 0 接到既有追跑收据，才能复验双方都主动移动后的选择。
- `wall` 是同一舞台的另一组自然行走输入。602 拍起双方朝同一世界方向移动，777 拍对手到达 ±600。778–922 拍每席 145 次推挤，受限一侧无法分担，另一侧回到 ±566。930 拍选 205，932 拍接触，933 拍支付，到 939 拍还未完整恢复。该分支仅作原生板边对照。场内均分公式不可沿用到板边，Core 保留原无墙范围、舞台配置及竞争输入拒绝。未开放异重、交叉、转向、KO、换局或其他角色。

## 可复核结果

[RouteCheck](../../tools/Q175/RouteCheck/Program.cs) 使用[独立物理键定义](../../tools/Q175/RouteCheck/ContactCase.cs) 从首局开始执行。原生记录只供断言。每拍对照输入、状态、Ctrl、朝向、动画、坐标、速度、实际攻击、生命、气量、请求及共享随机。使用第二个 Core 实例从该拍前存档重算，比较状态字节、事件、请求和写入。未做 Ikemen 原生存档恢复。

两份原生证据分别对应种子 0、123 的既有源产品。每轮 **32 场、30,080 拍、30,080 次存档复算**，计全场 136 次伤害支付、32 次防御、118 次推挤、790,445 次随机抽取、4,192 次阶段检查、8,320 次按键检查、4,096 次双后检查和 13,642 次预期拒绝。保留原 7000 第 12 个元素的 34 次实际缺图请求。两份输出逐字节相同，SHA-256 为 `d3939f25194314efcc5c7fdf4c18ecf99afad6929f89ee02c31980229d96d09e`。

[单项变异](../../tools/Q215/push_mutants.py) 逐个临时编译并确认原 Q213 首次拒绝仍在，再要求新入口在指定检查点检测到错误。

| 故意引入的错误 | 首个失败样本 | 拍 |
| --- | --- | ---: |
| 松前时漏掉推挤 | slide | 750 |
| 错误位移比例 | crowd | 747 |
| 重算时丢弃受方新位置 | crowd | 748 |
| 缺少推挤记录也放行 | crowd | 748 |
| 沿用较远距离选招 | crowd | 800 |

## 历史门禁

使用同一份 Release Core。冻结 Q213 的 RouteCheck 执行 Q175 至 Q211 的 22 组输入，合计 **534 场、501,960 拍**。本轮 RouteCheck 使用 `--run-brake` 另跑 Q213 的 **40 场、37,600 拍**，输出 SHA-256 为 `f7d1f430f2ce3100d9dddf7726bddb9630d325ec57c76a5a16b13e70804a5b9b`。共 **574 场、539,560 拍**历史输出逐字节一致。另加本轮 32 场后共 606 场、569,640 拍，未重复计算第二轮。Q211 及 Q213 的双原生归一化复核输出也与原记录一致，旧 4 个及 6 个变异仍分别在原检查点失败。

其余 23 份产物逐字节一致，包括 1,280 拍默认摘要 `6B70C53CBC6D6DFB7A58B8AE90119C11CD189B154DCFC1E7EAC4B42760323406`。Q8 通过 82 项，树仍为 `a7595340493dc4fcea52ae92be17837ee5c3fead`。本轮未跑全仓测试。重新编译 Core 时仍有原 `BattleSimulation.SourceObjects.cs` 第 152 行 CS8602 警告。

## 私有环境复跑

按 [Q213 私有环境说明](../integration-q213-k/README.md#私有环境复跑) 准备私有目录 P、授权 ZIP 目录 A、固定引擎 E、两份独立观察器、原有动作产品及冻结结果。下述命令从仓库根运行。变异脚本使用 Linux 临时目录，需可用的 .NET 8 SDK。输出目录必须是新路径。若已有两份采集，可省略 `--source` 和其后的两个目录进行复核。

```sh
set -eu
umask 077
export PYTHONPATH="$PWD/tools/MugenImporter" PYTHONDONTWRITEBYTECODE=1
set -- "$P/pair0.json" "$P/subject.json" "$P/peer.json" "$P/cast.json" "$P/fall0.json" "$P/session0.json"
set -- "$@" "$P/x0.json" "$P/recast0.json" "$P/close0.json" "$P/release0.json" "$P/launch0.json" "$P/route0.json"
dotnet build tools/Q175/RouteCheck -c Release -p:NuGetAudit=false -p:RunAnalyzers=false
check=tools/Q175/RouteCheck/bin/Release/net8.0/RouteCheck.dll
python3 tools/Q215/native_push_recheck.py --close "$P/close0.json" --peer "$P/peer.json" --archives "$A" --engine "$E" \
  --source "$P/native193-0" "$P/native193-123" --out "$P/native215-0" --repeat "$P/native215-123"
for seed in 0 123
do
  dotnet "$check" "$@" "$P/exit0.json" "$P/low$seed.json" --push-recheck "$P/retreat190-$seed.json" \
    "$P/air190-$seed.json" "$P/variant192-$seed.json" "$P/reply193-$seed.json" \
    "$P/intercept195-$seed.json" "$E/data/system.zss" "$P/native215-$seed" > "$P/q215-$seed.txt"
  tail -1 "$P/q215-$seed.txt"
done
cmp "$P/q215-0.txt" "$P/q215-123.txt"
sha256sum "$P/q215-0.txt"
dotnet "$check" "$@" "$P/exit0.json" "$P/low0.json" --run-brake "$P/retreat190-0.json" \
  "$P/air190-0.json" "$P/variant192-0.json" "$P/reply193-0.json" "$P/intercept195-0.json" \
  "$E/data/system.zss" "$P/native213-0" > "$P/q213-on215.txt"
cmp "$P/q213-on215.txt" "$P/q213-0.txt"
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

更早的冻结入口按 [Q213 回放命令](../integration-q213-k/README.md#私有环境复跑) 和[历史门禁](../integration-q205-k/README.md#历史门禁)里的对应命令复核，使用本提交构建的 Release Core。
