# Q231-K　京远拳完全落空后重新走近出拳

唯一父提交为 [Q229-K](../integration-q229-k/README.md) 的 `55924b29ded3c58312edc63b5aca543ff3434024`。新入口 [ParseAfterWhiffSession](../../core/BattleCore/Combat/SourceActualNeutralProgram.AfterWhiff.cs) 只用于京和古利查力度的混合首局。全部输入从实际开场开始。两席互换时对调物理左右。未写入位置、生命、气量或未来的命中状态。

**这次不要求先有普通技命中。** 空地首拳开始时，普通技接触账为空。原先的 Helper 在 F198 由 1000 气的指令发动，F248 接触，F249 扣 250 生命并给受方加 150 气。它保留在另一条历史中。板边另有一笔更早的普通技命中用于核验旧账。两条路线均由真正落空的 200 收招后重新行动。

## 空地双席

帧号从零起，位置按京朝向归一。以 fresh 为例，京从 F386 开始前进 50 拍，对方走近 61 拍并在 F493 停下。京在 F480 按前，F481 至 F492 按后，F493 按前，F494 松方向按 X。原生缓冲读到 x 和 Orochinagi，气量为 0，原 −1 按距离选择 200。

| 帧 | 京 | 古利查力度及结算 |
| ---: | --- | --- |
| 494 | 200 起手，前缘间距 39.469765 | 0，生命 950，气量 150 |
| 496–498 | AIR 200 第二元素的三拍攻击框均未接触 | 维持 0，没有目标、定格或接触写入 |
| 502 | 八拍结束，回到 0，Time 1 | 仍为 0 |
| 518 | 按前走一拍，从 96.669868 到 99.269867 | 170.139633，间距缩到 36.869766 |
| 519 | 松前按 X，20 先制动回 0，−1 只读 x，再选 200 | 继续待机时钟 |
| 521 | 首个活动拍实际重叠约 0.130234，写 touch，拍末定格余 8 | 前态 0，进入 5000，Time 0，尚未扣血 |
| 522 | 气量加 16 | 依次扣 23 生命、加 13 气。结果为 927 和 163 |
| 532 | 200 继续 | 5000 转 5001，位置 174.639633 |
| 535 | 收招回 0 | 5001，位置 184.479446 |
| 539–540 | 保持 0 | 191.964920 到 192.700638，显示 5005，速度归零 |
| 543 | 保持 0 | 5001 回到 0，Time 1，后续不再支付 |

F519 的制动前速度位型为 `400d70a4`。源程序在 −1 之前处理步行松键，进入 200 后速度为 0。碰撞检查用第二拳自己的 HitDef、攻击方当前显示元素与受方连续待机时钟。受方的初始碰撞时钟须计入第二拳的起手拍数。落空没有接触收据，也不增加受击数。

离墙能看到最后一小段滑行。初次独立验证在 F540 少算了这一段。检查原生 GetHitKnockedBack 与站立物理后，按滑行时间条件先乘 0.6，再位移，之后乘站立摩擦 0.85，绝对值小于 1 时清速。Core 复用已绑定的受击程序重算自由滑行。仅在实际触墙的路径检查攻击方回推。

## 判距和板边对照

[原生采集与源检查](../../tools/Q219/native_after_whiff.py) 从授权 ZIP、固定引擎数据和已有源产品核对触发条件、HitDef 位点、AIR、前宽、速度和滑行。按实际方向边沿与前进拍数驱动。下表为代表性输入，前缘间距保留浮点小数，出招按源整数距离，碰撞单独按框判断。

| 路线 | 首拳间距约值 | 再前进拍数 | 第二次 X | 第二拳间距约值 | 状态及结果 |
| --- | ---: | ---: | ---: | ---: | --- |
| fresh | 39.469765 | 1 | 519 | 36.869766 | 200 命中 |
| short | 44.869766 | 3 | 521 | 37.069771 | 200 落空，529 回 0 |
| long | 44.869766 | 4 | 522 | 34.469772 | 200 命中 |
| far | 39.469765 | 8 | 528 | 18.669777 | 200 命中 |
| close | 39.469765 | 9 | 529 | 16.069778 | 205 命中 |
| wall | 37.125000 | 1 | 830 | 34.525024 | 200 命中 |
| wall-wide | 42.125000 | 1 | 830 | 39.525024 | 200 落空，838 回 0 |
| wall-short | 42.125000 | 2 | 832 | 36.925049 | 200 命中 |
| wall-far | 37.125000 | 7 | 839 | 18.925171 | 200 命中 |
| wall-close | 37.125000 | 8 | 840 | 16.325195 | 205 命中 |

