# Q187-K　防御结束后的中立移动与连续后撤步

在隐藏的京对古利查力度会话里，**京回到 0 以后仍能完成前一次按后留下的 BB，也能在两次落地之间重新输入完整的 BB**。两次后撤后前走同样的 82 拍，在相同的第 781 拍按 X，京可以根据实际落点选出 205 或 200。两个角色随后各命中一次并回到可控的 0。

唯一父提交为 [Q186-K](../integration-q186-k/README.md) 的 `d2eea571beda6da130484022e959406a0c808c30`。本次只改显式启用的原包导入入口。两名角色仍隐藏，完整角色最终链接 **0/5**。未改正式名册、可见性或现代对战的移动与转向。

## 两席原生结果

原生使用固定 Ikemen GO `5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0` 和授权原包。双方槽 1、随机种子 1，京初始 1000 气，对方 0 气。每场都从真实开场经过 Helper 命中、受方起身、低气量回退和普通攻击。古利查力度按下再下加 X 进入 400。京第 592 拍首次按后，120 交给 150，第 593 拍松开并完成防御支付，京 23 气、对方 171 气，削血 0。第 610 拍脱离站防硬直。拍号从零开始，只用于描述输入和核对观测。

以下为京在上述按键之后的所有后方向区间，左闭右开。各行在左右席上得到相同的选招和交接拍号。

| 场景 | 后方向区间 | 进入 105 | 落地 106 | 106 回 0 | 前走后 X 拍号与选招 |
|---|---|---|---|---|---|
| neutral | [606,608) [616,617) | 616 | 634 | 638 | 712 → 205 |
| walk-release | [611,612) [613,614) | 613 | 631 | 635 | 712 → 205 |
| outside | [605,608) [616,619) | 无 | — | — | 680 → 205 |
| fresh | [616,619) [626,627) | 626 | 644 | 648 | 712 → 205 |
| late | [616,619) [627,630) | 无 | — | — | 680 → 205 |
| held | [616,618) [619,630) | 619 | 637 | 641 | 712 → 205 |
| twice | [606,608) [616,617) [640,641) [642,643) | 616、642 | 634、660 | 638、664 | 781 → 205 |
| twice-limit | [611,612) [613,614) [637,639) [647,648) | 613、647 | 631、665 | 635、669 | 781 → 200 |
| twice-fresh | [616,617) [618,619) [641,643) [644,645) | 618、644 | 636、662 | 640、666 | 781 → 200 |
| twice-late | [606,608) [616,617) [640,641) [651,653) | 616 | 634 | 638 | 712 → 200 |

- 后方向的有效期从首按算起。先检查第二个有效边沿，再处理过期。所以相隔 10 拍能完成 BB，11 拍则启动新的后走。按住不会续期，已触发 BB 的按键继续保持 11 拍只起跳一次。
- 静止路径在 140 自然结束后进入 0。制动路径在 20 松后回 0 的首拍仍带局部速度约 −1.80625。两者再按后均先准备 20，原始 −1 在 20 的正文前选择 105。前两拍沿用进入时的水平速度。AIR 105 第二元素触发速度赋值，水平 −5.8、竖直 −4，重力 0.56。落地读取当拍积分前的位置与速度。106 进入时清速度和高度，落尘一次，AIR 播完回可控 0。每次 BB 各发出 S5,1 和 S4,0 请求。
- 京在 682、714 或 783 接触，古利查力度在 737、769 或 829 接触。双方各在相应接触的下一拍结算，第一次扣 23，攻守加气 16 和 13，第二次扣 30，加气 21 和 18。终场京 970 血、57 气，对手 904 血、205 气。两个后撤都未新增接触或重复支付。

## 调度、恢复与拒绝

[ParseNeutralRetreatSession](../../core/BattleCore/Combat/SourceActualNeutralProgram.NeutralRetreat.cs) 复用同一组持有者、固定系统源和 [Q185 编译器](../../tools/Q185/retreat_product.py)。源 CMD 104 行给出 B, B 窗口，−1 第 1080 行选择 105。两段状态正文来自角色源 501、529 行。共用的 [DashBody](../../core/BattleCore/Combat/SourceActualNeutralProgram.GuardWalk.cs) 执行有序控制器和 AIR 时钟。运行时输入只有真实方向与按键，宿主没有任何对局拍号、按场景设置的位置或原生轨迹读取。

防御结算退役时，原记录保持封存。[中立运动记录](../../core/BattleCore/State/SourceNeutralMotion.cs) 接过 [方向时钟](../../core/BattleCore/Input/SourceDoubleTapClock.cs)，只在物理按下和松开时记录区间。普通走动和停止仍由原有混合宿主执行。无攻击判定且距离安全的后撤期间，双方根依次执行，共用随机流。只有在京已回到静止 0 且松开后方向时，前走才能将控制权交还普通技调度。

