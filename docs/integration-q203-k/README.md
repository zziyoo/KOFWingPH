# Q203-K　追跑松前后，谁先取得防御资格

唯一父提交为 [Q201-K](../integration-q201-k/README.md) 的 `9b2cfb3f3d81b823739d7fd8360e500e4ea3819f`。隐藏的 `SourceActualNeutralProgram.ParseAirBrakeSession` 在京 600 与古利查力度追跑相遇时，允许已验证的提前松前。**101 先恢复控制，接触前仍按后才转 120**。中途点过后又松开，受到的是普通命中。完整角色最终闭合 **0/5**。正式名册、可见性、现代对战与默认入口均未更改。

## 原生证据和源顺序

[双轮采集](../../tools/Q203/native_brake.py) 使用授权归档、固定 Ikemen GO `5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0` 和既有 Q193 的两个独立 Linux 观察器构建。两个二进制 SHA-256 分别为 `8890c8385b0c91c38aa86094ae825661031f2792eb4e7d46f339109dc08ac0db`、`8bc78c438aa043c43710b561287339fe3c55323613f1aaabdaa76fa5f8d94994`。每轮 22 组物理输入，各换席一次，共 44 场、41,360 拍。每场从开场启动。两轮 606,689 条归一化记录逐条一致，SHA-256 为 `834e8dd65b20cb98ac7c4a664f295529f9440aff0be086a863cf3f270c5cafdf`。

1. 主路线由既有混合开场、Helper 与地面交手继续。古利查力度前走 9 至 12 拍，停下，665 拍按 X 选出 201，京第二次按后进入 105。667 拍京被打中，恢复时从 5040 按 X 选 600。对手 682 拍在 201 尾端按前，松开再按前，原始 −1 选择 100。
2. 古利查力度 CNS 的 100 为站立攻击，Ctrl 为假。Time 8 或 9 松前仍要执行第 745 行的速度控制器。每拍本地位移 6.5，站立摩擦 0.85，收尾速度位为 `40b0cccd`。Time 至少为 10 且不再按前时，第 729 行停止通道 5 的声音，第 735 行禁止自动步行，第 745 行设置跑速，第 750 行转 101 并恢复控制。第 763 行起的 101 为站立、默认闲置、站立物理，入口速度为零。AIR 101 单元素三拍，进入拍 AnimTime 为 −3，第 769 行返回 0 的条件尚未满足。
3. 固定引擎 `src/char.go` 的 actionRun 先跑负状态和当前正文，随后在 12473–12496 行附近根据控制权、姿态、当前按后及威胁进入 120，再执行 +1 和物理。观察器的 RUN、POST、EXIT 分别读到 100、101、101 或 120。触碰时接收方的 AIR 仍为 101 或 120，对应四个或两个受击框。防御时 600 的 GuardFlag 为 HA，接触后从 120 转 150。未防时从 101 转 5000，京的 MoveCountered 为 0，InGuardDist 为假。此前命中正在攻击的 100 会产生反击标志。
4. 继续用 Q201 的空地前宽 12 / 18、身高 60 / 65、相等重量与推挤系数。脚本从两个归档重新提取 AIR 与尺寸，核对身体和受击框、防御姿态、物理位置及首个攻击框重叠。headclose 在刹车前一拍仍处于 100，双方推至间隔 30，随后 101 停住，京再移动，间隔 33 时命中。主路线只有这一组双席发生推挤。旧 100 间隔 33.5511 无推挤及连续三次推至 30 的证据由 Q201 保留。

| 观察到的接触拍 | 101 受击 | 120 站防 | 受击 / 防御后首次回到 0 |
|---|---:|---:|---|
| 694 | 4 | 2 | 714 / 715 |
| 695 | 12 | 8 | 715 / 716 |
| 696 | 4 | 2 | 716 / 717 |

这些拍号和间距只用于复核。实测接触间距 33.0 至 45.8511。early 和 hold 同为 34.4511，前者在转入 101 前松后，后者保持到交接拍。resume 在松前后中性一拍，到交接拍才按后，同样防住。

## Core 与边界

[刹车契约](../../core/BattleCore/Combat/SourceActualNeutralProgram.AirBrake.cs) 复用有所有者和摘要约束的 Q195 产品，校验 101 的状态头、唯一控制器和 100 的 Ctrl 转移。新增的 `Q203/C/AirBrake` 检查点保存首次松前和连续按后区间。按键记录、身体轨迹与账本由两个根交叉验证。重算从合法输入区间重新执行移动、碰撞与支付，原生日志只供外部断言。旧解析器保持原有协议。

