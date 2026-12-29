# Q221-K　靠墙一侧仍可部分移动时的推挤

唯一父提交是 [Q219-K](../integration-q219-k/README.md) 的 `53f80beb7410178b709837e51975b10d0cd5064b`。隐藏入口 [ParsePartialWallSession](../../core/BattleCore/Combat/SourceActualNeutralProgram.Wall.cs) 复用原先的双席开场、源站姿、近远选择、地面碰撞和板边击退。新增一条物理边沿，允许古利查力度在京松前之前松后。正式名册、可见性、现代对战和联网规则不变。整包闭合 **0/5**。

## 原生结论

固定 Ikemen GO `5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0` 的 `src/char.go` 第 14733–14800 行先按权重移动，限制在场地内，再比较**实际移距**和各方份额。等重、相同优先级、推挤因子为 1 时，一方实移加 0.0001 仍小于其份额，另一方就按整个重叠量为目标补移。靠墙一侧已经走完的那部分会保留，两个前缘之间因此能留下空隙。

以 `brake` 京在左席为例，帧号从 0 起。真实首局经 Helper、近拳、恢复和第 590 拍古利查力度同时按「下」与 X 的短暂姿态切换。602 拍起京按前，古利查力度按后。776 拍受方先松后，从 20、AIR 21 转为 0、AIR 0，原 0 的 VelSet 清零。京仍在 20 向前。两侧执行完动作后，按显示元素的 Clsn2 和原身体前宽计算重叠。以下是单精度值的十进制近似。

| 拍 | 京 / 对手推挤前 X | 重叠量 | 京 / 对手推挤后 X | 阶段 |
| ---: | ---: | ---: | ---: | --- |
| 777 | 564.670227 / 596.593872 | 2.076355 | 563.632080 / 597.632080 | 各让一半 |
| 778 | 566.232056 / 597.632080 | 2.599976 | 564.932068 / 598.932068 | 各让一半 |
| 779 | 567.142090 / 598.932068 | 2.210022 | 564.932068 / 600 | 京松前，余速仍引发推挤 |

779 拍受方按等分应移动约 1.105011，距边界只剩 1.067932。京总计后退 2.210022，前缘距离留下约 1.067932。此后京再后退 6 拍并松开，含制动滑动共移动 17.125。888 拍 −1 读取的整数前缘距离为 18，选出 200。若只让京补足受方走不完的余量，会抹掉这个空隙，距离会变为 17，选错为 205。

## 双席实测

复用两份独立的 Q193 Linux 观察器与已授权原包。观察器 SHA-256 分别为 `8890c8385b0c91c38aa86094ae825661031f2792eb4e7d46f339109dc08ac0db` 和 `8bc78c438aa043c43710b561287339fe3c55323613f1aaabdaa76fa5f8d94994`。[采集脚本](../../tools/Q219/native_wall.py) 从首拍输入物理按键，只压缩新生成的私有观察文件。每轮 10 组、双席共 **20 场、18,800 拍**，归一化后每轮 275,946 行，完全一致。SHA-256 为 `d2b3dab5990c150f6689e51808ca9f0373e5b0b6889d483bacc238940aa92654`。脚本核对原包身份、松键前共同前缀、状态阶段、原步速、摩擦、朝向、AIR、推挤、判距、碰撞及写入顺序。

下表 8 组由 Core 接通。分离时京在松前 8 拍后按后，全部于 888 拍按 X。镜像时按世界左右顺序核对位移。

| 组 | 受方松后 | 京松前 | 部分受限拍 | 京再按后拍数 | 整数距离 | 选招 | 结果 | 双方可控 0 |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | --- | ---: |
| brake | 776 | 779 | 779 | 6 | 18 | 200 | 命中 | 912 |
| near | 774 | 781 | 781 | 6 | 17 | 205 | 命中 | 912 |
| far | 775 | 780 | 780 | 6 | 18 | 200 | 命中 | 912 |
| repin | 777 | 779 | 778 | 6 | 17 | 205 | 命中 | 912 |
| touch | 776 | 779 | 779 | 13 | 35 | 200 | 命中 | 912 |
| whiff | 776 | 779 | 779 | 14 | 38 | 200 | 落空 | 896 |
| stop | 776 | 779 | 779 | 0 | 1 | 205 | 命中 | 912 |
| stride | 776 | 780 | 779 | 6 | 17 | 205 | 命中 | 912 |

