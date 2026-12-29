# Q225-K　上一笔地面受击结束前启动下一拳

唯一父提交是 [Q223-K](../integration-q223-k/README.md) 的 `3bb53a6afa95059d533813e48a0067bf3b2c0a25`。隐藏入口 [ParseRecoveryOverlapSession](../../core/BattleCore/Combat/SourceActualNeutralProgram.RecoveryOverlap.cs) 接通京在古利查力度 5001 末段起手，第一处攻击框与受方回 0 同拍或更晚的地面普通技。仍只验证这一对原包所有者、原有混合首局、等重及固定朝向的板边路径。正式配置、角色可见性、现代对战和联网参数不变。整包闭合仍为 **0/5**。

## 原生顺序

固定 Ikemen GO `5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0`。沿用 Q223 的授权包、私有源产品和两份独立 Linux 原生观察器。所有场次从首局开场输入物理方向和 X。原生和 Core 各自运行。帧号从 0 起。

`recovering` 的 888 拍按 X，选 205，890 拍接触，891 拍结算。受方 901 拍触墙，京 902、903 拍回推，904 拍回 0。之后京在左席时双方 X 约为 545.779907 和 600，两席互换后镜像。下表为真实拍末状态。

| 拍 | 京状态 / 时间 | 受方状态 / 时间 | 京气量 | 受方生命 / 气量 | 事件 |
| ---: | --- | --- | ---: | --- | --- |
| 910 | 0 / 7 | 5001 / 10 | 32 | 904 / 176 | 受方 AIR 5005，仍不可控 |
| 911 | 200 / 1 | 5001 / 11 | 32 | 904 / 176 | X 边沿，−1 看到目标 5001，整数前缘距离 20，选 200 |
| 912 | 200 / 2 | 0 / 1 | 32 | 904 / 176 | 受方动作槽实际执行 5001 → 0，旧目标关系解除 |
| 913 | 200 / 3 | 5000 / 0 | 32 | 904 / 176 | 攻击框与站姿受击框重合，建立新目标，攻方剩余定格 8 |
| 914 | 200 / 3 | 5000 / 1 | 48 | 881 / 189 | 依次写入攻方气量、受方扣血和受方气量，攻方剩余定格 7 |
| 935 | 0 | 0 / 1 | 48 | 881 / 189 | 双方均已可控 |

前移一拍至 `edge` 的 910 拍按 X，第一处有效框到 912 拍出现。原生该拍行动后记录显示受方已从 5001 进入 0，随后发生碰撞，拍末为 5000、前态 0。913 拍才支付。相同物理相位也有近拳命中和远拳落空。后移至 `same` 的 912 拍按 X，指令读取时受方仍在 5001，其动作槽稍后回 0，914 拍才接触。

## 执行及存档

- 继续使用 [墙边物理输入与位移](../../core/BattleCore/Combat/SourceActualNeutralProgram.Wall.cs)。双方必须静止，京可控且定格结束，目标已贴墙并处于上一笔已付款的 5001、震动已结束。仅接收新的孤立 X。−1 以实际位置重新选招。原版 `SourceGroundHitClock` 先检查 Hit 小于零，再递减。因而该状态的返回槽相对当前拍为 `Hit + 1`。选中源技 AIR 的首个非空攻击框必须不早于这个槽。运行时无场次名称、预设帧号或原生轨迹输入。
- 依据[原有命中来源](../../core/BattleCore/Combat/SourceActualNeutralProgram.Reselect.cs)给受方绑定上一次 HitDef。京的本拍新攻击独立执行，不继承旧 MoveHit。受方旧目标在 5001 期间仍存在。两方按实际优先级分别执行一次，检查上一支付不变。只有受方正文真的请求返回 0 才把终态写入共同账本，然后由[原碰撞和结算程序](../../core/BattleCore/Combat/SourceActualNeutralProgram.Mixed.cs)判断新攻击。允许上一返回拍和下一接触拍相同，写入伤害和气量仍发生在新接触的下一拍。
- 选招收据的 `RecoveringFrom` 指向上一次真实接触拍。启动时没有可供碰撞的待机 AIR，`IdleAirTime` 为零。历史复算从 5001 实际返回拍开始计算待机元素。检查异常身份、时钟、丢失关联、旧支付位、方向或双方竞争输入、重复按键、存档跨版本。新存档标识为 `Q225/C/RecoveryOverlap`，旧协议缺省省略新字段。

## 输入与实测

下表省略之前共同的 Helper、近拳、短蹲起及走位。每行两席互换，均从完整原生入口执行，列出板边阶段。距离以京为参照，最后一列是最后一次按 X 后双方首次共同可控的拍号。

