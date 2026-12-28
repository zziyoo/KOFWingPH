# Q133-K　从首局输入到父绑定攻击与受击震动

父提交 `c4f602fc6294a6bd8607fff122d39d0d47ec4e9c`。**五包最终链接仍为 0/5。** 本轮只增加隐藏的双根首局产品。未改正式名册、可见性、默认命令或旧产品。原包、产品、原生日志和二进制均留在私有工作区。

## 解决了哪一段

[Q7 表格](../integration-q7/README.md)中 KyoOrochiType 的 2010 第 205 行确实创建 ID 2000、状态 2020 的 normal Helper。它用 BindToParent 追随父角色，攻击时取得对手为目标。它没有把对手绑在自己身上。Q7 的通用整包链接器仍会报告未闭合依赖。

[编译器](../../tools/Q133/parent_cast.py)从两个已授权 ZIP、固定公共来源及 Q129 双根身份构造增量产品。包含 2000、2010、2020 共 38 个有序控制器、11 个本方 AIR、对方受击 AIR 和声音请求身份。私有产品 SHA256 为 `0890fd83947370d9c24d091dabda8d96206b33b97c7a61611ac6c37084f82672`，默认环境及 PYTHONHASHSEED=123 逐字节相同。变动一个尾字节即拒绝。

* [隐藏入口](../../core/BattleCore/Combat/SourceActualNeutralProgram.ParentCast.cs)为 `ParseParentCast(pair, subject, peer, product, startPower)`，随后走 `ForActualMixedSession`、`CreatePublicOpeningStart` 和真实 `BattleSimulation.Step`。双方槽 1，随机种子 1，舞台 ±600。存档标记 `Q133/C/ParentHelperCast`，双方时钟、命令进度、对象、特效、待付款和随机流共同校验。旧 Q129 没有新增的可空字段输出。
* 原生 Ikemen GO `5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0` 同包无图形探针，从 SetupCharRoundStart 前的原生 power override 选择 0 或 1000。常规零能量首局在旧四次接触上限内无法攒满该招。没有中途加能量或复写状态、随机、位置和生命。未运行窗口、音频混音或渲染。
* Kyo-98.cmd L22 为 25 拍的释放前、后、前、x。此次以相对朝向发实际物理键，首次前在 t184，随后持续后，第二个前在 t197 或 t199，下一拍按 X。避开 L99 的 FF。-1 L490 的 2500 分支不成立，L511 的 2000 由现有源触发器决定。零能量则进入原 200，收招后回到控制。只接受这一条受限输入语法，前方向两次激活间隔 13 或 15 拍，X 最长 38 拍，受方静止。实测组合见下表，未穷举中间按键长度。
* Kyo-98-H.cns L28 的首次 SuperPause 扣费一次，后续 32 拍仅父角色可动。L95 在元素 6 及松键条件成立后转 2010。L141 设速度 12，沿用公共站立摩擦。L205 创建的对象排在现有两根动作之后，同拍执行。后续按攻击优先级和 ID 排在受方之前。L252 从对象 Time 0 到 20 每拍绑定一次，持续 1 拍，偏移 60。L257 装入实际 HitDef，使用当前显示元素的攻击箱和对方受击箱检验接触。L352 注册入站覆盖 2025，L359 按 AIR 结束或根离开销毁。落空时对象完整退出，父角色 L224 回到 0。
* 命中拍取得异主目标并请求火花和声音，下一拍扣 250 生命并给受方 150 能量，只发一次 Hit。受方从 1200 到 950。纵向速度非零时，char.go L11739 采用 air.hittime 12 并加旧版兼容 1。公共 5000 反复 ChangeAnim 5030，受击震动跑满十次有效动作，最后一次将 hit time 降为 12。L292 的对象暂停与有效动作交替，冻结期间不推进根、对象或共享随机流。显示请求与 supermove 寿命单独推进。

## 双席结果

每行均互换 P1、P2。拍号从零开始。原生每局运行 400 拍，共 4,000 拍。下表为每一席的实际 Core 比对长度及累计随机抽取。

| 初距 | 能量 | 第二次前 / X 持续 | 转入 2010 / 出生 | 接触 / 付款 | 核对拍数 | 抽取 |
|---|---|---|---|---|---:|---:|
| 120 | 1000 | 197 / 1 | 232 / 246 | 248 / 249 | 269 | 6365 |
| 300 | 1000 | 197 / 1 | 232 / 246 | 落空 | 400 | 10279 |
| 120 | 0 | 197 / 1 | 普通拳 200 | 落空 | 400 | 10311 |
| 120 | 1000 | 199 / 38 | 238 / 252 | 254 / 255 | 275 | 6535 |
| 300 | 1000 | 199 / 38 | 238 / 252 | 落空 | 400 | 10279 |

