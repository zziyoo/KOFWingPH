# Q195-K　京的空中轻拳截击追跑

候选以 `653bae88f849fae7ba60e47cf8009fdb58e5d333` 为唯一父提交。[Q193](../integration-q193-k/README.md) 的对手停在原地，最小水平缺口仍有 12.4511。本轮让古利查力度在近拳最后一拍先按前，松开后再次按前，京在 5040 取得控制时按 X。**原生命中和站防都成立**。只在隐藏入口 `SourceActualNeutralProgram.ParseAirInterceptSession` 接入已验证的 201 起手、跑入或刹车防御、恢复及后续普通技。整包最终闭合 **0/5**。保留 940 拍、六次接触、两次 BB 和首段逼近十二拍限制。未修改现代对战、正式名册、角色可见性、资源或 main。

## 原生证据与输入

[采集脚本](../../tools/Q195/native_intercept.py) 使用固定 Ikemen GO `5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0` 和两个独立构建的 Q193 Linux 观察器，在两个新目录重新从原包开场。仅输入左右、下和 X 的物理键，不写坐标、速度、控制权、气量或状态。每轮 13 组双席，共 26 场、24,440 拍，600 共 18 次命中、6 次被防、2 次空挥。每轮 358,528 行归一化记录逐行一致，SHA-256 为 `dc094ab5233b244e21f048a745aec5b8fa33b6273f3b5c3202bccd28a91963e7`。两个观察器文件的 SHA-256 分别为 `8890c8385b0c91c38aa86094ae825661031f2792eb4e7d46f339109dc08ac0db` 和 `8bc78c438aa043c43710b561287339fe3c55323613f1aaabdaa76fa5f8d94994`。归一化结果用于比较独立运行，不要求不同构建目录产生同一可执行文件。

拍号从零起。沿用既有开场、Helper、地面接触及 592 拍站防。古利查力度从 616 拍前走，京在 662、665 各按一次后，古利查力度在 665 按 X，201 在 667 命中京的 105。京经 5020、5030 进入 5040。古利查力度在 682 按前一拍，683 松开，表中第二次前按住至接触，防御组在接触拍改按后一拍。表中重叠量来自原生碰撞，单位为角色局部坐标。两席互换后结果相同。

| 输入组 | 前走拍数 | 京 X | 再按前 | 接触拍和结果 | 重叠 X / Y | 京 52 → 0 | 对手回 0 |
|---|---:|---:|---:|---|---|---|---:|
| catch | 9 | 684 | 685 | 695 命中 | 30.3511 / 3.97 | 704 → 708 | 715 |
| chase | 11 | 684 | 686 | 695 命中 | 31.2511 / 3.97 | 704 → 708 | 715 |
| late | 12 | 684 | 688 | 695 命中 | 33 / 3.97 | 704 → 708 | 715 |
| second | 9 | 685 | 686 | 696 命中 | 33 / 2.07 | 705 → 709 | 716 |
| third | 9 | 686 | 686 | 696 命中 | 33 / 0.11 | 706 → 710 | 716 |
| block | 9 | 684 | 685 | 695 站防 | 8.1489 / 14 | 704 → 708 | 716 |
| close-block | 10 | 684 | 685 | 695 站防 | 10.9489 / 14 | 704 → 708 | 716 |
| late-block | 9 | 685 | 686 | 696 站防 | 5.1489 / 14 | 705 → 709 | 717 |

## 来源与时序

[生成器](../../tools/Q195/intercept_product.py) 核对归档、所有者、固定引擎、Q129 根产品、Q138 接收方和 Q193 攻击来源。两次在不同 Python 哈希种子下编译的私有产品逐字节相同，SHA-256 为 `33eaacd3de893742ca38b1c2a8152cc05dc71071a8d54683b881baaad73d2bed`。运行时校验精确产品及两席身份。

