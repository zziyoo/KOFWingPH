# Q219-K　板边推挤、脱离与原地重新判距

唯一父提交为 [Q217-K](../integration-q217-k/README.md) 的 `4e227779720f86987a783ed8a96171c4aa2ca5ff`。新增隐藏入口 [ParseWallSession](../../core/BattleCore/Combat/SourceActualNeutralProgram.Wall.cs)，范围为京和古利查力度的指定首局、等重、地面、固定场地双席组合。整包最终闭合 **0/5**。正式名册、可见性、联网及现代对战规则均未修改。

## 原生重跑

先核对两份 Q215 原有的板边观察。源引擎为 Ikemen GO `5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0`。使用授权原包和已独立构建的两份 Q193 Linux 观察器，从首拍重新输入按键。程序 SHA-256 分别为 `8890c8385b0c91c38aa86094ae825661031f2792eb4e7d46f339109dc08ac0db` 和 `8bc78c438aa043c43710b561287339fe3c55323613f1aaabdaa76fa5f8d94994`。

[双轮采集与源校验](../../tools/Q219/native_wall.py) 每轮 8 组、交换两席共 **16 场、15,040 拍**。两轮归一化记录逐行相同，每轮 221,356 行，SHA-256 为 `5fbdfbdf5222d3848200df22340fe8e27a92863784fa78216e78842614a443a2`。两席 pin 与原观察整场相同，其他样本逐行比对至按键分歧。以下拍号从 0 开始，位置按京在左侧表示。镜像时按实际世界坐标验证每一位单精度值。

| 组 | 同向按键拍数 | 推挤次数 / 席 | 京再按后拍数 | X 拍 | 京中心 X | 前缘整数距离 | 源状态与结果 | 双方可控 0 |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | --- | ---: |
| pin | 320 | 145 | 0 | 930 | 566 | 0 | 205 命中 | 939 拍仍在停顿 |
| stop | 210 | 35 | 0 | 888 | 566 | 0 | 205 命中 | 912 |
| short | 177 | 2 | 0 | 888 | 566 | 0 | 205 命中 | 912 |
| leave | 210 | 35 | 5 | 888 | 551.375 | 14 | 205 命中 | 912 |
| far | 210 | 35 | 9 | 888 | 541.375 | 24 | 200 命中 | 912 |
| edge | 210 | 35 | 14 | 888 | 528.875 | 37 | 200 落空 | 896 |
| miss | 210 | 35 | 15 | 888 | 526.375 | 39 | 200 落空 | 896 |
| away | 210 | 35 | 20 | 888 | 513.875 | 52 | 200 落空 | 896 |

### 实际顺序

1. 先走原开场、Helper 和近拳命中恢复，前两次接触在 248 和 496 拍，各于下一拍结算。旧入口 16 场均在第 590 拍拒绝。原生这一拍古利查力度从静止同时按下方向键「下」和 X，准备阶段已是 10，仍显示 AIR 0。−1 取到进入前的站立姿态，未触发要求蹲姿的 400。原正文切 AIR 10。下一拍全松，准备切 12，正文切 AIR 12。第 593 拍正文从 12 转入 0 并在同拍执行站立正文。三段均保留 Ctrl。复用[原姿态控制器](../../core/BattleCore/Combat/SourceActualNeutralProgram.GuardExit.cs)和各自 AIR。对应引擎 `src/char.go` 第 12257–12277 行。
2. 从第 602 拍起京向前、受方向后，双方为 20，分别执行 AIR 20、21。局部步速为 2.6、−2.4。受方在 777 拍首次受限到 600，保留摩擦后的 −2.04 速度。778 拍首次推挤。两个根先完成动作，按显示元素 Clsn2 和前宽 16、18 验证重叠。按世界左右顺序先等分，再夹到边界。若一方实移加 0.0001 仍小于应移，另一方按原推挤因子补足剩余位移。对应 `src/char.go` 第 14733–14800 行。连续推挤后两中心为 566、600。
3. 同拍松方向，受方原 0 根据前态清零，京受余速影响仍前移约 2.21，最后一次受限推挤发生在松键拍。脱离组等 8 拍再按后，京按原步速 −2.5 后退，松键另滑 −2.125。此后静止按 X，源 −1 以当时的整数前缘距离小于 18 选 205，否则选 200。攻击与受方 AIR 的实际 Clsn1 / Clsn2 决定接触。表中 24 命中、37 落空只标示本次观察点。
4. 双席合计 714 次身体推挤。最后一拳 8 次近拳命中、2 次远拳命中、6 次远拳落空。命中组第 890 拍或 932 拍进入受击 5000，下一拍发布一次攻方气量 +16、伤害 23、受方气量 +13。落空组没有新受击或付款。末拍命中组双方生命和气量分别为 1000 / 32、904 / 176，落空组为 1000 / 16、927 / 163。
5. 靠墙受击的坐标受限，但受击速度、5000 → 5001 → 0 仍按原时钟运行。攻方回推是独立偏移。按原地面普通技默认值，各自防御横速乘 1.3，逐拍乘 0.7，绝对值小于 1 时停止。源依据见 `src/char.go` 第 977–1002、9990–10075、10147–10151 行。提前出拳组从第 899 拍实际移动，近拳初始回推 −5.2，远拳 −5.85。stop 组京最终 X 约为 551.579834，far 组约为 525.152405。原 pin 两席只核到 939 拍，不外推后续恢复。

