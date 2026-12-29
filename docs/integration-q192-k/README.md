# Q192-K　后撤中的近远拳与落地走动

从 `54ce281cfd93b36a84ecdba8ca294d08e754642b` 单独派生。新入口 `SourceActualNeutralProgram.ParseClosePursuitSession` 只供隐藏的京与古利查力度首局混合会话使用，检查点标识为 `Q192/C/ClosePursuit`。旧入口仍拒绝超过五拍的追近。新入口允许最多十二拍，保留每场 940 拍、六次接触、两次 BB 上限。整包最终闭合 **0/5**，正式名册与可见性未动。

## 实际原生结果

用既有授权私有源包和固定 Ikemen GO `5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0` 做了两次独立构建和采集。每轮 30 场、28,200 拍，含六场边界对照。[观测器](../../tools/Q192/native_close_retreat.py) 在原版 −1 读取 P2BodyDist X 后记录当前可见状态、双方位置、朝向相对前宽与实际返回值，另取有效 HitDef。两轮测试程序的二进制不同，归一化后每轮 413,852 条观测逐行相等，SHA-256 为 `8d64164ccac7dfa27b1d70f310dc139d192747c0fde834f6b4b72bd466bfe36b`。

两席镜像物理方向。从开场接续既有 Helper、普通技与站防交手，592 拍挡下 400，615 结束防御记录。古利查力度自 616 前走若干拍，停下后按 X。京于 662 按后一次，665 再按后。除 limit、reach 持后十一拍外，第二次按后只持续一拍。下表距离是命令求值结果，拍号从零起。

| 路线 | 前走拍数 | X 拍 | 京在一席时的判距及结果 | 京在二席时的判距及结果 |
|---|---:|---:|---|---|
| order | 8 | 665 | 20 → 200 命中 | 16 → 201 命中 |
| limit | 9 | 665 | 18 → 201 命中 | 14 → 201 命中 |
| close、release、carry、resume | 10 | 665 | 15 → 201 命中 | 11 → 201 命中 |
| split | 10 | 667 | 21 → 200 命中 | 15 → 201 落空 |
| reach | 11 | 667 | 18 → 201 命中 | 12 → 201 命中 |
| delay | 12 | 668 | 21 → 200 命中 | 15 → 201 落空 |
| outside | 10 | 672 | 50 → 200 落空 | 44 → 200 落空 |
| ground | 10 | 681 | 102 → 200 落空 | 96 → 200 落空 |
| landed | 10 | 683 | 104 → 200 落空 | 108 → 200 落空 |

- 24 场中 201 选中 15 次，13 次命中、2 次落空。200 选中 9 次，3 次命中、6 次落空。两条持后路线共四次命中，均无格挡。
- order 中京先动时已切入空中 105，前宽 12。对手先动时可见的是 actionPrepare 刚准备的地面 20，前宽 16。split 和 delay 中京已经在 105，先后手读取的是不同的位移进度。按固定引擎 `src/char.go` 第 9374 行起的旧版本规则截断距离。故同样的相对输入换席可能改变选招和接触结果。
- 105 的 AIR 首元素两拍后才施加速度。完整后撤在 683 进地面 106，687 回 0。ground 的首个攻击框正好赶上 106，landed 中一席的 −1 看到 106，二席仍看到 105。两组均未相交。实测没有 106 命中，若判定框实际重叠仍拒绝地面后继。105/106 均无防御控制权。
- 第十三拍追近在 628 出现首次推挤，仍拒绝。另两组控制分别在 683 和 684 按京的 X。前者仍经 5030 到 5040，后者在 5040 首次恢复控制时由 `system.zss` 第 30–31 行重新执行 −1，进入未链接的 600。宿主对这两种 X 都明确拒绝。

## 源与宿主

[产品生成](../../tools/Q192/close_product.py) 复用 Q40 的三种站姿普通技产品，核对远拳与原 peer 相等，核对近拳身份和同一空中受击契约。授权范围只增加本路线的 201。两个 Python 哈希种子生成同一产品 `863eba4dc5714a7304f7f80b0617d859160cf1e98afc70bd972d5f0d7eb9d4c5`。沿用 Q190 的后撤和空中受击产品。

