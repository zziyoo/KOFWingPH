# Q170-K　气量不足时的原始指令回退

唯一父提交 `0c9e5df696e21b5e67ef0ded23ab2fdb7e68ed96`。五包完整最终链接仍为 **0/5**。新增隐藏入口 [ParseRetrySession](../../core/BattleCore/Combat/SourceActualNeutralProgram.Retry.cs) 复用 [Q169-K](../integration-q169-k/README.md) 的八个来源产品和原有双根宿主。只在开局配置京的初始能量，不改正式名册与可见性。

## 源语义

1. 固定 Ikemen GO `5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0`，授权 KyoOrochiType 和 Krizalid 原包，首局槽 1，人控双席，种子 1，起点 ±60。古利查力度初始 0 气。京在原生 SetupCharRoundStart 前选择 1000、1999 或 2000 气。比赛中不补气、重置血量或改位置。
2. Kyo-98.cmd 第 22 行的 25 拍指令是 `~F, B, F, x`。第 511 行的 2000 入口在本次人控条件下需要至少 1000 气，另一个低生命分支不成立。第 1090 行的 205 还要求 `p2bodydist X < 18`，本次均未满足。第 1101 行的 200 使用同一个 X 边沿。原始 -1 有序控制器决定最终选择。200 的 HitDef 在 Time 为 0 时安装，攻击框与受击框是否相交另按当拍 AIR 计算。
3. [原生观察器](../../tools/Q170/native_fallback.py) 在 bytecode.go 调用 ChangeState 前读取已求值的目标、实例及能量，保留原控制流。另核对该拍同时存在的特殊技指令、X、按键与实际状态。没有二次求值随机表达式。两次独立构建并执行无图形探针，每次 14 局、9,800 拍，筛选记录 SHA-256 均为 `72ec7b26bfc2fd4ee2bd92f46fb4c1890aa5637dfde04b07303516d7d80b01f0`。
4. Core 同一次会话先走原 5900 开场、2000、2010、2020 与异主存活恢复。首个子体退出、双方回到中立、起身保护结束后，再使用同一物理命令识别器。第二次转向可与受方连续前行重叠。第二次发布 X 的当拍执行原负状态和正状态正文。确认源程序实际进入 200 并激活 HitDef 后，将原付款、剩余气量、双方方向历史与按键消费拍交给共用普通技宿主。账本保留第一次子体实例 58，不重复分配、不重扣费用。普通技后续给气超过门槛也不会重用旧指令。
5. [检查点](../../core/BattleCore/State/SourceCommandRetry.cs) 将第二个命令游标与原始召唤的时钟、冻结数、碰撞及付款分开保存。低气量分支使用 `Q170/C/Retry`，上限 700 拍，保留四次接触限制。初始 2000 时沿用 Q169 的两次召唤与原有 920 拍上限。旧程序和存档不需要添加新参数。

## 双席实测

拍号从零算。首次前 184、后 185–196、前 197、X 198。246 出生，248 命中，249 扣 250 生命并给受方 150 气，298 销毁，385 受方起身回到 0。第二组为前 480、后 481–492、前 493、X 494。以下每一行均实际互换两席。距离为两根横坐标之差的绝对值，表中取第二次按 X 的拍末读数。

| 方案 | 京开局 → 第二次按键前 | 距离 | 实际选择与后继 |
|---|---|---:|---|
| strike | 1000 → 0 | 70.6698 | 200 于 496 命中，497 一次扣 23、京得 16 气、对手得 13 气。510 京收招，518 对手回 0。556 对手反击，642 京再命中，664 双方恢复 |
| edge | 1999 → 999 | 70.6698 | 与 strike 同键。497 京升至 1015 气，未再发动旧指令。最终双方生命 970 和 904，气量 1049 和 197 |
| defend | 1000 → 0 | 70.6698 | 495 对手按后，496 防住 200，497 双方分别得 8 和 6 气，零削血。517 防御结束，556 反击命中，642 京再命中 |
| outside | 1000 → 0 | 73.4698 | 受方少走一拍，200 落空，502 回 0，556 受方反击命中 |
| dry | 1000 → 0 | 376.4794 | 重现原地远距落空，502 回 0。双方从 533 起自然走近，京 640 再按 X，642 命中，664 恢复 |
| short | 1999 → 999 | 142.2698 | 200 落空，502 回 0，无第二个实例 |
| stock | 2000 → 1000 | 142.2698 | 与 short 物理键完全相同，选 2000，542 分配实例 59，544 命中，545 付款，594 退出，681 恢复 |

[独立 Core 输入计划](../../tools/Q170/Retry.cs) 只提供每席物理按键。原生记录只供[比较程序](../../tools/Q138/SessionCheck/Program.cs)读取。每拍使用 BattleSession.StepExact 提交，从前一拍 BattleCheckpoint 重新读取并由 BattleSimulation.Step 复算。关键拍重建两个程序实例。比较状态、前态、时间、动作及绘制元素、位置速度、控制、变量、生命气量、目标和防御、受击与起身时钟、声音与效果请求、命令选择、对象寿命和结算次序。复算还比较存档字节、事件、请求和有序付款写入。只验证 Core 存档恢复，未执行原生存档恢复、画面或混音。

