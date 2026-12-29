# Q181-K　接触当拍松后的站防

京在古利查力度 400 首次攻击框出现的同一拍松后，仍能防住。原生先执行 120 → 130 → 140，然后在碰撞前恢复防御标志。接触后，150 继承的前态与动画均为 140。提前一拍松后则走完一次后走和制动，400 直接命中。距离足够远时，140 虽有防御资格，400 仍会落空。

唯一父提交为 [Q180-K](../integration-q180-k/README.md) 的 `18334fb2a4021afb29a0a75c349594e117f83a54`。独立入口 [ParseContactReleaseSession](../../core/BattleCore/Combat/SourceActualNeutralProgram.ContactRelease.cs) 使用同一组 14 份源产品和固定的 `system.zss`。检查点为 `Q181/C/ContactRelease`，新增字段在旧协议中省略。正式名册、角色隐藏及 main 未改，五包完整链接仍为 **0/5**。

## 原生顺序与 Core 实现

[原生探针](../../tools/Q181/native_contact.py) 基于 Ikemen GO `5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0`。两名实际角色交换左右席，双方槽 1，种子 1，初始间距 120，京和古利查力度初始气量分别为 1000 和 0。双方从真实开场步进，京用 2000 → 2010 召唤，2020 命中并退场。双方恢复后，494 拍相同指令因气量不足回到近身 205。535 拍起让京前走 0、9 或 10 拍，另以古利查力度后走 9 拍形成落空。全程没有回填坐标、生命或气量。下文拍号从 0 开始，仅用于定位测试。

1. 古利查力度在 589 拍按下，590 拍下加 X 从 10 选 400。京在 591 拍按后。进入威胁范围后，京本拍正状态正文结束时仍为 0，晚于正文的防御检查将其送入 120。
2. 在 592 拍松后，京的常规负状态读取到后方向已松开。正状态开始为 120，时间 1。固定 `data/common1.cns.zss` 第 271、291、264、334 行对应防御开始、站防、防御结束判定和结束动作。120 动画耗尽先转到 130，130 因没有按后再转 140。此时前态为 130，动画 140，时间 0，控制开启。
3. 固定 `src/char.go` 第 12473–12480 行依据当前输入清除并重算 `SCF_guard`，此时它为关。进入 +1 时本拍恢复条件不成立。第 9963 行的 `inGuardState` 包含 140。第 12832–12835 行在有效动作更新中依据防御状态再次置位，此时 `SCF_guard` 为开。探针分别采样按键、正文结束、+1 前、更新前后、AIR 相交、实际可防判定及结算写入。
4. 第 11412–11444 行结合可防标志、攻击属性、姿态和生命作出判定。本入口限定非暂停、手动输入的站姿根与已校验的 MA 攻击。前走 10 拍时，原生重叠宽高位型为 `4206db18 / 41a00000`。防御类型 2，优先级 3。150 时间 0 保留动画 140，593 拍由 150 的真实正文切换 AIR 150 并请求反馈。
5. [源防御动作](../../core/BattleCore/Combat/SourceActualNeutralProgram.LaunchRoutes.cs) 保留两次转移中的直接前态。[碰撞](../../core/BattleCore/Combat/SourceActualNeutralProgram.Launch.cs) 先计算当前防御条件，再取双方当前 AIR 框。首次有效攻击元素的状态、前态、动画时钟、物理后键和两个阶段的防御标志写入 `SourceGuardSample`，供检查点重算验证。只在有当拍 140 交接证据时，[防御时钟](../../core/BattleCore/Combat/SourceCommonGuardContactProgram.cs) 允许站防受击继承 140。旧入口仍校验原来的 130。
6. 受击震动与滑移沿用公共状态第 349、357、374、383 行。603 拍转 151，初始局部速度 −5.5，站姿摩擦 0.85，拍末速度位型 `c095999a`。609 拍末速度位型 `bfe1afb2`。610 拍恢复控制时速度归零，经 130 到 140，同拍可由 +1 重入 −1。源 CMD 选 200，碰撞、支付和再次行动都由同一会话处理。

## 输入对照