## Core 与反例

[BattleSession 入口](../../core/BattleCore/Simulation/BattleSimulation.ActualNeutral.cs) 使用独立的 [C# 物理按键](../../tools/Q175/RouteCheck/WallCases.cs)。输出来自动作控制器、运动时钟、局部速度和位置。[原生校验](../../tools/Q219/native_wall.py) 从原包取 AIR、前宽、步速、松键控制器及选择条件。原生记录只用于比较。运行时存档标识为 `Q219/C/WallWalk`，新能力和记录在原入口默认省略。

从上一记已支付的近拳原点和受击时钟复算移动。记录按键组合、同向步行起止、分离和松键边沿。重算双方 AIR、摩擦、推挤、选招和角落回推，核对受方历史。针对首次推挤检查一拍的起走偏差。顶墙后不同合法起走时刻可能得到相同末态，不能仅凭末态反推出唯一输入。另测不可能的早起走、错误停止时间、缺失或改动的推挤记录、错误能力、改写出拳原点、额外按键及 940 拍越界。

对两份采集分别使用种子 0 和 123 对应的导入产品，逐拍核对双方的按键、状态前态、时间、AIR、当前和显示元素、控制、速度、位置、朝向、生命、气量、停顿、变量、声音、推挤、写入顺序和共享随机。独立 Core 实例从每拍开始前的存档复算，比较字节、事件、请求和支付写入。仅 Core 做存档恢复。两轮各 **15,040 次步进和 15,040 次恢复**，每轮 42 次伤害结算含前缀 32 次，395,506 次随机抽取，308 项预期拒绝。两份输出逐字节相同，SHA-256 为 `c30db376a93c672c76d7fd50ea23200184645da569919b6a35411f7ff8913d74`。

[单项变异测试](../../tools/Q219/wall_mutants.py) 从同一份源码建立临时工程，每次只改一个规则。先要求旧入口照常拒绝，再核对首次失败位置。

| 变异 | 样本 | 首次失败拍 |
| --- | --- | ---: |
| 右边界外移一单位 | pin 左席 | 777 |
| 遗漏受限一侧让出的推挤量 | pin 左席 | 778 |
| 放行第 321 拍同向移动 | pin 左席 | 922 |
| 长按后把单次边沿当成未隔离命令 | pin 左席 | 930 |
| 回推倍率改为 1.2 | stop 左席 | 899 |

### 验证范围

本入口要求前一近拳结算后双方静止，受方从站立同时按下和 X，随后全松并完成起身。双方随后同向移动最多 320 拍。须已发生有效板边推挤才允许同停。停后可选京单次后退，最多 20 拍，须静止并满足 8 拍间隔后再行动。仅允许一次后续 X，之后保持中性。表中 8 组有直接双席对照，未穷举时长组合。继续限制每场 940 拍、6 次接触、2 次 BB。尚未覆盖身体重叠当拍只有部分位移空间、异重、交叉、转向、板边防御、击倒换局及其他角色。下一步优先用原生物理输入取得可与完全顶墙区分的部分受限推挤，核对两个方向实际让位和再选招。

## 历史门禁

使用同一 Release Core 和冻结的 Q217 RouteCheck 重跑 Q175 至 Q215 的 24 组入口，共 **606 场、569,640 拍**。Q217 另有 **16 场、15,040 拍**，冻结与新 RouteCheck 均已复跑，SHA-256 为 `c39cca66058857b93e06c6fadf25754ff546cf571fb2f80250f3da90f5b6b15d`。共 622 场旧输出逐字节一致。加上新增场次共 638 场、599,720 拍，第二轮和重复入口未重复计数。Q211、Q213、Q215、Q217 的双份私有观察重新归一化核对。20 个既有变异仍在原检查点失败。Q215 只更新推挤函数调用的变异搜索串，保留原错误和断言。

其他 23 份历史输出与冻结版本逐字节相同，含 1,280 拍默认摘要 `6B70C53CBC6D6DFB7A58B8AE90119C11CD189B154DCFC1E7EAC4B42760323406`。Q8 的 82 项通过，树为 `a7595340493dc4fcea52ae92be17837ee5c3fead`。未执行全仓测试。原 `BattleSimulation.SourceObjects.cs` 第 152 行的 CS8602 编译警告仍在。

## 私有环境复跑

按 [Q217 私有环境说明](../integration-q217-k/README.md#私有环境复跑) 准备私有目录 P、授权 ZIP 目录 A、固定引擎 E、两份独立观察器、原有动作产品及冻结结果。下述命令从仓库根运行。变异脚本使用 Linux 临时目录，需可用的 .NET 8 SDK。输出目录必须是新路径。若已有两份采集，可省略 `--source` 和其后的两个目录进行复核。

```sh
set -eu
umask 077
export PYTHONPATH="$PWD/tools/MugenImporter" PYTHONDONTWRITEBYTECODE=1
set -- "$P/pair0.json" "$P/subject.json" "$P/peer.json" "$P/cast.json" "$P/fall0.json" "$P/session0.json"
set -- "$@" "$P/x0.json" "$P/recast0.json" "$P/close0.json" "$P/release0.json" "$P/launch0.json" "$P/route0.json"
export CreateHardLinksForCopyLocalIfPossible=true CreateHardLinksForCopyFilesToOutputDirectoryIfPossible=true
dotnet build tools/Q175/RouteCheck -c Release -p:NuGetAudit=false -p:RunAnalyzers=false
check=tools/Q175/RouteCheck/bin/Release/net8.0/RouteCheck.dll
python3 tools/Q219/native_wall.py --archives "$A" --engine "$E" --close "$P/close0.json" \
  --session "$P/session0.json" --peer "$P/peer.json" --prior "$P/native215-0" "$P/native215-123" \
  --source "$P/native193-0" "$P/native193-123" --out "$P/native219-0" --repeat "$P/native219-123"
for seed in 0 123
do
  dotnet "$check" "$@" "$P/exit0.json" "$P/low$seed.json" --wall-separation "$P/retreat190-$seed.json" \
    "$P/air190-$seed.json" "$P/variant192-$seed.json" "$P/reply193-$seed.json" \
    "$P/intercept195-$seed.json" "$E/data/system.zss" "$P/native219-$seed" > "$P/q219-$seed.txt"
  tail -1 "$P/q219-$seed.txt"
done
cmp "$P/q219-0.txt" "$P/q219-123.txt"
sha256sum "$P/q219-0.txt"
dotnet "$check" "$@" "$P/exit0.json" "$P/low0.json" --ground-separation "$P/retreat190-0.json" \
  "$P/air190-0.json" "$P/variant192-0.json" "$P/reply193-0.json" "$P/intercept195-0.json" \
  "$E/data/system.zss" "$P/native217-0" > "$P/q217-on219.txt"
cmp "$P/q217-on219.txt" "$P/q217-0.txt"
python3 tools/Q219/wall_mutants.py "$@" "$P/exit0.json" "$P/low0.json" --wall-separation "$P/retreat190-0.json" \
  "$P/air190-0.json" "$P/variant192-0.json" "$P/reply193-0.json" "$P/intercept195-0.json" \
  "$E/data/system.zss" "$P/native219-0"
python3 tools/Q217/native_separation.py --archives "$A" --engine "$E" --close "$P/close0.json" \
  --peer "$P/peer.json" --prior "$P/native215-0" "$P/native215-123" \
  --out "$P/native217-0" --repeat "$P/native217-123"
python3 tools/Q217/separation_mutants.py "$@" "$P/exit0.json" "$P/low0.json" --ground-separation "$P/retreat190-0.json" \
  "$P/air190-0.json" "$P/variant192-0.json" "$P/reply193-0.json" "$P/intercept195-0.json" \
  "$E/data/system.zss" "$P/native217-0"
python3 tools/Q215/native_push_recheck.py --close "$P/close0.json" --peer "$P/peer.json" \
  --archives "$A" --engine "$E" --out "$P/native215-0" --repeat "$P/native215-123"
python3 tools/Q215/push_mutants.py "$@" "$P/exit0.json" "$P/low0.json" --push-recheck "$P/retreat190-0.json" \
  "$P/air190-0.json" "$P/variant192-0.json" "$P/reply193-0.json" "$P/intercept195-0.json" \
  "$E/data/system.zss" "$P/native215-0"
python3 tools/Q213/native_run_brake.py --close "$P/close0.json" --peer "$P/peer.json" \
  --archives "$A" --engine "$E" --out "$P/native213-0" --repeat "$P/native213-123"
python3 tools/Q211/native_active_intercept.py --close "$P/close0.json" --peer "$P/peer.json" \
  --archives "$A" --engine "$E" --out "$P/native211-0" --repeat "$P/native211-123"
python3 tools/Q213/run_brake_mutants.py "$@" "$P/exit0.json" "$P/low0.json" --run-brake "$P/retreat190-0.json" \
  "$P/air190-0.json" "$P/variant192-0.json" "$P/reply193-0.json" "$P/intercept195-0.json" \
  "$E/data/system.zss" "$P/native213-0"
python3 tools/Q211/kill_mutants.py "$@" "$P/exit0.json" "$P/low0.json" --active-intercept "$P/retreat190-0.json" \
  "$P/air190-0.json" "$P/variant192-0.json" "$P/reply193-0.json" "$P/intercept195-0.json" \
  "$E/data/system.zss" "$P/native211-0"
Q8_IKEMEN="$E" python3 -B -m unittest discover -s tools/Q8
```

更早的冻结入口按 [Q217 回放命令](../integration-q217-k/README.md#私有环境复跑) 和[历史门禁](../integration-q205-k/README.md#历史门禁)里的对应命令复核，使用本提交构建的 Release Core。
