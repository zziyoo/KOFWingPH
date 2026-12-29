# Q205-K　远拳结束后的双前与落空刹车

唯一父提交为 [Q203-K](../integration-q203-k/README.md) 的 `745d73a0e7a1fcf0d890aef7d0fedf4783d8473f`。在隐藏入口 `SourceActualNeutralProgram.ParseRunWhiffSession` 中，古利查力度的远拳 200 可在尚未恢复控制时采集第一段前方向。双前需要在可控的 −1 扫描中成立。随后，京 600 对 101 落空时不生成接触。101 跑完原 AIR 的三拍再回到 0。近一档距离仍会真实命中。

保留 940 拍、六接触、两次 BB。完整角色最终闭合 **0/5**。未更改正式名册、角色可见性、现代对战或默认入口。

## 两轮原生与源码核对

[原生采集脚本](../../tools/Q205/native_run_whiff.py) 使用授权 ZIP，固定 Ikemen GO `5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0` 和已独立构建的两个 Q193 Linux 观察器。复用的二进制 SHA-256 分别为 `8890c8385b0c91c38aa86094ae825661031f2792eb4e7d46f339109dc08ac0db`、`8bc78c438aa043c43710b561287339fe3c55323613f1aaabdaa76fa5f8d94994`。每轮 24 组输入，各换席一次，共 48 场、45,120 拍，均从开场启动。两轮 663,930 条归一化记录逐条一致，SHA-256 为 `cfdfa7d3a177149e20ddef0f11459f4d93378a873d2b26d334d9e89350e00f06`。采集器直接观察物理输入、状态选择和正文阶段。FF 内部计时由固定源代码及边界输入验证，原观察器没有直接输出 FF 计时寄存器。

### 远拳与输入时钟

- 沿用开场和前四次真实接触。古利查力度在 616 拍起前走零至五拍，停下后 665 拍按 X。此距离下两席的 −1 都选择 200。京在第二次按后进入 105 时被截击。667 拍接触，668 拍支付 30 伤害、攻击方 21 气和受方 18 气。
- 200 的原始 AIR 元素时长为 2、5、3。第 1101 行 HitDef 的攻击方暂停为 10，接触拍计入其中。第 1125 行以 AnimTime 为零转入可控的 0。在这里，684 拍的 −1 仍读到 200、Time 10、Ctrl 假。正文随后转入 0。同拍京从受击恢复选中 600。685 拍按前时先在 PRE 进入 20，再由第 1154 行的 −1 选择 100。
- CMD 第 207 行的 FF 为两次前方向，时限 10。固定引擎 `src/input.go` 的 Command.Step 先匹配再清除超时前缀。675 拍首次按前时 200 仍在停顿，685 拍再按前仍有效。将首按提前至 674，间隔变为 11，走入 20。把第二次前放在 683 或 684，也没有选出 100。跨拍一直按住不会产生第二个边沿。
- [运行时](../../core/BattleCore/Combat/SourceActualNeutralProgram.RunWhiff.cs) 从源 AIR 时长、HitDef 和输入边沿推导首个可控扫描，复用 [SourceDoubleTapClock](../../core/BattleCore/Input/SourceDoubleTapClock.cs)。实际 −1 必须通过原命令、站立姿态、状态排除和 Ctrl 条件。按键完成后计时会清空，因此另保留首次按住结束时的时钟。回放会重新计算两个时钟，防止修改首按拍却保留同一份已消费的 FF。

### 空地交会

主路线在第二次前按住 8 至 10 拍后松开。100 的速度控制器仍运行至源交接条件成立。695 拍转 101，速度清零，站立、闲置且有控制。脚本从原包重新读取尺寸、AIR、受击框和攻击框，在两席分别计算重叠。下表列出交接时的实测间距，运行时不读取这些坐标。

| 前走拍数 | 中心间距 | 600 的结果 |
|---:|---:|---|
| 0 | 68.051132 | 落空 |
| 1 | 65.251129 | 落空 |
| 2 | 62.451126 | 落空 |
| 3 | 59.651123 | 落空 |
| 4 | 56.851120 | 命中，横向重叠约 0.149 |
| 5 | 54.051117 | 命中，横向重叠约 2.949 |

落空时 101 的 EXIT 依次为 Time 0、1、2，AnimTime 为 −3、−2、−1。697 拍京在碰撞前已落地，切至 52，空中攻击框退役。698 拍古利查力度的第 769 行控制器以 AnimTime 为零返回 0，并在同一次行动执行 0 的正文，发布 Time 1。京 701 拍回 0。全程没有额外伤害、气量、停顿或目标。735 拍京前走七拍，800 拍按 X，802 拍命中。860 拍古利查力度按 X，862 拍反击命中。最终京 HP / 气为 940 / 75，对手 904 / 226。