新检查点为 `Q187/C/NeutralRetreat`。旧入口省略新增字段。重算从防御摩擦的终点开始，按角色速度、制动、方向边沿、AIR、重力及落地条件重建运动，核对时钟、动作、位置和已完成的后撤记录。负例包括异版所有者混用、漏掉运动记录、重签后篡改方向时钟或释放点、伪造起跳和着地、重复使用第一次完成记录、空中重新按后、过早前走和重叠攻击。

**验证边界**仍为 940 拍和六次接触。只承接此次首次接触站防后、无反击且防御记录内没有 BB 的中立交接。交接后最多四段按后、两次 BB，普通后走连续最多 3 拍，已完成指令的按键可持续至窗口长度加一。第二次落地后禁止再按后。未接入后撤与对手攻击交叠、空中改向、前走后再开新一轮后撤、换边、墙边、KO、换局或第三角色。下一步应先在原生取证对手在 105 或 106 期间逼近时的碰撞和防御资格。当前后撤源仅带动作时长，不能据此推断受击框。保留旧缺图 `7000,11` 的缺失请求，不验收渲染和混音。

## 复验结果

- 先用 Q186 的采集器独立构建并复跑静止和制动对照各两席，两轮每轮 49,042 行与 Q186 的旧观测逐行相同。Q186 的原入口拒绝本次全部 20 场，4 场在第 613 拍，16 场在第 616 拍。
- [新观测器](../../tools/Q187/native_neutral.py) 将输入、命令和控制器检查扩至第 674 拍。两次独立构建和原生采集，每轮 20 场、18,800 拍、22 次 BB。257,814 条归一化观测逐行相同，SHA-256 为 `be437d80d5049c650f37a4f57b92f2fa6880d5556d67666d405958f66bf09263`。过滤扩展探针后，上述四场仍与旧观测一致。
- 用 `PYTHONHASHSEED=0/123` 重新生成后撤步产品，与运行中使用的冻结输入逐字节一致，SHA-256 为 `163528ab51f41446e1be2fa6f4ab75860bdc6b9e350665edb38c839d01230eb1`。
- [输入用例](../../tools/Q175/RouteCheck/ContactCase.cs) 和 [逐拍对照](../../tools/Q175/RouteCheck/Program.cs) 分开。每轮由 BattleSession.StepExact 执行 18,800 拍，并由独立 BattleSimulation 逐拍读取动作前的 Core 检查点重算 18,800 次，比较状态字节、事件与请求。核对原生方向、命令、根状态和前态、时钟、控制权、AIR、位置速度、碰撞、气血、支付顺序与共享随机。原生从开场跑两轮，未做原生存档还原。
- 两轮 Core 的输出 SHA-256 同为 `09929501fc8dc8867e932ee31d9f5af0b94a70f01ddbf2658d699f1ca2ae29cc`。每轮 6 场双后撤、10 场单后撤、4 场只后走。全场共 80 次伤害支付、20 次防住、0 次推挤、20 次缺图请求、494,950 次共享随机推进。共检查 3,400 次双方按键、1,284 次方向时钟，通过 4,747 次拒绝检查。
- 授权原包、私有生成产品、原始轨迹和运行二进制均留在云端私有目录。

## 复跑

