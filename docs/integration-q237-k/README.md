# Q237-K　首次远拳落空后重新召唤

唯一父提交为 [Q235-K](../integration-q235-k/README.md) 的 `d27d8fda278bcfd5714c193ca1edf4de63980c62`。新增隐藏入口 [ParseWhiffRecastSession](../../core/BattleCore/Combat/SourceActualNeutralProgram.WhiffRecast.cs)，复用双气槽、混合开场和受身恢复宿主。没有修改正式名册、可见性或现代对战。五包完整链接仍为 **0/5**。

## 从物理输入到第二次受击

以京对古利查力度的首局为例，双方交换席位后方向随朝向翻转。下面的帧号从 0 开始，仅用于定位证据。

| 帧 | 输入与实测结果 |
| --- | --- |
| 198 至 385 | 2000 气开局。第一组指令使京支付 1000，F246 分配 58，F248 接触，F249 结算，F298 退场，F385 受方恢复。此时受方 950 生命、150 气。 |
| 386 至 493 | 京前进 50 拍，对方从 F432 前进 61 拍。京 F480 保持中立，F481 至 F492 后，F493 前。较早的前方向已经过期。 |
| 494 至 502 | 松前按 X，仅匹配 x。实际身体距离 42，−1 行 1101 进入 200。行 18 的 HitDef 在进入拍执行。AIR 200 第二元素 F496 至 F498 才有攻击框，三拍均落空。F502 回 0，无新支付。 |
| 515 至 518 | 前、后、前、X，各一拍。实际匹配 x 与 Orochinagi。−1 的两个超杀候选按原顺序读命令，行 511 进入 2000。此时余 1000 气，SuperPause 的 poweradd 表达式扣至 0。 |
| 552 至 568 | 2000 转 2010。F566 在同一队列分配新对象 59，执行 2020。F566、567、568 双根先推挤至间距 34，再按父位移更新绑定。F568 命中时受方仍为 950 生命、150 气。 |
| 569 至 618 | F569 受方一次扣 250 生命、加 150 气，进入 AIR 5030 震动，身体前宽合计变为 32。F589 进入状态 5030，F607 进入 5050。F618 子体退场。 |
| 634 至 705 | 受方依次进入 5100、5101、5110、5120，F705 回 0。京 F636 已回 0。双方保持中立至 F919，受方最终 700 生命、300 气。 |

[指令时钟](../../core/BattleCore/Input/SourceReleaseClock.cs) 以实际末次前方向、后方向边沿、换向、首次按键和重新起手计算匹配。双前检测独立进行。首次普通技使用原始 −1、200 正文、AIR 和实际碰撞查询。只有它确实收招、重新输入完整且上一子体已退场时，才能移交命令识别器。气量、状态和对象分配仍由原控制器执行。[存档](../../core/BattleCore/State/SourceWhiffRecast.cs) 保留第一组命令、普通技的 HitDef 与收招记录、第二组输入边沿及推挤收据。两次子体付款通过原有 Earlier 和当前账本相连。存档标识为 `Q237/C/WhiffRecast`，旧模式不序列化新增字段。

[原生采集器](../../tools/Q219/native_whiff_recast.py) 从两个已授权 ZIP 重新提取 2010 和 5030 的受击框、元素时长并检查 SFF、所有者与等重条件。私有产品 SHA-256 为 `fff754206833ee3bbc6f79e50a77322083579da99896abac58f92e419feec8d6`。固定 Ikemen GO `5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0` 在 char.go 的 14930、14934、14945 行依次处理身体推挤、重新绑定、命中检测。Core 从当前实体位置、朝向、有效身体宽度与双方当前 AIR 的 Clsn2 计算等重分离，在已执行的 BindToParent 上重算子体 X，不增加动作时钟或绑定次数。每场实测 12 次推挤，两个子体各绑定 21 次、销毁一次。冻结拍不重复推挤。

## 红绿与边界

- 旧 Q169 双气槽入口在两席均于 F481 报 `Previous cast is not retired`。Q235 的低气入口继续保留原有拒绝。新入口仅接收上述移动长度与收招后 12、13、14 拍开始的完整重输。按键输入独立产生，原生记录只用于比较。
- 首次接通后，种子 1 提前一拍的样本在 F568 付款时超过每拍 16 个事件的容量。两个种子按旧投影计算的峰值分别是 18、17。仅在新入口中，width、nothitby、hitoverride、bindtoparent 保留完整有序请求与实际状态效果，不再额外占用展示事件 ID。事件上限未变，测试逐拍比较请求、展示事件顺序、ID、伤害及气量。
- F517、518、519 三种 X 均能发动，第二次接触分别在 F567、568、569，付款各晚一拍。第二次受方恢复分别在 F704、705、706。两席均一致。
- 两个额外原生对照保持独立。省去 F480 前但开局只有 1999 气时，F518 完整命令后余 999，回退 200 再次落空。保留 F480 前且开局 2000 气时，F494 已发超杀，F518 虽读到完整命令但不可再次起手。该路线的接触和付款在 F544、545。两条均未计入新入口的 Core 成功场次。
- 每种子 294 次拒绝检查，包括跨入口读档、错误气量、旧输入错误、错序重输、对方插键、提前出拳、错改第一击激活拍、子体重号、推挤量或父绑定错误、提前支付与重复支付、恢复后删除历史。篡改测试重算双方摘要，再由实际 Step 检查语义。
- 新入口沿用 920 拍上限，每场两次有效接触。第二次恢复后仅验中立，其他输入、第三次召唤、打防、板边和换局不在此范围。旧路径原有的 940 拍、六接触和两次 BB 限制未扩大。下一处直接可验证的缺口是同样省去 F480 前、剩 999 气时的第二次 200 及收招。

