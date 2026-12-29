# Q190-K　后撤中受击与落地恢复

在隐藏的京对古利查力度会话中，京从中立启动 105 后，即使继续按住后方向，也会被原包站轻拳 200 击中。能否打中取决于两人的距离和当拍 AIR 元素。命中打断后撤，受方走公共空中反应和自有落地。落空则走完原本的 106。

唯一父提交为 [Q187-K](../integration-q187-k/README.md) 的 `468dc36d71786503242d57374bba373872dab1c7`。仅显式调用 `ParseRetreatContactSession` 开启。没有改正式角色、可见性或主分支。**完整角色最终链接仍为 0/5**。

## 原生取证

使用授权私有原包及 Ikemen GO `5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0`。[采集器](../../tools/Q190/native_pursuit.py) 延长命令观测至 719。左右换席时同时镜像物理按键。两次独立构建、各运行 22 场，每场 940 拍。每轮 301,099 条归一化观测逐行相等，合计摘要为 `20ebf345a38d7935073901259b68d0c57a1f8704c481af4a08f3173178ef682d`。构建文件字节不同，仅比较观测结果。

每场从实际 5900 和首局开场开始，调色板 1，共享种子 1，京初始 1000 气，古利查力度 0 气。沿用已证的 Helper、普通攻击与 400 站防交接。第 592 拍首次按后即防住，593 支付，610 退出硬直，615 防御记录退役。以下拍号从 0 起算，只描述输入与观测。

古利查力度原地等待或从 616 开始前走 5 拍再停。京在 662 短按后，665 再按后。两席均先由 0 准备 20，再由原始 −1 选择 105。表中距离为 200 第一个出框拍两人根坐标的水平差绝对值，取两位小数。落地及返回指京的状态入口。

| 场景 | 前走拍数 | 第二次按后持续 | 对手 X | 出框拍 | 距离 | 结果 | 落地 → 0 |
|---|---:|---:|---:|---:|---:|---|---|
| early | 5 | 1 | 665 | 667 | 65.05 | 命中 | 52 于 703 → 707 |
| held | 5 | 11 | 665 | 667 | 65.05 | 命中 | 52 于 703 → 707 |
| opening | 0 | 1 | 666 | 668 | 84.85 | 命中 | 52 于 705 → 709 |
| short | 0 | 1 | 667 | 669 | 90.65 | 落空 | 106 于 683 → 687 |
| near | 5 | 11 | 667 | 669 | 76.65 | 命中 | 52 于 707 → 711 |
| last | 5 | 1 | 668 | 670 | 82.45 | 命中 | 52 于 708 → 712 |
| late | 5 | 11 | 669 | 671 | 88.25 | 落空 | 106 于 683 → 687 |
| land | 5 | 1 | 681 | 683 | 152.05 | 进入 106 时落空 | 106 于 683 → 687 |
| recover | 5 | 1 | 683 | 685 | 152.05 | 106 期间落空 | 106 于 683 → 687 |

另有 4 场原生对照。只在 665 按后并保持，京先走 20，再入 120，667 经 130 防到 150，668 双方分别获得 10、9 气，无扣血。对手走近 10 拍时原包改选 201，667 实际命中。两席分别验证这两种情况。本次 Core 在缺少有效 BB 或第六拍连续逼近时明确拒绝，未将这 4 场计入通过场数。

## 源与执行顺序