从仓库根运行。按 [Q186 私有环境说明](../integration-q186-k/README.md#复跑) 准备 Go、Python、.NET 8，以及干净引擎 E、授权原包目录 A、仓库外私有目录 P。P 中保留各阶段产品、原生基线和原输出。两份新原生目录和两个 Q187 用的 retreat 输出文件必须尚不存在。

```sh
set -eu
umask 077
export PYTHONPATH="$PWD/tools/MugenImporter" PYTHONDONTWRITEBYTECODE=1
set -- "$P/pair0.json" "$P/subject.json" "$P/peer.json" "$P/cast.json" "$P/fall0.json" "$P/session0.json"
set -- "$@" "$P/x0.json" "$P/recast0.json" "$P/close0.json" "$P/release0.json" "$P/launch0.json" "$P/route0.json"
dotnet build tools/Q175/RouteCheck -c Release -p:NuGetAudit=false -p:RunAnalyzers=false
check=tools/Q175/RouteCheck/bin/Release/net8.0/RouteCheck.dll
python3 tools/Q187/native_neutral.py --archives "$A" --engine "$E" --out "$P/native187-0"
python3 tools/Q187/native_neutral.py --archives "$A" --engine "$E" --out "$P/native187-123" \
  --repeat "$P/native187-0" --previous "$P/native186-0"
for seed in 0 123
do
  PYTHONHASHSEED="$seed" python3 tools/Q185/retreat_product.py --engine "$E" --archives "$A" \
    --subject "$P/subject.json" --out "$P/retreat187-$seed.json"
  dotnet "$check" "$@" "$P/exit0.json" "$P/low0.json" --neutral-retreat "$P/retreat187-$seed.json" \
    "$E/data/system.zss" "$P/native187-$seed" > "$P/q187-$seed.txt"
  tail -1 "$P/q187-$seed.txt"
done
cmp "$P/retreat187-0.json" "$P/retreat187-123.json"
cmp "$P/q187-0.txt" "$P/q187-123.txt"
dotnet "$check" "$@" "$P/exit0.json" "$P/low0.json" --guard-motion "$P/retreat187-0.json" "$E/data/system.zss" "$P/native186-0" > "$P/q186-on187.txt"
dotnet "$check" "$@" "$P/exit0.json" "$P/low0.json" --guard-walk "$P/retreat187-0.json" "$E/data/system.zss" "$P/native185-0" > "$P/q185-on187.txt"
dotnet "$check" "$@" "$P/exit0.json" "$P/low0.json" --guard-retake "$E/data/system.zss" "$P/native184-0" > "$P/q184-on187.txt"
dotnet "$check" "$@" "$P/exit0.json" "$P/low0.json" --guard-start "$E/data/system.zss" "$P/native183-0" > "$P/q183-on187.txt"
dotnet "$check" "$@" "$P/exit0.json" "$P/low0.json" --contact-release "$E/data/system.zss" "$P/native181-0" > "$P/q181-on187.txt"
dotnet "$check" "$@" "$P/exit0.json" "$P/low0.json" --standing "$E/data/system.zss" "$P/native180-0" > "$P/q180-on187.txt"
dotnet "$check" "$@" "$P/exit0.json" "$P/low0.json" --reversal "$E/data/system.zss" "$P/native179-0" > "$P/q179-on187.txt"
dotnet "$check" "$@" "$P/exit0.json" "$P/low0.json" --edges "$P/native178-0" > "$P/q178-on187.txt"
dotnet "$check" "$@" "$P/exit0.json" "$P/low0.json" "$P/native177-0" > "$P/q177-on187.txt"
dotnet "$check" "$@" "$P/exit0.json" "$P/native176-0" > "$P/q176-on187.txt"
dotnet "$check" "$@" "$P/native175-0" > "$P/q175-on187.txt"
for version in 186 185 184 183 181 180 179 178 177 176 175
do
  cmp "$P/q$version-on187.txt" "$P/q$version-0.txt"
done
sha256sum "$P/q187-0.txt" "$P"/q1??-on187.txt
Q8_IKEMEN="$E" python3 -B -m unittest discover -s tools/Q8
```

## 冻结门禁

用本次 Release Core 重跑旧入口。历史门禁在扩展测试入口之前启动，使用 Q186 的调用方式。最终 Q187 测试使用隔离构建，两份 Core 的 23,376 个方法体逐字节一致。历史原生轨迹沿用私有冻结版本，下列输出和对应基线逐字节相同。

| 入口 | 场数 | 拍数 | 输出 SHA-256 |
|---|---:|---:|---|
| Q186 | 22 | 20,680 | `29723592ebe177109743feace173f0972edb72c80305fdba24f5ed4787ee3c4e` |
| Q185 | 28 | 26,320 | `32c28f8b468c834cdbd40295fe4bdc870f8f53085e4a07b079653e163c8ac0ea` |
| Q184 | 26 | 24,440 | `c37aa37cdfb42ca5f91b8deb098486de02bbe275d37f0723f2f5631ed60f7ae8` |
| Q183 | 28 | 26,320 | `dafd6ff7a9b06e2bce95592d5170da3582bb91119beef0457922cbcc70ee3fc4` |
| Q181 | 26 | 24,440 | `d4f54971a7af7e70c5ac24e38682b5caeb8d82cdf08553196a2f6018faa5656b` |
| Q180 | 30 | 28,200 | `80570b4732110c1927bc8b7e88c5a7ef2ee514942c9f3f9b06a88c6cf39da87d` |
| Q179 | 18 | 16,920 | `a7ad981981edbb6e5a2e75e7757032658758b4b35390eceafcc6f661504e9b22` |
| Q178 | 30 | 28,200 | `3bbe4ff6604717f6d5c805db7ea4ade238d664a994fff3214c4d863d9a21bdc1` |
| Q177 | 16 | 15,040 | `2afac8029373ee18307b2b9a015617d3f70deb592fd0246077ede61a27fc6775` |
| Q176 | 14 | 13,160 | `25cd3b9711ae466d95fc2419fef12220220231068d86a639adcac59b86c2c94f` |
| Q175 | 18 | 16,920 | `437808a72c2d3631504ab35844536e9fd15781980e90a3403eae1077d129d411` |

另有 23 份历史输出逐字节一致，覆盖 Q174、Q173、Q172、Q171、Q170、Q169、Q168、Q138、Q137、Q133、Q129、Q127、Q124（Terry 样本 0）、Q63、Q57 和八份兼容摘要。复跑命令见 [Q174](../integration-q174-k/README.md#私有环境复跑) 与 [Q173](../integration-q173-k/README.md#私有环境复跑)。Q174 的 3,040 拍输出 SHA-256 为 `1093e248768d07b623e0aa88fcc72cdf5d13fc85d5856d965c97812ec523a10f`，默认 1,280 拍摘要为 `6B70C53CBC6D6DFB7A58B8AE90119C11CD189B154DCFC1E7EAC4B42760323406`。Q8 通过 82 项。未运行全仓套件。构建保留原有 `BattleSimulation.SourceObjects.cs` 第 152 行 CS8602 警告。
