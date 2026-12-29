# Q168-K　站防恢复、同拍互击和下一次输入

唯一父提交 `c2d285b44057bb8eecfcda904edb641d4ccb6f91`。隐藏入口 `SourceActualNeutralProgram.ParseContinuousSession` 复用 [Q138-K](../integration-q138-k/README.md) 两个根的源程序、开场、父绑定对象、公共受击和站防。接入 `BattleSimulation.ForActualMixedSession` 与 `BattleSession.StepExact`。正式名册及可见性不变，五包完整最终链接仍为 **0/5**。

## 从源文件到实际结算

* [命令证明](../../tools/Q168/command_product.py) 读取授权 ZIP 和固定引擎，遍历两份 CMD 的 98 与 84 项。在仅有水平与 X 的字母表中，扣除既有单键、双击和 AI 重复键证明后，京第 22 行要求两个方向，时限 25 拍。古利查力度第 269 和 279 行各要求一个方向，时限 1 拍。为方向历史加一拍余量，另保留双击窗口。实际按键只在缺少至少一个必要方向、松开且状态允许时作为独立 X。禁止把复合键或缓冲中的特殊技映射为普通拳。旧接口仍使用原始静默期。
* [双向命中](../../core/BattleCore/Combat/SourceActualNeutralProgram.Trade.cs) 以原始 200 的 HitDef、当前 AIR 攻击框和对方此刻的受击框判定。固定 Ikemen GO `5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0` 的 `src/char.go` 第 11219–11247 行处理优先级，第 14902–14945 行对同类攻击按角色 ID 升序检测，第 14217 行取得结果。两个普通技都是优先级 3、类型 Hit。先分别求出两个命中，再把各自的动作改为受击。验证时重建此前的有效框，拒绝错过第一处碰撞的记录。单向打断无攻击框的起手沿用旧破招规则。
* 第 12549、12657、12661 行分别处理暂存伤害、受击气和攻击气。碰撞后下一拍执行。普通单击时先处理出手者，互击时两人同为受击，按席位依次处理，每人先扣血，再收受击气和攻击气。京受 30、加 18 和 16，古利查力度受 23、加 13 和 21。互击后双方变成受方，不能额外叠加单击时攻击方的停顿。单边站防伤害 0，攻守双方各自按源值整除 2。观察值 `BattleStepResult.SourceContactWrites` 只供核对，不作为下一拍输入。
* [会话记录](../../core/BattleCore/Combat/SourceActualNeutralProgram.Continuous.cs) 区分已支付的 Helper、单方普通命中、已结束的站防和双向命中。每个根有独立受击时钟，较早回到 0 的根继续执行待机。第二个根实际返回后才一起归档。站防的 150/151 滑行、140 退出与恢复由公共控制器执行。历史碰撞用历史姿态复核，后续出拳不会污染先前的防御框。每步校验时间、档案一致性、生命、气量、目标及反向关系，保留 `guarded` 直到下一次受击覆盖。四次接触上限包括 Helper 一次、站防一次、互击两次。
* 主动选择新入口才签发 `Q168/C/ContinuousExchange`。新增的可选字段在旧存档中省略。运行时仅读取源产品和双方输入。原生文件只用于验证结果。

## 真实双席路线

两个授权原包均取槽 1，出生 −60 / +60，种子 1，京初始气 1000，对手 0。以第 0 拍为起点。两席互换后物理左右同步对调。所有路线从公共 5900 开场开始，京于 184 前、185–196 后、197 前、198 X。2000 扣气，2010 生成 2020，248 取得目标，249 支付 250 伤害与 150 受击气，受方经 5030 至 5120 于 385 回到 0。没有另开战斗或重置血气。386 开始按前，近组分别走 44、59 拍，远组 51、52 拍。首次出手的间距约为 69.870 与 71.270。表内时点指动作执行后的读数。