1. 古利查力度的 CMD 第 207 行声明 FF 窗口十拍。第一拍仍在 201，不能走动。第二次前由已有双击时钟识别，prepare 进入 20，再由 −1 第 1154 行选 100。仅接受该前缀下两个前边沿相差三至六拍的子域。
2. [跑步与碰撞](../../core/BattleCore/Combat/SourceActualNeutralProgram.AirIntercept.cs) 按 CNS 第 715 至 756 行及 AIR 100 推进。100 为站立攻击姿态，NoWalk，源速度 6.5，站立摩擦后保留 5.525。按后且 Time 达到 10 时先停声、进入零速 101，恢复控制后同拍进入 120，再判定 150。101 第 769 行的动画结束条件此时未成立。未开放上、长跳及无威胁刹车。
3. 京沿用 600 的实际控制器和 AIR。第 703 行 HitDef 在时间零生效，第三元素发声和出框。碰撞使用双方当前元素、朝向和积分后的单精度坐标，记录原始框序号、交叠和来源。跑步被打中时保留接触拍 AIR 100 和速度，进入 5000，随后执行 5001。站防按 HA 中的 H 进入 150，继而 151、140、0。
4. 碰撞当拍取得目标。下一拍仅支付一次。命中扣 20 HP，京加 14 气、古利查力度加 12 气。站防无削血，各加 7 和 6。京有七拍冻结，攻击框仍可见，不能再次结算。受方震动九拍，地面硬直采用原命中时长加一，防御沿用九拍。复用地面受击、防御和站立摩擦时钟。
5. 735 拍京再向前走七拍，800 按 X。late 选 200，其余七组选 205。802 接触、803 结算 23 伤害和 16 / 13 气。最终京的 HP / 气为 970 / 71 或 970 / 64，古利查力度为 884 / 217 或 904 / 211，分别对应 600 命中和站防。两侧都回到可操作的 0。

## 验证边界

[RouteCheck](../../tools/Q175/RouteCheck/Program.cs) 用物理键驱动真实 BattleSession，原生记录只用于断言。旧 Q193 入口在第一拍前输入时拒绝。新检查点 `Q195/C/AirIntercept` 保存双前边沿、运动游标、接触与接收时钟。每拍用独立 Core 从上拍检查点复算，对照字节、事件、请求及支付写入顺序。另与原生核对双方状态、控制、AIR、位置速度、变量、共享随机、声音、火花、震动、目标关系和判定。负例包括错误方向与重复按键、版本混搭、身份和产品漂移、篡改已重新封装的边沿、框、支付年龄、速度和时钟、额外接触和超出场长。没有执行 Ikemen 存档恢复。

每轮新入口通过 16 场、15,040 拍和 15,040 次逐拍恢复，其中 **600 命中十次、站防六次**。全流程累计 74 次伤害支付、22 次防御、零次推挤、392,714 次共享随机抽取、4,160 次命令检查、2,048 次双后时钟检查及 5,393 次预期拒绝。保留既有 7000 第十二元素缺图请求 16 次。两轮完整输出逐字节一致，SHA-256 为 `dc08a406e1388d2536ebac600182d3071d222dc3e304be34f8d849b1fb7652cc`。

五组额外原生对照在 Core 均保守拒绝。拒绝只表示当前导入范围不足。

| 输入组 | 原生结果 | Core 拒绝点 |
|---|---|---|
| outside | 前走五拍后 200 起手也能追跑并被打中 | 682，未验证 200 的双前前缀 |
| single | 684 才首次按前，走入 20，600 落空 | 684，未开放单次前进追击 |
| push | 684 再按前，接触拍两人间距变为 30 | 684，早于本次双前窗口 |
| before | 686 再按前，695 改按后，Time 9 仍处于 100，被打中 | 695，未接入过早松前的后继 |
| nearer | 前走十拍，685 再按前，695 命中，间距 33.5511 | 695，低于宿主现有间距下限 34 |

下一步优先核对 600 与 100 交会时的空地身体宽度和推挤顺序。未扩展自由跑跳、对空接收、蹲防、任意取消、KO 或换局。私有原包、生成产品、可执行文件和原始轨迹均不入库。

## 私有环境复跑