- [源产品](../../tools/Q190/air_contact_product.py) 绑定双方原始归档、定义、AIR、声音和编译器版本。读取 200 第 1101 行 HitDef，京的受击框、落地 52 和 AIR 47。公共 `common1.cns.zss` 的 5020、5030、5040 分别始于 547、563、606 行。沿用固定 `system.zss`。以 `PYTHONHASHSEED=0/123` 生成两份相同的空中受击产品，SHA-256 为 `4b1009512f65f72e6a539e28166d329eea82c35d7d78507da67375d012744d65`。复用 Q187 后撤产品 `163528ab51f41446e1be2fa6f4ab75860bdc6b9e350665edb38c839d01230eb1`。
- [调度](../../core/BattleCore/Combat/SourceActualNeutralProgram.Pursuit.cs) 沿用双方全局控制器、物理输入边沿、原包选招、200 正文、BB 时钟和 105/106 正文。根据动作优先级和席位运行双方，再比较攻击框与受击框。[碰撞](../../core/BattleCore/Combat/SourceActualNeutralProgram.AirNormal.cs) 使用实际朝向、位置、高度和 AIR 元素。HitFlag 为 MAF，GuardFlag 为 MA。即使进入防御距离，105 和 106 也没有控制权。持后不会强行造出防御。
- 命中拍进入 5020，保留当拍 105 的动画和速度。攻方冻结余数 9，受方震动 10，Hit 时钟初值 6。下一拍攻方取得 21 气，京扣 30 生命再得 18 气，各一次。付款沿用原包普通攻击结算产品。空中震动留在源游标，宿主 AirHitstun 不使用地面硬直计数。震动期间 AIR 5000 每个动作重置，受击语音的随机抽取与双方共享 RNG 一同核对。
- 命中后第 11 拍进入 5030，局部速度为 (−3, −4)，后续按源重力 0.35 推进。第 17 拍进入 5040，MoveType 回到 I、Ctrl 恢复。下降跨地面后自有 52 重置速度和高度、播放 S4,0。固定系统 +1 根据上次物理位移请求间隔 3 的落尘。52 第四个动作恢复 Ctrl，AIR 47 完成后同拍跑 0。未被击中时 106 自己发出间隔 1 的落尘请求。
- 两人均恢复后，京从 725 前走 42 拍，790 按 X，792 命中。古利查力度 850 按 X，852 命中。第 939 拍双方均为可控 0。若后撤遭命中，京与对手的生命/气量分别为 940/75、904/226。若落空，分别为 970/57、904/205。保留原包缺图 `7000,11` 的缺失请求。

## 验证与限制

[真实会话门禁](../../tools/Q175/RouteCheck/Program.cs) 使用 [物理输入](../../tools/Q175/RouteCheck/ContactCase.cs) 驱动 BattleSession。原生记录仅供比较。Q187 旧入口拒绝 18 场，14 场发生在 616 的前走，另两组两席分别在 666、667 按 X 时拒绝。新入口检查控制器选择、方向、BB 时钟、AIR 显示元素、位置速度位模式、生命、气量、冻结、控制权、目标、Guarded、触碰顺序、付款、效果、声音和共享随机状态。

两轮均通过，每轮 18 场、16,920 次精确步进及 16,920 次独立检查点恢复。10 场空中命中，8 场后撤落空。按整场统计含先前的交手和落地后的两次主动出拳，共 82 次伤害结算、18 次防御、12 次推挤、28 次缺图请求、445,867 次随机抽取、4,680 次双方输入检查、2,304 次 BB 时钟检查和 4,451 次预期拒绝。两轮输出逐字节相同，SHA-256 为 `f92e91fa5a27cb387f4d7c61eb3d5274d2353f1cffec5039078f6140ee8cc58a`。

检查点为 `Q190/C/RetreatContact`。双根共享同一份追击历史。回读从已结清的防御记录、走位边沿及动作时钟复核原点、重叠框、冻结和落地。负例覆盖版本与归档不符、删除选择、伪造速度或接触拍、破坏受击时钟、付款金额或中断时的高度、重复出拳、第七次接触和超出 940 拍。逐拍恢复只在 Core 运行。Ikemen 两次均从头实跑。

**验证范围**限于 Q187 已退役的防御记录、无换边的双根中立输入。保留 940 拍、六次接触及最多两次 BB。一次追击允许此前原地或一次至多 5 拍的前走，对手必须已停稳，按 X 时京正进入或处于后撤。已证命中均发生在 105。106 只证落空。没有接通贴身 201、直接站防交接、空中改向或可控 5040 的新按键、同步移动推挤、墙角、倒地击飞、KO、换局、第三角色、渲染或混音。下一步优先验证更近距离下 201 的实际正文、碰撞与后续反应。

## 私有环境复跑

