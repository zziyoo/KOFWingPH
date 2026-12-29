# Q201-K　空中轻拳与地面追跑的身体推挤

候选从 [Q195-K](../integration-q195-k/README.md) 的 `274c4bae105cf8a4911ce6fb087375dcefddee2f` 单独派生。京的 600 对古利查力度的 100 在相隔 33.5511 时可以命中，无需推挤。更早双前时，双方连续三拍被推至相隔 30，第三次推挤后才命中。隐藏入口 `SourceActualNeutralProgram.ParseAirPushSession` 只接入这类有来源的空地交会及已验证的站防后继。地面间距规则、现代对战和板边处理保持原状。940 拍、六次接触、两次 BB 的限制保留。完整角色最终闭合 **0/5**，正式名册及角色可见性未改。

## 两次原生采集

[观察与复核脚本](../../tools/Q201/native_air_push.py) 运行固定 Ikemen GO `5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0` 的两个 Q193 Linux 观察器。各自从开场启动新进程，每轮 18 组双席物理输入、36 场、33,840 拍，包含 14 组正例和四组对照。两个构建的 SHA-256 分别为 `8890c8385b0c91c38aa86094ae825661031f2792eb4e7d46f339109dc08ac0db` 和 `8bc78c438aa043c43710b561287339fe3c55323613f1aaabdaa76fa5f8d94994`。每轮 496,444 行归一化观察逐行相等，SHA-256 为 `ab575e4dc82cb826e8cf569bc509b0043abd241409e548ab601ef7a05981032b`。

依据原包中的 Size 和 AIR，以及固定引擎 char.go 第 410、4428、14524、14890 行附近、system.go 的 clsnOverlap 与 common.go 的 RectIntersectAABB。复核脚本从两个授权归档重新读取尺寸和动作帧。Core 复用已校验的 [Q174](../../tools/Q174/launch_product.py) 空地宽度、[Q175](../../tools/Q175/route_product.py) 身高和重量、Q193 与 Q195 的 AIR、速度和攻击产品。原来的发射方和受击方在截击时互换角色。

| 参数 | 京的空中 600 | 古利查力度的地面 100 |
|---|---:|---:|
| 身体框左右边 | −12 / 12 | −18 / 18 |
| 上下边 | −60 / 0 | −65 / 0 |
| 站立前宽 | 16 | 18 |
| 重量 / 推挤系数 | 100 / 1 | 100 / 1 |

[空地身体计算](../../core/BattleCore/Combat/SourceActualNeutralProgram.AirPush.cs) 仅在两根持有同一追击记录、京仍处于 600、对手仍在有权的地面状态时选取对应前宽。碰撞前先走完双方控制器和速度积分，按各自朝向转换身体框，逐边保留单精度舍入。水平重叠为正、垂直范围相交且双方当前元素的 Clsn2 相交时，按同优先级等重规则各自向外移动重叠量的一半。速度不随位置修正。用修正后的位置判断 Clsn1 对 Clsn2，再取得目标和登记待支付事件。落地恢复原有站立前宽。

以 push 为例，693 拍水平重叠 1.5489，694、695 拍各重叠 3.5。三次推挤后间距均为 30。695 拍实际攻击交叠宽度为 24。命中后的七拍冻结不重复推挤或付款。703 拍间距为 33，704 拍进入 52，间距为 36。每次推挤都保留双方受击框序号、推挤前坐标和重叠量的位模式，独立于普通地面走动的推挤记录。

## 输入和对照

沿用 Q195 首局，零基拍号。616 起古利查力度前走，京在 662 和 665 各按后一次，古利查力度在 665 按 X 选 201，在 667 打中 105。682 按前一次，在近拳中采样，683 松开。京在 5040 恢复控制时按 X，古利查力度第二次按前后跑至接触，站防组在接触拍改按后一拍。两席镜像。表中重叠为推挤前的身体框水平交叠量，间距为接触拍推挤后的中心间距，均保留四位小数。

