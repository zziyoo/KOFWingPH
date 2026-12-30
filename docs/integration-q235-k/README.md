# Q235-K　京首次远拳落空后的完整方向重输

父提交为 [Q233-K](../integration-q233-k/README.md) 的 `ca47226cc09db8075ca321fa918fe93a63d52f73`。新增隐藏入口 [ParseReentrySession](../../core/BattleCore/Combat/SourceActualNeutralProgram.BufferRestart.cs) 允许京在这一混合首局里完整重输前、后、前、X。**首次 200 落空后，剩 0 或 999 气的回退和后续恢复已进入 BattleSession。** 另在原生引擎证明了保留 1000 气直至后一次 X 所需的不同输入。该高气量前缀未接入这个 Core 入口。整包闭合仍为 **0/5**。

## 物理输入与源顺序

使用授权的 KyoOrochiType 和 Krizalid，固定 Ikemen GO `5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0`。拍号从零开始。两席交换后按京的朝向重建物理左右键。第一次超杀 F198 发动，F246 分配 Helper 58，F248 接触，F249 付 250 伤害与 150 受方气量。开场和受方完整起身沿用原入口。

在标准间距中京从 F386 起前进 50 拍，对手从 F432 起前进 61 拍。F480 前，F481 至 F492 后，F493 前，F494 松前按 X。京剩 0 或 999 气，首次 200 在 F496 至 F498 落空，F502 回到 0，首次 Helper 付款记录保留。

| 拍 | 本次样本 | 原生与 Core 核对 |
| ---: | --- | --- |
| 515 | 前 | 20 的第 1 拍，AIR 20，京的归一化 X 为 99.269867 |
| 516 | 后 | 20 的第 2 拍，AIR 21，X 为 96.769867。Q233 在这次换向拒绝 |
| 517 | 前 | 20 的第 3 拍，AIR 20，X 为 99.369865。中间的后方向已清除双前前缀 |
| 518 | 松前按 X | 先从 20 制动到 0，再评估 −1。原生缓冲同时含 x 与 Orochinagi，前缘整数距离 36，进入 200 的第 1 拍 |
| 520 | 攻击框重叠 | 受方进入 5000，此拍尚未扣血 |
| 521 | 一次结算 | 京加 16 气至 16 或 1015，受方生命从 950 到 927，气从 150 到 163 |
| 531、534、542 | 硬直与恢复 | 受方进入 5001、京回到 0、受方回到 0，按此顺序完成 |

开局 1000 时将重输整体提前或延后一拍，分别在 F517 / F519 出拳，F519 / F521 接触，受方 F541 / F543 恢复。另让双方初次接近各少走一拍，F518 前缘整数距离变为 42，0 和 999 气均选择 200 并落空，F526 收招，无新增支付。

[源控制器](../../core/BattleCore/Combat/SourceActualNeutralProgram.cs) 的 −1 顺序由两处超杀候选（行 490、511）和近远 X（行 1090、1101）共同决定。两处超杀都会读取同一命令并求值最大生命与当前生命之比。开发时，放入真实命令后旧普通技宿主在 F518 报未支持的算术。只覆盖 511 仍在更早的 490 失败。现在仅在新入口读到绑定的组合命令、剩余气量与开局扣款一致且不足门槛时，对该生命比表达式求值。未改普通取消规则，低生命和其他变量模式未经验证。

[输入历史](../../core/BattleCore/State/SourceNormalSequence.cs) 在实际收到后方向时才保存其边沿。恢复和实时判定共享 [命令时钟](../../core/BattleCore/Input/SourceReleaseClock.cs) 和双前时钟，先核对已消费的上次输入，再计算新输入。换向保留 20 的状态时钟，动画依各自的 AIR 重启，位移及摩擦使用角色所属的源运动。只纳入中场、对手静止、上一次普通技没有命中或防住且已完全收招的单次重输。存档版本为 `Q235/C/Reentry`，旧版本省略新字段。运行时不读原生记录，也没有按采集帧号选招。

## 1000 气何时可以使用

| 输入区别 | 实际原生结果 | 本轮 Core 边界 |
| --- | --- | --- |
| 开局 2000，保留 F480 前 | F494 已花完剩余 1000 气进入 2000，F518 虽再次识别完整指令，仍在 2000 第 25 拍，不能再起手。Helper 59 于 F544 接触、F545 付款 | 新入口拒绝该开局气量，原 Q169、Q170 入口保留 |
| 开局 1999，只省去 F480 前 | F494 仅 x，200 落空。F518 完整重输，999 气回退 200，距离 39，仍落空 | 新入口实测在 F481 拒绝缺前置方向的后方向，读档后相同 |
| 开局 2000，也只省去 F480 前 | F494 同样首次 200 落空。F518 余 1000 气，进入 2000 并扣至 0。F552 转 2010，F566 分配 Helper 59，F568 接触，F569 受方生命 950 → 700、气 150 → 300 | 只作原生与命令组件对照，未在 Core 跨越此前缺失的前缀 |

