# Q127-K　KyoOrochiType 真实首局与公共状态交接

独立父提交 `dc47623fd192697c58c0c459ef9fa968bac4f0b8`。五包整角色最终链接仍为 **0/5**。没有修改正式角色、可见性或安装数据。

[Q7](../integration-q7/README.md) 已证明缺失的公共 0 可从固定外部来源生成。[Q57](../integration-q57/README.md) 已有受控近远拳会话。[Q63](../integration-q63/README.md) 已有与 Krizalid 的双向普通交互。Q66 已允许与假零互换席位走动。这些入口都不能证明 Kyo 自 5900 取得人控。本轮只对双方均为同一授权 Kyo 的首局补齐开场交接。近远拳和受方沿用 Q57。

## 可执行路径

[编译器](../../tools/Q127/opening.py)使用同一原包的 DEF、CNS、AIR、SND 和默认外部公共来源，显式选槽 1。复用 Q69 的公共入口、身份与声音解析，Q124 的 ACT 校验。Q57 产品必须逐字节通过原摘要。开场产品保留未完成、未链接标志。

- `SourceActualNeutralProgram.ParsePublicOpening(entry, session)` 绑定开场、同一原包和公共战斗库。经 `BattleSimulation.ForActualNeutral` 和 `CreatePublicOpeningStart` 从 5900 启动。输入、两人动作队列、碰撞、付款、公共 0 与 20 持续在同一个 `BattleSimulation.Step` 中执行。
- 每拍先走回合时钟，再执行 Q57 的 −3、−2、−1 共 146 个原包控制器。开场补接 −2 第 451 行的 NoBarDisplay。首拍全局写入后，公共 5900 第 991、992 行重置变量，994 行重映射，996 行转 190。浮点库在已接受域内保持零。
- 原包 190 第 233、240、246 行按序测试真实 P2 名和缺席 P4，镜像局未选中这些对手专属分支。252 行在 Time 为 1 时转入 191。191 用 AIR 190，第 265 行断言 Intro，第 270、275 行在第六元素发声，第 280 行在第三元素生成绑定特效，第 290 行在 AnimTime 为零时转公共 0。当拍执行公共 0，保留旧动画供其判断。
- 两席共享随机流。按固定版 char.go 的优先级在动作准备前排序。攻击方优先于待机方，随后是受击方，同级按 ID。固定席位顺序的红测在第二席空挥收招 t132 多抽三次，累计 6,014 次，原生 6,011 次。修正只对新入口生效。原 Q57、Q63 的直接受控入口不改执行顺序。
- 新检查点标记 `Q127/C/PublicOpeningSession`，两席摘要包括开场时钟、特效年龄、变量、动作历史、随机流及首次控制后的会话。原受控入口和新入口互拒。开场重置及命中音曾触发单拍事件容量红测。保留 16 个战斗事件上限，内部变量重置、标志及调试输出存入有序 `PublicOpeningRequests`，已执行的标志与变量由权威状态承接。声音、特效和命中仍产生战斗事件。

## 原生证据

[探针](../../tools/Q127/probe.py)校验 Q74 的 98 文件清单，使用 Ikemen GO `5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0`。Go 同包测试沿用 Q124 的首局调色板设置，在临时副本给 playSound 加只读观察。使用原生加载、编译、负状态、真实输入缓冲、动作、碰撞及全局时钟。无图形上传及混音，保留默认公共状态，跳过回合画面。未启动完整前端。原生没有存档读回。

授权原包 SHA-256 为 `f86f6b65b8d63a41f2939f02d92244c64c83dd8d991a5b8c1115a5a685adbbeb`。Q57 会话为 `82d7c36c12ee3a18c21b4770924763e7e235277d26e8bacee9721d7c490dfc65`。新开场为 `8a545cc535180339ee23c97f780eac81e27eabca35bdaddc8eba080b8a91026d`。六份原生有效行摘要见探针的 EXPECTED。

两席原始生命各 1,000，种子 1，舞台边界 ±600。各局 208 拍，t 从零计。t0 进入 190，t1 进入 191，t37 创建 AIR 191，t96 退休，共 59 拍。t79 两席各请求两个声音。t116 进入 0，t120 首次进入可控回合，随机游标累计 5,340 次，种子 122312879。t124 单按 X，t182–184 按后，t185 松开。Core 独立生成按键，原生观测只用于比较。