| 方案 | 两席各执行一局的观察 |
|---|---|
| return | 476 古利查力度防住，497 回到 0，498 立即前行，551 出拳，553 打中京 |
| reverse | 476 京防住，503 回到 0，504 立即前行，557 出拳，559 打中 |
| blockcounter | 与 return 同样起手，京于 553 按拳，当拍起手被打断，579 恢复 |
| reblock | 第一次防住后走近反击，553 京也防住，580 恢复 |
| hitblock | 476 古利查力度击中京，564 防住还击，585 恢复 |
| empty | 防住后保持距离，530 和 550 双方先后落空，无额外付款 |
| whiffblock | 京在远组 474 出拳落空，527 防住，554 恢复，561 再落空 |
| simultaneous | 474 同按，476 互击，477 付款，498 与 502 分别恢复 |
| trade、fartrade | 京 474、对手 476 按拳，两个间距均在 478 互击，479 付款，500 与 504 分别恢复。近组 505 双方前行，562 京再命中 |
| tradeback | 同样互击，510 再走近，562 改由古利查力度再命中 |
| repeat、counter | 沿用原人控键序，分别验证同方连续命中、单方破招后对手还击 |

起手按键与时间只存在于[原生采集器](../../tools/Q168/native_continuous.py)和[独立 Core 输入计划](../../tools/Q168/ContinuousCheck/Continuous.cs)。宿主中无方案名、原生轨迹或指定帧触发。

## 复跑

按 [Q138-K 的私有准备命令](../integration-q138-k/README.md) 生成原六个产品和旧原生观察。A 指授权 ZIP 目录，E 指干净的固定 Ikemen 源码，P 为工作树外的私有目录。需要 .NET 8、Python 和能够编译该固定引擎测试的 Go 环境。新输出须使用未占用的路径。

```sh
set -eu
umask 077
export PYTHONPATH="$PWD/tools/MugenImporter" PYTHONDONTWRITEBYTECODE=1
for seed in 0 123
do
  PYTHONHASHSEED=$seed python3 tools/Q168/command_product.py --archives "$A" --engine "$E" \
    --out "$P/x$seed.json"
done
cmp "$P/x0.json" "$P/x123.json"
python3 tools/Q168/native_continuous.py --archives "$A" --engine "$E" --out "$P/native168"
set -- "$P/pair0.json" "$P/subject.json" "$P/peer.json" "$P/cast.json" "$P/fall0.json" "$P/session0.json"
dotnet run -c Release -p:NuGetAudit=false -p:RunAnalyzers=false --project tools/Q138/SessionCheck -- \
  "$@" "$P/native168" --continuous "$P/x0.json"
dotnet run -c Release -p:NuGetAudit=false -p:RunAnalyzers=false --project tools/Q138/SessionCheck -- \
  "$@" "$P/native138"
dotnet run -c Release -p:NuGetAudit=false -p:RunAnalyzers=false --project tools/Q168/SessionBytes -- "$@"
```

[旧接口字节检查](../../tools/Q168/SessionBytes/Program.cs) 只依赖冻结 Q138 接口。另将 SessionBytes 的 dll、deps.json、runtimeconfig.json 复制到私有空目录，放入精确父提交构建的 `NewKOF.BattleCore.dll`，同样执行 `dotnet "$DIR/SessionBytes.dll" "$@"`。散列包括每场初始存档、每拍结果存档、事件、公开请求，旧 trade 路线仍拒绝第 476 拍。Q137、Q133 及之前门禁见 [Q138-K](../integration-q138-k/README.md)、[Q129-K](../integration-q129-k/README.md)。

## 证据和边界