## 证据

采用两套 Q193 观察器，种子 1 复用两套原构建。种子 123 从两套源码分别构建，仅改测试初始化的 sys.randseed。Go 1.27.0，Linux amd64。脚本检查还原种子后的完整 src 文件清单、实际首拍 RNG 以及每对观察器的归一化行。每种子 5 组输入 × 双席 × 940 拍，每个构建 9,400 拍。四次合计采集 37,600 拍，按唯一种子和输入组合计 20 场 18,800 拍。

| 对局种子 | 归一化行数 | 原生摘要 SHA-256 | Core 逐拍存档串 SHA-256 |
| --- | ---: | --- | --- |
| 1 | 136,326 | `811908c3ce0b5ae75f1d22ba859bad5b4e7133fd3c2c789d0f81721c3d5b562f` | `060A073218C7AD20377F530B961A4A8865F7994F0494FAB3DD66B3DD88F3A7EB` |
| 123 | 136,324 | `07b342bcf66a5fb32d602324f9b4ffea2952d1054ff43f7aa501cbb31e4ec0fa` | `ACC4A1C39D0A5DC8342494769E91D057FB73C5929BDF3C8D657A2C27C3912CCF` |

[实际会话](../../tools/Q138/SessionCheck/Program.cs) 从开场开始。每种子 6 场 × 920 拍，各有 5,520 次 BattleSession.StepExact 和 5,520 次读档 Step 复算、12 次伤害、72 次推挤，随机推进分别为 144,514 和 144,612 次。核对按键、选招与余额、双根状态及前态、AIR 和显示元素、变量、位置速度位型、逐拍共享 RNG、暂停、请求、绑定、目标、接触顺序、付款及终态。复算还比较逐字节存档、事件与原状态不变性。原生验证是独立启动，存档恢复验证仅针对 Core。

## 回归

本轮使用相同的 Core 构建重跑 Q231、Q233、Q235 的 46,760 拍完整路线及各自拒绝前缀，三份结果逐字节未变。Q235 的 24 场旧原生采样也重新核对了 329,928 行，归一化摘要未变。另 23 份既有输出全部逐字节相同，含 Q133、Q137、Q138、Q168 至 Q174 与默认 1,280 拍的 `6B70C53CBC6D6DFB7A58B8AE90119C11CD189B154DCFC1E7EAC4B42760323406`。按文件名排序、逐行写入小写 SHA-256、两个空格、文件名和 LF 的 23 份清单摘要为 `63eeba49aa8f93ddb203a591ca4235f1d9f94bde66eb3b2df21e380c148a94d8`。Q8 树 `a7595340493dc4fcea52ae92be17837ee5c3fead` 未变，82 项通过。未重跑 Q175 至 Q229 全矩阵、全仓测试或旧版源码变异套件。构建仍有既存的 BattleSimulation.SourceObjects.cs 第 152 行 CS8602 警告。

## 私有环境复跑

沿用 [Q235](../integration-q235-k/README.md#私有环境复跑) 与 [Q193](../integration-q193-k/README.md) 的私有输入和工具链。A 是授权归档目录，E 是干净的固定 Ikemen 源码，P 是仓库外的私有证据目录。两个 native193 目录要保留 src、go.mod、go.sum、Opening.test、q74-headless.ini、chars 和 data。先加载原生构建的 Go、CGO、运行库环境。已有 4 组采样时去掉 `--capture` 即可用原始日志重验。该脚本不下载角色、不改动原始构建。

```sh
set -eu
umask 077
export PYTHONPATH="$PWD/tools/MugenImporter" PYTHONDONTWRITEBYTECODE=1
export GOPROXY=off GOTOOLCHAIN=local
export CreateHardLinksForCopyLocalIfPossible=true CreateHardLinksForCopyFilesToOutputDirectoryIfPossible=true
N="$P/q237"
python3 -B tools/Q219/native_whiff_recast.py --engine "$E" --archives "$A" \
  --builds "$P/native193-0" "$P/native193-123" --out "$N" --capture
dotnet build tools/Q138/SessionCheck --artifacts-path "$P/build237" -c Release \
  -p:RunAnalyzers=false -p:NuGetAudit=false -p:DebugType=None -p:UseAppHost=false -p:ProduceReferenceAssembly=false
check="$P/build237/bin/SessionCheck/release/SessionCheck.dll"
set -- "$P/pair0.json" "$P/subject.json" "$P/peer.json" "$P/cast.json" "$P/fall0.json" "$P/session0.json"
dotnet "$check" "$@" "$N/one-a" --whiff-recast "$P/x0.json" "$P/recast0.json" "$N/push.json" 1
dotnet "$check" "$@" "$N/native-b" --whiff-recast "$P/x0.json" "$P/recast0.json" "$N/push.json" 123
Q8_IKEMEN="$E" python3 -B -m unittest discover -s tools/Q8
```

历史检查按 Q235 的复跑方法将本次同一个 Release Core 放在独立的冻结检查器目录，保留各自原始参数。逐份 `cmp` 与父提交的留存结果比较。两个实际对局种子的随机推进与存档自然不同，只在同种子的两套原生构建以及同一步的存档复算之间要求一致。
