# Q173-K　松开方向同拍出拳与连续六次接触

唯一父提交 [Q172-K](../integration-q172-k/README.md) `2756c4b6e9fe09e29e6ee4f8f805a26eece6e6f7`。本次只扩展隐藏的京与古利查力度首局对战。五包完整最终链接仍为 **0/5**，正式名册及可见性不变。

## 入口和执行顺序

[ParseReleaseSession](../../core/BattleCore/Combat/SourceActualNeutralProgram.Release.cs) 复用 Q172 的九个私有源产品和同一套混合根调度，增加一份[指令名称与时窗证明](../../tools/Q173/release_product.py)。发布范围为双席互换、槽 1、种子 1、开场位置 ±60、京 1000 气和对方 0 气。开场后输入只含实际左右方向、X 或空输入。首个超杀命中后第二次指令仍按原作低气量条件走普通技。没有在恢复时写坐标、生命或气量。

1. 固定 Ikemen GO `5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0` 的 `src/char.go` 第 12267–12277 行处理自动走位及刹车，第 12458–12469 行运行 -1 并完成缓冲转移。原生观察器在这些位置以及原命令表达式求值后采样。走位中松开方向并按 X，刹车先把 20 变成 0。-1 看到前态 20、Time 0、上一拍的坐标和速度。此时尚未运行站立摩擦，200 或 205 的状态头随后清零速度。双席的 62 次直接松方向普通技均复现这一顺序，另有 18 次普通技在空输入后按下。
2. 运行时以历史方向、实际行走动画与时间、按键边沿和源物理核实出拳方。对方须静止且两根都已恢复。松方向后留 1 至 6 拍的取样使用各自的站立程序校验速度。京向前走完的二进制速度值为 `400d70a4`，空一拍后为 `3ff072b1`，空两拍后清零。古利查力度 State 0 第 1076 行的 VelSet 在前态为 20 时清 X，第 1071 行只清 Y。更晚的输入仍须通过原有方向隔离检查。尚在京多方向指令窗口中的歧义输入拒绝。
3. 选招仍执行各自原始 -1。京第 1090、1101 行依据两根中心距减 16 与 18 后向零取整的 `p2bodydist X` 选择，低于 18 进 205，否则进 200。古利查力度松后同拍的 `back_x` 存在于命令缓存，实际读取 X 并在第 1575 行选 200。松前且空一拍时也选 200。松前同拍另有 `fwd_x`，第 1518 行先选 202，这条路径见下文。不会把 202 替换成普通拳。
4. 京防住对方 200 后，退防 140 已有控制权。实测路径限定在无威胁、攻击方已站立、退防动作还剩一拍时直接按前。真实 140→20 发生在负状态前，复用行走正文和退防 AIR 时钟。历史防御记录重算防御滑动与姿态时钟，区分前走与自然退回 0。
5. 新检查点 `Q173/C/Release` 记录后续 X 前的方向时间、状态时间、速度位型和缓冲命令。恢复时重新核对每次选择、原始判定框、命中或防御收据、支付来源及退防转移。仅此入口允许最多五次地面普通技输入、六次总接触、700 拍。首次 Helper 占一次接触。落空只占输入次数。其他入口保留原有上限。

## 双席实测

[原生观察器](../../tools/Q173/native_release.py) 和 [Core 物理输入](../../tools/Q173/Release.cs) 分开构造。每次采集 11 组双席共 22 场、15,400 拍。正向 20 场完整 14,000 拍，另两场都只对照前 538 拍并拒绝第 538 拍的 202。每份记录中 Core 实际提交并逐拍恢复 **15,076 拍**。帧号从零开始。

每场从 5900 开始。第 198 拍按下第一次指令的 X，246 出生实例 58，248 接触，249 结算 250 伤害和受方 150 气，298 销毁，385 起身。第二组指令在第 494 拍按 X，京以 205 命中。下表列出接着四拳的来源和结果。除 blend 外按键在第 538、580、622、664 拍。表中“防”表示对方防住，“空”表示无接触，未标注均为京命中。中心距取按键前的位置，保留四位小数。

| 路线 | 四次中心距 | 实测顺序 |
|---|---|---|
| outside | 53.7240、52.8849、52.0459、51.2068 | 200、200、200、205 |
| inside | 53.5240、52.6849、51.8459、48.5000 | 200、200、205、205 |
| coast | 51.5140、51.1581、56.0023、63.3533 | 205、205、200、200，依次空 1 至 4 拍 |
| stop | 56.7140、56.2649、85.9509、57.3509 | 200、200、200 空、200，依次空 5、6、1、0 拍 |
| push | 34.0000、34.0000、34.0000、34.0000 | 205、205、205、205 |
| retreat | 81.9240、48.1240、47.3781、49.2323 | 200 空、205、205、205 |
| guard | 51.1240、54.9242、53.3494、56.9747 | 205 防、200 防、200 防、200 防 |
| counter | 63.5239、61.6948、60.8558、60.0168 | 对方 200 命中、200、200、200 |
| reverse | 79.1239、69.4948、66.0558、65.2168 | 京防住对方 200、200、200、200 |
| blend | 56.3240、78.8850、39.8849、34.0000 | 528 拍 200、565 拍原地 200 空、614 拍 205、657 拍 205 |