| 路线 | X 拍 | 整数距离 | 状态 | 实际接触拍 | 共同可控 |
| --- | --- | --- | --- | --- | ---: |
| recovering | 888, 911 | 17, 20 | 205, 200 | 890, 913 | 935 |
| same | 888, 912 | 17, 20 | 205, 200 | 890, 914 | 936 |
| edge | 888, 910 | 17, 20 | 205, 200 | 890, 912 | 934 |
| near | 888, 911 | 0, 5 | 205, 205 | 890, 913 | 935 |
| far | 888, 911 | 19, 25 | 200, 200 | 890, 913 | 935 |
| slide | 888, 912 | 0, 7 | 205, 205 | 890, 914 | 936 |
| whiff | 888, 911 | 34, 41 | 200, 200 | 890，第二拳落空 | 919 |
| late-miss | 888, 912 | 34, 41 | 200, 200 | 890，第二拳落空 | 920 |
| repeated | 820, 843, 866, 889 | 0, 5, 20, 36 | 205, 205, 200, 200 | 822, 845, 868, 891 | 913 |
| mixed | 840, 864, 887 | 17, 24, 40 | 205, 200, 200 | 842, 866，第三拳落空 | 895 |
| early-hit | 888, 910 | 0, 5 | 205, 205 | 890, 912 | 934 |
| early-miss | 888, 910 | 34, 41 | 200, 200 | 890，第二拳落空 | 918 |

`repeated` 连续三次在上一笔反应未退役时开启下一拳。加上前序 Helper、第一记近拳共六次接触，最终京气量 80，受方生命 835、气量 215。`mixed` 第二拳和第三拳在不同恢复时机发出，第三拳未再次扣血或加气。上限保持 940 拍、六次接触、两次 BB。

### 明确拒绝

四组额外原生负例均双席实测。Core 对这些场次只比较和恢复到第二次按键前，拒绝发布该拍。

| 路线 | 第二次 X | 原生现象 |
| --- | ---: | --- |
| locked | 903 | 京仍在 205，无新攻击转移 |
| unlock | 904 | 输入扫描时仍在 205，稍后正文才回 0，无新攻击转移 |
| first | 905 | 京选 200，907 拍直接打到 5001，929 拍双方恢复 |
| before | 909 | 京选 200，911 拍直接打到 5001，933 拍双方恢复 |

后两组确有真实再命中，接收前态为 5001，旧受击并未正常回 0。下一缺口是根据实际受击 AIR 判定重击并保存被打断的上一反应。没有把这种情形提前改为站姿。异重、交叉换向、板边防御、KO 和换局未接通。

## 复核结果

- [原生采集与差分](../../tools/Q219/native_wall.py) 复用 Q193 的两份独立 Linux 构建，观察器 SHA-256 为 `8890c8385b0c91c38aa86094ae825661031f2792eb4e7d46f339109dc08ac0db`、`8bc78c438aa043c43710b561287339fe3c55323613f1aaabdaa76fa5f8d94994`。独立运行两轮，每轮 **32 场、30,080 拍**，归一化后 442,032 行逐行一致，SHA-256 为 `f91e6513968569fbca2e35ab0c28b23ea0e6c560255f65e370bd870a197e0c69`。板边共 58 次命中、8 次落空。两席的 `recovering` 和 `locked` 与 Q223 同名记录逐行一致。原生没有执行读档。
- 冻结 Q223 在 `recovering` 两席均拒绝 911 拍输入。[RouteCheck](../../tools/Q175/RouteCheck/WallCases.cs) 在每种输入下先实际复现父入口拒绝，再用新入口独立运行。两轮采用源产品种子 0、123 及各自的原生记录，运行 `BattleSession.StepExact`。另一个模拟实例每拍读取拍前存档独立复算，对比状态字节、请求、事件和接触写入。逐拍核对物理键、双方状态及时间、前态、控制权、AIR 当前元素与显示元素、位置速度、朝向、变量、生命、气量、定格、声音、共享随机和写入顺序，重叠时另核对目标身份、MoveHit 与受击收据的连续性。
- 每轮 **24 场、22,560 拍**完整执行。再计 8 个拒绝前缀、7,242 拍，共 **29,802 次拍前存档恢复**。完整路径共享随机抽取 586,792 次。完整组板边命中 46 次、落空 8 次，前缀包含 8 次板边首击，合计 54 次板边命中。再计各场前序 Helper 与普通技命中，共 118 次伤害结算。两轮各 1,560 项预期拒绝。两份输出 SHA-256 相同，为 `5f4ccb7f914f8cfd04344accb7c99c5e8af927ff6cbde1c9435f9f7fd6679bc6`。
- 原生比 Core 多出的 4 次命中来自 `first` 和 `before` 的两席第二拳。909 拍按键前受方虽然已贴墙，上一拍本地速度仍非零，因此仅放松剩余时间这一处并不能让该反例进入。保留速度和恢复时钟的双重限制。

[独立编译的变异检查](../../tools/Q219/overlap_mutants.py) 每个版本只改变一条规则。相同双席输入表中先跑指定的左席见证，先核对旧入口拒绝，再要求变异版本在精确拍号首次失败。以下 8 项均检出。