从仓库根运行。先按 [Q187 说明](../integration-q187-k/README.md#复跑) 准备 Go、Python、.NET 8、干净引擎 E、授权原包目录 A、仓库外私有目录 P。P 中保留各阶段产品、原生基线和原输出。两份新原生目录与新产品输出路径应尚不存在。

```sh
set -eu
umask 077
export PYTHONPATH="$PWD/tools/MugenImporter" PYTHONDONTWRITEBYTECODE=1
set -- "$P/pair0.json" "$P/subject.json" "$P/peer.json" "$P/cast.json" "$P/fall0.json" "$P/session0.json"
set -- "$@" "$P/x0.json" "$P/recast0.json" "$P/close0.json" "$P/release0.json" "$P/launch0.json" "$P/route0.json"
dotnet build tools/Q175/RouteCheck -c Release -p:NuGetAudit=false -p:RunAnalyzers=false
check=tools/Q175/RouteCheck/bin/Release/net8.0/RouteCheck.dll
python3 tools/Q190/native_pursuit.py --archives "$A" --engine "$E" --out "$P/native190-0"
python3 tools/Q190/native_pursuit.py --archives "$A" --engine "$E" --out "$P/native190-123" \
  --repeat "$P/native190-0"
for seed in 0 123
do
  PYTHONHASHSEED="$seed" python3 tools/Q185/retreat_product.py --engine "$E" --archives "$A" \
    --subject "$P/subject.json" --out "$P/retreat190-$seed.json"
  PYTHONHASHSEED="$seed" python3 tools/Q190/air_contact_product.py --engine "$E" --archives "$A" \
    --subject "$P/subject.json" --peer "$P/peer.json" --out "$P/air190-$seed.json"
  dotnet "$check" "$@" "$P/exit0.json" "$P/low0.json" --retreat-contact "$P/retreat190-$seed.json" \
    "$P/air190-$seed.json" "$E/data/system.zss" "$P/native190-$seed" > "$P/q190-$seed.txt"
  tail -1 "$P/q190-$seed.txt"
done
cmp "$P/retreat190-0.json" "$P/retreat190-123.json"
cmp "$P/air190-0.json" "$P/air190-123.json"
cmp "$P/q190-0.txt" "$P/q190-123.txt"
dotnet "$check" "$@" "$P/exit0.json" "$P/low0.json" --neutral-retreat "$P/retreat190-0.json" "$E/data/system.zss" "$P/native187-0" > "$P/q187-on190.txt"
dotnet "$check" "$@" "$P/exit0.json" "$P/low0.json" --guard-motion "$P/retreat190-0.json" "$E/data/system.zss" "$P/native186-0" > "$P/q186-on190.txt"
dotnet "$check" "$@" "$P/exit0.json" "$P/low0.json" --guard-walk "$P/retreat190-0.json" "$E/data/system.zss" "$P/native185-0" > "$P/q185-on190.txt"
dotnet "$check" "$@" "$P/exit0.json" "$P/low0.json" --guard-retake "$E/data/system.zss" "$P/native184-0" > "$P/q184-on190.txt"
dotnet "$check" "$@" "$P/exit0.json" "$P/low0.json" --guard-start "$E/data/system.zss" "$P/native183-0" > "$P/q183-on190.txt"
dotnet "$check" "$@" "$P/exit0.json" "$P/low0.json" --contact-release "$E/data/system.zss" "$P/native181-0" > "$P/q181-on190.txt"
dotnet "$check" "$@" "$P/exit0.json" "$P/low0.json" --standing "$E/data/system.zss" "$P/native180-0" > "$P/q180-on190.txt"
dotnet "$check" "$@" "$P/exit0.json" "$P/low0.json" --reversal "$E/data/system.zss" "$P/native179-0" > "$P/q179-on190.txt"
dotnet "$check" "$@" "$P/exit0.json" "$P/low0.json" --edges "$P/native178-0" > "$P/q178-on190.txt"
dotnet "$check" "$@" "$P/exit0.json" "$P/low0.json" "$P/native177-0" > "$P/q177-on190.txt"
dotnet "$check" "$@" "$P/exit0.json" "$P/native176-0" > "$P/q176-on190.txt"
dotnet "$check" "$@" "$P/native175-0" > "$P/q175-on190.txt"
for version in 187 186 185 184 183 181 180 179 178 177 176 175
do
  cmp "$P/q$version-on190.txt" "$P/q$version-0.txt"
done
sha256sum "$P/q190-0.txt" "$P"/q1??-on190.txt
Q8_IKEMEN="$E" python3 -B -m unittest discover -s tools/Q8
```

## 历史门禁

用最终 Release Core 重跑下列 12 个入口，共 276 场、259,440 拍。原生轨迹沿用私有冻结版本，每拍均恢复复算，包含检查点摘要的各入口输出与历史基线逐字节相同。

| 入口 | 场数 | 拍数 | 输出 SHA-256 |
|---|---:|---:|---|
| Q187 | 20 | 18,800 | `09929501fc8dc8867e932ee31d9f5af0b94a70f01ddbf2658d699f1ca2ae29cc` |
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
