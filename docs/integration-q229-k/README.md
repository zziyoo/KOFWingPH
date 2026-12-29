# Q229-K　板边追击落空时保留已有地面受击

唯一父提交为 [Q227-K](../integration-q227-k/README.md) 的 `628119b38c1a801f3dcdf254451448d3e1f8b31b`。新增 [ParseReactionWhiffSession](../../core/BattleCore/Combat/SourceActualNeutralProgram.ReactionWhiff.cs)，只接通已经绑定到京和古利查力度的混合首局。复用既有 200、205、5001 的程序、所有者、AIR、尺寸和结算。仍限 940 拍、六次接触和两次 BB。正式名册、角色可见性、现代对战与联网配置不变。整包闭合 **0/5**。

## 第四拳落空

物理输入从双方开场开始。沿用之前的 Helper、普通技、F590 下加 X 和起身，F602 起京前进 176 拍，古利查力度后退 175 拍。京松键 8 拍后退 6 拍。F820、837、854、871 各按一拍 X。原生按整数前缘距离 17、20、36、52 依次选 205、200、200、200。双席镜像使用相反的物理方向。没有输入坐标、资源、下一拍状态或随机结果。

- F822、839、856 写接触。F823、840、857 每次依次给京加 16 气、受方扣 23 生命、受方加 13 气。最后一笔支付后京气量 64，受方生命 858、气量 202。
- 第四拳起手时按京朝向归一化的位置为 513.334716796875 和 600。扣除双方前宽后实际间距 52.665283203125。F871 由 −1 选中远拳。原 200 的 HitDef 在 time=0 安装，AIR 三个元素各 2、3、3 拍，只有第二元素有攻击框。
- 双方动作执行后以当拍显示的 AIR 做几何测试。三拍活动框全落空。F878 才解除目标并保存上一击的正常返回收据。受击计数始终为 3，京的新拳 MoveHit 为 0。没有第四次 touch、定格或支付。

| 帧 | 京状态 / 显示元素 | 受方状态 / 显示 AIR / 元素 | 受方局部速度约值 | 旧 Hit 余量 |
| ---: | --- | --- | ---: | ---: |
| 871 | 200 / 1 | 5001 / 5000 / 2 | −1.996674 | 5 |
| 872 | 200 / 1 | 5001 / 5000 / 2 | −1.697173 | 4 |
| 873 | 200 / 2 | 5001 / 5000 / 2 | −1.442597 | 3 |
| 874 | 200 / 2 | 5001 / 5000 / 2 | −1.226208 | 2 |
| 875 | 200 / 2 | 5001 / 5005 / 1 | 0 | 1 |
| 876 | 200 / 3 | 5001 / 5005 / 1 | 0 | 0 |
| 877 | 200 / 3 | 5001 / 5005 / 1 | 0 | −1 |
| 878 | 200 / 3 | 0 / 0 / 1 | 0 | 已退役 |
| 879 | 0 / 1 | 0 / 0 / 1 | 0 | 已退役 |

F874 的受方本拍仍显示 5000 第 2 元素，下一元素已为 1。F877 拍末 Hit 降至 −1，5001 在下一次动作槽开始才满足返回条件。京自己的 AIR 在 F878 执行完第八拍，F879 才回到 0。

## 近边界对照

[采集](../../tools/Q219/native_wall.py) 只改变双方移动长度和 X 按键时机。下表列最后一次 X，距离为前缘浮点间距。所有拍号从零起。接触时的归属与原生出招选择由 RANGE、CHOICE、实际指令读取消耗、动作顺序及碰撞共同检查。

| 输入组 | 第几拳 | X | 间距约值 | 首个活动拍结果 | 受方回 0 | 京回 0 |
| --- | ---: | --- | ---: | --- | --- | --- |
| outside | 4 | 871 | 52.665283 | 落空 | 878 | 879 |
| four-hit、four-end | 4 | 871、875 | 40.862854 | 873、877 命中 | 895、899 | 887、891 |
| edge-hit、end-hit | 3 | 854、858 | 42.921692 | 856、860 命中 | 878、882 | 870、874 |
| edge-miss、end-miss | 3 | 854、858 | 43.758728 | 落空 | 861 | 862、866 |
| phase0 至 phase4 | 4 | 871 至 875 | 43.362854 | 落空 | 878 | 879 至 883 |