命中时对手以 101 身份进入 5000，京的攻击停顿为 7，696 拍结算一次 20 伤害和 14 / 12 气。对手经 5001 于 715 拍回 0。802 拍的地面命中已是第六次接触。最终京 HP / 气为 970 / 71，对手 884 / 217。

## Core 门禁与拒绝

[RouteCheck](../../tools/Q175/RouteCheck/Program.cs) 用物理键运行 BattleSession，只用原生记录做断言。未修改的 Q203 Core 对 28 场主路线均在远拳的首次前方向处拒绝。新检查点 `Q205/C/RunWhiff` 保留已消费命令的证据、松前区间和落空退役拍。每拍从上一检查点在独立 Core 恢复，用同一帧输入比较完整状态字节、事件、请求和有序支付，同时检查原生双方状态、控制、动画、位置、速度、命令、共享随机和账本。没有执行原生存档恢复。

每轮主路线 28 场、26,320 拍、26,320 次逐拍恢复，含 24 次 600 落空和 4 次 600 命中。全场累计 140 次伤害支付、28 次防御、0 次身体推挤、692,904 次共享随机抽取、7,280 次按键核对、3,584 次双后核对和 9,412 次预期拒绝。保留 52 次原有缺图请求。两个独立观察器的采集分别配合种子 0、123 的动作产品，Core 输出逐字节一致，SHA-256 为 `42dbaaf06cf21770c7666b7a6c771f94130fda648440e997a554d2e30e6305b0`。

额外 10 组双席原生对照不计入上述 Core 主路线。负例包括修改已封口快照中的首次按住时钟、消费时钟、101 AIR、速度、返回时间和权限，以及下列真实输入边界。

| 原生对照 | 观察 | 本入口 |
|---|---|---|
| expired、early、locked、join | 超时、尚未恢复或没有松开，走入 20 | 拒绝后续步行，不延后触发 FF |
| empty | 没有第二个前，保持 0 | 不补第二个边沿 |
| later、dash | 较晚选出 100，仍在跑时已被 600 命中 | 拒绝晚一拍的追跑前缀 |
| long | 按前超过交接，受击前仍是 100 | 拒绝继续追跑 |
| four、five | 101 被命中后再按一次 X，four 落空，five 出现第七次接触 | 主路线 clip、closer 仅跑至第六次接触，不放宽上限 |

下一缺口是 FF 过期或过早完成后的 20 步行和恢复，以及晚启动仍在 100 时的接触。未接入 101 中的新取消、从 200 追跑后持后防御、未证实的墙角、异重或交叉推挤、KO、换局。Q203 既有 201 前缀的防御路径保持原样。原包、生成产品、素材、原始轨迹与二进制保留在私有云端。

## 私有环境复跑

