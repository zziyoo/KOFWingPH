# Q171-K　京的近身轻拳与第一次召唤后的连续结算

唯一父提交 `1fe50f2727631b383be1640ac09a6cfa3961d100`。五包完整最终链接仍为 **0/5**。新增 [ParseCloseRetrySession](../../core/BattleCore/Combat/SourceActualNeutralProgram.Close.cs) 只用于隐藏的首局混合宿主。角色名册、正式可见性与原来的入口不变。

## 来源和执行边界

* 固定 Ikemen GO `5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0`，授权 KyoOrochiType 和 Krizalid 原包，槽 1，种子 1，起点 ±60，双席互换。京在开场前配置 1000 或 1999 气，对手 0。开场后全部由物理输入驱动。没有改坐标、气量或生命。
* [私有产品编译](../../tools/Q171/close_product.py) 重建 Q138 混合宿主证明，重用 Q57 从京原包提取的有序负状态和两套普通技，核验远拳等于 Q129 原产品。近拳和远拳的 HitDef 仅火花位置与地面速度不同，分别派生受方的防御响应和攻击方的效果。运行时仍由两名角色各自的程序执行。两个哈希种子 0、123 生成同一摘要 `80dc4be0a52a67ec493b5948f96350fd9b84e1a6eff4748f34723f03361dc394`。
* 京的 CMD 第 22 行为 `~F, B, F, x`。再次按 X 时，气量不足且低生命条件未触发，第 511 行的 2000 未入选。第 1090 行的 205 要求 `p2bodydist X < 18`，随后是第 1101 行的 200。按 char.go 第 9264、9374 行，迎面时扣双方前宽 16 和 18，再按旧版本向零截断，故此姿态的中心距分界为 52。预选程序只确定可用状态库，进入动作仍须原始 -1 转移、同拍消费 X 并安装对应 HitDef。
* 京的 205 在第 73 行安装 HitDef，97、104 行处理声音，109 行返回。AIR 时长 2、3、3，第二元素攻击框为 `[3,-94,37,-64]`。击退速度 −4，火花偏移 (−15,−80)。200 用第 18 行，速度 −4.5，偏移 (−20,−80)。按对手 State 0 全部 15 个受击姿势，205 在垂直相交的框上最小水平可达距离为 53。静止站立且小于 52 时未观察到 205 落空，落空用实际出现的 200 验证。
* 按 char.go 第 14524 行起的推挤顺序，双根行动后、命中检测前，按实例 56、57 的顺序计算世界体积边界并检查双方 Clsn2。仅处理地面 0/20、等重 100、默认推力 1、无墙、无转身，双方各分一半。保留单精度独立舍入，44 次推挤的前后位置与重叠量逐位比对。个别拍间距 33.999992，仅有当拍推挤凭据且可复算时允许两单位末位误差。新入口的场地最小间距参数不得大于 34。
* 新检查点 `Q171/C/Close` 同时保留第一次子体、原始指令、第二次指令、选择时两根的 X 及当拍推挤。击退后从受击或防御记录核对原点。选择不写入共享程序，恢复时重新根据来源和账本选择。旧入口无新增序列化字段。

## 实际双席结果

拍号从零计。每局第一次前 184、后 185–196、前 197、X 198。子体 58 在 246 出生，248 命中，249 一次扣 250 并给受方 150 气，298 销毁，385 受方起身。双方从恢复后自然走近，第二组前 480、后 481–492、前 493、X 494。下表是第 494 拍选招前的间距，每行两个座次均实测。压住路线初始 1999，其余 1000。

| 输入方案 | 中心距 | 原生距离值 | 每局推挤次数 | 选择及结果 |
|---|---:|---:|---:|---|
| inside | 51.869743 | 17 | 0 | 205 命中 |
| outside | 52.069740 | 18 | 0 | 200 命中 |
| guard | 51.869743 | 17 | 0 | 205 站防 |
| touch | 34 | 0 | 1 | 205 命中 |
| pressed | 34 | 0 | 14 | 205 站防，余气 999，防住后变为 1007 |
| release | 61.399994 | 27 | 7 | 先贴身，第二次按键时已拉开，200 命中 |
| miss | 73.469765 | 39 | 0 | 200 落空，502 回 0 |

命中或防住均在 496 接触。命中于 497 一次扣 23，京和受方分别得 16、13 气，京在 510 收招，对手在 518 恢复。防御时受方 495–508 按后，497 无损血且双方分别得 8、6 气，517 恢复。全部 14 场对手在 554 真实按 X，556 命中，557 扣京 30，攻方得 21 气、京得 18 气。573 对手回 0，582 京回 0。首次子体没有再分配，普通技给气跨过门槛也不重用按键。

## 证据和旧协议

[原生采集](../../tools/Q171/native_close.py) 在两次独立构建中观察已求值的距离、转移、推挤、碰撞和付款。每次 14 场、8,400 拍，选定观察行摘要均为 `c56a35c7f7b8d7d510a412f7c4dcf9fe29820ce671ac9fdedeb3bc13d28afcce`。[Core 门禁](../../tools/Q171/Close.cs) 单独生成双方输入，用 BattleSession 推进，逐拍从 BattleCheckpoint 恢复再调用 BattleSimulation.Step。比对双方状态、时间、AIR、控制、位置速度、生命与气量、变量、停顿、共享 RNG、子体寿命、判定、请求与付款顺序。只在 Core 执行存档恢复。原生记录不作为运行输入。