**42/43 属于 Q229 的 5001 受击框。** 本轮站姿在 42.125000 已经落空，未专测整数 43。站姿最接近的实际两侧为 36.925049 命中和 37.069771 落空。历史回放仍覆盖受击中的 42.921692 命中和 43.758728 落空。

板边的独立前史由 F494 的 205 命中、F590 对方下加 X、F602 起双方同向移动 176 和 175 拍形成。京松开 8 拍再退 14、16 或 17 拍。wall 在 F820 以 200 起手，F822 至 F824 三拍均落空，F828 收招。F829 走一步，F830 出拳，F832 接触，F833 只新增一次支付。京气量 32，受方生命 904、气量 176。受方由 599.937073 滑至 600，京由 531.412048 回推至 528.000916。F846 和 F854 分别恢复控制。

## 存档与拒绝边界

新增 `Q231/C/AfterWhiff`。能力默认关闭，旧存档不写入新增字段。新步行记录仅保存起步、按键两个时刻。旧选择保留原来的输入、所有者、起点和 AIR 时钟。读档续步重新检查落空判定、实体间隔、逐步 float32 位移和实际制动速度，再检查新接触来源、接收时钟与回推。正常接触和付款继续由混合会话负责。

- 只支持指定开场下的第一次远拳落空，或已证实的板边接近后首拳落空。双方静止并可控后，京在既有按键检查窗口内重新按前，连续 1 至 10 拍，松前同时按一次 X。对手保持中立。不允许这段新步行发生身体推挤。再次出拳后只验证无输入收招。
- early 在 F502 开始动作槽时仍处于攻击，原生该拍结束才回 0。F503 的 X 没有前进位移，仍落空。Core 在 F502 拒绝，未把该拍算作步行。
- command 在 F517 前进，F518 松前按 X。原生只读 x，F520 命中。Core 对 `~F,B,F,x` 的保守检查仍把 F492 的后方向算在窗口内，F518 停止发布。推迟一拍的 fresh 已通过。这是下一项命令缓冲缺口。
- 不扩大到任意追击、另一动作取消、交叉、异重、防御、KO 或换局。空地 700 拍、板边 940 拍、六次接触和两次 BB 的限制不变。正式名册、可见性、现代对战和联网参数不变，整包闭合 **0/5**。

## 原生与 Core 对照

固定 Ikemen GO `5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0`。沿用 Q193 两个独立构建，观察器 SHA-256 分别为 `8890c8385b0c91c38aa86094ae825661031f2792eb4e7d46f339109dc08ac0db` 和 `8bc78c438aa043c43710b561287339fe3c55323613f1aaabdaa76fa5f8d94994`。

- 每个构建重新运行 16 组输入，双席 32 场，各 30,080 拍。两轮每轮 441,130 行归一化观察相同，SHA-256 为 `1a3af32b0c401d4c35cfc11bc4b14471f631b55a953cd85dd7226b8848154e49`。另在两个新目录执行下方完整采集命令，重得相同结果。只按一对构建计数。
- 父版 Core 在 fresh 的 F518 以方向历史未证明为由拒绝，在 wall 的 F829 要求已有板边受击收据，两席一致。新检查器另逐场要求 Q229 入口仍拒绝这次前进。
- [RouteCheck](../../tools/Q175/RouteCheck/WallCases.cs) 用独立物理按键执行 BattleSession.StepExact。原生记录只供离线核对。每拍将执行前存档读入另一份 Core，复算并对比状态字节、请求、事件和有序接触写入。核对原生输入、双方状态、前态、Time、AIR 显示与下一元素、控制、浮点位置和速度、朝向、定格、变量、目标、受击时钟、气量、生命、音效请求及共享随机。未在原生引擎内读档。
- 每轮完整 28 场中空地和板边各 14 场，共 22,960 拍。另有四段拒绝前缀共 2,040 拍。逐拍恢复合计 25,000 次。完整场中的两次选招合计 24 次命中、32 次落空，全部首拳及四次再出拳落空。含前缀在内的 70 次支付由 32 次较早的 Helper、14 次板边路线开头的 205 和 24 次新命中组成。14 次身体推挤均发生在前面的板边接近阶段。
- 两轮输出逐字节一致，SHA-256 为 `195d2325dd22e71e98509161a049a25850ec1d3310bc090cdec9631ce2ecc3eb`。每轮 954 次预期拒绝，覆盖错误版本、能力、步行起点、伪造按键时刻、修改坐标最低位、漏按、双方同时出拳和步数上限。文件后缀 0 与 123 标识产品生成种子，原生及 Core 比赛随机种子同为 1。

[8 项独立变异](../../tools/Q219/after_whiff_mutants.py) 各自重新编译并检查首次错误拍。板边仍强求一笔已付命中在 F829 失败。丢掉本次 X 和读档多走一步在 F519 失败。强求整单位重叠在 F521 失败，放大待机受击框在 F523 失败。用按键时钟替代接触时钟和重复给气在 F522 失败，读取静止的受方位置在 F533 失败。