[绑定](../../core/BattleCore/Combat/SourceActualNeutralProgram.ClosePursuit.cs) 先根据当时可见的根选择执行库，再由 [动作调度](../../core/BattleCore/Combat/SourceActualNeutralProgram.Pursuit.cs) 执行原 −3、−2、−1 和正状态正文。−1 第 1564 行的距离条件为小于等于 18，后续第 1575 行选择远拳。检查实际 ChangeState 来源行。201 的 HitDef 与返回分别在 1143 和 1164 行，AIR 时长为 2、4、3。200 对应 1101 和 1125 行，AIR 时长为 2、5、3。

201 省略了 hitflag 和 air.type。固定引擎 `src/char.go` 第 747、967 行给出默认位与继承关系。两招原生生效的 hitflag、guardflag、air_type、air_hittime 分别是 23、7、1、5。火花相对偏移分别为 201 的 (−5, −80) 和 200 的 (0, −73)。实际碰撞依照出框时各自 AIR 与受方框、位置、朝向及高度计算。命中进入 5020，下一拍单次支付 30 点伤害、攻方 21 气、受方 18 气。攻方剩余冻结 9 拍，受方震动 10 拍。近拳比远拳早一拍收招，攻击者回 0 和受方解除目标关系的时刻分别验证。

close 的四种恢复输入共用 667 命中、678 进 5030、684 进 5040、703 进自有 52。公共 5040 的 HitOver 恢复 Ctrl，继续原空中速度与重力。京在 706 的 52 动作后重新取得地面控制。close 不按前，release 在 684–706 持前，两者 707 回 0。carry 在 684–709 持前，resume 在 706–709 持前，二者 707 在准备阶段直接进入 20，前态 52，旧动画 47 由行走正文切至 20。空中按前未改水平速度。四种测试都在 725 再前走，京在 790 出拳、792 命中，古利查力度在 850 出拳、852 命中。所有 24 场末双方均可控，追击命中时生命与气量为京 940/75、古利查力度 904/226，落空时分别为 970/57、904/205。

delay 中有一次自然推挤后两前沿经单精度运算恰好相等，中心距比前宽和低两个浮点间隔。仅带新追击记录、两前沿精确相等且误差在两个间隔内的根对，沿用原推挤后的精度范围。未调整现代对战或板边规则。

## 验证

Q190 旧入口在 24 个新场次均于 621 拍拒绝第六步前走。新入口两轮各完成 24 场、22,560 拍及 22,560 次独立恢复。每轮全场共 112 次伤害支付、24 次防御、141 次推挤、40 次缺图请求、594,508 次共享随机抽取、6,240 次双方命令采样检查、3,020 次双后时钟检查以及 6,177 次预期拒绝。两轮完整输出逐字节相同，SHA-256 为 `e491e4b16ea7769b5c0ffa7e64a3d43a97693db91992bbebb1011dd1519f4cdf`。

[RouteCheck](../../tools/Q175/RouteCheck/Program.cs) 从物理输入驱动 BattleSession，原生数据只供比较。逐拍对照状态、前态、时间、AIR 游标、Ctrl、伤害与双方气量、位置和速度位模式、随机数、命令、防御资格、触碰和付款顺序、声音与特效。每次将步进前的检查点读入另一实例，复算后比较检查点字节、事件、请求及写入，原生引擎仅独立重跑。负例包括错误来源、跨版本配对、伪造距离与采样姿态、篡改 AIR 接触及支付、提前输入、错误走动交接和第七次接触。

仍保留一次追击、单次恢复前方向区间和已有地面再操作的限制。未覆盖任意空中操作、自由变向、600 正文、106 命中、击杀、换局或第三角色。原包缺失的 7000 资源请求继续如实记录。私有原包、生成产品、原始轨迹、素材及二进制未提交。

## 私有环境复跑