每轮 Core 共 8,400 次恢复，215,571 次共享随机推进，142 项有序碰撞与结算观察，36 笔伤害（14 次子体、4 次 205、4 次京的 200、14 次对方反击），4 次零削血站防。每轮拒绝 1,385 个负例，包括旧入口走近仍拒绝、错配宿主与场地、篡改产品、按键、气量、子体、重复付款、选择原点、推挤和超出后续动作范围。涉及快照内容的语义测试会重签双根摘要。

| 回归 | 拍数 | 检查点及发布摘要 |
|---|---:|---|
| Q170 | 9,800 | `48313D41FDE1F566432BB3441AD3576E49209F4EC69ED97E7FBC769F06172B82` |
| Q169 | 9,200 | `DA6EEB2CEB3337CC031F79543E8A2612E83F7F3BF38B6B8826C4102DFBD4F31D` |
| Q168 | 15,600 | `FE18D4B5051CE119A48C4E5E7238A90F2D6475D7211415CDF087A3C36155F729` |
| Q138 | 9,352 | `C865DE09D9F04E5DF3AA6EED1AF3832D71758AB29DD69FF081B3F4154E7DFE81` |
| Q137 | 4,360 | `D52B9D90ECE579B63BEB9ED8D17FC9BBED563AFF9ADAAA804C84430BAFA4192C` |
| Q133 | 3,488 | `EA8880F45BF95E762DDAC73B64DED66999D9FACF33CCCF8B6857FF51D3490B63` |
| 默认入口 | 1,280 | `6B70C53CBC6D6DFB7A58B8AE90119C11CD189B154DCFC1E7EAC4B42760323406` |

Q170 用同一份 PriorBytes 测试执行文件分别加载父提交和候选 Core 比较。其余摘要与父阶段留存收据逐项比对。旧原生门禁用私有存量记录复跑。Q170、Q169、Q168、Q138 分别保留 876、537、658、374 个拒绝，覆盖剩余 0、999、1000 气时的回退或第二次合法召唤。Q129 为 8,712 拍，Q127 为 1,248 拍，Q57 为 5,384 拍，Q63 为 5,880 拍，Q124 为 668 拍且 Terry 样本 0，Q8 为 82 项。Release 编译有原有的 `BattleSimulation.SourceObjects.cs` 第 152 行 CS8602 警告。

## 私有环境复跑

沿用 [Q170 准备步骤](../integration-q170-k/README.md) 生成前八个产品。A 指向授权原包目录，E 指向干净的固定引擎，P 为工作树外的私有目录，BASE 为本候选父提交 Q170 的独立工作树。使用 .NET 8、Python 和可构建该版本引擎的 Go 环境。原生采集需要新目录。

```sh
set -eu
umask 077
export PYTHONPATH="$PWD/tools/MugenImporter" PYTHONDONTWRITEBYTECODE=1
set -- "$P/pair0.json" "$P/subject.json" "$P/peer.json" "$P/cast.json" "$P/fall0.json" "$P/session0.json"
python3 tools/Q50/product.py --archives "$A" --engine "$E" --near-session --out "$P/set171.json"
for seed in 0 123
do
  PYTHONHASHSEED=$seed python3 tools/Q171/close_product.py --archives "$A" --engine "$E" \
    --subject "$2" --peer "$3" --normal "$P/set171.json" --out "$P/close$seed.json"
done
cmp "$P/close0.json" "$P/close123.json"
for dest in native171 verify171
do
  python3 tools/Q171/native_close.py --archives "$A" --engine "$E" --out "$P/$dest"
  dotnet run -c Release -p:NuGetAudit=false -p:RunAnalyzers=false --project tools/Q138/SessionCheck -- \
    "$@" "$P/$dest" --close "$P/x0.json" "$P/recast0.json" "$P/close0.json"
done

dotnet build -c Release -p:NuGetAudit=false -p:RunAnalyzers=false "$BASE/core/BattleCore"
dotnet build -c Release -p:NuGetAudit=false -p:RunAnalyzers=false tools/Q170/PriorBytes
check=tools/Q170/PriorBytes/bin/Release/net8.0
mkdir "$P/prior171"
cp "$check"/PriorBytes.* "$P/prior171/"
cp "$BASE/core/BattleCore/bin/Release/net8.0/NewKOF.BattleCore.dll" "$P/prior171/"
dotnet "$P/prior171/PriorBytes.dll" "$@" "$P/x0.json" "$P/recast0.json" --retry > "$P/ref171.txt"
dotnet "$check/PriorBytes.dll" "$@" "$P/x0.json" "$P/recast0.json" --retry > "$P/new171.txt"
cmp "$P/ref171.txt" "$P/new171.txt"
```

## 仍未闭合

本入口上限 600 拍，保留四次接触总上限。只验证一次合法子体命中恢复、地面走近、第二组输入和恢复后的对方反击。未证明近拳落空、按键时对手仍在移动、贴墙推挤、换边、空中动作、KO 或换局。下一步应把已支付的近远拳记录与下一次自由走位、重新判距和控制恢复接通，先解决两次选择可能属于不同状态库时的历史凭据验证。
