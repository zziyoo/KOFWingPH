# Q169-K　同一场对战的第二次召唤

唯一父提交 `2b29c7fb3232e0393662f652e47bc50d3ecd3169`。[Q168-K](../integration-q168-k/README.md) 默认入口仍使用原有单次召唤及 600 拍边界。这个候选仅增加显式的隐藏入口 `SourceActualNeutralProgram.ParseRecastSession(pair, subject, peer, cast, recovery, session, commands, product)`。五包完整最终链接 **0/5**。没有改正式名册、可见性或 main。

## 原始来源与运行边界

* 固定 Ikemen GO `5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0`。使用私有授权 KyoOrochiType 与 Krizalid 原包、槽 1、首局、双方人控，种子 1，起点 ±60，Core 舞台范围 ±600。原生通过 `SetupCharRoundStart` 前的比赛初始能量选项给京 2000 气，古利查力度 0 气。此配置用于证明两次合法扣费。没有在比赛中写回生命、气量、坐标或随机数。
* Kyo-98.cmd 第 22 行要求 25 拍内的 `~F, B, F, x`。每次都独立识别物理方向与 X，再执行原 -1 第 511 行的状态选择和能量判定。Kyo-98-H.cns 第 28 行 SuperPause 每次仅扣 1000。2000 松键转 2010。第 205 行在两根的现有队列后追加 2020，同拍取得动作槽。两次声明的 Helper ID 均为 2000，均使用槽 1。引擎为两根分配 56、57，新子体取得 58、59。槽复用不复用实例 ID。
* 每次出生后第 252 行按实际动作时钟写入 21 次 BindToParent。第 257 行的 HitDef 使用当拍 AIR 框判定，攻击目标由本次子体持有。第 292 行由 MoveHit 触发的暂停延长真实寿命。第 359 行 DestroySelf 后解除目标，退场帧减出生帧等于 AIR 的 34 拍加有效冻结拍数。近距离命中冻结 18 拍，较远命中 16，站防或落空 0。
* [增量编译器](../../tools/Q169/recast_product.py) 复核之前的父技、对手与资源身份，检查防御音效、火花 4120 共 16 拍及帧引用，构建共用站防反应程序。按固定引擎 char.go 第 931–946、1042 行的兼容默认值，防御继承停顿、水平速度与 22 拍滑动时长，给气减半。命中付 250 生命、给受方 150 气，防住付 25 生命、给 75 气。碰撞当拍写 touch，次拍结算一次。站防伤害只发一个带金额的 Blocked，未再发 Hit。
* [宿主](../../core/BattleCore/Combat/SourceActualNeutralProgram.Recast.cs) 等旧子体、暂停、效果和起身保护均结束后，才接受下一次方向切换并归档旧收据。保存此前的受击系统变量，第二次 5030 继承此前的地面速度标志 3。[存档](../../core/BattleCore/State/SourceRecast.cs) 记录实例游标、出生与冻结、退场、碰撞来源、付款与恢复。恢复时复验原 HitDef 摘要、AIR 元素和框重叠。第二次落空保留第一次收据，第二次防住或命中保留两笔。两根回到 0 后，普通技沿用同一接触计数、伤害及双方气量，失效的目标不会转移给父角色。

## 实际观察

以下拍号从 0 算。按键只在[原生采集器](../../tools/Q169/native_recast.py)及[独立 Core 测试](../../tools/Q169/Recast.cs)中。宿主不读取方案名、测试拍号或轨迹。

首次前 184、后 185–196、前 197、X 198。京于 198 进入 2000，232 进入 2010，246 出生，248 接触，249 付款，298 退场，316 父角色回 0。对手 368 进入 5120，385 回 0。第二次前 480、后 481–492、前 493、X 494。能量足够时 494 再入 2000，528 进入 2010，542 出生。

| 两席分别运行 | 第二次对象和受方 | 双方恢复后的下一次操作 |
|---|---|---|
| paid | 544 命中，545 付费，594 退场，京 612 回 0，受方 681 回 0 | 古利查力度 792 击中京，京 880 还击命中。902 双方均恢复。最终京生命 970、气 34，对手生命 677、气 334 |
| trade | 与 paid 相同 | 790 同时出拳，792 双向命中，793 分别付款，814、818 分别恢复 |
| wide | 546 命中，547 付费，592 退场，受方 681 回 0 | 古利查力度 812 命中，838 双方均恢复 |
| guard | 对手 543 按后，544 站防，545 扣血给气，576 退场，579 防御结束，594 京回 0 | 古利查力度 732 反击命中，758 双方均恢复 |
| miss | 保持第一次倒地后的间距，576 退场，无第二笔子体付款，594 京回 0 | 古利查力度 774 命中，800 双方均恢复 |
| dry，仅原生 | 京初始 1000，第二组相同输入于 494 进入原始普通技 200，502 回 0 | 未创建第二个对象。新入口不接收这组低能量配置 |

## 核验