第三拳的两组对照只有京前进 176 与 175 拍的区别，实际横向重叠从 0.078308 变成分离 0.758728。第四拳在同一前进长度下只多退一拍，重叠 2.137146 变成分离 0.362854。原生选招与是否接触分别检验。第五种起手相位在 F877 首次判空，最后两拍活动框还要与受方回 0 后的待机框重新比较。

## 状态与恢复

[并存动作](../../core/BattleCore/Combat/SourceActualNeutralProgram.RecoveryOverlap.cs) 仍要求静止可控的京、独立 X、旧命中已付和受方已抵墙。原受击按其 HitDef 所有者推进，下一拳用重新判距选中的程序。每个活动拍由共同碰撞逻辑检查。首个活动拍确实命中才进入 Q227 的中断链。若落空，保留活动中的旧受击和新拳的独立 HitDef，直到受方按源时钟返回。返回拍先归档，再走常规碰撞，之后继续京自己的收招。运行时没有采样表或指定拍号分支。

[选择历史检查](../../core/BattleCore/Combat/SourceActualNeutralProgram.Reselect.cs) 在读档续步时用上一击的实际所有者和原受击时钟，重算已经经过的起手和活动窗口，检查是否遗漏接触。已经返回的剩余部分按真实待机起点检查。新增存档版本 `Q229/C/ReactionWhiff`，能力位默认不序列化。Q227 旧入口仍拒绝首个活动拍未命中的路径。

边界仍排除近拳在此阶段落空、首次落空后才接触、受方未恢复而京先收招、活动中追加指令、其他体重、交叉、板边防御、KO 和换局。完整四拳用尽此路径的站立按键预算，落空也占一次选招。未准入任意第五拳。

## 验证

固定 Ikemen GO `5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0`。复用 Q193 的两套独立构建，各自重新执行 12 组输入、双席 24 场。两个观察器 SHA-256 为 `8890c8385b0c91c38aa86094ae825661031f2792eb4e7d46f339109dc08ac0db` 和 `8bc78c438aa043c43710b561287339fe3c55323613f1aaabdaa76fa5f8d94994`。

- 两轮原生归一化记录各 332,088 行，逐行一致，SHA-256 为 `2d13d270dfddbcfbaa775fe8232027fe9e405ded5c97d338aae769cca4eb9cc5`。其中 outside 的两席也分别与 Q227 留存记录一致。重新从受方授权包提取并比对的私有几何产品摘要为 `5614782b63e7bb378ea5263fd79fff4af39ab4be4c10700e858894df1d9e3d88`。原生未进行读档。
- 先用父版原检查器复现 outside 两席 F873 的明确拒绝。新检查器在同样物理输入下复查父接口，16 场在首个活动拍拒绝落空，8 场如实发布命中。新入口两轮均为 **24 场、22,560 拍、22,560 次恢复**。每轮板边连击 72 次接触、16 次落空、44 次身体推挤，包含开场 Helper 和前序普通技共 120 次伤害写入。共享随机 581,376 次。Core 输出逐字节一致，SHA-256 为 `ef60697ce988394f46964859abc5390c3a686fec07477126b3b0f470361adb72`。
- [RouteCheck](../../tools/Q175/RouteCheck/WallCases.cs) 用物理输入驱动 BattleSession.StepExact，另一个实例从该拍开始前的 BattleCheckpoint 加载后执行，比较状态字节、请求、事件和有序写入。逐拍核对原生输入、状态、前态、时间、显示与下一元素、控制、朝向、位置和速度位型、定格、受击时钟、目标、气量、生命、火花、声音及共享随机。每轮 2,714 次预期拒绝，包含丢失 HitDef、破坏上一击支付或时钟、重复收据、抢按 X 和错版存档。
- 初版新检查把开场的普通技收据也计入了板边连击，在 F873 报错。修正后以第一记板边 X 为起点，逐一比较此段已归档和仍活跃的接触拍，开场收据依旧由完整会话校验。

[8 项独立编译变异](../../tools/Q219/reaction_whiff_mutants.py) 都在指定的首次错误拍检出。把受击框扩大 1 单位在 F856 失败。未接触就归档、重开旧支付、重复加气和提前清速均在 F873 失败。首拍落空后撤掉 HitDef、存档少算一拍均在 F874 失败，延迟显示 5005 在 F875 失败。

## 历史回归