* 新命令产品在 PYTHONHASHSEED 为 0、123 时字节相同，SHA-256 为 `f1b95a08f6fdac0eedbd5458cbe5420c55077e903292731afdb4a440ea30bf80`。原始 ZIP、六份既有产品和新命令产品均只在私有目录。
* 两次独立构建的无图形 Ikemen 各采 26 局，每局 600 拍。观察字段 SHA-256 均为 `618ebae8ef866c98f195b0939979fb302cbb07cc81044e5deb37d017fb85eaea`。摘要范围由采集器 verify 指明。原始日志另有测试耗时差异和未进入的 3510 状态警告参数打印顺序差异。没有执行原生存档恢复。
* [会话门禁](../../tools/Q138/SessionCheck/Program.cs) 用真实 `BattleSession.StepExact` 提交动作。每拍再从之前的 `BattleCheckpoint` 经 `BattleSimulation.Step` 独立重算，逐字节比较存档，核对事件、公开请求、接触与支付顺序以及输入状态不变。对比原生的输入、状态、前态、时间、Ctrl、AIR 当前与显示元素、朝向、位置速度、生命、气、停顿、变量、共享种子、对象队列、绑定、目标、接触、震动、受击、倒地、免疫、声音和特效。随机调用数由逐拍原生种子按相同发生器推算。
* 新入口实跑并复算 **15,600 拍**，共享随机累计 401,560 次。64 次起身后普通拳输入中 36 次命中、16 次被防、8 次落空、4 次起手被打断。36 次普通命中含 8 次互击的 16 笔。另有 26 笔 Helper 伤害、546 次父绑定和 26 次销毁。270 项有序观察由 78 次接触、62 笔伤害、78 笔受方气量和 52 笔攻击气量组成。另核对 45,396 个已求值的调试参数、750 个 ForceFeedback 和 704 个 AfterImage 请求。
* 658 次拒绝检查覆盖命令产品更改、跨协议、方向键时序、过早松防或重防、互击中途行动、越过间距下限、错误框、伪造付款、过期目标、丢失和重复档案等。篡改历史时同时重算双方配对摘要，防止仅靠摘要不匹配通过测试。开发中旧路径拒绝第二个 X，首次放行后又暴露方向静默期、旧间距下限及历史站防误读当前反击框，均用真实输入复验。

### 冻结接口回归

本轮用同一候选 Release Core 重跑以下门禁，旧原生对照使用既有私有观察。Q138 同时跑了冻结门禁程序和当前兼容模式，两份结果一致。Q138 字节摘要在精确父版和当前版分别计算，以下其余字节结果与已验收的旧摘要逐项一致。

| 入口 | 步数与结果 | 检查点、事件和公开请求 SHA-256 |
|---|---|---|
| Q138 | 9,352 拍，34 笔命中、4 次站防、2 次破招、374 次拒绝 | `C865DE09D9F04E5DF3AA6EED1AF3832D71758AB29DD69FF081B3F4154E7DFE81` |
| Q137 | 4,360 拍，359 次拒绝 | `D52B9D90ECE579B63BEB9ED8D17FC9BBED563AFF9ADAAA804C84430BAFA4192C` |
| Q133 | 3,488 拍，267 次拒绝 | `EA8880F45BF95E762DDAC73B64DED66999D9FACF33CCCF8B6857FF51D3490B63` |
| Q133 DefaultBytes | 1,280 拍，按原程序口径 | `6B70C53CBC6D6DFB7A58B8AE90119C11CD189B154DCFC1E7EAC4B42760323406` |

Q129 共 8,712 拍，38 笔命中，8 次上限拒绝。Q127 共 1,248 拍，Q57 共 5,384 拍，Q63 共 5,880 拍，Q124 共 668 拍且 Terry 样本为 0，Q8 共 82 项通过。Release 构建仍有 `BattleSimulation.SourceObjects.cs` 第 152 行既有 CS8602 警告。

### 保留限制

仅验证上述来源、单局、水平移动与站立 200，至多 600 拍、四次接触。首轮交锋最低间距仍为 69。站防或互击完整返回后，最低间距取本轮原生实测 67.230667，仍检查双方体积与墙距。互击只放行间距 69 至 71.271 内的同拍起手、或京先出且另一方在其首个攻击元素起手的已证形式。仍拒绝其他优先级、未证同时空挥、站防未结束时重入、双方受击仅一人恢复时抢先操作。首次 Helper 结束后只接普通技，未开放再召唤、蹲防、跳跃、挤墙、KO、换局和完整包。后续优先采集先恢复一侧在对手仍受击时移动或出拳的真实输入，再分离每席可控资格与共享档案归档时点。