[RouteCheck](../../tools/Q175/RouteCheck/Program.cs) 先以未修改的 Q201 Core 跑同一组输入，32 场全在提前松前处拒绝，其中 693 拍 12 场、694 拍 14 场、695 拍 6 场。新入口每轮 32 场、30,080 拍，用 BattleSession 逐拍提交，在独立 Core 每拍从上个检查点恢复并比较状态字节、事件、请求与支付。未执行原生存档恢复。

命中 20 次，防住 12 次。触碰拍京停顿计数为 7，下一拍命中支付 20 伤害和京 / 对手 14 / 12 气，站防无削血，双方分别获 7 / 6 气。京从 600 落入 52 再回 0，对手经 5000、5001 或 150、151、140 回 0。京 735 拍再前走七拍，800 拍按 X，third 双席选择 200，其余选择 205。802 再次命中，803 支付 23 伤害和 16 / 13 气。双方最终均可控。

每轮完整 32 场累计 148 次伤害支付、44 次防御、2 次身体推挤、785,434 次共享随机抽取、8,320 次按键核对、4,096 次双后核对和 11,281 次预期拒绝。保留原有 7000 第十二元素缺图请求 32 次。用两套原生采集和种子 0、123 生成的动作产品复核，Core 输出逐字节一致，SHA-256 为 `604ab700d9d380e79194873002470410b9024d3a51e9435a5b844ef2890c680f`。

另外六组各换席一次，单列原生差分。下面的旁路检查不计入 32 场完整的逐拍恢复。

| 输入 | 原生结果 | Core 边界 |
|---|---|---|
| retain | 到 Time 10 才松前，未按后，101 受击 | 从 stop 分叉验证状态与一次付款 |
| run | 先在 Time 9 被击中，仍是 100 | 拒绝把提前松前后的这次接触算作 101 |
| renew | 交接时重新按前，仍是 100 | 拒绝新的前边沿 |
| press | 交接时按 X，先选 201 再受击 | 拒绝未接入的攻击取消 |
| delay | 先追跑，690 拍才按 X，仍可命中 101 | 拒绝 FF 成立时尚无空中动作的前缀 |
| wide | 对手未走近，665 选 200。695 进入 101，京落空，698 对手回 0，701 京回 0 | 682 首个前边沿即拒绝 200 前缀 |

下一缺口是 200 的尾拍缓冲、101 未接触时的完整三拍与返回 0。保留每场 940 拍、六次接触、两次 BB。松前最多提前两拍，只允许单段按后，拒绝未证的二次边沿、抢先出拳、101 或 120 上的实际推挤、交叉穿越、墙角、异重、KO、换局及越界数据。错误能力配对、松前或按后记录、位置、接触时钟和重复结算均有负例。授权包、媒体、生成产品、二进制和原始轨迹只保留在私有云端。

## 私有环境复跑

