# Q176-K · 下后防结束后站起和续战

唯一父提交为 [Q175-K](../integration-q175-k/README.md) 的 `473a317c6f331dab456a05d7e9571d6c88748dbb`。这是隐藏的首局双根入口。角色名册和可见性不变，五包完整闭合仍为 **0/5**。

京持续按下后时，古利查力度的 202、203 都从头顶落空。威胁消失后，实际进入 **140 → 京自有 11 → 公共 12 → 0**。主动松下并继续按后会让 20 抢在 12 结束前接管。保持下、只松后则留在蹲姿。两段都不产生伤害、防御支付或 152/153，不可据此推断蹲防硬直。

## 原生与旧边界

从两个授权的原始归档、槽 1、第一局、初始距离 120、京初始气量 1000、对手 0、共享随机种子 1 开始。每局都经过 5900、开场、子体命中与回收、受方起身、京 205 和双方恢复。延用前版 near 的物理按键至第 590 拍。没有改写中途位置、气量或状态。下表以零起算，方向按角色朝向换算，左右两席独立运行。

- **RED**　旧 Core 对原生可达操作在两席均拒绝。第 638 拍只松后报 `Outside verified directional recovery.`，同拍全松报 `Unproved crouch exit.`，继续下后到 641 报 `Unproved directional guard.`。检查器每局还先用旧入口重验首个拒绝点。
- 第 590 拍古利查力度松前进按 X，真实 fwd_x 进入 202。京自第 591 拍按下后，经自有 10 和动作后部的公共 120，592 进入 131。攻方 606 进入 203，622 到 204，635 回 0。611 至 622 连续 12 次推挤，635 拍碰撞更新后威胁解除，636 拍进入 140，动画 141。以下是两席共同实测结果，拍号只用于输入测试和对照。

| 用例 | 松后 | 松下 | 进入 11 | 进入 12 | 进入 20 | 回 0 | 京再次 X 和源选择 |
|---|---:|---:|---:|---:|---:|---:|---|
| hold | 693 | 693 | 641 | 693 | — | 699 | 720 → 205 |
| together | 644 | 644 | 641 | 644 | — | 650 | 695 → 205 |
| back-up | 644 | 674 | 641 | 674 | — | 680 | 681 → 205 |
| during | 638 | 656 | 641 | 656 | — | 662 | 663 → 205 |
| early-both | 638 | 638 | — | 638 | — | 644 | 693 → 205 |
| down-up | 648 | 644 | 641 | 644 | 645 | 648 | 705 → 205 |
| long | 756 | 747 | 641 | 747 | 748 | 756 | 835 → 200 |

京的 X 在两拍后命中，下一拍扣 23 血，攻受双方分别加 16 和 13 气。古利查力度再于 888 按 X，真实进入 200，890 命中，891 扣 30 血，分别加 21 和 18 气。916 拍双方均已回到 0。所有伤害和气量均由既有源表达式、碰撞和支付账本产生。

## 源顺序和保存

1. [产品生成器](../../tools/Q176/exit_product.py) 核对 Q175 产品、固定引擎与归档身份，并核实公共库中的 11 被覆盖而 12 仍归公共库。读取京自有文件第 443 行的 11、449 和 454 行两个控制器及 AIR。两种 Python 哈希种子生成相同产品，SHA-256 为 `17669b13188995554a26083de90ce50b8c362620f2c6048e2c26148f23547597`。传入不对应的旧攻击产品作为防守库会拒绝。
2. [新入口](../../core/BattleCore/Combat/SourceActualNeutralProgram.GuardExit.cs) 为 `ParseCrouchExitSession`，复用原有 `ForActualMixedSession`、`BattleSession`、公共防守程序和两个角色的负状态。Ikemen GO `5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0` 的 `src/char.go` 在 12520 行运动更新前检查 140 的状态时间与动画总长。641 拍正状态执行后仍为 140，运动前已经是 11、时间 0、动画 11、蹲姿和蹲物理。进入 11 的当拍执行一次 VelSet，原有 ChangeAnim 条件在这些路线未成立。保持元素持续时间为 -1，显示元素不变，原生 AnimTime 仍递增。
3. 源文件 12263 行附近的站起、行走与刹车判定早于负状态。松下时在负状态前进入 12，正状态前应用 AIR 12。公共第 65 行状态和 68 行控制器根据两段各三拍的动画结束转回 0，当拍执行站立正文。若仍按后，下一拍可先转 20，沿用公共行走正文换 AIR 21。松后刹车回 0 当拍仍有余速。两条后退路线的局部横速位型依次为行走时 `c0080000`、刚回 0 时 `bfe73334` 和下一拍 `00000000`。从 140 到站起这段原生 Ctrl 保持为真，允许输入的范围另受验证入口约束。back-up 和 during 在站起回 0 的紧下一拍成功出拳。
4. 新存档标签为 `Q176/C/HeldGuard`。同一账本分别保存进入 140、进入 11、两个方向松开、开始后退和退役时刻，完整退役后保留双方共有历史。恢复时校验来源、威胁、姿态、AIR、速度、按键边沿和间隔，后退位置由源位移重新计算。旧入口省略新增字段。运行时不读取原生轨迹，原生记录只供检查器对照。

## 逐拍证据