最后一行中，原生有 21 次新子体绑定，最后一次显示子体状态 2020 的观察拍为 F617。京 F636 回 0，受方经历 5000、5030、5050、5100、5101、5110、5120 后 F705 回 0。全场扣气仅 F198 和 F518 两次，接触和受方支付分别归属 58 和 59。原有重召唤宿主要求上一条攻击从受验证的方向前缀开始，无法保留一次独立普通技落空后再开始这一新召唤。下一缺口是允许前一拳只读 x 的合法输入前缀，并在保留其空挥历史时切换至第二次施放的宿主。

另测后、前、后、X 和前、后、X，均只识别 x。前、后、后、前、X 实际也能识别完整命令，但不在本轮接通范围。三种输入在新入口分别于首个后方向、缺失回前的 X、第二个后方向明确拒绝。没有开放任意多拍重输、第三次施放、板边交叉、其他角色、KO 或换局。沿用 940 拍、六接触、两次 BB 上限。无墙路线的验证驱动在 700 拍检查收尾并验证终止拒绝。

## 证据与回放

- [采集与断言](../../tools/Q219/native_reentry.py) 复用 Q193 的两套独立构建，SHA-256 分别为 `8890c8385b0c91c38aa86094ae825661031f2792eb4e7d46f339109dc08ac0db` 和 `8bc78c438aa043c43710b561287339fe3c55323613f1aaabdaa76fa5f8d94994`。每轮原生 12 组双席共 24 场、22,560 拍。两轮 329,928 行归一记录一致，摘要 `51b667f334b95d225fa22053789c1fd1e3e0a6929b0eb96abc144ed95a2f77ae`。核验脚本沿用 Q231 的几何和位移复算，补充原始后退速度、方向变化、余额与两次超杀的独立计数。原生未执行存档恢复。
- [命令检查](../../tools/Q175/RouteCheck/ReentryCases.cs) 每轮按 24 场分别从 F480 采样到 F539，共 1,440 次扫描、40 次完整匹配。6 次开局气量拒绝，4 次缺前置方向的实时及读档拒绝。所有命令观察只作后验对照。
- [混合会话](../../tools/Q175/RouteCheck/WallCases.cs) 每轮为 6 组双席，实际从 5900 开始，12 场共 8,400 拍。每拍 BattleSession.StepExact 对照独立实例在拍前存档上的 Step，核对状态字节、请求、事件、支付顺序及输入前状态未改动。原生还逐拍核对根状态、时间、控制、朝向、AIR 元素、位型位置与速度、变量、定格、生命、气量、声音和共享随机游标。共 218,236 次随机推进，624 次会话预期拒绝。总共 8 次普通命中、16 次普通落空、20 次伤害支付（含 12 次 Helper 58）。这 12 场不含高气量原生对照。
- Q233 的旧入口只使用 1000 初始气，红例在这一相同开局下验证方向边界。1999 的新场次另按自身的真实气量与原生对照。产品生成种子分别为 0 与 123，比赛种子均为 1。Core 两轮输出 SHA-256 均为 `5014bf005730ce05fa3e1172c97e8be508ef6361376b49b889268736c4b26c1d`。

[变异测试](../../tools/Q219/reentry_mutants.py) 每次只修改私有副本中的一个条件，并按旧版明确拒绝和本版首个偏差拍同时判定。7 项均检出。

| 变异 | 用例 | 首个偏差 |
| --- | --- | ---: |
| 后退沿用前进步幅 | repeat | 517 |
| 反向按键后仍保留双前 | repeat | 517 |
| 从命令时钟删除新后方向 | repeat | 518 |
| 丢弃已识别命令 | repeat | 518 |
| 999 气时跳过生命比求值 | below | 518 |
| 放大攻击范围让第二拳假命中 | outside | 520 |
| 重复发放命中气量 | below | 521 |

## 历史门禁

