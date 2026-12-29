# Q174-K　古利查力度前进拳两次命中，京倒地起身

唯一父提交为 [Q173-K](../integration-q173-k/README.md) `d53ced117905f20bda146e0c9046f188573d761f`。只扩展隐藏的双根首局验证入口。五包的完整最终链接仍为 **0/5**，正式名册和可见性没有改动。

## 实际入口与证据

[LaunchCheck](../../tools/Q174/LaunchCheck/Program.cs) 在 `BattleSimulation.ForActualMixedSession` 创建原始开局。双方槽 1、共享随机种子 1、起点 ±60，京初始 1000 气，古利查力度 0 气。先由京的第一个方向指令进入 2000、2010，子体 2020 命中并退出。古利查力度起身后，两人自然靠近，京的同组指令在低气量下改出 205。两人恢复时京满血、16 气，古利查力度 927 血、163 气。此时再由古利查力度前进，松方向的同拍按 X。没有写入中途的坐标、生命、气量或随机数。

旧 `ParseReleaseSession` 在两席分别于第 538 或 549 拍拒绝了 -1 第 1518 行的 202 转移。新 [ParseLaunchSession](../../core/BattleCore/Combat/SourceActualNeutralProgram.Launch.cs) 复用前十份产品，另外要求一份两位所有者都匹配的[原始状态和受击产品](../../tools/Q174/launch_product.py)。入口版本 `Q174/C/Launch` 由两个宿主共同确认。新路径只接收这次已证实的 `fwd_x`。原始方向时窗、State 20 释放、-3/-2/-1、源状态选择、变量及共享随机仍经原有根调度。

[原生采集](../../tools/Q174/native_launch.py) 使用 Ikemen GO `5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0`。两个独立私有构建各运行两组输入、每组互换两席，各 4 场 × 760 拍。下列时间从零开始，均为实际观测。Core 从物理输入独立运行，原生日志只用于检查。

| 前进长度 | 中心距 | 松开且按 X | 202 接触 / 扣血 | 203 接触 / 扣血 | 204 / 攻方回 0 | 京进入 5030 / 5100 / 5120 / 回 0 |
|---|---:|---:|---|---|---|---|
| 3 拍 | 63.52395 | 538 | 544 / 545 | 566 / 567 | 592 / 605 | 579 / 611 / 687 / 711 |
| 5 拍 | 57.92394 | 549 | 555 / 556 | 577 / 578 | 603 / 616 | 590 / 622 / 698 / 722 |

- 202、203、204 在原包第 1501、1561、1617 行，共 14 个正状态控制器。按序求值音效、Width、HitDef、VarSet、VelAdd、PosSet 和 ChangeState。202 状态头入场加 20 气。HitDef 第 1529、1587 行都没有指定 priority。固定引擎 `src/char.go` 第 753 行默认值为 4。首轮对照发现先前普通技的优先级 3 不能沿用。
- 第一次冻结结束后，MoveHit 使第 1549 行写入 Var(5)。第二次 HitDef 对该变量求值。两次使用本次 AIR 的攻击框和受方当拍显示的受击框，第二次还要加上 203 的空中位移。京当时在 5001，第一段的地面反应尚未结束。冻结前留下的第一份地面时钟和付款收据与第二段分开保存，避免把 5001 误计为已回到 0 的站立攻击。
- 原始 damage、角色攻防值及公共气量系数决定结算。两次命中时实际攻防倍率都是 1。每次先确认接触，下一拍依次加攻方气量、扣受方生命、加受方气量。第一次为 28、40、24，第二次为 35、50、30。最终京 910 血、70 气，古利查力度 927 血、246 气。每次 12 拍受方震动，攻方接触后还冻结 11 拍。未放行第二段无前段确认时的分支。
- 203 依源速度与加速度运动，按原高度与速度判断转入 204。京的第二段 5000 重新启动 AIR 5030，震动解除当拍交给同一 [SourceLiveRecovery](../../core/BattleCore/Combat/SourceLiveRecovery.cs) 执行京选中的公共 5030、5035、5050、5100、5101、5110、5120 共 51 个控制器。保留落地前越过地面的原生坐标、反弹、倒地计时、防御倍率 1.5、起身无敌、倍率恢复及回 0 后的衰减。京覆盖了致死状态 5150，故生成存活反应时不要求公共 5150。原 KO 编译入口仍执行其检查。

