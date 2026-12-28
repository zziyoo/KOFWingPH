# Q129-K　异主首局、公用入口和连续接触

唯一父提交为 [Q127-K](../integration-q127-k/README.md) `b52affdab55a5822e3d73cf494d8e15c0b555110`。本轮接通 Kyo-OrochiType 对 Krizalid，交换先后席。两人从各自 5900 出生，保留开场期间写入和共享随机流，再进入 [Q63](../integration-q63/README.md) 的人控战斗。正式名册与可见性不变，五包最终链接仍为 **0/5**。

## 如何接入

[生成器](../../tools/Q129/public_pair.py) 复用 Q69 的公共 5900、角色文件选择、资源身份与声音解析，Q124 的 ACT 颜色表校验，Q127 的延迟开场选择，以及两份未经修改的 Q63 单招会话。实际 ZIP、DEF、SFF、SND、AIR 和双方战斗库分别绑定。源产品的 `dependencyClosed` 和 `finalLinked` 均为 false。

```csharp
var (subject, peer) = SourceActualNeutralProgram.ParsePublicPair(
    pairBytes, subjectSessionBytes, peerSessionBytes, subjectSlot, 1);
var simulation = BattleSimulation.ForActualMixedSession(
    subject, peer, new StageDefinition(-600, 600, 0, 60));
var state = simulation.CreatePublicOpeningStart(-35, 35, 1);
var result = simulation.Step(state, FrameInput.Empty(0));
```

交换席位时仅交换传给 `ForActualMixedSession` 的两个程序。调用者不能传入已获控制的变量表，不能用单人入口或旧 Q63 直接会话代替任一方。每个根持有自己的出生槽、颜色表摘要、动画、标志、特效寿命与状态库。新检查点标记为 `Q129/C/PublicPairSession`。旧 Q127 和 Q63 保留原标记与载入入口。

## 源码与实测交接

- 先执行各自 −3、−2、−1。两份 Q63 库分别有 146 和 120 个全局位点。Kyo 的 −2 第 663 行使用真实 PalNo 和 RoundState。槽 7–12 在首拍把 var(5) 写为 1，公共 5900 第 991 行重置前的原生观测共 12 次。第 991、992 行清空整数与浮点库，第 994 行映射至各自选槽，第 996 行转 190。首拍结束 var(5) 均为 0。槽 1–12 只有六个不同 RGBA 摘要，槽 1 与 10 同色仍须区分。对手只验槽 1。
- 每方的 190 用实际对手 DEF 名称，P4 缺席。Kyo 第 233、240、246 行都未选中专属对手，第 252 行在 t1 转 191，播放 AIR 190。t37 创建 AIR 191，t96 退休，t116 进入公共 0。另一方的 190 在第 241、246、251 行请求声音，第 256 行断言 Intro，第 261、271、281、288 行的专属分支均未选择，第 303 行在 t176 转本包 0。
- 每拍动作之前，回合倒计时读取上一拍两方 Intro 的逻辑或。Kyo 已回到 0 时仍须继续执行另一方的开场和双方全局。t180 步后双方首次 Ctrl，种子为 275161122，累计 4,175 次抽取。t 以零为起点。新入口拒绝在上一个快照尚未交出控制时输入。实测首次按键为 t184 的 X。
- 采用实际输入、原状态 200、HitDef、双方 AIR 和各自受方库。按原生动作优先级更新共享随机流。碰撞当拍产生接触音与火花，下一拍结算一次。命中 Kyo 扣 30，命中另一方扣 23。命中火花 AIR 4000 和 7000 分别存活 18 和 12 拍。存档保留各自年龄。发声、特效与临时变量写入可以在 `PublicOpeningRequests` 复查。
- 原包缺件有实际影响。Kyo 受击的 −2 第 645 行控制器会请求 S0,99。SND 表没有该样本。编译时校验缺失，运行时保留原始请求并标记 `missing-sample`。九次此类请求均能对照原生调用。没有替换、补录或声称播放。