* 两次分别从固定源码编译无图形原生探针，分别 12 局、11,040 拍，包括两局低能量对照。选定事件流的 SHA-256 均为 `63d47d070fd711e3388a9e4d7d57f0307a68057b2b7866ff261dcfca42414200`。增量产品在 PYTHONHASHSEED 取 0、123 时均为 `598a740da77bedd2e493935b8888e81463cbc570f0f64d70634627990bc69422`。
* [实际入口](../../tools/Q138/SessionCheck/Program.cs) 经 `ForActualMixedSession`、`CreatePublicOpeningStart` 和 `BattleSession.StepExact` 执行五组双席，共 10 局、9,200 拍。每一拍均从前一状态写出、读取 BattleCheckpoint 并用 BattleSimulation.Step 复算，关键交接额外重建程序，比较检查点字节、事件、公开请求与结算次序。恢复验证只针对 Core。未执行原生存档恢复、画面或混音。
* 对照双席物理按键、命令、状态和前态、时间、AIR 与绘制元素、控制权、坐标速度、生命、气量、变量、命中及防御标志、免疫槽、目标、暂停时钟、对象队列、绑定、声音和效果请求。按每拍原生共享种子反推累计 242,603 次随机推进。10 局共 20 次出生、420 次绑定、20 次销毁。两次召唤合计 16 笔非防御命中、2 笔防御扣血、2 次落空。另有 14 笔普通命中，共 32 笔生命扣款。110 条有序碰撞与结算写入，其中双向互击 2 局。
* 负例采用双席重签后的状态变异，检查实例回退、错出生时间、绑定数、归档丢失、碰撞来源和框号、重复或提前付款、给气量、冻结拍数、退场时间、错误初始能量、旧新存档交叉使用、并发输入及超时。两席分别从 trade 恢复后另走一个仅 Core 的负例分支，古利查力度前行 18 拍，京再出拳，第五次接触在 882 因四次上限被拒。确认拒绝原因且前一状态未改写。共 537 次预期拒绝，负例分支未计入 9,200 拍。
* [Q168](../integration-q168-k/README.md) 复用并重新校验两轮既有原生观察，分别 26 局、15,600 拍，摘要 `618ebae8ef866c98f195b0939979fb302cbb07cc81044e5deb37d017fb85eaea`。父版和新版检查器各用候选 Core 对照一轮，均与旧输出逐字一致，62 笔命中、4 次破招、16 次站防、401,560 次随机推进、658 次拒绝。Q138 也使用两版检查器与原有证据。旧入口另用保留的摘要程序核验。

| 旧入口 | 运行数 | 与父版本一致的 SHA-256 |
|---|---:|---|
| Q138 | 9,352 | `C865DE09D9F04E5DF3AA6EED1AF3832D71758AB29DD69FF081B3F4154E7DFE81` |
| Q137 | 4,360 | `D52B9D90ECE579B63BEB9ED8D17FC9BBED563AFF9ADAAA804C84430BAFA4192C` |
| Q133 | 3,488 | `EA8880F45BF95E762DDAC73B64DED66999D9FACF33CCCF8B6857FF51D3490B63` |
| Q133 DefaultBytes | 1,280 | `6B70C53CBC6D6DFB7A58B8AE90119C11CD189B154DCFC1E7EAC4B42760323406` |

另跑 Q129 共 8,712 拍，Q127 共 1,248 拍，Q57 共 5,384 拍，Q63 共 5,880 拍，Q124 共 668 拍且 Terry 样本 0，Q8 共 82 项。Release 构建仍有既有 `BattleSimulation.SourceObjects.cs` 第 152 行 CS8602 警告。

## 复跑

依 [Q168-K 的准备及旧入口命令](../integration-q168-k/README.md) 准备工作树外的私有目录 P、已授权 ZIP 目录 A、固定干净引擎 E、.NET 8、Python、Go 编译依赖。每个输出需用新路径。以下两次原生运行各构建自己的探针，私有产品、日志和二进制均留在 P。

```sh
set -eu
umask 077
export PYTHONPATH="$PWD/tools/MugenImporter" PYTHONDONTWRITEBYTECODE=1
for seed in 0 123
do
  PYTHONHASHSEED=$seed python3 tools/Q169/recast_product.py \
    --archives "$A" --engine "$E" --pair "$P/pair0.json" \
    --session "$P/session0.json" --out "$P/recast$seed.json"
done
cmp "$P/recast0.json" "$P/recast123.json"
for dest in native169 verify169
do
  python3 tools/Q169/native_recast.py --archives "$A" --engine "$E" --out "$P/$dest"
done
dotnet run -c Release -p:NuGetAudit=false -p:RunAnalyzers=false --project tools/Q138/SessionCheck -- \
  "$P/pair0.json" "$P/subject.json" "$P/peer.json" "$P/cast.json" "$P/fall0.json" \
  "$P/session0.json" "$P/native169" --recast "$P/x0.json" "$P/recast0.json"
```

## 仍未放行

新存档 `Q169/C/Recast` 仅在此入口将上限延至 920 拍，涵盖最后一次恢复的 902 拍及其后中立。接触仍限四次。父状态 2010 与受方 5000 或 150 同时存在时，允许实际滑动中观测到的最小间距 68.209915，站立与步行沿用旧几何门禁。没有开放其他方向时长、首发防御、受身途中插招、旧对象仍存活时再召唤、第三次召唤、蹲防、跳跃、挤墙、KO 或换局。这是首局内连续多次交锋。下一步优先将低能量时真实 -1 普通技回退与此前普通技账本接通，覆盖单次召唤后任意已证常规交锋再输入的合法分支。
