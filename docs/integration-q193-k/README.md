# Q193-K　京在空中恢复控制后按 X

本候选从 `5239f87435828cd6d152da6e4427a4bc6b1cd2b8` 单独派生。隐藏入口 `SourceActualNeutralProgram.ParseAirReplySession` 支持京在后撤被打中、恢复控制时按一次 X，执行原包 600，空挥落地，再与古利查力度继续交手。**没有取得 600 命中或被防住的原生样本**，遇到攻击框重叠会拒绝继续。保留 940 拍、六次接触、两次 BB 和十二拍追近上限。整包最终闭合 **0/5**。未改正式名册、可见性、现代对战或板边规则。

## 原生实测

[采集脚本](../../tools/Q193/native_air_reply.py) 在固定 Ikemen GO `5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0` 中观察 −1 选招、正状态控制器、位置积分后的有效 HitDef 和落地判定后实际提交的碰撞帧。使用两个独立构建的 Linux 测试程序，每轮从授权原包启动 32 场、30,080 拍，包含 11 组双席正例、5 组双席边界对照。每轮 441,940 条归一化观测逐行相同，SHA-256 为 `d96cd2e6261cb418a26bfffca47ace0c126e382aaec413cf019f25a79686a6f4`。

两席镜像物理键，从首局开场经过既有 Helper、普通技和 592 拍的站防接触。古利查力度从 616 拍前走，京在 662 和 665 各按一拍后。对手在 665 拍按 X，shift 延后两拍。表中距离为原生 −1 读到的 P2BodyDist X，按京在一席、二席的顺序列出。拍号从零起，攻击框拍数为每席实际提交数。

| 路线 | 对手前走 | 判距 | 对手状态 | 京按 X | 落入 52 | 攻击框拍数 |
|---|---:|---|---|---:|---:|---:|
| near | 12 | 9 / 5 | 201 | 684 | 697 | 9 |
| far | 5 | 29 / 25 | 200 | 684 | 697 | 9 |
| order | 8 | 20 / 16 | 200 / 201 | 684 | 697 | 9 |
| first | 10 | 15 / 11 | 201 | 684 | 697 | 9 |
| shift | 11 | 18 / 12 | 201 | 686 | 700 | 10 |
| next | 10 | 15 / 11 | 201 | 685 | 698 | 9 |
| later | 10 | 15 / 11 | 201 | 695 | 702 | 3 |
| sound | 10 | 15 / 11 | 201 | 698 | 702 | 0 |
| short | 10 | 15 / 11 | 201 | 699 | 702 | 0 |
| cross | 10 | 15 / 11 | 201 | 702 | 702 | 0 |
| past | 10 | 15 / 11 | 201 | 703 | 703 | 0 |

- 667 拍或 shift 的 669 拍，京的 105 被打中，下一拍扣 30 HP，对手与京分别得 21 和 18 气。5020 震动后进入 5030，再进 5040。首个可控动作通过 `data/system.zss` 第 30–31 行在 +1 重入 −1，10 场在这个动作选择 600。其余 12 场在已可控的 5040 常规 −1 选中。远拳样本首拍保留上一拍的防御距离标志，测试按前态核对。
- 22 场共执行 208 拍 600 正文及物理，其中 116 拍在碰撞阶段仍有攻击框。用两根的原生位置、朝向、攻击框前缘 43 和对手站姿所有 AIR 帧中最远受击框前缘 23 交叉核算，最小水平间隙为 12.45109558，出现在 near 的 688 拍。600 没有接触或收付款。
- sound 在元素 3 的声音控制器执行后同拍落地，攻击框从未提交。short 连声音也未触发。past 在 702 拍末 Y 已越过地面，但仍为可控的 5040，703 拍 −1 先选出 600，再于同拍落入 52。到 704 拍才按 X 的对照已在 52，未选出 600。
- 735 拍起靠近。京于 800 拍按 X，205 在 802 接触，次拍扣对手 23 HP，双方分别得 16 和 13 气。古利查力度于 860 按 X，200 在 862 接触，次拍扣京 30 HP，双方分别得 21 和 18 气。939 拍末双方均为可控的 0，京 HP / 气量为 940 / 75，古利查力度为 904 / 226。

## 源与执行顺序

[私有产品生成](../../tools/Q193/air_reply_product.py) 复用 Q174 的归属、AIR、精灵和声音检查。绑定 Q129 的京与 Q190 受击和落地来源，从编译后的 −1 第 1240 行取得 600 的真实命令入口。`PYTHONHASHSEED=0` 与 `123` 的产品逐字节相等，SHA-256 为 `800c89ee045e573883f07a2d55fb054f706b0ed6ad9e6b68bf88b93f87410045`。