间距 300 的短按和长按分别于 t280、t286 销毁对象，t298、t304 父角色回 0。间距 120 的零能量对照 t198 出 200，t206 回 0，未创建对象。

[逐拍门禁](../../tools/Q133/ChainCheck/Program.cs)比对真实物理键、命令、双方 State、Prev、Time、Ctrl、AIR 和当前及显示元素、横向位置与速度的 float32 位、朝向、HP、能量、停顿、变量、特效 ID 和寿命、声音顺序、共享随机种子及抽取数。另比对对象身份、状态、父绑定调用、目标 ID、HitDef 与受方待扣伤害、震动、击退速度及时间。每拍从检查点重新 Step，比较完整字节、事件、有序请求及输入状态未变。

**明确终点**。命中后 t269 或 t275 原生进入状态 5030，Core 在该步拒绝，已验证到此前一拍。后续空中运动、剩余暂停、5035/5050、落地和起身只在原生观察到，分别于 t385、t391 回 0。实际未开放另一按钮、其他槽、低血模式、2210、2500、入站 2025、主动防御、反击、连发、场边挤压或跨局。显示仅核对请求和时钟，未核对每个特效的渲染坐标或像素。

## 复跑

沿用 [Q129 的环境与前置产品](../integration-q129-k/README.md)。A 为授权原包目录，E 为固定引擎干净源码，P 是工作树外的私有目录，含 pair0.json、subject.json、peer.json。运行下列命令前须准备原生 Go 链接环境和 .NET 8。

```sh
set -eu
umask 077
export PYTHONDONTWRITEBYTECODE=1 PYTHONPATH="$PWD/tools/MugenImporter"
python3 tools/Q133/parent_cast.py --archives "$A" --engine "$E" --pair "$P/pair0.json" --out "$P/cast.json"
python3 tools/Q133/native_chain.py --archives "$A" --engine "$E" --out "$P/native133"
dotnet run -c Release -p:NuGetAudit=false -p:RunAnalyzers=false --project tools/Q133/ChainCheck -- \
  "$P/pair0.json" "$P/subject.json" "$P/peer.json" "$P/cast.json" "$P/native133"
```

[原生探针](../../tools/Q133/native_chain.py)固定短按、长按两组摘要，另对按文件名排序的 BIND 与 HIT 行计算摘要 `8b5fc47edb7a727c866967b276f4c34e294397fa98ab8834cadf539013f7b4c5`。增加绑定和目标记录前后，两组原有观察值的摘要相同。

## 实测汇总与回归

| 门禁 | 记录 |
|---|---|
| Q133-K | Core 3,488 拍，3,488 次从该拍之前的检查点复算，87,538 次共享随机抽取。228 个对象存活拍，136 次父绑定写入。四次取得目标、四次付款，四次落空销毁，267 次拒绝检查通过 |
| Q129-K | 重跑原生 24 局、12 槽共 8,720 拍，摘要仍为 `e47c33cfcdfd81b6042fe149f21be2c046910861b43d08a856e5aa657a5c89ed`。Core 8,712 拍、38 次结算、445 次普通拒绝、8 次第五次接触拒绝 |
| Q127-K | 沿用私有原生记录，Core 六局 1,248 拍，77 次拒绝 |
| Q57 / Q63 | Core 各 5,384 / 5,880 拍，各 64 次命中，分别 16 次接触上限拒绝 |
| Q124 / Q8 | 假零 668 拍，46 次拒绝，未运行 Terry。Q8 82 项通过 |

[默认路径字节对照](../../tools/Q133/DefaultBytes/Program.cs)只调用旧 ABI。两个版本各运行槽 1 和 10、双席、初距 70 的 4 局共 1,280 拍，累计首帧及后续每拍的检查点字节、事件、有序源请求。父提交与本候选的 SHA256 同为 `6B70C53CBC6D6DFB7A58B8AE90119C11CD189B154DCFC1E7EAC4B42760323406`。以下 BASE 为已构建父提交工作树的绝对路径。

```sh
for root in "$BASE" "$PWD"
do
  dll="$root/core/BattleCore/bin/Release/net8.0/NewKOF.BattleCore.dll"
  dst="$P/compare-$(basename "$root")"
  dotnet build tools/Q133/DefaultBytes -c Release -p:BattleAssembly="$dll" -o "$dst"
  cmp "$dll" "$dst/NewKOF.BattleCore.dll"
  dotnet "$dst/DefaultBytes.dll" "$P/pair0.json" "$P/subject.json" "$P/peer.json"
done
```

其他回归参数见 [Q129-K 的复跑清单](../integration-q129-k/README.md)。本轮用定向门禁，未运行完整 Core 或全部 Python 测试，也未验证原生存档恢复。Release 构建仍有已有的 `BattleSimulation.SourceObjects.cs:152` CS8602。
