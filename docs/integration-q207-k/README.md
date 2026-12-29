# Q207-K　远拳后双前过期步行与追跑受击

唯一父提交为 [Q205-K](../integration-q205-k/README.md) 的 `9ac8560f2e7209adc153a2b2ec086e67b08c48c4`。新增隐藏入口 [ParseWalkInterceptSession](../../core/BattleCore/Combat/SourceActualNeutralProgram.WalkIntercept.cs)，使用原有两名角色的校验产品。接入的两条路径都由开场开始，保留首次 Helper、四次既有接触、远拳 200 截击京的后撤和 5040 恢复首拍的空中 600。运行时只使用当前状态、物理键和已认证的角色数据。下列拍号和间距仅用于复核采集。

## 原生与源顺序

[采集器](../../tools/Q207/native_walk_intercept.py) 在固定 Ikemen GO `5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0` 上复用两份独立构建的 Q193 观察器，校验授权 ZIP 身份、来源、角色尺寸和动作数据。两份 Linux 测试程序 SHA-256 分别为 `8890c8385b0c91c38aa86094ae825661031f2792eb4e7d46f339109dc08ac0db`、`8bc78c438aa043c43710b561287339fe3c55323613f1aaabdaa76fa5f8d94994`。

每份构建重新采集 25 组输入，各换席一次，共 50 场、47,000 拍。两轮各 690,999 条归一化记录逐条一致，SHA-256 为 `0c72df3f01d392a8a87642ceb1250e14a1bd8c15feaed70f73b60c114ef6e942`。其中 14 场过期步行、16 场在 100 被打中进入新增 Core 对照，另 20 场是原生控制组。观察器记录物理键、状态选择和动作阶段。FF 内部计时从固定引擎的 Command.Step、CMD 时限与边界输入推导，未直接读取原生 FF 寄存器。

### 双前过期后进入 20

古利查力度 665 拍选中远拳，667 拍接触，668 拍支付 30 伤害及双方 21 / 18 气。由 200 的 AIR 时长和攻击停顿推得首个可控扫描。684 拍 −1 仍在 200，Ctrl 假，正文随后转 0，京在同拍由 5040 选出 600。

| 首按前 | 再按前 | 间隔 | 原生结果 |
|---:|---:|---:|---|
| 675 | 685 | 10 | 选择 100，松前后到达 Q205 的 101 |
| 674 | 685 | 11 | 进入 20，未选 100 |
| 676 | 686 | 10 | 685 保持 0，686 先准备 20，再由 −1 选择 100 |
| 675 | 686 | 11 | 685 保持 0，686 进入 20 |
| 674 | 686 | 12 | 同样进入 20 |

[首按与消费](../../core/BattleCore/Combat/SourceActualNeutralProgram.RunWhiff.cs) 复用 SourceDoubleTapClock。过期后的新按前启动新的前缀。首次或紧接的下一次可控扫描才可接受第二个方向边沿。未完成 FF 时，[根调度](../../core/BattleCore/Combat/SourceActualNeutralProgram.Pursuit.cs) 走已有 Prepare、全局控制器、20 正文、AIR 和站立物理。实采第二次按前持续 1、6、9、10、12 拍。每拍局部位移 2.8，摩擦后的速度约 2.38。松前的准备阶段已在 0，仍带 AIR 20，随后 0 正文切换 AIR 并清零速度，无额外位移。恢复时从先前的起点、方向边沿、源速度与摩擦重算位置和 AIR 时钟。

600 对走动和停下后的对手均落空。每个活动元素都与对手实际 AIR 受击框核对，发生未链接的接触会拒绝。京在 697 拍落地至 52，701 拍回 0。双方继续走位和出拳，802、862 拍交替命中。终局京 HP / 气为 940 / 75，古利查力度 904 / 226。

### 晚启动的 100 先于刹车受击

100 的原始控制器要求松前且 Time 至少为 10 才转入 101。按序执行速度、控制器、物理、碰撞及次拍付款。松键记录本身不能决定是否已经刹车。

| 原生对照 | 第二次前 | 持续拍数 | 695 拍正文及碰撞 | 结果 |
|---|---:|---:|---|---|
| brake | 685 | 10 | Time 10，进入 101 | 落空 |
| clip | 685 | 9 | Time 10，进入 101 | 普通命中 |
| four | 686 | 8 | Time 9，松前后仍为 100 | 打康 |
| later | 686 | 9 | Time 9，当拍松前仍为 100 | 打康 |
| live | 686 | 10 | Time 9，仍按住前 | 打康 |
| carry | 685 | 11 | Time 10，仍按住前 | 打康 |

clip 和 four 的碰撞中心间距都约 56.85112。前者用 AIR 101，横向重叠约 0.14888，后者用 AIR 100，重叠约 26.14888。16 场新增命中覆盖间距约 54.05112 至 68.05113。攻击方的打康计数和威胁依据实际被打断的状态判定。100 受击当拍保留原动画与非零速度并进入 5000，未执行 101 的停声。696 拍只结算一次 20 伤害、京 14 气、受方 12 气。京的 7 拍停顿后在 704 拍落到 52。对手经 5000、5001 于 715 拍回 0。后续 802 拍地面命中达到第六次接触，终局京 HP / 气为 970 / 71，古利查力度 884 / 217。

## Core 与历史门禁