## 验证范围

每份原生证据对应 3,040 次真实 `BattleSession.StepExact` 提交，另用独立加载的 Core 从每拍前的 `BattleCheckpoint` 读回，经 `BattleSimulation.Step` 重算 3,040 次。比较状态字节、事件、请求、有序接触写入和原快照不变性。验证的是 Core 存档恢复。原生对照为两次独立从头运行，未进行原生存档恢复。

- 每拍对照实键、状态、前态、时间、控制、AIR 当前与显示元素、X 和水平速度位型、面向、生命、气量、定格、变量、共享随机、声音请求、效果寿命、震动和残影请求、接触及支付顺序。新分支另比对双方 Y 和垂直速度位型、MoveHit、威胁距离、目标关系、两次 AIR 重叠量、震动和受击时间、倒地时间、免疫与攻防倍率。
- 每份结果为 `steps=3040 restores=3040 payments=16 missing=8 draws=79687 negatives=99`。16 次伤害事件包括 4 次 Helper、4 次 205、8 次新命中。两份完全相同的检查器输出 SHA-256 为 `1093e248768d07b623e0aa88fcc72cdf5d13fc85d5856d965c97812ec523a10f`。99 个负例之外还单独验证旧入口 4 次拒绝。负例包括混用入口和所有者、改产品、错种子、提前松方向、双攻、越界输入、篡改并重新封存接触几何、命中确认、付款、空中速度和防御倍率。
- 两份原生选定行摘要均为 `cc408044aab7241c6cfd8d7904ed7b54777efeed04657b999277cfce3f724b7c`。两个哈希种子生成的私有产品均为 `5c54bbe268ae7e900a922108d0698fb921d0cb3b25e7071078d31763dcfb55d4`。
- 古利查力度原始 AIR 7005 第 11 个元素引用的 SFF (7005, 10) 缺失。沿用原 AIR 生命周期并发布缺图请求，每场两次，不补图。未验证画面渲染、音频混合或音量。私有包、产品、日志和二进制不在仓库内。

## 边界

只有上述已恢复的 205 后、两组窄距离范围及相应前进长度才接受新动作。两次攻击都要求实际相交，第一段无确认、格挡、落空、宽度导致推挤、第三角色、换边、KO、换局都没有接入。新动作后的按键一律拒绝，只验证双方恢复与空输入到第 759 拍。原通用入口保留 700 拍与六接触上限，760 拍的延长只对已经触发新动作的会话生效。下一步应从第一段未命中的原生执行出发，确认第二段独立命中的条件、结算和退场，同时扩展双方回到 0 后的下一次自由输入。

## 私有环境复跑

按 [Q173-K 准备步骤](../integration-q173-k/README.md) 复用十份旧产品。A 是授权 ZIP 目录，E 是固定引擎的干净工作树，P 是仓库之外的私有目录，BASE 是精确父提交的工作树。配置 Python、.NET 8 和可构建固定引擎的 Go 环境及动态库。为采集和生成指定不存在的输出文件或目录。

