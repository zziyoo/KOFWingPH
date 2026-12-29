# Q209-K　第三次可控扫描起跑与空中命中后的地面拳

唯一父提交为 [Q207-K](../integration-q207-k/README.md) 的 `b4f353f376f3973be900240448dbb2b5e18c4d3f`。新增隐藏入口 [ParseThirdScanSession](../../core/BattleCore/Combat/SourceActualNeutralProgram.ThirdScan.cs)，沿用同一批所有者绑定产品、普通技、受击与支付程序。京 600 命中后，地面 200 能否再次命中取决于双方先前的实际位移。下面的拍号和距离都来自实测，仅供复核。

## 原生输入与源时钟

[采集与复核脚本](../../tools/Q209/native_third_scan.py) 从固定 Ikemen GO `5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0` 的两份独立 Q193 观察器构建重新采集。测试程序 SHA-256 分别为 `8890c8385b0c91c38aa86094ae825661031f2792eb4e7d46f339109dc08ac0db`、`8bc78c438aa043c43710b561287339fe3c55323613f1aaabdaa76fa5f8d94994`。每轮 22 组物理输入均换席，共 44 场、41,360 拍，其中 28 场接入新增 Core 对照，16 场为原生边界对照。每轮 607,254 条归一化记录逐条相同，SHA-256 为 `7f97a938d951250a9cc8eb97ab1b8197ac3e246d43338fb64ce5fa4e39c8f687`。

- 保留从首局开场、Helper 到京后撤受击的前缀。古利查力度在 665 拍选中远拳 200，667 拍接触，668 拍支付 30 伤害及 21 / 18 气。首个可控扫描由 200 的源 AIR 总时长、攻击停顿以及 −1 先于正文执行的顺序计算。684 拍扫描仍在 200，正文随后回 0。同拍京在 5040 恢复时选出 600。
- 685、686 拍古利查力度均空手保持 0，687 拍按前先由准备阶段进入 20，随后 −1 选中 100。首按实采 677、678、682、684。间隔 10 仍有效，间隔 11 过期。FF 内部计时由固定命令实现、原 CMD 与输入边沿推导，观察器记录物理键、选择和控制器阶段，未直接读取 FF 寄存器。
- [输入采样](../../core/BattleCore/Combat/SourceActualNeutralProgram.RunWhiff.cs) 沿用 SourceDoubleTapClock 和已证的前两次扫描。新增分支只有前缀仍有效时才能继续等候，且第二个边沿必须完成 FF。允许起跑的观察范围止于 600 第一个有效攻击框之前的最后一个动作更新，由 AIR 各元素时长之和确定。这个限制只界定本次验证范围，原版的 FF 并不以对手攻击为触发条件。
- 100 每拍局部位移 6.5。687 拍起跑，695 拍 Time 为 8，即使当拍已经松前也未满足 101 的 Time 至少 10 条件。实测按前 8 拍或 9 拍，均在 100 身份下被 600 打康。接触时的间距约 60.55112 至 74.55113，未发生身体推挤。696 拍只支付一次 20 伤害、京 14 气、古利查力度 12 气。京停顿 7 拍，704 拍落入 52，708 拍回到 0。受方经 5000、5001 于 715 拍回到 0。

## 恢复后重新判距

京从 735 拍开始前进，源速度为 2.6，摩擦系数为 0.85。松键后第一拍 0 正文仍带约 2.21 位移，下一拍速度归零。800 拍京按 X 选择 200。源 AIR 为 2、3、3 拍，第二元素提供攻击框。复核脚本从两个原包读取独立站姿与攻击 AIR，按动作时钟、朝向和单精度坐标重算重叠。