按 [Q201](../integration-q201-k/README.md#私有环境复跑) 生成仓库外的私有目录 P、授权 ZIP 目录 A、固定引擎 E 和旧产品。保留两个 Q193 独立观察器目录、历史原生目录和冻结输出。以下命令从仓库根运行，新输出要使用空闲路径。已有两轮 Q203 采集时，去掉第一条 Python 命令中的 `--source` 和两个源目录即可只作核对。

```sh
set -eu
umask 077
export PYTHONPATH="$PWD/tools/MugenImporter" PYTHONDONTWRITEBYTECODE=1
set -- "$P/pair0.json" "$P/subject.json" "$P/peer.json" "$P/cast.json" "$P/fall0.json" "$P/session0.json"
set -- "$@" "$P/x0.json" "$P/recast0.json" "$P/close0.json" "$P/release0.json" "$P/launch0.json" "$P/route0.json"
dotnet build tools/Q175/RouteCheck -c Release -p:NuGetAudit=false -p:RunAnalyzers=false
check=tools/Q175/RouteCheck/bin/Release/net8.0/RouteCheck.dll
python3 tools/Q203/native_brake.py --archives "$A" --engine "$E" \
  --source "$P/native193-0" "$P/native193-123" --out "$P/native203-0" --repeat "$P/native203-123"
for seed in 0 123
do
  dotnet "$check" "$@" "$P/exit0.json" "$P/low$seed.json" --air-brake "$P/retreat190-$seed.json" \
    "$P/air190-$seed.json" "$P/variant192-$seed.json" "$P/reply193-$seed.json" \
    "$P/intercept195-$seed.json" "$E/data/system.zss" "$P/native203-$seed" > "$P/q203-$seed.txt"
  tail -1 "$P/q203-$seed.txt"
done
cmp "$P/q203-0.txt" "$P/q203-123.txt"
sha256sum "$P/q203-0.txt"
dotnet "$check" "$@" "$P/exit0.json" "$P/low0.json" --air-push "$P/retreat190-0.json" \
  "$P/air190-0.json" "$P/variant192-0.json" "$P/reply193-0.json" "$P/intercept195-0.json" \
  "$E/data/system.zss" "$P/native201-0" > "$P/q201-on203.txt"
cmp "$P/q201-on203.txt" "$P/q201-0.txt"
dotnet "$check" "$@" "$P/exit0.json" "$P/low0.json" --air-intercept "$P/retreat190-0.json" \
  "$P/air190-0.json" "$P/variant192-0.json" "$P/reply193-0.json" "$P/intercept195-0.json" \
  "$E/data/system.zss" "$P/native195-0" > "$P/q195-on203.txt"
cmp "$P/q195-on203.txt" "$P/q195-0.txt"
dotnet "$check" "$@" "$P/exit0.json" "$P/low0.json" --air-reply "$P/retreat190-0.json" \
  "$P/air190-0.json" "$P/variant192-0.json" "$P/reply193-0.json" \
  "$E/data/system.zss" "$P/native193-0" > "$P/q193-on203.txt"
cmp "$P/q193-on203.txt" "$P/q193-0.txt"
dotnet "$check" "$@" "$P/exit0.json" "$P/low0.json" --close-pursuit "$P/retreat190-0.json" \
  "$P/air190-0.json" "$P/variant192-0.json" "$E/data/system.zss" "$P/native192-0" > "$P/q192-on203.txt"
cmp "$P/q192-on203.txt" "$P/q192-0.txt"
dotnet "$check" "$@" "$P/exit0.json" "$P/low0.json" --retreat-contact "$P/retreat190-0.json" \
  "$P/air190-0.json" "$E/data/system.zss" "$P/native190-0" > "$P/q190-on203.txt"
cmp "$P/q190-on203.txt" "$P/q190-0.txt"
dotnet "$check" "$@" "$P/exit0.json" "$P/low0.json" --neutral-retreat "$P/retreat190-0.json" "$E/data/system.zss" "$P/native187-0" > "$P/q187-on203.txt"
dotnet "$check" "$@" "$P/exit0.json" "$P/low0.json" --guard-motion "$P/retreat190-0.json" "$E/data/system.zss" "$P/native186-0" > "$P/q186-on203.txt"
dotnet "$check" "$@" "$P/exit0.json" "$P/low0.json" --guard-walk "$P/retreat190-0.json" "$E/data/system.zss" "$P/native185-0" > "$P/q185-on203.txt"
dotnet "$check" "$@" "$P/exit0.json" "$P/low0.json" --guard-retake "$E/data/system.zss" "$P/native184-0" > "$P/q184-on203.txt"
dotnet "$check" "$@" "$P/exit0.json" "$P/low0.json" --guard-start "$E/data/system.zss" "$P/native183-0" > "$P/q183-on203.txt"
dotnet "$check" "$@" "$P/exit0.json" "$P/low0.json" --contact-release "$E/data/system.zss" "$P/native181-0" > "$P/q181-on203.txt"
dotnet "$check" "$@" "$P/exit0.json" "$P/low0.json" --standing "$E/data/system.zss" "$P/native180-0" > "$P/q180-on203.txt"
dotnet "$check" "$@" "$P/exit0.json" "$P/low0.json" --reversal "$E/data/system.zss" "$P/native179-0" > "$P/q179-on203.txt"
dotnet "$check" "$@" "$P/exit0.json" "$P/low0.json" --edges "$P/native178-0" > "$P/q178-on203.txt"
dotnet "$check" "$@" "$P/exit0.json" "$P/low0.json" "$P/native177-0" > "$P/q177-on203.txt"
dotnet "$check" "$@" "$P/exit0.json" "$P/native176-0" > "$P/q176-on203.txt"
dotnet "$check" "$@" "$P/native175-0" > "$P/q175-on203.txt"
for version in 187 186 185 184 183 181 180 179 178 177 176 175
do
  cmp "$P/q$version-on203.txt" "$P/q$version-0.txt"
done
Q8_IKEMEN="$E" python3 -B -m unittest discover -s tools/Q8
```

## 历史门禁

同一 Release Core 对照冻结原生记录。Q175 到 Q195 保留 **356 场、334,640 拍**，加上 Q201 共 **384 场、360,960 拍**，逐拍恢复。表中各入口完整输出均与冻结版本逐字节相等。

| 入口 | 场数 | 拍数 | 输出 SHA-256 |
|---|---:|---:|---|
| Q201 | 28 | 26,320 | `cd5b397fef3dbc8069776cb27528ea8521ba0fc9fac8df8ef8fb7087761745db` |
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