1. 受击已结算、控制恢复且物理 X 边沿合法时，执行原 −1 的变量、命令、排除 105、空中姿态与 Ctrl 条件。首拍从 5030 进入 5040 后暂停该状态的位移，+1 重入 −1，再按 `src/char.go` 第 12503 行起的顺序执行排队的 600。后按则直接走常规 −1。运行时不按测试拍号选招。
2. [600 正文](../../core/BattleCore/Combat/SourceActualNeutralProgram.AirReply.cs) 取京自有普通技 CNS 第 683 行开始的空中攻击和空中物理，撤销控制，juggle 8，精灵优先级 2，入态气量增量 0。依序检查第 693、698 行的两个 PlaySnd 和第 703 行的 HitDef。状态时间为 0 时激活一次 HitDef，原生有效 attr / hitflag / guardflag 为 68 / 23 / 5，优先级 3，名义伤害 20，防御伤害 0，暂停 8 / 9。只绑定激活与退役，受方后续效果尚未验证。AIR 600 各元素时长为 2、2、10、4、5、−1，第三元素首拍才依序请求两次声音。
3. 保留原速度，按朝向积分，以角色自己的 0.56 加速度更新纵向速度。依 `src/char.go` 第 12523 行附近的顺序，向下且到达地面时才自动执行原 52，先清除 600 的有效攻击，再提交 AIR 47。下一拍 +1 检查落地扬尘，落地后三拍恢复 Ctrl，四拍回 0。仍在 600 时按双方各自的 AIR、朝向、位置和高度检查重叠。只允许已经恢复的静止对手，未链接的碰撞直接抛错。
4. 检查点 `Q193/C/AirReply` 保存 X 边沿、选招来源、已执行的物理拍数、落地前的单精度位模式和有效攻击。双方共享一次追击记录，恢复时从原接触与输入重算状态。旧入口不写新增可选字段。

## 正反例与回放

[RouteCheck](../../tools/Q175/RouteCheck/Program.cs) 先验证 Q192 入口在 22 场各自按空中 X 的拍上拒绝，再用 [物理键](../../tools/Q175/RouteCheck/ContactCase.cs) 驱动新入口的 BattleSession。原生记录只供比对。逐拍核对状态、前态、时间、AIR、控制、速度与坐标、共享随机、效果、接触、生命及气量。每拍将步进前的检查点交给另一 BattleSimulation，比较复算后的检查点字节、事件、公开请求及支付写入。原生只做独立重跑，存档恢复验证限于 Core。

五组双席对照中，原生在 105、106、5030 硬直和 52 落地时按 X 均未选出 600，600 中再按 X 也未重新启动。Core 对这些尚未支持的按键明确拒绝，另测按住不放、方向与 X 并按、同时出拳、错误按钮、跨版本配对、篡改产品、选招行、年龄、位置和速度、缺失或错时的 HitDef、接触上限。未扩展自由空中输入、取消、106 命中、KO 或换局。下一缺口是用合法输入建立更近的有效空中交会，先在原生确认框重叠、防御资格及目标反应，再开放支付。

每轮新入口 **22 场、20,680 拍、20,680 次逐拍恢复**，全场计 110 次伤害支付、22 次防御、零次推挤、544,932 次共享随机抽取、5,720 次命令检查、2,816 次双后时钟检查和 6,251 次预期拒绝。原有 7000 第十二元素缺图请求共 44 次，600 的 AIR 无缺图。两轮最终输出逐字节相等，SHA-256 为 `b4c9a7cc213d7f7248aec1bcf9b413fb5f59cbeb25d1be7c5172e7badb5f62cb`。

## 私有环境复跑