- `repin` 和 `stride` 在步行中用掉剩余空间，松前拍又发生一次完全贴墙推挤。其余 6 组在制动时才用完剩余空间。双席共 60 次推挤，40 次等分、16 次部分受限、4 次完全受限。
- 选招来自原 −1 读取的双方当前前缘距离，命中来自实际 AIR 攻击框和受方受击框。14 次命中在 890 拍进入 5000，891 拍按顺序写入攻方气量 +16、受方伤害 23 和气量 +13，随后沿原板边回推和 5000 → 5001 → 0 返回。末拍双方生命 / 气量分别为 1000 / 32、904 / 176。两次落空没有新的支付，末拍分别为 1000 / 16、927 / 163。

### 两个原生可达的拒绝对照

- `free` 在 777 拍松后、778 拍松前。受方尚能承担完整的一半，停在约 599.937073。原生 205 命中后到 901 拍才随 5001 的位移触墙，京从 902 拍才出现横向回推。Core 在 778 拍拒绝未形成贴墙的停止。下一缺口是这种**受击中途才触墙**的回推时钟。
- `early` 在 773 拍松后，剩余约 10.6062。原生在 782 拍仍能产生部分受限推挤并在之后选中 205。Core 在 773 拍拒绝超出本轮提前松键范围的输入。原生两组各两席均完整运行，Core 仅验证拒绝前缀，拒绝拍用实时状态与读档状态分别检查。

## Core 实现与回归

- 冻结版 Q219 Core 在 `brake` 的 776 拍抛出 `Unsupported paired walk`。新 [RouteCheck](../../tools/Q175/RouteCheck/WallCases.cs) 仍逐场确认旧解析入口在受方先松后时拒绝。受方的方向边沿 `PeerStop` 独立保存。双方都必须使用新能力。存档标识为 `Q221/C/PartialWall`，原存档省略新字段。
- [实际步进](../../core/BattleCore/Combat/SourceActualNeutralProgram.Mixed.cs) 用本拍物理按键和先前已结算的状态，执行两侧动作，再按世界坐标依次处理推挤和边界。复算沿用同一个 [ResolvePush](../../core/BattleCore/Combat/SourceActualNeutralProgram.Close.cs)，按各自的松键边沿恢复两个 AIR 时钟。选招使用推挤及分离后的实际位置。运行时不读取采集文件，不写入预设的目标坐标。
- 仅双席等重、同优先级、原朝向及地面形态。受方先松键时必须仍有空间，距边界最多为受方原后退步长的 4 倍，且前一拍没有推挤。只允许京继续一次，最多 7 拍，受方已经贴墙后须松前。停步当拍必须确有推挤并抵达边界。4 和 7 分别限定这次验证的距离与追赶时长。最初的共同移动、静止期、后退和 X 沿用 Q219 的限制。每场上限仍为 940 拍、6 次接触、2 次 BB。拒绝未证实的异重、交叉、转向、板边防御与换局。
- 两轮 Core 分别对照两套原生采集和导入种子 0、123 的对应产品。每轮完整 16 场 15,040 拍，另有 4 个拒绝前缀 3,102 拍，共 **18,142 次拍前存档复算**。使用独立模拟实例比较状态字节、请求、事件、写入次序和随机状态。原生只做独立重跑。完整组共享随机合计 394,636 次抽取。包含前缀在内共 54 次伤害结算、594 项预期拒绝。检查了能力串用、过早放开、方向重按、超出追赶范围、改动松键时间、推挤前位置与重叠量、出拳原点以及时间上限。两份输出字节一致，SHA-256 为 `966f24ebaac9f5984721398d4b3895c86b1100fcbc39d71f3bb3811ff7c87391`。

[独立编译的变异测试](../../tools/Q219/partial_mutants.py) 在 `brake` 左席逐项检验首次失败拍，5 项全部检出。

| 故意引入的错误 | 首次失败拍 |
| --- | ---: |
| 未触墙就让一侧承担整个重叠量 | 777 |
| 忽略仍有可移动空间的受限推挤 | 779 |
| 从自由一侧应移动的总量中扣掉受限侧已移距离 | 779 |
| 把角落容差从 0.0001 改到 0.05 | 779 |
| 选招时漏掉一单位间距 | 888 |