未修改的 Q205 Core 对 30 场新增输入均拒绝，其中 28 场在 685 拍，2 场在 695 拍。新检查点 `Q207/C/WalkIntercept` 单独校验双方权限、步行分支、新前缀时钟、先松前后受击的身份以及原接触历史。旧入口不启用。测试还会对修改后的双方存档重新计算摘要，检验错误 AIR、单比特坐标和速度偏差、FF 时钟、受击身份、付款及返回拍是否遭拒。

每轮新增 **30 场、28,200 拍、28,200 次独立逐拍恢复**。按整场统计，共 150 次伤害支付、30 次防御、0 次身体推挤、739,434 次共享随机抽取、7,800 次输入核对、3,840 次双后核对和 11,149 次预期拒绝。保留 44 次既有 7000 缺图请求。两套原生采集分别搭配种子 0 和 123 的动作产品，Core 输出逐字节一致，SHA-256 均为 `00c28961c1f87fea6be04b46d870e85d96997c85af374fd38a61a0ea1b51f4cc`。

复用的 [RouteCheck](../../tools/Q175/RouteCheck/Program.cs) 从真实开场运行 BattleSession，每拍从上一个检查点在独立 Core 复算，比较状态字节、事件与请求。原生记录仅作断言，检查双席输入、控制权、状态时间、动画元素、坐标速度、共享随机、攻击框与受击账本。没有执行 Ikemen 原生存档恢复。

同一份 Release Core 对照冻结记录，Q175 至 Q203 共 416 场、391,040 拍。Q205 原有 28 场、26,320 拍和 9,412 次拒绝保持原样，完整输出 SHA-256 为 `42dbaaf06cf21770c7666b7a6c771f94130fda648440e997a554d2e30e6305b0`。历史 444 场、417,360 拍的逐拍恢复与冻结输出全部逐字节一致。加上新增路线一次共 474 场、445,560 拍。23 份其他产物全部逐字节相同，含默认 1,280 拍摘要 `6B70C53CBC6D6DFB7A58B8AE90119C11CD189B154DCFC1E7EAC4B42760323406`。Q8 通过 82 项，Git 树保持 `a7595340493dc4fcea52ae92be17837ee5c3fead`。未运行全仓套件。Core 构建保留原有 `BattleSimulation.SourceObjects.cs` 第 152 行 CS8602 警告。

## 保留边界

- 早于恢复时完成的双前、无松键的连续按前在原生可进入 20。此处只接入过期后出现的新边沿，继续拒绝这两种来源。首按更早、第三个可控扫描才起跑、走动超出已证上限或加入其他按键也会拒绝。
- 更短的七拍追跑按前、受击后继续按前、跑动中的新防御或取消仍未接入。下一项可单独验证的缺口是第三次扫描才选中 100 的接触与后续距离变化。原生 more 组在 695 拍命中，802 拍的后续拳落空。
- 保留 940 拍、六接触、两次 BB，以及未验证墙角、异重、交叉推挤、KO 与换局的拒绝。正式名册、可见性、默认入口和现代对战不变。完整角色最终闭合 **0/5**。原包、生成产品、原始轨迹与二进制留在私有云端。

## 私有环境复跑

按 [Q205 私有环境说明](../integration-q205-k/README.md#私有环境复跑) 准备私有目录 P、授权 ZIP 目录 A、固定引擎 E、两份独立观察器、原有动作产品及冻结结果。下述命令从仓库根运行。输出目录必须是新路径。若已有两份采集，可省略 `--source` 和其后的两个目录进行复核。

```sh
set -eu
umask 077
export PYTHONPATH="$PWD/tools/MugenImporter" PYTHONDONTWRITEBYTECODE=1
set -- "$P/pair0.json" "$P/subject.json" "$P/peer.json" "$P/cast.json" "$P/fall0.json" "$P/session0.json"
set -- "$@" "$P/x0.json" "$P/recast0.json" "$P/close0.json" "$P/release0.json" "$P/launch0.json" "$P/route0.json"
dotnet build tools/Q175/RouteCheck -c Release -p:NuGetAudit=false -p:RunAnalyzers=false
check=tools/Q175/RouteCheck/bin/Release/net8.0/RouteCheck.dll
python3 tools/Q207/native_walk_intercept.py --peer "$P/peer.json" --archives "$A" --engine "$E" \
  --source "$P/native193-0" "$P/native193-123" --out "$P/native207-0" --repeat "$P/native207-123"
for seed in 0 123
do
  dotnet "$check" "$@" "$P/exit0.json" "$P/low$seed.json" --walk-intercept "$P/retreat190-$seed.json" \
    "$P/air190-$seed.json" "$P/variant192-$seed.json" "$P/reply193-$seed.json" \
    "$P/intercept195-$seed.json" "$E/data/system.zss" "$P/native207-$seed" > "$P/q207-$seed.txt"
  tail -1 "$P/q207-$seed.txt"
done
cmp "$P/q207-0.txt" "$P/q207-123.txt"
sha256sum "$P/q207-0.txt"
dotnet "$check" "$@" "$P/exit0.json" "$P/low0.json" --run-whiff "$P/retreat190-0.json" \
  "$P/air190-0.json" "$P/variant192-0.json" "$P/reply193-0.json" "$P/intercept195-0.json" \
  "$E/data/system.zss" "$P/native205-0" > "$P/q205-on207.txt"
cmp "$P/q205-on207.txt" "$P/q205-0.txt"
Q8_IKEMEN="$E" python3 -B -m unittest discover -s tools/Q8
```

更早的冻结入口按 [Q205 回放命令](../integration-q205-k/README.md#私有环境复跑) 和[历史门禁](../integration-q205-k/README.md#历史门禁)里的对应命令复核，使用本提交构建的 Release Core。