冻结检查器加载本版 Release Core，Q175 至 Q227 共 30 组、726 场、682,440 拍输出与父版逐字节一致。加入本轮 24 场为 **750 场、705,000 拍**，不重复计第二轮、拒绝前缀和附加对照。Q227 父版、冻结检查器搭配本版 Core、本版检查器运行旧入口的 SHA-256 均为 `2ac39aeafa2ed1fbebc264f802d51573786b60c6eb82b67b2c44ae899dcd4ec1`。Q227 原生留存记录重新校验通过，原 9 项变异仍在相同拍检出。

其余 23 份产物均与父版逐字节一致，含默认 1,280 拍摘要 `6B70C53CBC6D6DFB7A58B8AE90119C11CD189B154DCFC1E7EAC4B42760323406`。Q8 通过 82 项，树 `a7595340493dc4fcea52ae92be17837ee5c3fead`。未跑全仓测试。原有 `BattleSimulation.SourceObjects.cs` 第 152 行 CS8602 警告仍在。

## 私有环境复跑

按 [Q227 的准备说明](../integration-q227-k/README.md#私有环境复跑) 设置 A、E、P，沿用其源产品和 Q193 的两套原生构建。原生目录需为新路径。使用既有私有证据复核时去掉 `--source` 及其两个参数。

```sh
set -eu
umask 077
export PYTHONPATH="$PWD/tools/MugenImporter" PYTHONDONTWRITEBYTECODE=1
export CreateHardLinksForCopyLocalIfPossible=true CreateHardLinksForCopyFilesToOutputDirectoryIfPossible=true
dotnet build tools/Q175/RouteCheck --artifacts-path "$P/build229" -c Release \
  -p:RunAnalyzers=false -p:NuGetAudit=false -p:DebugType=None -p:UseAppHost=false -p:ProduceReferenceAssembly=false
check="$P/build229/bin/RouteCheck/release/RouteCheck.dll"
python3 -B tools/Q219/native_wall.py --reaction-whiff --engine "$E" --archives "$A" \
  --close "$P/close0.json" --session "$P/session0.json" --peer "$P/peer.json" \
  --prior "$P/native215-0" "$P/native215-123" --source "$P/native193-0" "$P/native193-123" \
  --out "$P/native229-0" --repeat "$P/native229-123"
set -- "$P/pair0.json" "$P/subject.json" "$P/peer.json" "$P/cast.json" "$P/fall0.json" "$P/session0.json"
set -- "$@" "$P/x0.json" "$P/recast0.json" "$P/close0.json" "$P/release0.json" "$P/launch0.json" "$P/route0.json" "$P/exit0.json"
for seed in 0 123
do
  dotnet "$check" "$@" "$P/low$seed.json" --reaction-whiff "$P/retreat190-$seed.json" \
    "$P/air190-$seed.json" "$P/variant192-$seed.json" "$P/reply193-$seed.json" \
    "$P/intercept195-$seed.json" "$E/data/system.zss" "$P/native229-$seed" > "$P/q229-$seed.txt"
  tail -1 "$P/q229-$seed.txt"
done
cmp "$P/q229-0.txt" "$P/q229-123.txt"
sha256sum "$P/q229-0.txt"
python3 -B tools/Q219/reaction_whiff_mutants.py "$@" "$P/low0.json" --reaction-whiff \
  "$P/retreat190-0.json" "$P/air190-0.json" "$P/variant192-0.json" "$P/reply193-0.json" \
  "$P/intercept195-0.json" "$E/data/system.zss" "$P/native229-0"
dotnet "$check" "$@" "$P/low0.json" --interrupted-reaction "$P/retreat190-0.json" \
  "$P/air190-0.json" "$P/variant192-0.json" "$P/reply193-0.json" "$P/intercept195-0.json" \
  "$E/data/system.zss" "$P/native227-0" > "$P/q227-on229.txt"
cmp "$P/q227-on229.txt" "$P/q227-0.txt"
python3 -B tools/Q219/interrupt_mutants.py "$@" "$P/low0.json" --interrupted-reaction \
  "$P/retreat190-0.json" "$P/air190-0.json" "$P/variant192-0.json" "$P/reply193-0.json" \
  "$P/intercept195-0.json" "$E/data/system.zss" "$P/native227-0"
Q8_IKEMEN="$E" python3 -B -m unittest discover -s tools/Q8
```

其余历史命令沿用 Q227 及其引用的私有输入。在独立目录中为冻结检查器加载本版 Release Core，保持原参数和输出流，再逐份使用 cmp 核对父版留存结果。