| 物理输入 | 592 拍结果 | 首次结算与后续 |
|---|---|---|
| 590 按后，591 松后 | 20 → 0 后直接进入 5000 | 593 京扣 25 血、得 15 气，对手得 17 气。603 进 5001，614 回 0 |
| 591 按后，592 松后 | 140 → 150 | 593 削血 0，京得 7 气至 23，对手得 8 气至 171 |
| 591 按后，593 才松或一直按到 610 松后出拳 | 130 → 150 | 继承动画 130，防御付款相同 |
| 592 松后，603、606 或 608 重新按后 | 按 140 防住 | 只记录一次松开间隔，保持至 X，未重复结算 |
| 对手先后走 9 拍，京于 592 松后 | 140 保持，400 落空 | 后续有效元素也无相交。597 京回 0，603 对手回 0，无碰撞付款 |

反击对照中，609 拍 X 仍在硬直，既未出拳也未缓存到下一拍。610 拍 X 触发同拍重入，611 拍 X 由常规 −1 选择。京前走 10 拍时，610 或 611 出拳分别在 612 或 613 命中，下一拍京得 16 气、对手扣 23 血并得 13 气，仅一次。未前走或只走 9 拍时反击落空。全部路线 636 拍双方都已恢复，645 拍京重新前走，680、735 拍各方依次主动出拳，682、737 拍命中，763 拍双方回 0。

**边界对照**。原生在 592 松后、601 再按后时出现 `BB`。602 再按后已没有 `BB`。Core 保留原有双击窗口的额外一拍余量，两种均拒绝，603 起有通过样本。另一路在 592 才首次按后，原生在动作正文后才进入 120，并由 120 直接进 150。当前入口要求更早进入 120，拒绝这一输入。三条对照均采集双席，计入原生场数，未计入 Core 全程通过场次。

## 复跑