## 历史回归

Q229 的 24 场旧入口用冻结检查器和本版检查器分别执行，均与父版输出逐字节一致，SHA-256 为 `ef60697ce988394f46964859abc5390c3a686fec07477126b3b0f470361adb72`。Q229 留存的 332,088 行原生记录已双轮重验。Q8 通过 82 项，树 `a7595340493dc4fcea52ae92be17837ee5c3fead`。未运行全仓测试。Core 编译仍有已有的 `BattleSimulation.SourceObjects.cs` 第 152 行 CS8602 警告。

已逐份比对 Q175 至 Q229 的 31 组冻结检查结果。750 场、705,000 拍与父版逐字节一致。Q229 原有 8 项变异仍在原拍检出。另有 23 份历史产物逐字节一致，含默认 1,280 拍摘要 `6B70C53CBC6D6DFB7A58B8AE90119C11CD189B154DCFC1E7EAC4B42760323406`。合入本轮统计后为 **778 场、727,960 拍**，不重计第二轮、附加复跑和拒绝前缀。

## 私有环境复跑

按 [Q229 的准备说明](../integration-q229-k/README.md#私有环境复跑) 设置 A、E、P，沿用其源产品和 Q193 的两套原生构建。原生目录需为新路径。使用既有私有证据复核时去掉 `--source` 及其两个参数。

```sh
set -eu
umask 077
export PYTHONPATH="$PWD/tools/MugenImporter" PYTHONDONTWRITEBYTECODE=1
export CreateHardLinksForCopyLocalIfPossible=true CreateHardLinksForCopyFilesToOutputDirectoryIfPossible=true
dotnet build tools/Q175/RouteCheck --artifacts-path "$P/build231" -c Release \
  -p:RunAnalyzers=false -p:NuGetAudit=false -p:DebugType=None -p:UseAppHost=false -p:ProduceReferenceAssembly=false
check="$P/build231/bin/RouteCheck/release/RouteCheck.dll"
python3 -B tools/Q219/native_after_whiff.py --engine "$E" --archives "$A" \
  --close "$P/close0.json" --session "$P/session0.json" --peer "$P/peer.json" \
  --source "$P/native193-0" "$P/native193-123" \
  --out "$P/native231-0" --repeat "$P/native231-123"
set -- "$P/pair0.json" "$P/subject.json" "$P/peer.json" "$P/cast.json" "$P/fall0.json" "$P/session0.json"
set -- "$@" "$P/x0.json" "$P/recast0.json" "$P/close0.json" "$P/release0.json" "$P/launch0.json" "$P/route0.json" "$P/exit0.json"
for seed in 0 123
do
  dotnet "$check" "$@" "$P/low$seed.json" --after-whiff "$P/retreat190-$seed.json" \
    "$P/air190-$seed.json" "$P/variant192-$seed.json" "$P/reply193-$seed.json" \
    "$P/intercept195-$seed.json" "$E/data/system.zss" "$P/native231-$seed" > "$P/q231-$seed.txt"
  tail -1 "$P/q231-$seed.txt"
done
cmp "$P/q231-0.txt" "$P/q231-123.txt"
sha256sum "$P/q231-0.txt"
python3 -B tools/Q219/after_whiff_mutants.py "$@" "$P/low0.json" --after-whiff \
  "$P/retreat190-0.json" "$P/air190-0.json" "$P/variant192-0.json" "$P/reply193-0.json" \
  "$P/intercept195-0.json" "$E/data/system.zss" "$P/native231-0"
dotnet "$check" "$@" "$P/low0.json" --reaction-whiff "$P/retreat190-0.json" \
  "$P/air190-0.json" "$P/variant192-0.json" "$P/reply193-0.json" "$P/intercept195-0.json" \
  "$E/data/system.zss" "$P/native229-0" > "$P/q229-on231.txt"
cmp "$P/q229-on231.txt" "$P/q229-0.txt"
python3 -B tools/Q219/reaction_whiff_mutants.py "$@" "$P/low0.json" --reaction-whiff \
  "$P/retreat190-0.json" "$P/air190-0.json" "$P/variant192-0.json" "$P/reply193-0.json" \
  "$P/intercept195-0.json" "$E/data/system.zss" "$P/native229-0"
Q8_IKEMEN="$E" python3 -B -m unittest discover -s tools/Q8
```

其余历史命令沿用 Q229 及其引用的私有输入。在独立目录中为冻结检查器加载本版 Release Core，保持原参数和输出流，再逐份使用 cmp 核对父版留存结果。