- [采集器](../../tools/Q176/native_exit.py) 独立构建两份固定版本的 Ikemen GO 探针，每轮 7 种操作 × 两席 × 940 拍。两轮选定原生观测行的 SHA-256 均为 `e9ee246a54f2abbebfc67eb694e5f37f3355f66ba64091d5f20837c1df329bc2`。逐文件另查原始日志，差别为测试耗时和未到达的古利查力度 3510 警告中两个参数的排列。没有在 Ikemen 中做存档恢复。
- [检查器](../../tools/Q175/RouteCheck/Program.cs) 在每拍提交真实 `BattleSession.StepExact`，以另一份独立载入的程序从前一拍 `BattleCheckpoint` 读回再调用 `BattleSimulation.Step`。逐项比较存档字节、事件、请求、接触与支付写入和原存档不变性。复核双方实键、状态与前态、时间、Ctrl、AIR 当前和显示元素、横纵运动、朝向、变量、生命、气量、控制时钟、目标、接触几何、推挤、音效和效果请求。以独立随机序列追到原生每拍共享种子，再对照 Core 的种子和调用次数。
- [新增对照](../../tools/Q175/RouteCheck/CrouchCases.cs) 在 140 入场到退役的 588 个动作拍核对负状态前、正状态前后以及运动前的观测，含接管顺序、继承控制、动画时间、姿态、物理和威胁。后退分支另按每拍速度和坐标位型核对。
- **GREEN**　每轮 `steps=13160 restores=13160 payments=56 blocks=0 pushes=168 missing=0 draws=347628 negatives=530 phases=588`。每局四次付款分别来自先前子体、前置 205、起立后京的普通技、对手回击。两份完整检查输出 SHA-256 为 `25cd3b9711ae466d95fc2419fef12220220231068d86a639adcac59b86c2c94f`。
- 负例包括产品改字节、新旧入口混搭、错误种子、错误下后入口、威胁消失前释放、再次按下已松方向、前下、退出中提前出拳、第九拍后退、改动 AIR 时钟、重算摘要后挪动 140 入口、移除退役历史与超时。摘要仅用于一致性检查。

## 复跑

按 [Q175 私有环境](../integration-q175-k/README.md#复跑) 准备 P、A、E 和旧产品。在仓库根目录使用 .NET 8、Python 和可构建固定引擎的 Go 环境。每次使用新的私有输出名，授权归档、生成产品、二进制和原始记录均留在仓库外。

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
  PYTHONHASHSEED="$seed" python3 tools/Q176/exit_product.py --engine "$E" --archives "$A" \
    --routes "$P/route0.json" --out "$P/exit$seed.json"
  python3 tools/Q176/native_exit.py --archives "$A" --engine "$E" --out "$P/native176-$seed"
  dotnet "$check" "$@" "$P/exit$seed.json" "$P/native176-$seed" > "$P/q176-$seed.txt"
  tail -1 "$P/q176-$seed.txt"
done
cmp "$P/exit0.json" "$P/exit123.json"
cmp "$P/q176-0.txt" "$P/q176-123.txt"
dotnet "$check" "$@" "$P/native175-0" > "$P/q175-compat.txt"
cmp "$P/q175-compat.txt" "$P/q175-0.txt"
sha256sum "$P/q176-0.txt" "$P/q175-compat.txt"
Q8_IKEMEN="$E" python3 -B -m unittest discover -s tools/Q8
```

## 兼容和未验证范围

- 同一 Release Core 运行 [Q175 原入口](../integration-q175-k/README.md#历史门禁) 和既有私有原生记录，18 场 16,920 拍、恢复 16,920 次、80 次伤害、8 次防御、32 次推挤、8 次缺图、446,985 次随机和 420 个拒绝全部保留，完整输出 SHA-256 仍为 `437808a72c2d3631504ab35844536e9fd15781980e90a3403eae1077d129d411`。六接触和拒绝第七次的测试仍在。前进拳伤害命中时 AIR 7005 的原有缺图请求仍发布，新场景两段落空没有产生此请求。
- Q174 3,040 拍输出 SHA-256 仍为 `1093e248768d07b623e0aa88fcc72cdf5d13fc85d5856d965c97812ec523a10f`。Q173 15,076 拍和六接触旧摘要仍为 `49B236971F3C2DDA07B07DFEF41F0A62091754ABE33E2B6ED797BF49472029BA`。按 [旧摘要表](../integration-q173-k/README.md#既有门禁) 比对 Q172 到默认的九组摘要共 74,080 拍。默认 1,280 拍为 `6B70C53CBC6D6DFB7A58B8AE90119C11CD189B154DCFC1E7EAC4B42760323406`。
- 使用冻结检查器分别加载父版和候选版 Core，23 份旧检查输出逐字节一致。含 Q174、Q173、Q172、Q171、Q170、Q169、Q168、Q138、Q137、Q133，另含 Q129 的 8,712 拍、Q127 的 1,248 拍、Q124 的 668 拍（Terry 样本为 0）、Q63 的 5,880 拍、Q57 的 5,384 拍以及 8 份兼容摘要文件。
- Q80、Q105、Q137、Q174 四份私有产品重新生成后与旧文件逐字节一致。Q8 通过 82 项。首次编译有既存的 `BattleSimulation.SourceObjects.cs` 第 152 行 CS8602 警告。
- 新入口仅验证下后防保持到 140 出现后再单向释放，从 12 转 20 的后退最多八个动作拍。仅在先前规定的方向技会话中使用，940 拍和六次接触限制未扩展。仍拒绝自由蹲走、松开再按、姿态切换中提前攻击等未接入的操作。未验证任意距离、任意松键时刻、受击中的蹲防退出、换边、墙角、KO、换局、第三角色、完整命令库、实际图像渲染或音频混合。旧阶段只复跑旧证据，未重新采集其原生记录，未跑全项目全套测试。