按 [Q180 的私有目录说明](../integration-q180-k/README.md#复跑) 准备 P、A、E 及已有源产品和旧版对照。使用 Go、Python、.NET 8，以下命令从仓库根运行。两份新原生目录必须不存在。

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
  PYTHONHASHSEED="$seed" python3 tools/Q177/low_product.py --engine "$E" --archives "$A" \
    --session "$P/session0.json" --peer "$P/peer.json" --out "$P/low181-$seed.json"
  cmp "$P/low181-$seed.json" "$P/low$seed.json"
  python3 tools/Q181/native_contact.py --archives "$A" --engine "$E" --out "$P/native181-$seed"
  dotnet "$check" "$@" "$P/exit0.json" "$P/low181-$seed.json" --contact-release "$E/data/system.zss" \
    "$P/native181-$seed" > "$P/q181-$seed.txt"
  tail -1 "$P/q181-$seed.txt"
done
cmp "$P/q181-0.txt" "$P/q181-123.txt"
dotnet "$check" "$@" "$P/exit0.json" "$P/low0.json" --standing "$E/data/system.zss" "$P/native180-0" > "$P/q180-on181.txt"
dotnet "$check" "$@" "$P/exit0.json" "$P/low0.json" --reversal "$E/data/system.zss" "$P/native179-0" > "$P/q179-on181.txt"
dotnet "$check" "$@" "$P/exit0.json" "$P/low0.json" --edges "$P/native178-0" > "$P/q178-on181.txt"
dotnet "$check" "$@" "$P/exit0.json" "$P/low0.json" "$P/native177-0" > "$P/q177-on181.txt"
dotnet "$check" "$@" "$P/exit0.json" "$P/native176-0" > "$P/q176-on181.txt"
dotnet "$check" "$@" "$P/native175-0" > "$P/q175-on181.txt"
for version in 180 179 178 177 176 175
do
  cmp "$P/q$version-on181.txt" "$P/q$version-0.txt"
done
sha256sum "$P/q181-0.txt" "$P"/q17[5-9]-on181.txt "$P/q180-on181.txt"
Q8_IKEMEN="$E" python3 -B -m unittest discover -s tools/Q8
```

## 验收

[物理键用例](../../tools/Q175/RouteCheck/ContactCase.cs) 和 [RouteCheck](../../tools/Q175/RouteCheck/Program.cs) 从实际开局调用 `BattleSimulation.ForActualMixedSession` 与 `BattleSession.StepExact`。每一步由独立加载的模拟实例读取上一步检查点，重算并对照状态字节、事件、请求和结算写入。测试独立生成双方输入，原生数据仅用于对照。检查点恢复只在 Core 执行，原生为两次分别构建并从头运行。

- **旧入口**。先用冻结 Q180 DLL 验证，提前松后在 590 拍被拒，当拍松后在 592 拍被拒，远端落空间距在 589 拍被拒。两个既有的保持防御输入在旧版可行。新版逐场复核首次拒绝或原有站防路径。
- **原生**。两轮各 32 场、30,080 拍，其中六场为边界对照。观测行 SHA-256 均为 `2efbab0ffe6b9477e681257ea75e8ed7d3d1d9270a3b06197ea26c81ff09e840`。逐文件差异只有 Go 耗时和未进入的状态 3510 警告参数顺序。源产品 Q177 在 Python 哈希种子 0、123 一致，Q80、Q105、Q137、Q174 的相关产品也重新生成并与冻结文件逐字节比对。
- **两轮 Core**。每轮 13 条输入、双席 26 场，共 24,440 拍和 24,440 次步前恢复。4 场 400 直接命中，20 场防住，2 场 400 落空。防住的 20 场中，12 场反击命中，6 场反击落空，2 场提前按键没有出拳。总计 120 次伤害支付含此前的 Helper、近身拳和双方后续攻击。30 次缺图均保留原包 7000,11 的缺失请求。两轮输出逐字节相同，SHA-256 为 `d4f54971a7af7e70c5ac24e38682b5caeb8d82cdf08553196a2f6018faa5656b`。

```text
Q181 steps=24440 restores=24440 payments=120 blocks=20 pushes=16 missing=30 draws=640806 negatives=3501 phases=864 keys=2600
```

逐拍检查双方的状态、前态、时间、AIR 及元素、控制、位置、速度、朝向、生命、气量、随机推进、声音、请求、碰撞与结算顺序。负例包括越界按键、双击窗口、错误的源程序搭配、系统文件替换，以及重算校验值后伪造的前态、动画、防御标志、后键、走位、重按间隔、伤害和已支付标记。到达第六次接触的场次继续拒绝第七次尝试，所有场次拒绝第 940 拍的新输入。

保持每局 940 拍和六次接触上限。当前独立入口限定站姿、指定的 400 及实测入场距离，不包含自由蹲走、任意连按、额外取消、墙边、KO 或换局。下一处可验证的缺口是首次在碰撞拍按后时的 120 → 150 交接，以及由 120 继承的动画与防御时钟。

## 历史回归

用此次编译的 Core 重跑旧门禁，沿用既有私有原生对照。下表各版 RouteCheck 与冻结输出逐字节一致。

| 入口 | 场数 | 拍数 | 输出 SHA-256 |
|---|---:|---:|---|
| Q180 | 30 | 28,200 | `80570b4732110c1927bc8b7e88c5a7ef2ee514942c9f3f9b06a88c6cf39da87d` |
| Q179 | 18 | 16,920 | `a7ad981981edbb6e5a2e75e7757032658758b4b35390eceafcc6f661504e9b22` |
| Q178 | 30 | 28,200 | `3bbe4ff6604717f6d5c805db7ea4ade238d664a994fff3214c4d863d9a21bdc1` |
| Q177 | 16 | 15,040 | `2afac8029373ee18307b2b9a015617d3f70deb592fd0246077ede61a27fc6775` |
| Q176 | 14 | 13,160 | `25cd3b9711ae466d95fc2419fef12220220231068d86a639adcac59b86c2c94f` |
| Q175 | 18 | 16,920 | `437808a72c2d3631504ab35844536e9fd15781980e90a3403eae1077d129d411` |

另有 23 份历史产物与父版逐字节一致，覆盖 Q174、Q173、Q172、Q171、Q170、Q169、Q168、Q138、Q137、Q133、Q129、Q127、Q124（本次 Terry 样本 0）、Q63、Q57 和八份兼容摘要。复跑方法见 [Q174](../integration-q174-k/README.md#私有环境复跑) 及 [Q173](../integration-q173-k/README.md#既有门禁)。Q174 的 3,040 拍输出 SHA-256 为 `1093e248768d07b623e0aa88fcc72cdf5d13fc85d5856d965c97812ec523a10f`，默认 1,280 拍摘要为 `6B70C53CBC6D6DFB7A58B8AE90119C11CD189B154DCFC1E7EAC4B42760323406`。Q8 通过 82 项。未运行全仓套件。构建仍有既存的 `BattleSimulation.SourceObjects.cs` 第 152 行 CS8602 警告。