- blend 第 528 拍是本次另一个能复现的失败点。京上一拳始于第 494 拍，旧的 36 拍隔离规则会拒绝间隔 34 拍的按键。原包水平输入域排除了其它按钮和上下方向，京剩余的复合 X 指令时限为 25 拍，证明窗口含边界共 26 拍，前后双击各为 10 拍。新入口只有从已验证的 20 松方向同拍按 X 才使用水平窗口。第 520 拍过早按前仍拒绝，第 522 拍开始前走，第 528 拍出 200，第 565 拍原地按 X 复选 200 落空。
- 分界两侧开场后双方前走拍数分别为 54 与 65、53 与 66。第 622 拍前京都连续走了 9 拍，按键时距离相差 0.2，分别读到 18 与 17。前进惯性没有额外走进近拳范围。
- reverse 中京在第 565 拍末为 140、Time 4，第 566 拍前走直接进入 20。第 580 拍松方向按 X，第 582 拍命中，第 583 拍仅扣对方 23。双方最终生命 1000 与 858、气量 73 与 212。counter 中古利查力度先打掉京 30 生命，京恢复后再走近。两路均无同时打康。
- 每份对照有 32 次推挤、440 条有序接触及支付观察、375,340 次共享随机推进。108 笔伤害中，Helper 为 22 笔，京 205 为 50 笔、200 为 34 笔，对方 200 为 2 笔。另有 10 次零削血站防、6 次京 200 落空。六次接触的五拳全中路径，古利查力度生命从 1200 降至 835，双方气量为 80 和 215。所有完整场次在第 699 拍末双方都回到 0。
- [SessionCheck](../../tools/Q138/SessionCheck/Program.cs) 用真实 BattleSession.StepExact 提交输入，再从每拍之前的 BattleCheckpoint 重读并经 BattleSimulation.Step 重算，关键帧重载源程序。对照原生状态、前态、时间、AIR 及显示元素、控制权、坐标与速度、命令读取、生命气量、变量、随机种子、父子关系、请求、推挤、碰撞和付款顺序。原生日志只用于断言。存档恢复仅验证 Core。

## 真实拒绝和未证边界

两席 unlinked 在第 538 拍松开古利查力度的前进方向并按 X。原生缓冲同时有 X 和 `fwd_x`，-1 实际读取 `fwd_x`，进入 202。原生第 544 拍接触、545 拍扣京 40，第 565 拍进入 203，566 拍再接触、567 拍扣 50，592 拍进入 204。京经过 5030、5035、5050 和倒地状态，第 699 拍还在 5120。当前 Core 在第 538 拍的第 1518 行转移处拒绝，复读快照同样拒绝，BattleSession 的已提交步、状态及调度计数均不变。该分支后面的 324 个原生拍未计入 Core。

下一步优先编译这条 202→203→204 的多段判定和气量，并为相反受击方向的京补齐空中及起身响应。没有开放持续按住方向加 X、任意时刻取消防御、其它复合指令、任意非零速、同拍双攻、贴墙换边、蹲跳、205 落空、第三角色、KO 或换局。

## 私有环境复跑

按 [Q172 准备步骤](../integration-q172-k/README.md) 复用九个已验证产品。使用 Python、.NET 8 及能构建固定引擎的 Go 环境，含原生动态库。A 为授权原包目录，E 为固定引擎的干净目录，P 为工作树外私有目录，BASE 为精确父工作树。输出产品与采集目录使用新名称。脚本只将观察器装入私有引擎副本。