| 组 | 前走拍数 | 京 X | 再按前 | 推挤重叠量 | 600 接触拍 | 间距 | Q195 |
|---|---:|---:|---:|---|---:|---:|---|
| nearer | 10 | 684 | 685 | 无 | 695 | 33.5511 | 695 拒绝 |
| push | 12 | 684 | 684 | 1.5489、3.5、3.5 | 695 | 30 | 684 拒绝 |
| skirt | 11 | 684 | 685 | 无 | 695 | 30.7511 | 695 拒绝 |
| single | 12 | 684 | 686 | 无 | 695 | 34.4511 | 通过 |
| double | 12 | 684 | 685 | 2.0489 | 695 | 30 | 694 拒绝 |
| edge | 9 | 684 | 684 | 0.1489 | 695 | 30 | 684 拒绝 |
| cross | 11 | 684 | 684 | 2.2489、3.5 | 695 | 30 | 684 拒绝 |
| mid | 10 | 684 | 684 | 2.9489 | 695 | 30 | 684 拒绝 |
| shift | 12 | 685 | 685 | 2.0489、3.5 | 696 | 30 | 694 拒绝 |
| small | 12 | 686 | 686 | 无 | 696 | 30.9511 | 696 拒绝 |
| late | 11 | 685 | 685 | 2.7489 | 696 | 30 | 695 拒绝 |
| grazing | 10 | 686 | 686 | 无 | 696 | 36.5511 | 通过 |
| brake | 12 | 684 | 685 | 无 | 695 站防 | 34.4511 | 694 拒绝 |
| block | 12 | 685 | 686 | 无 | 696 站防 | 37.4511 | 通过 |

冻结的 Q195 Core 独立跑完这组输入，双席各 11 场拒绝、三场通过。新入口保留真实 FF 采样及释放要求，补入间隔两拍的第二个前边沿。接触后按 Q195 的时钟在下一拍结算一次。命中扣 20 HP，京和古利查力度分别获得 14 和 12 气。站防无削血，分别获得 7 和 6 气。京从 600 落入 52 后返回 0，对手经 5000、5001 或 150、151、140 恢复。735 拍京前走七拍，800 按 X 选中 205，802 接触，803 支付 23 伤害，最终两人回 0。

## Core 与拒绝边界

[RouteCheck](../../tools/Q175/RouteCheck/Program.cs) 用同样的物理键启动 BattleSession。原生日志仅用于断言。每拍从上拍的 `Q201/C/AirPush` 检查点在独立 Core 重新步进，比较完整状态字节、事件、请求及有序写入。双根共享的推挤历史从原始选择、输入和物理演算重新验证。负例包括移除早先推挤、改动任一方推前坐标一位、错误重叠量、元素、框索引、错拍、跨版本配对和超限接触。未执行 Ikemen 存档恢复。

每轮 28 场、26,320 拍、26,320 次逐拍恢复。600 命中 24 次，被站防 4 次。14 场发生共 22 次实际推挤。全局包含 136 次伤害支付、32 次防御、687,266 次共享随机抽取、7,280 次命令检查、3,584 次双后检查和 9,776 次预期拒绝。保留既有 7000 第十二元素缺图请求 28 次。两个不同种子产品组与两批独立原生记录对应的 Core 输出逐字节一致，SHA-256 为 `cd5b397fef3dbc8069776cb27528ea8521ba0fc9fac8df8ef8fb7087761745db`。

四个额外原生对照各跑两席。clear 沿用更宽的 36.3511 间距，无身体推挤。front 在 682 后持续按前，进入 20，未形成 FF。locked 在 683 提前按 X，未选出 600。early 在奔跑 Time 9 改按后，下一拍进入 101，松键后以 101 身份被击中。后三种输入明确拒绝。未接入刹车 101 本身受击、站防中实际发生身体推挤、第四次推挤、交叉、无受击框交叠的身体穿越、异重、墙角、KO 或换局。下一步可从 early 的 101 受击开始，区分停止移动和取得防御资格。

原包、生成产品、原始轨迹和观察器二进制只留在私有云端。

## 私有环境复跑