| 输入组 | 古利查力度前期多走拍数 | 京恢复后走动拍数 | 715 拍间距 | 800 拍间距 | 地面结果 |
|---|---:|---:|---:|---:|---|
| more | 0 | 10 | 101.04135 | 72.83137 | 落空，808 拍正常回 0 |
| one | 0 | 11 | 101.04135 | 70.23137 | 802 拍横向重叠约 0.76863 |
| shift | 1 | 10 | 98.24135 | 70.03136 | 802 拍横向重叠约 0.96864 |
| closer | 5 | 8 | 87.04134 | 64.03135 | 802 拍横向重叠约 6.96865 |
| answer | 0 | 10 | 101.04135 | 72.83137 | 落空后对手 860 拍按 X，862 拍命中 |
| wide | 0 | 8 | 101.04135 | 78.03136 | 落空后同样被对手 200 命中 |

| 28 场新增对照的结果 | 场次 | 京最终 HP / 气 | 古利查力度最终 HP / 气 |
|---|---:|---:|---:|
| 200 命中，803 拍支付 23 伤害及 16 / 13 气 | 18 | 970 / 71 | 884 / 217 |
| 200 落空，无后续攻击或额外支付 | 6 | 970 / 55 | 907 / 204 |
| 200 落空后对手反击，863 拍支付 30 伤害及 21 / 18 气 | 4 | 940 / 73 | 907 / 225 |

首次地面出拳即使落空也会留下输入与选招记录。[选招发布](../../core/BattleCore/Combat/SourceActualNeutralProgram.Reselect.cs) 与检查点恢复调用同一份来源校验。恢复检查先从双方已验证的落地、受击返回位置出发，重算京的步行及制动、对手的待机 AIR 时钟，再由 [CheckSelections](../../core/BattleCore/Combat/SourceActualNeutralProgram.Reselect.cs) 复核已过活动元素与原付款记录。反击后仍复核前一记落空的来源。运行时不读取采集记录。

## Core 与旧入口

原 Q207 Core 对 28 场输入均在 686 拍以 `Unlinked post-punch edge.` 拒绝。负例还发现，如果只在恢复时核验选招，745、746、750 拍提前按 X 会先发布 200，下一拍才报错。最终版在发布当拍拒绝这三组输入，双席分别尝试双方按键，检查拒绝前后状态字节不变。

新快照使用 `Q209/C/ThirdScan`，双方都须启用新入口。对两侧一起修改且重新计算摘要的检查点，拒绝伪造的 FF 时钟、起跑分支、付款和站姿选招来源，含攻守方单比特坐标偏差、待机动画偏差以及联动修改步行末拍与制动时间。

[RouteCheck](../../tools/Q175/RouteCheck/Program.cs) 从开场运行真实 BattleSession，逐拍将动作、状态与控制、动画元素、位置速度、物理键、共享随机、碰撞几何、接触写入顺序和请求与原生观察作对照。每拍在另一份 Core 从该拍前的存档复算，比较状态字节、事件、写入与请求。未运行 Ikemen 原生存档恢复。

每轮通过 **28 场、26,320 拍、26,320 次逐拍恢复**。按整场累计 134 次伤害支付、28 次防御、0 次身体推挤、689,445 次共享随机抽取、3,668 次阶段检查、7,280 次命令采样核对、3,584 次双后核对和 10,534 次预期拒绝。保留既有 7000 缺图请求 32 次。两份采集分别搭配种子 0 与 123 的动作产品，Core 检查输出逐字节一致，SHA-256 均为 `9cf55243e2d1596ea758de5a052e2c5322abe537b68f45c0aeca175c7f270fc0`。

使用同一份 Release Core，Q175 至 Q207 的 20 组冻结回放共 **474 场、445,560 拍**，检查输出逐字节匹配。使用新增命令行选项后的检查程序复核 Q207，旧 30 场、28,200 拍输出的 SHA-256 仍为 `00c28961c1f87fea6be04b46d870e85d96997c85af374fd38a61a0ea1b51f4cc`。按路线去重，含本轮新增共 **502 场、471,880 拍**。其他 23 份冻结输出逐字节相同，含默认 1,280 拍摘要 `6B70C53CBC6D6DFB7A58B8AE90119C11CD189B154DCFC1E7EAC4B42760323406`。Q8 通过 82 项，Git 树保持 `a7595340493dc4fcea52ae92be17837ee5c3fead`。没有运行全仓套件。Core 构建保留已有的 `BattleSimulation.SourceObjects.cs` 第 152 行 CS8602 警告。