## 双席原生与 Core

[探针](../../tools/Q129/mixed_probe.py) 使用 Ikemen GO `5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0`，核对 Q74 的 98 个引擎输入。只在私有副本加入声音请求和整数重置前的观察点。沿用 Q124 的调色板设置，首拍前后均检查 0,0 与 9000,0 键精灵的实际映射。真实引擎负责命令缓冲、控制器、碰撞、时钟与物理。使用无图形、无混音的 Go 同包测试，跳过回合画面。

[输入代码](../../tools/Q129/inputs.go.in) 只发物理按键。[Core 检查器](../../tools/Q129/MixedCheck/Program.cs) 独立产生相同输入并执行 Step。两侧都没有回填位置、生命、能量、随机数或状态轨迹。

| Kyo 槽 | 起始间距 | 前两次攻击，t184 和 t282 | 第二次判定时中心距 |
|---|---:|---|---:|
| 1、5、9 | 70 | Kyo 命中，对手前走 3 拍后命中 | 84.1610 |
| 2、6、10 | 76 | 对手命中，Kyo 前走 12 拍后命中 | 69.3609 |
| 3、7、11 | 78 | 对手命中，Kyo 前走 12 拍后落空 | 71.3609 |
| 4、8、12 | 120 | Kyo 落空，对手前走 3 拍后落空 | 111.6000 |

以上为实测分组，未穷举每个槽与每个间距的笛卡尔积。距离是原生观察值，实际判定由碰撞箱计算。槽 1、10 的双席四局延长至 580 拍，t380 和 t478 再交替进攻，四次付款后双方生命分别为 940、1,154，能量各 68。t576 对手再次出拳，原生 t578 接触，t579 将 Kyo 生命扣到 910。Core 遵守四次接触上限，从 t578 拒绝，原状态与读回后的状态均检查拒绝且不发生突变。

## 云端结果

| 门禁 | 结果 |
|---|---|
| 原生 | 24 局共 8,720 拍。20 局各 320 拍，4 局各 580 拍。长局前 320 拍与扩展前的独立运行一致 |
| [实际 Step 与存档复算](../../tools/Q129/MixedCheck/Program.cs) | 8,712 拍比较通过，8,712 次从该拍之前的检查点复算。其余 8 拍只属于原生第五次接触和付款 |
| 人控交互 | 60 次出招，286 个行走席位拍。Kyo 主动命中结算 16 次，对手 22 次。两次主动攻击之间保留位置、变量、生命、能量及接触记录 |
| 共享流与请求 | 从每拍原生种子推导出 220,781 次抽取。295 次声音请求中 9 次为缺样本请求。1,416 个开场特效席位拍和 552 个命中火花席位拍 |
| 拒绝 | 445 次产品、槽位、席位、时钟、输入、舞台和越界拒绝，另有 8 次第五次接触拒绝 |
| 旧路径 | Q127-K 原生六份摘要一致，Core 1,248 拍、77 次拒绝。Q57 5,384 拍，Q63 5,880 拍，Q124 假零对照 668 拍。Q8 共 82 项 |

逐拍对照双方 State、Prev、Time、动画号、控制、横向位置与速度的 float32 位、生命、能量、停顿、朝向、60 个整数变量、根数量、回合阶段、倒计时、显示请求与寿命、声音、输入和共享随机游标。开场动作另比较 AIR 当前及显示元素。复算检查完整存档字节、战斗事件、有序请求以及旧状态不变。原生第五次接触用于验证边界，没有将四次限制抬高。Core 使用 Release 和 `-p:NuGetAudit=false -p:RunAnalyzers=false`，仍有既有的 `BattleSimulation.SourceObjects.cs:152` CS8602 警告。

## 复跑

从仓库根运行。A 指向两个授权 ZIP 所在目录，E 为固定的干净 Ikemen 源码树，P 是工作树外尚未创建的私有目录。需要已有 Go 依赖与原生链接环境、Python 和 .NET 8。脚本拒绝覆盖生成产品。Q124 的四个参数沿用该轮私有假零对照与错配产品。