按 [Q195](../integration-q195-k/README.md#私有环境复跑) 生成仓库外的私有目录 P、授权 ZIP 目录 A、固定引擎 E 和旧产品。保留两个 Q193 独立观察器目录、历史原生目录和冻结输出。以下命令从仓库根运行，新输出要使用空闲路径。已有两轮 Q201 采集时，去掉第一条 Python 命令中的 `--source` 和两个源目录即可只作核对。

```sh
set -eu
umask 077
export PYTHONPATH="$PWD/tools/MugenImporter" PYTHONDONTWRITEBYTECODE=1
set -- "$P/pair0.json" "$P/subject.json" "$P/peer.json" "$P/cast.json" "$P/fall0.json" "$P/session0.json"
set -- "$@" "$P/x0.json" "$P/recast0.json" "$P/close0.json" "$P/release0.json" "$P/launch0.json" "$P/route0.json"
dotnet build tools/Q175/RouteCheck -c Release -p:NuGetAudit=false -p:RunAnalyzers=false
check=tools/Q175/RouteCheck/bin/Release/net8.0/RouteCheck.dll
python3 tools/Q201/native_air_push.py --archives "$A" --engine "$E" \
  --source "$P/native193-0" "$P/native193-123" --out "$P/native201-0" --repeat "$P/native201-123"
for seed in 0 123
do
  dotnet "$check" "$@" "$P/exit0.json" "$P/low0.json" --air-push "$P/retreat190-$seed.json" \
    "$P/air190-$seed.json" "$P/variant192-$seed.json" "$P/reply193-$seed.json" \
    "$P/intercept195-$seed.json" "$E/data/system.zss" "$P/native201-$seed" > "$P/q201-$seed.txt"
  tail -1 "$P/q201-$seed.txt"
done
cmp "$P/q201-0.txt" "$P/q201-123.txt"
sha256sum "$P/q201-0.txt"
dotnet "$check" "$@" "$P/exit0.json" "$P/low0.json" --air-intercept "$P/retreat190-0.json" \
  "$P/air190-0.json" "$P/variant192-0.json" "$P/reply193-0.json" "$P/intercept195-0.json" \
  "$E/data/system.zss" "$P/native195-0" > "$P/q195-on201.txt"
cmp "$P/q195-on201.txt" "$P/q195-0.txt"
dotnet "$check" "$@" "$P/exit0.json" "$P/low0.json" --air-reply "$P/retreat190-0.json" \
  "$P/air190-0.json" "$P/variant192-0.json" "$P/reply193-0.json" \
  "$E/data/system.zss" "$P/native193-0" > "$P/q193-on201.txt"
cmp "$P/q193-on201.txt" "$P/q193-0.txt"
dotnet "$check" "$@" "$P/exit0.json" "$P/low0.json" --close-pursuit "$P/retreat190-0.json" \
  "$P/air190-0.json" "$P/variant192-0.json" "$E/data/system.zss" "$P/native192-0" > "$P/q192-on201.txt"
cmp "$P/q192-on201.txt" "$P/q192-0.txt"
dotnet "$check" "$@" "$P/exit0.json" "$P/low0.json" --retreat-contact "$P/retreat190-0.json" \
  "$P/air190-0.json" "$E/data/system.zss" "$P/native190-0" > "$P/q190-on201.txt"
cmp "$P/q190-on201.txt" "$P/q190-0.txt"
dotnet "$check" "$@" "$P/exit0.json" "$P/low0.json" --neutral-retreat "$P/retreat190-0.json" "$E/data/system.zss" "$P/native187-0" > "$P/q187-on201.txt"
dotnet "$check" "$@" "$P/exit0.json" "$P/low0.json" --guard-motion "$P/retreat190-0.json" "$E/data/system.zss" "$P/native186-0" > "$P/q186-on201.txt"
dotnet "$check" "$@" "$P/exit0.json" "$P/low0.json" --guard-walk "$P/retreat190-0.json" "$E/data/system.zss" "$P/native185-0" > "$P/q185-on201.txt"
dotnet "$check" "$@" "$P/exit0.json" "$P/low0.json" --guard-retake "$E/data/system.zss" "$P/native184-0" > "$P/q184-on201.txt"
dotnet "$check" "$@" "$P/exit0.json" "$P/low0.json" --guard-start "$E/data/system.zss" "$P/native183-0" > "$P/q183-on201.txt"
dotnet "$check" "$@" "$P/exit0.json" "$P/low0.json" --contact-release "$E/data/system.zss" "$P/native181-0" > "$P/q181-on201.txt"
dotnet "$check" "$@" "$P/exit0.json" "$P/low0.json" --standing "$E/data/system.zss" "$P/native180-0" > "$P/q180-on201.txt"
dotnet "$check" "$@" "$P/exit0.json" "$P/low0.json" --reversal "$E/data/system.zss" "$P/native179-0" > "$P/q179-on201.txt"
dotnet "$check" "$@" "$P/exit0.json" "$P/low0.json" --edges "$P/native178-0" > "$P/q178-on201.txt"
dotnet "$check" "$@" "$P/exit0.json" "$P/low0.json" "$P/native177-0" > "$P/q177-on201.txt"
dotnet "$check" "$@" "$P/exit0.json" "$P/native176-0" > "$P/q176-on201.txt"
dotnet "$check" "$@" "$P/native175-0" > "$P/q175-on201.txt"
for version in 187 186 185 184 183 181 180 179 178 177 176 175
do
  cmp "$P/q$version-on201.txt" "$P/q$version-0.txt"
done
Q8_IKEMEN="$E" python3 -B -m unittest discover -s tools/Q8
```

## 历史门禁

同一 Release Core 对照冻结原生记录。Q175 到 Q193 共 340 场、319,600 拍，加上 Q195 的 16 场后为 **356 场、334,640 拍**，逐拍恢复。表中各入口完整输出均与冻结版本逐字节相等。

| 入口 | 场数 | 拍数 | 输出 SHA-256 |
|---|---:|---:|---|
| Q195 | 16 | 15,040 | `dc08a406e1388d2536ebac600182d3071d222dc3e304be34f8d849b1fb7652cc` |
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