从 [Q192](../integration-q192-k/README.md#私有环境复跑) 准备仓库外独占目录 P、授权原包目录 A、固定干净引擎 E、编译工具和旧产品。保留两组 Q190、Q192 产品与历史原生目录。以下命令在仓库根运行，每个新输出请使用空闲路径。原生和 Core 都从开场开始。

```sh
set -eu
umask 077
export PYTHONPATH="$PWD/tools/MugenImporter" PYTHONDONTWRITEBYTECODE=1
set -- "$P/pair0.json" "$P/subject.json" "$P/peer.json" "$P/cast.json" "$P/fall0.json" "$P/session0.json"
set -- "$@" "$P/x0.json" "$P/recast0.json" "$P/close0.json" "$P/release0.json" "$P/launch0.json" "$P/route0.json"
dotnet build tools/Q175/RouteCheck -c Release -p:NuGetAudit=false -p:RunAnalyzers=false
check=tools/Q175/RouteCheck/bin/Release/net8.0/RouteCheck.dll
for seed in 0 123
do
  export PYTHONHASHSEED="$seed"
  python3 tools/Q193/air_reply_product.py --archives "$A" --engine "$E" --subject "$P/subject.json" \
    --air "$P/air190-$seed.json" --out "$P/reply193-$seed.json"
done
cmp "$P/reply193-0.json" "$P/reply193-123.json"
python3 tools/Q193/native_air_reply.py --archives "$A" --engine "$E" --peer "$P/peer.json" \
  --reply "$P/reply193-0.json" --out "$P/native193-0"
python3 tools/Q193/native_air_reply.py --archives "$A" --engine "$E" --peer "$P/peer.json" \
  --reply "$P/reply193-123.json" --out "$P/native193-123" --repeat "$P/native193-0"
for seed in 0 123
do
  dotnet "$check" "$@" "$P/exit0.json" "$P/low0.json" --air-reply "$P/retreat190-$seed.json" \
    "$P/air190-$seed.json" "$P/variant192-$seed.json" "$P/reply193-$seed.json" \
    "$E/data/system.zss" "$P/native193-$seed" > "$P/q193-$seed.txt"
  tail -1 "$P/q193-$seed.txt"
done
cmp "$P/q193-0.txt" "$P/q193-123.txt"
sha256sum "$P/q193-0.txt" "$P/reply193-0.json"
dotnet "$check" "$@" "$P/exit0.json" "$P/low0.json" --close-pursuit "$P/retreat190-0.json" \
  "$P/air190-0.json" "$P/variant192-0.json" "$E/data/system.zss" "$P/native192-0" > "$P/q192-on193.txt"
cmp "$P/q192-on193.txt" "$P/q192-0.txt"
dotnet "$check" "$@" "$P/exit0.json" "$P/low0.json" --retreat-contact "$P/retreat190-0.json" \
  "$P/air190-0.json" "$E/data/system.zss" "$P/native190-0" > "$P/q190-on193.txt"
cmp "$P/q190-on193.txt" "$P/q190-0.txt"
dotnet "$check" "$@" "$P/exit0.json" "$P/low0.json" --neutral-retreat "$P/retreat190-0.json" "$E/data/system.zss" "$P/native187-0" > "$P/q187-on193.txt"
dotnet "$check" "$@" "$P/exit0.json" "$P/low0.json" --guard-motion "$P/retreat190-0.json" "$E/data/system.zss" "$P/native186-0" > "$P/q186-on193.txt"
dotnet "$check" "$@" "$P/exit0.json" "$P/low0.json" --guard-walk "$P/retreat190-0.json" "$E/data/system.zss" "$P/native185-0" > "$P/q185-on193.txt"
dotnet "$check" "$@" "$P/exit0.json" "$P/low0.json" --guard-retake "$E/data/system.zss" "$P/native184-0" > "$P/q184-on193.txt"
dotnet "$check" "$@" "$P/exit0.json" "$P/low0.json" --guard-start "$E/data/system.zss" "$P/native183-0" > "$P/q183-on193.txt"
dotnet "$check" "$@" "$P/exit0.json" "$P/low0.json" --contact-release "$E/data/system.zss" "$P/native181-0" > "$P/q181-on193.txt"
dotnet "$check" "$@" "$P/exit0.json" "$P/low0.json" --standing "$E/data/system.zss" "$P/native180-0" > "$P/q180-on193.txt"
dotnet "$check" "$@" "$P/exit0.json" "$P/low0.json" --reversal "$E/data/system.zss" "$P/native179-0" > "$P/q179-on193.txt"
dotnet "$check" "$@" "$P/exit0.json" "$P/low0.json" --edges "$P/native178-0" > "$P/q178-on193.txt"
dotnet "$check" "$@" "$P/exit0.json" "$P/low0.json" "$P/native177-0" > "$P/q177-on193.txt"
dotnet "$check" "$@" "$P/exit0.json" "$P/native176-0" > "$P/q176-on193.txt"
dotnet "$check" "$@" "$P/native175-0" > "$P/q175-on193.txt"
for version in 187 186 185 184 183 181 180 179 178 177 176 175
do
  cmp "$P/q$version-on193.txt" "$P/q$version-0.txt"
done
Q8_IKEMEN="$E" python3 -B -m unittest discover -s tools/Q8
```

## 历史门禁

同一 Release Core 对照冻结原生记录，复跑 [Q192](../integration-q192-k/README.md#历史门禁) 之前的 294 场和 Q192 自身 24 场，共 318 场、298,920 拍。每一拍都恢复检查点并复算。表中各入口输出均与其冻结版本逐字节相等。

| 入口 | 场数 | 拍数 | 输出 SHA-256 |
|---|---:|---:|---|
| Q192 | 24 | 22,560 | `e491e4b16ea7769b5c0ffa7e64a3d43a97693db91992bbebb1011dd1519f4cdf` |
| Q190 | 18 | 16,920 | `f92e91fa5a27cb387f4d7c61eb3d5274d2353f1cffec5039078f6140ee8cc58a` |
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

另有 23 份历史输出逐字节一致，覆盖 Q174、Q173、Q172、Q171、Q170、Q169、Q168、Q138、Q137、Q133、Q129、Q127、Q124（Terry 样本 0）、Q63、Q57 和八份兼容摘要。复跑命令见 [Q174](../integration-q174-k/README.md#私有环境复跑) 与 [Q173](../integration-q173-k/README.md#私有环境复跑)。Q174 的 3,040 拍输出 SHA-256 为 `1093e248768d07b623e0aa88fcc72cdf5d13fc85d5856d965c97812ec523a10f`，默认 1,280 拍摘要为 `6B70C53CBC6D6DFB7A58B8AE90119C11CD189B154DCFC1E7EAC4B42760323406`。Q8 通过 82 项，`tools/Q8` 的 Git 树仍为 `a7595340493dc4fcea52ae92be17837ee5c3fead`。未运行全仓套件。Core 构建保留原有 `BattleSimulation.SourceObjects.cs` 第 152 行 CS8602 警告。