Q233 和 Q231 的两组原生记录均重新验算。Q233 冻结及本版检查器加载新 Core 后输出均为 `435129b29a9981bb787768e0889df0a246ee7d6dc2ea2c13eff3fbac8ee7d08c`，保留 F516 旧拒绝。Q231 冻结输出为 `195d2325dd22e71e98509161a049a25850ec1d3310bc090cdec9631ce2ecc3eb`。Q170 的 999/1000 气路径保留 9,800 拍和 876 项拒绝，SHA-256 为 `e90925c981fe712765971a74d061f26284eb00bfee51976e87ef9df07e1c077c`。

Q175 至 Q233 共 33 组旧检查，800 场、743,360 拍，输出均与父版逐字节一致。加入本轮 12 场后，按各版完整路线计 812 场、751,760 拍。未重复计入第二轮、命令检查或拒绝前缀。另 23 份历史输出逐份一致，包括默认 1,280 拍的 `6B70C53CBC6D6DFB7A58B8AE90119C11CD189B154DCFC1E7EAC4B42760323406`。适配了 Q233 变异脚本的一处方法签名，8 项旧变异均在原指定拍检出。Q8 树 `a7595340493dc4fcea52ae92be17837ee5c3fead` 未变，82 项通过。未跑全仓测试，既有 `BattleSimulation.SourceObjects.cs` 第 152 行 CS8602 警告仍在。

## 私有环境复跑

按 [Q233 的准备说明](../integration-q233-k/README.md#私有环境复跑) 设置 A、E、P，沿用其源产品和 Q193 的两套原生构建。原生目录需为新路径。使用既有私有证据复核时去掉 `--source` 及其两个参数。

```sh
set -eu
umask 077
export PYTHONPATH="$PWD/tools/MugenImporter" PYTHONDONTWRITEBYTECODE=1
export CreateHardLinksForCopyLocalIfPossible=true CreateHardLinksForCopyFilesToOutputDirectoryIfPossible=true
dotnet build tools/Q175/RouteCheck --artifacts-path "$P/build235" -c Release \
  -p:RunAnalyzers=false -p:NuGetAudit=false -p:DebugType=None -p:UseAppHost=false -p:ProduceReferenceAssembly=false
check="$P/build235/bin/RouteCheck/release/RouteCheck.dll"
python3 -B tools/Q219/native_reentry.py --engine "$E" --archives "$A" \
  --close "$P/close0.json" --session "$P/session0.json" --peer "$P/peer.json" \
  --source "$P/native193-0" "$P/native193-123" \
  --out "$P/native235-0" --repeat "$P/native235-123"
set -- "$P/pair0.json" "$P/subject.json" "$P/peer.json" "$P/cast.json" "$P/fall0.json" "$P/session0.json"
set -- "$@" "$P/x0.json" "$P/recast0.json" "$P/close0.json" "$P/release0.json" "$P/launch0.json" "$P/route0.json" "$P/exit0.json"
for seed in 0 123
do
  dotnet "$check" "$@" "$P/low$seed.json" --reentry "$P/retreat190-$seed.json" \
    "$P/air190-$seed.json" "$P/variant192-$seed.json" "$P/reply193-$seed.json" \
    "$P/intercept195-$seed.json" "$E/data/system.zss" "$P/native235-$seed" > "$P/q235-$seed.txt"
  tail -1 "$P/q235-$seed.txt"
done
cmp "$P/q235-0.txt" "$P/q235-123.txt"
sha256sum "$P/q235-0.txt"
python3 -B tools/Q219/reentry_mutants.py "$@" "$P/low0.json" --reentry \
  "$P/retreat190-0.json" "$P/air190-0.json" "$P/variant192-0.json" "$P/reply193-0.json" \
  "$P/intercept195-0.json" "$E/data/system.zss" "$P/native235-0"
dotnet "$check" "$@" "$P/low0.json" --buffer-restart "$P/retreat190-0.json" \
  "$P/air190-0.json" "$P/variant192-0.json" "$P/reply193-0.json" "$P/intercept195-0.json" \
  "$E/data/system.zss" "$P/native233-0" > "$P/q233-on235.txt"
cmp "$P/q233-on235.txt" "$P/q233-0.txt"
python3 -B tools/Q219/buffer_restart_mutants.py "$@" "$P/low0.json" --buffer-restart \
  "$P/retreat190-0.json" "$P/air190-0.json" "$P/variant192-0.json" "$P/reply193-0.json" \
  "$P/intercept195-0.json" "$E/data/system.zss" "$P/native233-0"
Q8_IKEMEN="$E" python3 -B -m unittest discover -s tools/Q8
```

其余历史命令沿用 Q233 及其引用的私有输入。在独立目录中为冻结检查器加载本版 Release Core，保持原参数和输出流，再逐份使用 cmp 核对父版留存结果。
