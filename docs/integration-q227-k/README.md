# Q227-K　板边地面受击被下一拳打断

从 [Q225-K](../integration-q225-k/README.md) 的 `d873e70d44e9852da56e2d3c82e755fdc64c7d95` 单父派生。新入口 [ParseInterruptedReactionSession](../../core/BattleCore/Combat/SourceActualNeutralProgram.InterruptReaction.cs) 只验证京与古利查力度在既有混合首局中的地面普通技路径。保留 940 拍、六次接触、两次 BB 和既有等重、朝向、板边限制。未修改正式名册、隐藏状态、现代对战或联网配置。完整角色闭合仍为 **0/5**。

## 原生与源程序

两席均从真实开场开始，只输入方向和 X。固定 Ikemen GO 为 `5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0`，复用 Q193 两份独立 Linux 构建。两份观察器的 SHA-256 分别为 `8890c8385b0c91c38aa86094ae825661031f2792eb4e7d46f339109dc08ac0db`、`8bc78c438aa043c43710b561287339fe3c55323613f1aaabdaa76fa5f8d94994`。

第一次 X 为 F888，选 205，F890 接触，F891 扣血，F901 触墙，F902 开始回推。F904 输入扫描时京仍处于 205，正文稍后回 0。F905 才能再次用 X 起手。以下拍号从零起，距离为物理移动及回推后的整数前缘距离。

| 第二次 X | 选招距离 | 碰撞 | 受方当拍显示 AIR / 元素 | 碰撞拍末局部速度 | 新支付 | 双方可控 |
| ---: | ---: | ---: | --- | ---: | ---: | ---: |
| 905 | 20 | 907 | 5000 / 2 | −1.28230846 | 908 | 929 |
| 906 | 20 | 908 | 5000 / 2 | −1.08996224 | 909 | 930 |
| 907 | 20 | 909 | 5005 / 1 | 0 | 910 | 931 |
| 908 | 20 | 910 | 5005 / 1 | 0 | 911 | 932 |
| 909 | 20 | 911 | 5005 / 1 | 0 | 912 | 933 |

- 两个所有者的坐标约为 545.779907 和 600，换席取镜像。受方世界坐标受限时，5001 仍按原有滑行、摩擦和 AIR 时钟运行。F909 按键前一拍速度仍非零。F908 显示元素为 2，该拍末下一元素已回到 1。不能把下一元素用于碰撞。
- 在这五条路径，京的 −1 均选 200。源 200 与 205 的第一个控制器在 time=0 安装各自的 HitDef。两者为 S,NA、MAF、地面 High、Light，各自读取原攻击框、速度、优先级、定格及伤害。命中拍先执行京的动作槽，再执行 5001 的动作槽，然后按实际 Clsn1 / Clsn2 判断。接触把 5001 直接转为 5000，前态仍为 5001，时间为 0。下一拍执行新受击正文时才清掉旧局部速度。
- 旧支付后受方生命 904、气量 176，京气量 32。新接触当拍只写 touch，京定格余 8。下一拍先由京写气量，再由受方扣血和写气量，生命 881、受方气量 189、京气量 48。真实定格、震动、受击时钟及事件顺序由逐拍记录核对。
- 后一拳在距离 41 时仍能碰到受击姿态，横向重叠约 1.200928。Q225 的同距离站姿返回路径落空。两者复用同一几何测试，各取自己的受方 AIR。距离 5 的 205 和距离 25 的 200 也完成双席对照。

## 实现和存档

[采集工具](../../tools/Q219/native_wall.py) 从已授权的受方 ZIP 重新解析 AIR 5000、5005，检查所有权、SFF 对应图像、受击正文时钟和碰撞框。私有 `reaction.json` 仅由原包和已绑定的受方源产品生成，SHA-256 为 `5614782b63e7bb378ea5263fd79fff4af39ab4be4c10700e858894df1d9e3d88`。Core 校验摘要和所有者，关联远近两套原有程序。观察日志只用于测试比较。

[重叠起手](../../core/BattleCore/Combat/SourceActualNeutralProgram.RecoveryOverlap.cs) 仍要求静止可控的京、孤立 X、真实已付的对手受击和已证的贴墙来源。按旧 HitDef 推进受方，在实际动作槽结束前不替换它。到第一处活动框时，[共同碰撞与结算](../../core/BattleCore/Combat/SourceActualNeutralProgram.Mixed.cs) 使用本拍姿态。中断的旧收据保留最后一次有效动作后的完整时钟、速度与已付款位，不伪造终止。新收据用 `RehitFrom` 指向它。恢复时复算原始命中、动作槽数和接续关系，检查新收据紧邻旧收据且归属一致。正常回 0 的路径继续沿用 Q225 的返回时钟。