| 故意引入的错误 | 路线 | 首次失败拍 |
| --- | --- | ---: |
| 额外要求一拍待机，阻止恢复同拍接触 | edge | 910 |
| 漏掉 Hit 已为负的返回槽 | same | 912 |
| 用新拳的 HitDef 继续结算旧受击 | recovering | 911 |
| 新攻击沿用上一拳的 MoveHit | recovering | 911 |
| 重开已支付的受击记录 | near | 911 |
| 丢弃旧受击的返回收据 | recovering | 912 |
| 跳过回 0 同拍的合法碰撞 | edge | 912 |
| 人为扩大碰撞范围让远拳误中 | whiff | 913 |

## 历史门禁

同一份本次 Release Core 与冻结版 Q223 检查器复跑 28 组历史路径，Q175 至 Q221 的 654 场及 Q223 的 24 场，合计 **678 场、637,320 拍**，输出与父版逐字节一致。加本轮 24 场共 **702 场、659,880 拍**，不重复计第二轮、拒绝前缀或额外检查器。Q223 的父版原始复跑、冻结检查器搭配新 Core、当前检查器搭配新 Core 三份输出均为 `19fa2de5ec24563efaf8327bb5ce53663b36c492e49e8b66462c4f3182c38bee`。

其余 23 份历史产物逐字节一致，默认 1,280 拍摘要 `6B70C53CBC6D6DFB7A58B8AE90119C11CD189B154DCFC1E7EAC4B42760323406`。复核 Q219、Q221、Q223 的旧原生记录，Q223 原 6 项变异均保持首次失败拍。Q8 的 82 项通过，树 `a7595340493dc4fcea52ae92be17837ee5c3fead`。没有跑全仓测试。完整构建仍有原 `BattleSimulation.SourceObjects.cs` 第 152 行 CS8602 警告。

## 私有环境复跑

按 [Q223 准备说明](../integration-q223-k/README.md#私有环境复跑) 准备私有目录 P、原包目录 A、固定引擎 E、先前两套 Linux 观察器和源产品。以下从仓库根运行。新观察器输出目录必须尚不存在。如已采集，可省去 `--source` 和它的两个目录。新采集写为私有 gzip 文件，旧路径继续读取原文件。

```sh
set -eu
umask 077
export PYTHONPATH="$PWD/tools/MugenImporter" PYTHONDONTWRITEBYTECODE=1
export CreateHardLinksForCopyLocalIfPossible=true CreateHardLinksForCopyFilesToOutputDirectoryIfPossible=true
dotnet build tools/Q175/RouteCheck --artifacts-path "$P/build225" -c Release \
  -p:RunAnalyzers=false -p:NuGetAudit=false -p:DebugType=None -p:UseAppHost=false -p:ProduceReferenceAssembly=false
check="$P/build225/bin/RouteCheck/release/RouteCheck.dll"
python3 -B tools/Q219/native_wall.py --overlap --engine "$E" --archives "$A" \
  --close "$P/close0.json" --session "$P/session0.json" --peer "$P/peer.json" \
  --prior "$P/native215-0" "$P/native215-123" --source "$P/native193-0" "$P/native193-123" \
  --out "$P/native225-0" --repeat "$P/native225-123"
set -- "$P/pair0.json" "$P/subject.json" "$P/peer.json" "$P/cast.json" "$P/fall0.json" "$P/session0.json"
set -- "$@" "$P/x0.json" "$P/recast0.json" "$P/close0.json" "$P/release0.json" "$P/launch0.json" "$P/route0.json" "$P/exit0.json"
for seed in 0 123
do
  dotnet "$check" "$@" "$P/low$seed.json" --recovering-overlap "$P/retreat190-$seed.json" \
    "$P/air190-$seed.json" "$P/variant192-$seed.json" "$P/reply193-$seed.json" \
    "$P/intercept195-$seed.json" "$E/data/system.zss" "$P/native225-$seed" > "$P/q225-$seed.txt"
  tail -1 "$P/q225-$seed.txt"
done
cmp "$P/q225-0.txt" "$P/q225-123.txt"
sha256sum "$P/q225-0.txt"
dotnet "$check" "$@" "$P/low0.json" --late-wall "$P/retreat190-0.json" \
  "$P/air190-0.json" "$P/variant192-0.json" "$P/reply193-0.json" "$P/intercept195-0.json" \
  "$E/data/system.zss" "$P/native223-0" > "$P/q223-on225.txt"
cmp "$P/q223-on225.txt" "$P/q223-0.txt"
python3 -B tools/Q219/overlap_mutants.py "$@" "$P/low0.json" --recovering-overlap "$P/retreat190-0.json" \
  "$P/air190-0.json" "$P/variant192-0.json" "$P/reply193-0.json" "$P/intercept195-0.json" \
  "$E/data/system.zss" "$P/native225-0"
Q8_IKEMEN="$E" python3 -B -m unittest discover -s tools/Q8
```

旧入口按 [Q223](../integration-q223-k/README.md#私有环境复跑) 及其引用运行，冻结的检查器只在私有独立目录替换为本次构建的 Core，逐文件用 `cmp` 核对父版输出。变异临时目录只链接不变的 `.cs` 输入，修改点单独复制。压缩原生记录、角色包、产品与编译产物均留在私有工作区。