在仓库根执行，依照 [Q190 的复跑说明](../integration-q190-k/README.md#私有环境复跑) 准备工具、私有原包目录 A、干净引擎 E、仓库外私有目录 P 与旧产品。下列步骤沿用 Q190 的两组 retreat、air、历史原生目录和旧输出。新建目录和新产品名应尚不存在。

```sh
set -eu
umask 077
export PYTHONPATH="$PWD/tools/MugenImporter" PYTHONDONTWRITEBYTECODE=1
set -- "$P/pair0.json" "$P/subject.json" "$P/peer.json" "$P/cast.json" "$P/fall0.json" "$P/session0.json"
set -- "$@" "$P/x0.json" "$P/recast0.json" "$P/close0.json" "$P/release0.json" "$P/launch0.json" "$P/route0.json"
dotnet build tools/Q175/RouteCheck -c Release -p:NuGetAudit=false -p:RunAnalyzers=false
check=tools/Q175/RouteCheck/bin/Release/net8.0/RouteCheck.dll
python3 tools/Q192/native_close_retreat.py --archives "$A" --engine "$E" --out "$P/native192-0"
python3 tools/Q192/native_close_retreat.py --archives "$A" --engine "$E" --out "$P/native192-123" \
  --repeat "$P/native192-0"
for seed in 0 123
do
  export PYTHONHASHSEED="$seed"
  python3 tools/Q40/product.py --archives "$A" --engine "$E" --sessionNearSet --out "$P/normal192-$seed.json"
  python3 tools/Q192/close_product.py --engine "$E" --peer "$P/peer.json" \
    --normal "$P/normal192-$seed.json" --air "$P/air190-$seed.json" --out "$P/variant192-$seed.json"
  dotnet "$check" "$@" "$P/exit0.json" "$P/low0.json" --close-pursuit "$P/retreat190-$seed.json" \
    "$P/air190-$seed.json" "$P/variant192-$seed.json" "$E/data/system.zss" "$P/native192-$seed" > "$P/q192-$seed.txt"
  tail -1 "$P/q192-$seed.txt"
done
cmp "$P/normal192-0.json" "$P/normal192-123.json"
cmp "$P/variant192-0.json" "$P/variant192-123.json"
cmp "$P/q192-0.txt" "$P/q192-123.txt"
sha256sum "$P/q192-0.txt" "$P/variant192-0.json"
dotnet "$check" "$@" "$P/exit0.json" "$P/low0.json" --retreat-contact "$P/retreat190-0.json" \
  "$P/air190-0.json" "$E/data/system.zss" "$P/native190-0" > "$P/q190-on192.txt"
cmp "$P/q190-on192.txt" "$P/q190-0.txt"
dotnet "$check" "$@" "$P/exit0.json" "$P/low0.json" --neutral-retreat "$P/retreat190-0.json" "$E/data/system.zss" "$P/native187-0" > "$P/q187-on192.txt"
dotnet "$check" "$@" "$P/exit0.json" "$P/low0.json" --guard-motion "$P/retreat190-0.json" "$E/data/system.zss" "$P/native186-0" > "$P/q186-on192.txt"
dotnet "$check" "$@" "$P/exit0.json" "$P/low0.json" --guard-walk "$P/retreat190-0.json" "$E/data/system.zss" "$P/native185-0" > "$P/q185-on192.txt"
dotnet "$check" "$@" "$P/exit0.json" "$P/low0.json" --guard-retake "$E/data/system.zss" "$P/native184-0" > "$P/q184-on192.txt"
dotnet "$check" "$@" "$P/exit0.json" "$P/low0.json" --guard-start "$E/data/system.zss" "$P/native183-0" > "$P/q183-on192.txt"
dotnet "$check" "$@" "$P/exit0.json" "$P/low0.json" --contact-release "$E/data/system.zss" "$P/native181-0" > "$P/q181-on192.txt"
dotnet "$check" "$@" "$P/exit0.json" "$P/low0.json" --standing "$E/data/system.zss" "$P/native180-0" > "$P/q180-on192.txt"
dotnet "$check" "$@" "$P/exit0.json" "$P/low0.json" --reversal "$E/data/system.zss" "$P/native179-0" > "$P/q179-on192.txt"
dotnet "$check" "$@" "$P/exit0.json" "$P/low0.json" --edges "$P/native178-0" > "$P/q178-on192.txt"
dotnet "$check" "$@" "$P/exit0.json" "$P/low0.json" "$P/native177-0" > "$P/q177-on192.txt"
dotnet "$check" "$@" "$P/exit0.json" "$P/native176-0" > "$P/q176-on192.txt"
dotnet "$check" "$@" "$P/native175-0" > "$P/q175-on192.txt"
for version in 187 186 185 184 183 181 180 179 178 177 176 175
do
  cmp "$P/q$version-on192.txt" "$P/q$version-0.txt"
done
Q8_IKEMEN="$E" python3 -B -m unittest discover -s tools/Q8
```

## 历史门禁

用同一 Release Core 对照私有冻结原生记录重跑 [Q190](../integration-q190-k/README.md#历史门禁) 的全部 276 场，再加 Q190 本身 18 场，共 294 场、276,360 拍。下表各项均含逐拍检查点恢复与摘要比对。

| 入口 | 场数 | 拍数 | 输出 SHA-256 |
|---|---:|---:|---|
| Q190 | 18 | 16,920 | `f92e91fa5a27cb387f4d7c61eb3d5274d2353f1cffec5039078f6140ee8cc58a` |
| Q187 | 20 | 18,800 | `09929501fc8dc8867e932ee31d9f5af0b94a70f01ddbf2658d699f1ca2ae29cc` |
| Q186 | 22 | 20,680 | `29723592ebe177109743feace173f0972edb72c80305fdba24f5ed4787ee3c4e` |
| Q185 | 28 | 26,320 | `32c28f8b468c834cdbd40295fe4bdc870f8f53085e4a07b079653e163c8ac0ea` |
| Q184 | 26 | 24,440 | `c37aa37cdfb42ca5f91b8deb098486de02bbe275d37f0723f2f5631ed60f7ae8` |
| Q183 | 28 | 26,320 | `dafd6ff7a9b06e2bce95592d5170da3582bb91119beef0457922cbcc70ee3fc4` |
| Q181 | 26 | 24,440 | `d4f54971a7af7e70c5ac24e38682b5caeb8d82cdf08553196a2f6018faa5656b` |
| Q180 | 30 | 28,200 | `80570b4732110c1927bc8b7e88c5a7ef2ee514942c9f3f9b06a88c6cf39da87d` |
| Q179 | 18 | 16,920 | `a7ad981981edbb6e5a2e75e7757032658758b4b35390eceafcc6f661504e9b22` |
| Q178 | 30 | 28,200 | `3bbe4ff6604717f6d5c805db7ea4ade238d664a994fff3214c4d863d9a21bdc1` |
| Q177 | 16 | 15,040 | `2afac8029373ee18307b2b9a015617d3f70deb592fd0246077ede61a27fc6775` |
| Q176 | 14 | 13,160 | `25cd3b9711ae466d95fc2419fef12220220231068d86a639adcac59b86c2c94f` |
| Q175 | 18 | 16,920 | `437808a72c2d3631504ab35844536e9fd15781980e90a3403eae1077d129d411` |

另有 23 份历史输出逐字节一致，覆盖 Q174、Q173、Q172、Q171、Q170、Q169、Q168、Q138、Q137、Q133、Q129、Q127、Q124（Terry 样本 0）、Q63、Q57 和八份兼容摘要。复跑命令见 [Q174](../integration-q174-k/README.md#私有环境复跑) 与 [Q173](../integration-q173-k/README.md#私有环境复跑)。Q174 的 3,040 拍输出 SHA-256 为 `1093e248768d07b623e0aa88fcc72cdf5d13fc85d5856d965c97812ec523a10f`，默认 1,280 拍摘要为 `6B70C53CBC6D6DFB7A58B8AE90119C11CD189B154DCFC1E7EAC4B42760323406`。Q8 通过 82 项。未运行全仓套件。Core 构建保留原有 `BattleSimulation.SourceObjects.cs` 第 152 行 CS8602 警告。