使用同一 Release Core 和冻结版 Q219 RouteCheck，Q175–Q217 的 25 组历史入口 **622 场、584,680 拍**逐字节一致。Q219 原有 **16 场、15,040 拍**也已用新旧检查器分别复跑，均为 `c30db376a93c672c76d7fd50ea23200184645da569919b6a35411f7ff8913d74`，原两轮归一化摘要不变。总计 638 场旧路径，加本轮 16 场完整路径，共 **654 场、614,760 拍**，不重复计第二轮、额外检查器和拒绝前缀。其余 23 份旧输出逐字节一致，默认 1,280 拍摘要 `6B70C53CBC6D6DFB7A58B8AE90119C11CD189B154DCFC1E7EAC4B42760323406`。Q8 的 82 项通过，树 `a7595340493dc4fcea52ae92be17837ee5c3fead`。Q219、Q215、Q217 的 15 项旧变异保持原首次失败位置。Q215 只调整推挤调用的变异匹配串。未运行全仓测试，原 `BattleSimulation.SourceObjects.cs` 第 152 行 CS8602 编译警告保留。

## 私有环境复跑

按 [Q219 准备说明](../integration-q219-k/README.md#私有环境复跑) 准备私有目录 P、原包目录 A、固定引擎 E、先前两套 Linux 观察器和源产品。以下从仓库根运行。新观察器输出目录必须尚不存在。如已采集，可省去 `--source` 和它的两个目录。新采集写为私有 gzip 文件，旧路径继续读取原文件。

```sh
set -eu
umask 077
export PYTHONPATH="$PWD/tools/MugenImporter" PYTHONDONTWRITEBYTECODE=1
export CreateHardLinksForCopyLocalIfPossible=true CreateHardLinksForCopyFilesToOutputDirectoryIfPossible=true
dotnet build tools/Q175/RouteCheck --artifacts-path "$P/build221" -c Release \
  -p:RunAnalyzers=false -p:NuGetAudit=false -p:DebugType=None -p:UseAppHost=false
check="$P/build221/bin/RouteCheck/release/RouteCheck.dll"
python3 -B tools/Q219/native_wall.py --partial --engine "$E" --archives "$A" \
  --close "$P/close0.json" --session "$P/session0.json" --peer "$P/peer.json" \
  --prior "$P/native215-0" "$P/native215-123" --source "$P/native193-0" "$P/native193-123" \
  --out "$P/native221-0" --repeat "$P/native221-123"
set -- "$P/pair0.json" "$P/subject.json" "$P/peer.json" "$P/cast.json" "$P/fall0.json" "$P/session0.json"
set -- "$@" "$P/x0.json" "$P/recast0.json" "$P/close0.json" "$P/release0.json" "$P/launch0.json" "$P/route0.json" "$P/exit0.json"
for seed in 0 123
do
  dotnet "$check" "$@" "$P/low$seed.json" --partial-wall "$P/retreat190-$seed.json" \
    "$P/air190-$seed.json" "$P/variant192-$seed.json" "$P/reply193-$seed.json" \
    "$P/intercept195-$seed.json" "$E/data/system.zss" "$P/native221-$seed" > "$P/q221-$seed.txt"
  tail -1 "$P/q221-$seed.txt"
done
cmp "$P/q221-0.txt" "$P/q221-123.txt"
sha256sum "$P/q221-0.txt"
dotnet "$check" "$@" "$P/low0.json" --wall-separation "$P/retreat190-0.json" \
  "$P/air190-0.json" "$P/variant192-0.json" "$P/reply193-0.json" "$P/intercept195-0.json" \
  "$E/data/system.zss" "$P/native219-0" > "$P/q219-on221.txt"
cmp "$P/q219-on221.txt" "$P/q219-0.txt"
python3 -B tools/Q219/partial_mutants.py "$@" "$P/low0.json" --partial-wall "$P/retreat190-0.json" \
  "$P/air190-0.json" "$P/variant192-0.json" "$P/reply193-0.json" "$P/intercept195-0.json" \
  "$E/data/system.zss" "$P/native221-0"
Q8_IKEMEN="$E" python3 -B -m unittest discover -s tools/Q8
```

其余旧入口和变异参照 [Q219](../integration-q219-k/README.md#私有环境复跑)、[Q217](../integration-q217-k/README.md#私有环境复跑) 及 [Q205](../integration-q205-k/README.md#历史门禁)，用本次构建的 Core 对比冻结输出。