按 [Q203](../integration-q203-k/README.md#私有环境复跑) 生成仓库外的私有目录 P、授权 ZIP 目录 A、固定引擎 E 和旧产品。保留两个 Q193 独立观察器目录、历史原生目录和冻结输出。以下命令从仓库根运行，新输出要使用空闲路径。已有两轮 Q205 采集时，去掉第一条 Python 命令中的 `--source` 和两个源目录即可只作核对。

```sh
set -eu
umask 077
export PYTHONPATH="$PWD/tools/MugenImporter" PYTHONDONTWRITEBYTECODE=1
set -- "$P/pair0.json" "$P/subject.json" "$P/peer.json" "$P/cast.json" "$P/fall0.json" "$P/session0.json"
set -- "$@" "$P/x0.json" "$P/recast0.json" "$P/close0.json" "$P/release0.json" "$P/launch0.json" "$P/route0.json"
dotnet build tools/Q175/RouteCheck -c Release -p:NuGetAudit=false -p:RunAnalyzers=false
check=tools/Q175/RouteCheck/bin/Release/net8.0/RouteCheck.dll
python3 tools/Q205/native_run_whiff.py --peer "$P/peer.json" --archives "$A" --engine "$E" \
  --source "$P/native193-0" "$P/native193-123" --out "$P/native205-0" --repeat "$P/native205-123"
for seed in 0 123
do
  dotnet "$check" "$@" "$P/exit0.json" "$P/low$seed.json" --run-whiff "$P/retreat190-$seed.json" \
    "$P/air190-$seed.json" "$P/variant192-$seed.json" "$P/reply193-$seed.json" \
    "$P/intercept195-$seed.json" "$E/data/system.zss" "$P/native205-$seed" > "$P/q205-$seed.txt"
  tail -1 "$P/q205-$seed.txt"
done
cmp "$P/q205-0.txt" "$P/q205-123.txt"
sha256sum "$P/q205-0.txt"
dotnet "$check" "$@" "$P/exit0.json" "$P/low0.json" --air-brake "$P/retreat190-0.json" \
  "$P/air190-0.json" "$P/variant192-0.json" "$P/reply193-0.json" "$P/intercept195-0.json" \
  "$E/data/system.zss" "$P/native203-0" > "$P/q203-on205.txt"
cmp "$P/q203-on205.txt" "$P/q203-0.txt"
dotnet "$check" "$@" "$P/exit0.json" "$P/low0.json" --air-push "$P/retreat190-0.json" \
  "$P/air190-0.json" "$P/variant192-0.json" "$P/reply193-0.json" "$P/intercept195-0.json" \
  "$E/data/system.zss" "$P/native201-0" > "$P/q201-on205.txt"
cmp "$P/q201-on205.txt" "$P/q201-0.txt"
dotnet "$check" "$@" "$P/exit0.json" "$P/low0.json" --air-intercept "$P/retreat190-0.json" \
  "$P/air190-0.json" "$P/variant192-0.json" "$P/reply193-0.json" "$P/intercept195-0.json" \
  "$E/data/system.zss" "$P/native195-0" > "$P/q195-on205.txt"
cmp "$P/q195-on205.txt" "$P/q195-0.txt"
dotnet "$check" "$@" "$P/exit0.json" "$P/low0.json" --air-reply "$P/retreat190-0.json" \
  "$P/air190-0.json" "$P/variant192-0.json" "$P/reply193-0.json" \
  "$E/data/system.zss" "$P/native193-0" > "$P/q193-on205.txt"
cmp "$P/q193-on205.txt" "$P/q193-0.txt"
dotnet "$check" "$@" "$P/exit0.json" "$P/low0.json" --close-pursuit "$P/retreat190-0.json" \
  "$P/air190-0.json" "$P/variant192-0.json" "$E/data/system.zss" "$P/native192-0" > "$P/q192-on205.txt"
cmp "$P/q192-on205.txt" "$P/q192-0.txt"
dotnet "$check" "$@" "$P/exit0.json" "$P/low0.json" --retreat-contact "$P/retreat190-0.json" \
  "$P/air190-0.json" "$E/data/system.zss" "$P/native190-0" > "$P/q190-on205.txt"
cmp "$P/q190-on205.txt" "$P/q190-0.txt"
dotnet "$check" "$@" "$P/exit0.json" "$P/low0.json" --neutral-retreat "$P/retreat190-0.json" "$E/data/system.zss" "$P/native187-0" > "$P/q187-on205.txt"
dotnet "$check" "$@" "$P/exit0.json" "$P/low0.json" --guard-motion "$P/retreat190-0.json" "$E/data/system.zss" "$P/native186-0" > "$P/q186-on205.txt"
dotnet "$check" "$@" "$P/exit0.json" "$P/low0.json" --guard-walk "$P/retreat190-0.json" "$E/data/system.zss" "$P/native185-0" > "$P/q185-on205.txt"
dotnet "$check" "$@" "$P/exit0.json" "$P/low0.json" --guard-retake "$E/data/system.zss" "$P/native184-0" > "$P/q184-on205.txt"
dotnet "$check" "$@" "$P/exit0.json" "$P/low0.json" --guard-start "$E/data/system.zss" "$P/native183-0" > "$P/q183-on205.txt"
dotnet "$check" "$@" "$P/exit0.json" "$P/low0.json" --contact-release "$E/data/system.zss" "$P/native181-0" > "$P/q181-on205.txt"
dotnet "$check" "$@" "$P/exit0.json" "$P/low0.json" --standing "$E/data/system.zss" "$P/native180-0" > "$P/q180-on205.txt"
dotnet "$check" "$@" "$P/exit0.json" "$P/low0.json" --reversal "$E/data/system.zss" "$P/native179-0" > "$P/q179-on205.txt"
dotnet "$check" "$@" "$P/exit0.json" "$P/low0.json" --edges "$P/native178-0" > "$P/q178-on205.txt"
dotnet "$check" "$@" "$P/exit0.json" "$P/low0.json" "$P/native177-0" > "$P/q177-on205.txt"
dotnet "$check" "$@" "$P/exit0.json" "$P/native176-0" > "$P/q176-on205.txt"
dotnet "$check" "$@" "$P/native175-0" > "$P/q175-on205.txt"
for version in 187 186 185 184 183 181 180 179 178 177 176 175
do
  cmp "$P/q$version-on205.txt" "$P/q$version-0.txt"
done
Q8_IKEMEN="$E" python3 -B -m unittest discover -s tools/Q8
```

## 历史门禁

同一 Release Core 对照冻结原生记录。Q175 到 Q201 保留 **384 场、360,960 拍**，加上 Q203 共 **416 场、391,040 拍**，逐拍恢复。表中各入口完整输出均与冻结版本逐字节相等。

| 入口 | 场数 | 拍数 | 输出 SHA-256 |
|---|---:|---:|---|
| Q203 | 32 | 30,080 | `604ab700d9d380e79194873002470410b9024d3a51e9435a5b844ef2890c680f` |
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