14 局合计 44 次 -1 状态选择、16 次子体出生和销毁、336 次父绑定、38 次接触，含 36 笔实际扣血及 2 次零削血站防。134 条有序写入由 38 次接触、22 次攻击方给气、36 次扣血和 38 次受方给气构成。根据每拍原生种子验证共享随机累计推进 253,270 次。两份独立原生记录分别通过同一 Core 检查程序，未将重复跑计入覆盖数。

负例共 876 次预期拒绝。包括不在实测集合的开局气量、污染产品、跨入口及跨气量恢复、第二次指令尚未完成就按键、改写第一次子体身份或销毁时刻、丢失或重放命令、篡改原始能量与已付标志、强行重复按键、越过时间上限。对账本的变异会重新计算双根摘要，检查语义校验确实生效。

## 旧入口

[PriorBytes](../../tools/Q170/PriorBytes/Program.cs) 只使用父提交已有的 API。保持比较程序二进制不变，分别加载父版与候选版 Core，依次哈希初始存档、每拍存档、事件、公开请求以及有序付款写入。前两行使用这一口径。其余行沿用各自冻结的检查程序与原有口径。

| 入口 | 步数 | 两版相同的 SHA-256 |
|---|---:|---|
| Q169 | 9,200 | `DA6EEB2CEB3337CC031F79543E8A2612E83F7F3BF38B6B8826C4102DFBD4F31D` |
| Q168 | 15,600 | `FE18D4B5051CE119A48C4E5E7238A90F2D6475D7211415CDF087A3C36155F729` |
| Q138 | 9,352 | `C865DE09D9F04E5DF3AA6EED1AF3832D71758AB29DD69FF081B3F4154E7DFE81` |
| Q137 | 4,360 | `D52B9D90ECE579B63BEB9ED8D17FC9BBED563AFF9ADAAA804C84430BAFA4192C` |
| Q133 | 3,488 | `EA8880F45BF95E762DDAC73B64DED66999D9FACF33CCCF8B6857FF51D3490B63` |
| 默认 DefaultBytes | 1,280 | `6B70C53CBC6D6DFB7A58B8AE90119C11CD189B154DCFC1E7EAC4B42760323406` |

复用两轮既有原生记录，Q169 仍为 32 笔伤害、2 次防御扣血及 537 次拒绝，Q168 为 62 笔命中、16 次站防及 658 次拒绝。Q138 的 34 笔命中、4 次防御、374 次拒绝未变。另跑 Q129 共 8,712 拍、Q127 共 1,248 拍、Q57 共 5,384 拍、Q63 共 5,880 拍、Q124 共 668 拍且 Terry 样本为 0、Q8 共 82 项。Release 编译保留既有 `BattleSimulation.SourceObjects.cs` 第 152 行 CS8602 警告。

## 私有环境复跑

先按 [Q169 的准备命令](../integration-q169-k/README.md) 生成八个私有产品。A 为已授权原包目录，E 为固定干净引擎，P 为工作树外私有目录，BASE 指向精确父提交的独立工作树。使用 .NET 8、Python 及可编译固定引擎的 Go 环境。两次原生采集使用新的输出目录。

```sh
set -eu
umask 077
export PYTHONPATH="$PWD/tools/MugenImporter" PYTHONDONTWRITEBYTECODE=1
set -- "$P/pair0.json" "$P/subject.json" "$P/peer.json" "$P/cast.json" "$P/fall0.json" "$P/session0.json"
for dest in native170 verify170
do
  python3 tools/Q170/native_fallback.py --archives "$A" --engine "$E" --out "$P/$dest"
  dotnet run -c Release -p:NuGetAudit=false -p:RunAnalyzers=false --project tools/Q138/SessionCheck -- \
    "$@" "$P/$dest" --retry "$P/x0.json" "$P/recast0.json"
done

dotnet build -c Release -p:NuGetAudit=false -p:RunAnalyzers=false "$BASE/core/BattleCore"
dotnet build -c Release -p:NuGetAudit=false -p:RunAnalyzers=false tools/Q170/PriorBytes
check=tools/Q170/PriorBytes/bin/Release/net8.0
mkdir "$P/prior170"
cp "$check"/PriorBytes.* "$P/prior170/"
cp "$BASE/core/BattleCore/bin/Release/net8.0/NewKOF.BattleCore.dll" "$P/prior170/"
dotnet "$P/prior170/PriorBytes.dll" "$@" "$P/x0.json" "$P/recast0.json" > "$P/reference170.txt"
dotnet "$check/PriorBytes.dll" "$@" "$P/x0.json" "$P/recast0.json" > "$P/candidate170.txt"
cmp "$P/reference170.txt" "$P/candidate170.txt"
```

## 保留范围

只验证上述人控首局、站立横向移动、首次召唤命中恢复及第二组指令。70.6698 与 73.4698 是两个真实测点，不能据此推断所有姿态、动画元素或距离的精确分界。未接入近身 205、其他方向或时长、起身中抢招、第三次特殊技、空中动作、KO 或换局。下一项优先在公共推挤与体积约束下证明 205 的原始近距选择、判定和回退，继续保持已验证的 200 范围。