```sh
set -eu
umask 077
mkdir "$P"
export PYTHONPATH="$PWD/tools/MugenImporter"
export PYTHONDONTWRITEBYTECODE=1
python3 tools/Q50/product.py --archives "$A" --engine "$E" --out "$P/subject.json" --mixed-session
python3 tools/Q40/product.py --archives "$A" --engine "$E" --out "$P/peer.json" --session200
for seed in 0 123
do
  PYTHONHASHSEED=$seed python3 tools/Q129/public_pair.py --archives "$A" --engine "$E" \
    --subject "$P/subject.json" --peer "$P/peer.json" --out "$P/pair$seed.json"
done
cmp "$P/pair0.json" "$P/pair123.json"
python3 tools/Q129/mixed_probe.py --archives "$A" --engine "$E" --out "$P/native"
dotnet run -c Release --project tools/Q129/MixedCheck -- "$P/pair0.json" "$P/subject.json" "$P/peer.json" "$P/native"

python3 tools/Q50/product.py --archives "$A" --engine "$E" --out "$P/set.json" --near-session
python3 tools/Q127/opening.py --archives "$A" --engine "$E" --session "$P/set.json" --out "$P/entry.json"
python3 tools/Q127/probe.py --archives "$A" --engine "$E" --out "$P/mirror"
dotnet run -c Release --project tools/Q127/OpeningCheck -- "$P/entry.json" "$P/set.json" "$P/mirror"
dotnet run -c Release --project tools/Q57/ActualKyoSessionCheck -- "$P/set.json"
dotnet run -c Release --project tools/Q63/ActualMixedSessionCheck -- "$P/subject.json" "$P/peer.json"
dotnet run -c Release --project tools/Q124/BirthCheck -- "$ZERO_BIRTH" "$ZERO_BATTLE" "$ZERO_LOGS" "$RUGAL_MOTION"
Q8_IKEMEN="$E" python3 -B -m unittest discover -s tools/Q8
```

| 私有输入或证据 | SHA-256 |
|---|---|
| Kyo 授权 ZIP | `f86f6b65b8d63a41f2939f02d92244c64c83dd8d991a5b8c1115a5a685adbbeb` |
| 对手授权 ZIP | `f1f649cbe5c065cce0dad3270ed761b62a12973f4397035d356a485116dea2e2` |
| Kyo Q63 库 | `d75e83a6b9bdb50dac77dbac8abd0afdc70e0009743ab4c789354f991b9fe896` |
| 对手 Q63 库 | `ad68574e2fe44ebdb309736bcb68c336e1533f07412dc1bc71026704ec85023a` |
| Q129 两根开场，两个 Python 种子字节一致 | `74b6fcbd1a4a9ae50e5bb046709a43416be7303e4cbafac6a581240fc6554963` |
| 各局前 320 拍含出生、重置行 | `2398d7dd066ba5985e179b2f7233acaa5eeaac08fb0b954dbb1b3ea8003ff49f` |
| 含延长局的原生有效行 | `e47c33cfcdfd81b6042fe149f21be2c046910861b43d08a856e5aa657a5c89ed` |

## 验收边界

覆盖固定种子 1、单人队、首局、对称出生和 ±600 舞台。交互沿用 Q63 的人控水平移动与独立 X 输入，最低间距 69，最多四次接触、600 拍。两侧只共享已经证明的外部公共状态，正体选择、受方和资源仍归各自所有者。未验证 Kyo 对 Shingo、Benimaru、Iori 等专属开场，其他异主组合、对手其他调色槽、AI、站蹲防、跳跃、必杀、KO 和换局。Q7 记录的 2010→2020 等整包缺口仍在。未运行图形前端、实际音频播放、原生存档恢复或完整 Core 套件。所有原包、生成产品、完整轨迹和可执行文件均在云端私有目录。