Ikemen 的 char.go 在未防御的 MoveType H 中接触会增加受击计数。该计数从连续中断关系复算。原生 F907 还同时显示旧火花第 18 拍和新火花第 1 拍。旧显示逻辑在这里拒绝第二次创建。现在只准入实测的最后一拍重叠，并对照历史收据校验两份寿命。旧入口不获得这项权限。新存档标识为 `Q227/C/InterruptReaction`，新字段在缺省时省略。

## 连续操作和拒绝

| 路径 | 物理 X | 选招距离 | 接触拍 | 原生双方恢复 |
| --- | --- | --- | --- | ---: |
| chain | 820、837、854、871 | 0、5、20、36 | 822、839、856、873 | 895 |
| mixed | 840、859、878 | 17、24、40 | 842、861、880 | 902 |
| outside | 820、837、854、871 | 17、20、36、52 | 822、839、856 | 879 |

`chain` 按顺序选 205、205、200、200。最后一次命中时受击计数为 4。连同前序 Helper 与普通技共六次接触，最终受方生命 835、气量 215，京气量 80。

`locked` 与 `unlock` 的第二次 X 分别在 903、904 拍，原生都没有新攻击转移。Core 继续拒绝发布这两次输入。`outside` 第四次按 X 合法，873 拍出现攻击框时没有接触。原生 878 拍受方回 0，879 拍京收招，受方生命 858、气量 202，京气量 64。Core 只接通到 872 拍，显式拒绝 873 拍，原存档恢复后也拒绝。下一缺口是无接触时保持上一受击反应，独立运行剩余活动框和收招，直到受方真正退出 5001。未扩大到异重、交叉换向、板边防御、KO 或换局。

## 对照与覆盖

- [原生差分](../../tools/Q219/native_wall.py) 的最终矩阵含 15 组物理输入，各交换左右席。两轮各 **30 场、28,200 拍**，归一化后 414,528 行逐行相同，SHA-256 为 `dca09d849d8ba3d285d61fb4302a6387bd0424731faf9718c2c2480fcdf1f941`。每轮板边 42 次推挤、64 次命中、2 次落空。34 次直接再命中里，20 次带非零速度并显示 AIR 5000，14 次速度为零并显示 AIR 5005。四条旧边界的两席记录与 Q225 同名观察逐行相同。
- [实际入口](../../tools/Q175/RouteCheck/WallCases.cs) 在每场先运行旧入口，核实首个新输入被拒绝，再从开场独立运行新入口。源产品种子 0 和 123 对应两份原生采集。每轮 **24 场、22,560 拍**完整对战，另计六个拒绝前缀共 5,360 拍，合计 **27,920 次**逐拍存档复算。完整路线累计 585,074 次共享随机抽取。计入前缀后有 64 笔板边命中及 60 笔前序 Helper 和普通技付款，共 124 次伤害写入。两次原生落空都在 Core 拒绝范围内，未计作 Core 落空通过。
- 两轮输出相同，SHA-256 为 `2ac39aeafa2ed1fbebc264f802d51573786b60c6eb82b67b2c44ae899dcd4ec1`。每轮 1,932 项预期拒绝，包括错位输入、未支付上一击、受击时钟或速度漂移、丢失或复制收据、错误前态、新击提前标为已付以及存档跨版本。替换受方几何产品为无效内容也在解析时拒绝。
- [独立编译的 9 项变异](../../tools/Q219/interrupt_mutants.py) 均在指定左席首个错误拍检出。分别为强制局部静止 F905、误用待机框 F907、漏跑 5001 最后一拍 F908、伪造回 0 F911、提前清速 F907、重开旧支付 F907、继承已付标志 F909、第三次命中重置计数 F856、定格中重复加气 F908。
- 初期不完整构建首次暴露 F907 并存火花拒绝。一次中间检查运行期间重建了同一输出目录，旧进程异常退出，该次未计入。最终两轮使用同一份稳定 Release Core 和检查器，独立跑完并比较。没有跑全仓测试，原有 `BattleSimulation.SourceObjects.cs` 第 152 行 CS8602 警告仍在。

## 历史门禁