按 [Q193](../integration-q193-k/README.md#私有环境复跑) 生成仓库外的私有目录 P、授权 ZIP 目录 A、固定引擎 E 和旧产品。保留两个 Q193 独立观察器目录、历史原生目录和冻结输出。以下命令从仓库根运行，新输出要使用空闲路径。已有两轮 Q195 采集时，去掉第一条 Python 命令中的 `--source` 和两个源目录即可只作核对。

```sh
set -eu
umask 077
export PYTHONPATH="$PWD/tools/MugenImporter" PYTHONDONTWRITEBYTECODE=1
set -- "$P/pair0.json" "$P/subject.json" "$P/peer.json" "$P/cast.json" "$P/fall0.json" "$P/session0.json"
set -- "$@" "$P/x0.json" "$P/recast0.json" "$P/close0.json" "$P/release0.json" "$P/launch0.json" "$P/route0.json"
dotnet build tools/Q175/RouteCheck -c Release -p:NuGetAudit=false -p:RunAnalyzers=false
check=tools/Q175/RouteCheck/bin/Release/net8.0/RouteCheck.dll
python3 tools/Q195/native_intercept.py --source "$P/native193-0" "$P/native193-123" \
  --out "$P/native195-0" --repeat "$P/native195-123"
for seed in 0 123
do
  export PYTHONHASHSEED="$seed"
  python3 tools/Q195/intercept_product.py --archives "$A" --engine "$E" --subject "$P/subject.json" \
    --peer "$P/peer.json" --session "$P/session0.json" --reply "$P/reply193-$seed.json" \
    --out "$P/intercept195-$seed.json"
  dotnet "$check" "$@" "$P/exit0.json" "$P/low0.json" --air-intercept "$P/retreat190-$seed.json" \
    "$P/air190-$seed.json" "$P/variant192-$seed.json" "$P/reply193-$seed.json" \
    "$P/intercept195-$seed.json" "$E/data/system.zss" "$P/native195-$seed" > "$P/q195-$seed.txt"
  tail -1 "$P/q195-$seed.txt"
done
cmp "$P/intercept195-0.json" "$P/intercept195-123.json"
cmp "$P/q195-0.txt" "$P/q195-123.txt"
sha256sum "$P/intercept195-0.json" "$P/q195-0.txt"
dotnet "$check" "$@" "$P/exit0.json" "$P/low0.json" --air-reply "$P/retreat190-0.json" \
  "$P/air190-0.json" "$P/variant192-0.json" "$P/reply193-0.json" \
  "$E/data/system.zss" "$P/native193-0" > "$P/q193-on195.txt"
cmp "$P/q193-on195.txt" "$P/q193-0.txt"
dotnet "$check" "$@" "$P/exit0.json" "$P/low0.json" --close-pursuit "$P/retreat190-0.json" \
  "$P/air190-0.json" "$P/variant192-0.json" "$E/data/system.zss" "$P/native192-0" > "$P/q192-on195.txt"
cmp "$P/q192-on195.txt" "$P/q192-0.txt"
dotnet "$check" "$@" "$P/exit0.json" "$P/low0.json" --retreat-contact "$P/retreat190-0.json" \
  "$P/air190-0.json" "$E/data/system.zss" "$P/native190-0" > "$P/q190-on195.txt"
cmp "$P/q190-on195.txt" "$P/q190-0.txt"
dotnet "$check" "$@" "$P/exit0.json" "$P/low0.json" --neutral-retreat "$P/retreat190-0.json" "$E/data/system.zss" "$P/native187-0" > "$P/q187-on195.txt"
dotnet "$check" "$@" "$P/exit0.json" "$P/low0.json" --guard-motion "$P/retreat190-0.json" "$E/data/system.zss" "$P/native186-0" > "$P/q186-on195.txt"
dotnet "$check" "$@" "$P/exit0.json" "$P/low0.json" --guard-walk "$P/retreat190-0.json" "$E/data/system.zss" "$P/native185-0" > "$P/q185-on195.txt"
dotnet "$check" "$@" "$P/exit0.json" "$P/low0.json" --guard-retake "$E/data/system.zss" "$P/native184-0" > "$P/q184-on195.txt"
dotnet "$check" "$@" "$P/exit0.json" "$P/low0.json" --guard-start "$E/data/system.zss" "$P/native183-0" > "$P/q183-on195.txt"
dotnet "$check" "$@" "$P/exit0.json" "$P/low0.json" --contact-release "$E/data/system.zss" "$P/native181-0" > "$P/q181-on195.txt"
dotnet "$check" "$@" "$P/exit0.json" "$P/low0.json" --standing "$E/data/system.zss" "$P/native180-0" > "$P/q180-on195.txt"
dotnet "$check" "$@" "$P/exit0.json" "$P/low0.json" --reversal "$E/data/system.zss" "$P/native179-0" > "$P/q179-on195.txt"
dotnet "$check" "$@" "$P/exit0.json" "$P/low0.json" --edges "$P/native178-0" > "$P/q178-on195.txt"
dotnet "$check" "$@" "$P/exit0.json" "$P/low0.json" "$P/native177-0" > "$P/q177-on195.txt"
dotnet "$check" "$@" "$P/exit0.json" "$P/native176-0" > "$P/q176-on195.txt"
dotnet "$check" "$@" "$P/native175-0" > "$P/q175-on195.txt"
for version in 187 186 185 184 183 181 180 179 178 177 176 175
do
  cmp "$P/q$version-on195.txt" "$P/q$version-0.txt"
done
Q8_IKEMEN="$E" python3 -B -m unittest discover -s tools/Q8
```

## 历史门禁

同一 Release Core 对照冻结原生记录。Q175 到 Q192 共 318 场、298,920 拍，加上 Q193 的 22 场后为 **340 场、319,600 拍**，逐拍恢复。表中各入口完整输出均与冻结版本逐字节相等。

| 入口 | 场数 | 拍数 | 输出 SHA-256 |
|---|---:|---:|---|
| Q193 | 22 | 20,680 | `b4c9a7cc213d7f7248aec1bcf9b413fb5f59cbeb25d1be7c5172e7badb5f62cb` |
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