```sh
set -eu
umask 077
export PYTHONPATH="$PWD/tools/MugenImporter" PYTHONDONTWRITEBYTECODE=1
set -- "$P/pair0.json" "$P/subject.json" "$P/peer.json" "$P/cast.json" "$P/fall0.json" "$P/session0.json"
dotnet build -c Release -p:NuGetAudit=false -p:RunAnalyzers=false tools/Q174/LaunchCheck
launch=tools/Q174/LaunchCheck/bin/Release/net8.0/LaunchCheck.dll
for seed in 0 123
do
  PYTHONHASHSEED="$seed" python3 tools/Q174/launch_product.py --archives "$A" --engine "$E" --out "$P/launch$seed.json"
  python3 tools/Q174/native_launch.py --archives "$A" --engine "$E" --out "$P/native174-$seed"
  dotnet "$launch" "$@" "$P/x0.json" "$P/recast0.json" "$P/close0.json" "$P/release0.json" "$P/launch$seed.json" "$P/native174-$seed" > "$P/q174-$seed.txt"
  tail -1 "$P/q174-$seed.txt"
done
cmp "$P/launch0.json" "$P/launch123.json"
cmp "$P/q174-0.txt" "$P/q174-123.txt"

dotnet build -c Release -p:NuGetAudit=false -p:RunAnalyzers=false "$BASE/core/BattleCore"
dotnet build -c Release -p:NuGetAudit=false -p:RunAnalyzers=false tools/Q170/PriorBytes
prior=tools/Q170/PriorBytes/bin/Release/net8.0
mkdir "$P/prior173"
cp "$prior"/PriorBytes.* "$P/prior173/"
cp "$BASE/core/BattleCore/bin/Release/net8.0/NewKOF.BattleCore.dll" "$P/prior173/"
dotnet "$P/prior173/PriorBytes.dll" "$@" "$P/x0.json" "$P/recast0.json" --release "$P/close0.json" "$P/release0.json" > "$P/ref173-bytes.txt"
dotnet "$prior/PriorBytes.dll" "$@" "$P/x0.json" "$P/recast0.json" --release "$P/close0.json" "$P/release0.json" > "$P/new173-bytes.txt"
cmp "$P/ref173-bytes.txt" "$P/new173-bytes.txt"

dotnet build -c Release -p:NuGetAudit=false -p:RunAnalyzers=false tools/Q138/SessionCheck
check=tools/Q138/SessionCheck/bin/Release/net8.0/SessionCheck.dll
dotnet "$check" "$@" "$P/native173-0" --release "$P/x0.json" "$P/recast0.json" "$P/close0.json" "$P/release0.json"
dotnet "$check" "$@" "$P/native172" --reselect "$P/x0.json" "$P/recast0.json" "$P/close0.json"
dotnet "$check" "$@" "$P/native171" --close "$P/x0.json" "$P/recast0.json" "$P/close0.json"
dotnet "$check" "$@" "$P/native170" --retry "$P/x0.json" "$P/recast0.json"
dotnet "$check" "$@" "$P/native169" --recast "$P/x0.json" "$P/recast0.json"
dotnet "$check" "$@" "$P/native168" --continuous "$P/x0.json"
dotnet "$check" "$@" "$P/native138"
Q8_IKEMEN="$E" python3 -B -m unittest discover -s tools/Q8
```

旧门禁复用各阶段的私有原生记录。新采集仅限本页的两组输入。Q80、Q105 的旧默认生成结果与精确父提交逐字节相同，分别匹配 `SourceKnockout` 与 `SourcePeerLanding` 原有摘要。Q137 也重新生成并与冻结产品逐字节核对。Core 编译仍有既有 `BattleSimulation.SourceObjects.cs` 第 152 行 CS8602 警告。


## 旧入口结果

用同一个 [PriorBytes](../../tools/Q170/PriorBytes/Program.cs) 可执行程序分别装载精确父版和候选版 Core。Q173 的初始检查点、每拍检查点、事件、请求、有序接触写入共 15,076 拍，摘要都是 `49B236971F3C2DDA07B07DFEF41F0A62091754ABE33E2B6ED797BF49472029BA`。Q173 的原生对照仍报告 `steps=15076 hits=108 counters=0 blocks=10 draws=375340 rejects=4710`，包含原有六接触路线和旧入口对 202 的拒绝。

其余 [Q173-K 旧摘要表](../integration-q173-k/README.md#既有门禁) 的九组共 74,080 拍逐项一致。两部分合计 89,156 拍，默认入口的 1,280 拍仍为 `6B70C53CBC6D6DFB7A58B8AE90119C11CD189B154DCFC1E7EAC4B42760323406`。

| 检查器 | 实际步数 |
|---|---:|
| Q172 / Q171 / Q170 | 12,600 / 8,400 / 9,800 |
| Q169 / Q168 / Q138 | 9,200 / 15,600 / 9,352 |
| Q137 / Q133 | 4,360 / 3,488 |
| Q129 / Q127 | 8,712 / 1,248 |
| Q57 / Q63 | 5,384 / 5,880 |
| Q124 | 668，Terry 样本为 0 |

Q8 的 82 项测试通过。未运行完整项目全量测试、五包最终链接或其它角色的新增对局。