本版 Release Core 搭配冻结检查器运行 Q175 至 Q225 共 29 组 **702 场、659,880 拍**，逐组与父版输出按字节比较，全数一致。加上本轮 24 场完整路径为 **726 场、682,440 拍**，不重复计入第二轮、拒绝前缀和同一路径的额外检查。冻结及当前两个检查器复跑 Q225 的摘要均为 `5f4ccb7f914f8cfd04344accb7c99c5e8af927ff6cbde1c9435f9f7fd6679bc6`。Q225 原 8 项变异的首次失败拍均不变。

其余 23 份历史输出逐字节一致，含默认 1,280 拍摘要 `6B70C53CBC6D6DFB7A58B8AE90119C11CD189B154DCFC1E7EAC4B42760323406`。Q8 的 82 项通过，树 `a7595340493dc4fcea52ae92be17837ee5c3fead`。独立复查 Q225 双轮原生记录也保留原摘要。

## 私有环境复跑

按 [Q225 准备说明](../integration-q225-k/README.md#私有环境复跑) 设置原包目录 A、固定引擎 E、私有产物目录 P、两套独立原生观察器及此前的源产品。从仓库根运行。新采集目录不得已存在。已有采集可去掉 `--source` 及其两个参数，仍会重新从原包解析受击框并逐字节核对产物。

```sh
set -eu
umask 077
export PYTHONPATH="$PWD/tools/MugenImporter" PYTHONDONTWRITEBYTECODE=1
export CreateHardLinksForCopyLocalIfPossible=true CreateHardLinksForCopyFilesToOutputDirectoryIfPossible=true
dotnet build tools/Q175/RouteCheck --artifacts-path "$P/build227" -c Release \
  -p:RunAnalyzers=false -p:NuGetAudit=false -p:DebugType=None -p:UseAppHost=false -p:ProduceReferenceAssembly=false
check="$P/build227/bin/RouteCheck/release/RouteCheck.dll"
python3 -B tools/Q219/native_wall.py --interrupt --engine "$E" --archives "$A" \
  --close "$P/close0.json" --session "$P/session0.json" --peer "$P/peer.json" \
  --prior "$P/native215-0" "$P/native215-123" --source "$P/native193-0" "$P/native193-123" \
  --out "$P/native227-0" --repeat "$P/native227-123"
set -- "$P/pair0.json" "$P/subject.json" "$P/peer.json" "$P/cast.json" "$P/fall0.json" "$P/session0.json"
set -- "$@" "$P/x0.json" "$P/recast0.json" "$P/close0.json" "$P/release0.json" "$P/launch0.json" "$P/route0.json" "$P/exit0.json"
for seed in 0 123
do
  dotnet "$check" "$@" "$P/low$seed.json" --interrupted-reaction "$P/retreat190-$seed.json" \
    "$P/air190-$seed.json" "$P/variant192-$seed.json" "$P/reply193-$seed.json" \
    "$P/intercept195-$seed.json" "$E/data/system.zss" "$P/native227-$seed" > "$P/q227-$seed.txt"
  tail -1 "$P/q227-$seed.txt"
done
cmp "$P/q227-0.txt" "$P/q227-123.txt"
sha256sum "$P/q227-0.txt"
python3 -B tools/Q219/interrupt_mutants.py "$@" "$P/low0.json" --interrupted-reaction \
  "$P/retreat190-0.json" "$P/air190-0.json" "$P/variant192-0.json" "$P/reply193-0.json" \
  "$P/intercept195-0.json" "$E/data/system.zss" "$P/native227-0"
dotnet "$check" "$@" "$P/low0.json" --recovering-overlap "$P/retreat190-0.json" \
  "$P/air190-0.json" "$P/variant192-0.json" "$P/reply193-0.json" "$P/intercept195-0.json" \
  "$E/data/system.zss" "$P/native225-0" > "$P/q225-on227.txt"
cmp "$P/q225-on227.txt" "$P/q225-0.txt"
Q8_IKEMEN="$E" python3 -B -m unittest discover -s tools/Q8
```

其它历史检查沿用 Q225 及其引用的私有输入。将本版 Release Core 配到冻结检查器的独立目录，合并同一命令的标准输出及错误流，再按原文件逐份比较。原生比较通过 `control_rows` 读取两套观察器从开场执行的记录。原生未进行读档。Core 用 `BattleSession.StepExact` 驱动物理输入，再用独立实例加载每拍执行前的 `BattleCheckpoint`，比较状态字节、事件、请求及有序结算写入。