```sh
set -eu
umask 077
export PYTHONPATH="$PWD/tools/MugenImporter" PYTHONDONTWRITEBYTECODE=1
set -- "$P/pair0.json" "$P/subject.json" "$P/peer.json" "$P/cast.json" "$P/fall0.json" "$P/session0.json"
dotnet build -c Release -p:NuGetAudit=false -p:RunAnalyzers=false tools/Q138/SessionCheck
check=tools/Q138/SessionCheck/bin/Release/net8.0/SessionCheck.dll
for seed in 0 123
do
  PYTHONHASHSEED="$seed" python3 tools/Q173/release_product.py --archives "$A" --engine "$E" --out "$P/release$seed.json"
  python3 tools/Q173/native_release.py --archives "$A" --engine "$E" --out "$P/native173-$seed"
  dotnet "$check" "$@" "$P/native173-$seed" --release "$P/x0.json" "$P/recast0.json" "$P/close0.json" "$P/release$seed.json" > "$P/q173-$seed.txt"
  tail -2 "$P/q173-$seed.txt"
done
cmp "$P/release0.json" "$P/release123.json"
cmp "$P/q173-0.txt" "$P/q173-123.txt"

dotnet build -c Release -p:NuGetAudit=false -p:RunAnalyzers=false "$BASE/core/BattleCore"
dotnet build -c Release -p:NuGetAudit=false -p:RunAnalyzers=false tools/Q170/PriorBytes
prior=tools/Q170/PriorBytes/bin/Release/net8.0
mkdir "$P/prior173"
cp "$prior"/PriorBytes.* "$P/prior173/"
cp "$BASE/core/BattleCore/bin/Release/net8.0/NewKOF.BattleCore.dll" "$P/prior173/"
dotnet "$P/prior173/PriorBytes.dll" "$@" "$P/x0.json" "$P/recast0.json" --reselect "$P/close0.json" > "$P/ref173.txt"
dotnet "$prior/PriorBytes.dll" "$@" "$P/x0.json" "$P/recast0.json" --reselect "$P/close0.json" > "$P/new173.txt"
cmp "$P/ref173.txt" "$P/new173.txt"
dotnet "$check" "$@" "$P/native172" --reselect "$P/x0.json" "$P/recast0.json" "$P/close0.json"
dotnet "$check" "$@" "$P/native171" --close "$P/x0.json" "$P/recast0.json" "$P/close0.json"
dotnet "$check" "$@" "$P/native170" --retry "$P/x0.json" "$P/recast0.json"
dotnet "$check" "$@" "$P/native169" --recast "$P/x0.json" "$P/recast0.json"
dotnet "$check" "$@" "$P/native168" --continuous "$P/x0.json"
dotnet "$check" "$@" "$P/native138"
Q8_IKEMEN="$E" python3 -B -m unittest discover -s tools/Q8
```

两种 Python 哈希种子下的指令产品均为 `2b382580a9a03a5c0644dad9f3fa649465c2b7e7b142f90b6390b4a53e546ecc`。两个独立构建的原生探针各跑一份双席矩阵，含后补的 blend，所选观测行摘要均为 `28e79727ac920f4ac6d1a899fdf20ac0852e6e6ffdb0fff1f69bface72eefdb3`。产品、原始日志、原包与可执行文件留在私有环境。

## 既有门禁

复用各阶段原始私有证据。Q172 在候选 Core 上使用冻结检查器与新检查器分别执行，输出与原记录一致。另用同一 [PriorBytes](../../tools/Q170/PriorBytes/Program.cs) 分别加载父版与候选版 Core，比对初始快照和逐拍检查点、事件、请求及有序支付。其他摘要与原记录比对。

| 入口 | 拍数 | 摘要 |
|---|---:|---|
| Q172 | 12,600 | `380329C25982E43EA0C1461595A3BD720561FF8277C34840515969B100DC4CAE` |
| Q171 | 8,400 | `272C3B43F310F3D1B5FCF500455C149E5CFC8D4CCF455163AF4791CC810A1C65` |
| Q170 | 9,800 | `48313D41FDE1F566432BB3441AD3576E49209F4EC69ED97E7FBC769F06172B82` |
| Q169 | 9,200 | `DA6EEB2CEB3337CC031F79543E8A2612E83F7F3BF38B6B8826C4102DFBD4F31D` |
| Q168 | 15,600 | `FE18D4B5051CE119A48C4E5E7238A90F2D6475D7211415CDF087A3C36155F729` |
| Q138 | 9,352 | `C865DE09D9F04E5DF3AA6EED1AF3832D71758AB29DD69FF081B3F4154E7DFE81` |
| Q137 | 4,360 | `D52B9D90ECE579B63BEB9ED8D17FC9BBED563AFF9ADAAA804C84430BAFA4192C` |
| Q133 | 3,488 | `EA8880F45BF95E762DDAC73B64DED66999D9FACF33CCCF8B6857FF51D3490B63` |
| 默认 | 1,280 | `6B70C53CBC6D6DFB7A58B8AE90119C11CD189B154DCFC1E7EAC4B42760323406` |

九组旧入口共 74,080 拍。另跑 Q129 的 8,712 拍、Q127 的 1,248 拍、Q57 的 5,384 拍、Q63 的 5,880 拍和 Q124 的 668 拍（Terry 样本为 0），以及 Q8 的 82 项测试。Core 编译保留原有 `BattleSimulation.SourceObjects.cs` 第 152 行 CS8602 警告。

每份新门禁报告 `PASS steps=15076 hits=108 counters=0 blocks=10 draws=375340 rejects=4710`。4,710 次拒绝包括旧 Q172 入口在第 538 拍拒绝移动出拳、双根所有者或入口混用、篡改指令产品、删改当前或历史选择与速度、错误退防时机、支付来源错位、同时按键、输入超限、700 拍越界和未接通的 202。负例中的历史记录编辑重算了双方存档摘要。