## 未接入边界

原生较早的 686 拍起跑仍在 Q207 覆盖内。下一阻塞是 688 拍才起跑，此时 600 已经出现攻击框，695 拍仍以约 1.94887 的横向重叠打中，恢复后京 200 落空。再迟至 689 拍，600 落空，古利查力度 699 拍进入 101，702 拍回到 0，随后京改选 205 并命中。这两条只作原生对照。

第三次扫描前已过期的前缀、首按本身先进入步行的 FF、过早松前、受击后继续按前均保持拒绝。六接触后原生仍可出拳，实采 last 组 860 拍古利查力度出拳落空，Core 继续拒绝新增选择。保留 940 拍、六接触、两次 BB，以及墙角、异重、交叉推挤、KO 和换局等未验证边界。正式名册、可见性与现代对战不变。完整角色最终闭合 **0/5**。原包、生成产品、原始轨迹与二进制仅留在私有云端。

## 私有环境复跑

按 [Q207 私有环境说明](../integration-q207-k/README.md#私有环境复跑) 准备私有目录 P、授权 ZIP 目录 A、固定引擎 E、两份独立观察器、原有动作产品及冻结结果。下述命令从仓库根运行。输出目录必须是新路径。若已有两份采集，可省略 `--source` 和其后的两个目录进行复核。

```sh
set -eu
umask 077
export PYTHONPATH="$PWD/tools/MugenImporter" PYTHONDONTWRITEBYTECODE=1
set -- "$P/pair0.json" "$P/subject.json" "$P/peer.json" "$P/cast.json" "$P/fall0.json" "$P/session0.json"
set -- "$@" "$P/x0.json" "$P/recast0.json" "$P/close0.json" "$P/release0.json" "$P/launch0.json" "$P/route0.json"
dotnet build tools/Q175/RouteCheck -c Release -p:NuGetAudit=false -p:RunAnalyzers=false
check=tools/Q175/RouteCheck/bin/Release/net8.0/RouteCheck.dll
python3 tools/Q209/native_third_scan.py --peer "$P/peer.json" --archives "$A" --engine "$E" \
  --source "$P/native193-0" "$P/native193-123" --out "$P/native209-0" --repeat "$P/native209-123"
for seed in 0 123
do
  dotnet "$check" "$@" "$P/exit0.json" "$P/low$seed.json" --third-scan "$P/retreat190-$seed.json" \
    "$P/air190-$seed.json" "$P/variant192-$seed.json" "$P/reply193-$seed.json" \
    "$P/intercept195-$seed.json" "$E/data/system.zss" "$P/native209-$seed" > "$P/q209-$seed.txt"
  tail -1 "$P/q209-$seed.txt"
done
cmp "$P/q209-0.txt" "$P/q209-123.txt"
sha256sum "$P/q209-0.txt"
dotnet "$check" "$@" "$P/exit0.json" "$P/low0.json" --walk-intercept "$P/retreat190-0.json" \
  "$P/air190-0.json" "$P/variant192-0.json" "$P/reply193-0.json" "$P/intercept195-0.json" \
  "$E/data/system.zss" "$P/native207-0" > "$P/q207-on209.txt"
cmp "$P/q207-on209.txt" "$P/q207-0.txt"
Q8_IKEMEN="$E" python3 -B -m unittest discover -s tools/Q8
```

更早的冻结入口按 [Q207 回放命令](../integration-q207-k/README.md#私有环境复跑) 和[历史门禁](../integration-q205-k/README.md#历史门禁)里的对应命令复核，使用本提交构建的 Release Core。