|起始间距|选中状态|双席结果|t207 累计抽取，P1 主动 / P2 主动|
|---|---|---|---|
|44|205|t126 接触，t127 各局付 23 一次，t140 攻方返回，t148 受方返回|9,879 / 9,876|
|70|200|同上，双方能量分别为 16、13|9,879 / 9,876|
|120|200|落空，t132 攻方返回，无付款|10,067 / 10,064|

[逐拍对照](../../tools/Q127/OpeningCheck/Program.cs)检查双方 State、Prev、Time、动画号、控制、横向位置和速度的 float32 位、HP、能量、停顿、朝向、60 个整数、回合、显示计数、开场特效年龄、所有 PlaySnd 及 HitDef 声音请求、共享随机种子和由种子推导的调用次数。开场 190 和 191 另核对当前与显示 AIR 元素。对照检查点从每一拍重做 Step，比较完整字节、事件和控制器请求。

## 未证实范围

仅首局、单人队、镜像、槽 1、固定对称出生间距。未交给人控前的输入拒绝。真实验证的按键是上述 X 与后走释放。未运行开场分支 192–194、异主首局、AI、跳跃、KO 和换局。没有宣称逐像素渲染、音频播放、原生回滚或整包注册。仍受 Q57 的 600 拍和最多四次接触等约束。Q7 整包首个已记录的 2010→2020 攻击与绑定缺口未解决。

## 复跑

在仓库根执行。A 指向私有授权 ZIP 目录，E 指向 Q74 固定的干净 Ikemen 树，P 为仓库外尚未创建的私有目录。需要既有的 Go 模块和原生构建依赖、Python 及 .NET。旧回归的变量依次指向 Q63 两份异主产品、Q124 假零出生及战斗产品、原生日志目录和卢卡尔运动产品。

```sh
set -eu
umask 077
mkdir "$P"
export PYTHONPATH="$PWD/tools/MugenImporter"
export PYTHONDONTWRITEBYTECODE=1
python3 tools/Q50/product.py --archives "$A" --engine "$E" --out "$P/set.json" --near-session
python3 tools/Q127/opening.py --archives "$A" --engine "$E" --session "$P/set.json" --out "$P/entry.json"
PYTHONHASHSEED=123 python3 tools/Q127/opening.py --archives "$A" --engine "$E" --session "$P/set.json" --out "$P/seed123.json"
cmp "$P/entry.json" "$P/seed123.json"
python3 tools/Q127/probe.py --archives "$A" --engine "$E" --out "$P/native"
dotnet run -c Release --project tools/Q127/OpeningCheck -- "$P/entry.json" "$P/set.json" "$P/native"
dotnet run -c Release --project tools/Q57/ActualKyoSessionCheck -- "$P/set.json"
dotnet run -c Release --project tools/Q63/ActualMixedSessionCheck -- "$KYO_SESSION" "$KRIZ_SESSION"
dotnet run -c Release --project tools/Q124/BirthCheck -- "$ZERO_BIRTH" "$ZERO_BATTLE" "$ZERO_LOGS" "$RUGAL_MOTION"
Q8_IKEMEN="$E" python3 -B -m unittest discover -s tools/Q8
```

## 云端实测

原生先运行间距 70、120，再以同一测试程序补跑 44。最终命令一次跑齐六局。已核对 Go 测试源逐字节一致及六份观测摘要。Core Release 运行附加 `-p:NuGetAudit=false -p:RunAnalyzers=false`，仍有原有的 `BattleSimulation.SourceObjects.cs:152` CS8602 警告。

- Q127-K 通过 1,248 拍、1,248 次逐拍恢复、77 次拒绝检查。合计 4 次命中、18 个走动拍、708 个开场特效席位拍、41 次声音请求、59,641 次随机抽取。
- Q57 通过 5,384 拍，近远拳各 32 次命中。Q63 通过 5,880 拍，异主各 32 次命中。
- Q124 仅使用已有假零对照组和错配运动产品，668 拍及 668 次恢复通过，46 次拒绝。未加载 Terry。Q8 共 82 项通过。未运行完整 Core 套件。
- 开场产品以 `PYTHONHASHSEED=123` 重生与初次生成逐字节一致。原包、生成产品、原生日志及可执行文件均留在私有目录。
