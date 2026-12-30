# Q239-K　首次远拳落空后，完整重输但气量不足

唯一父提交是 [Q237-K](../integration-q237-k/README.md) 的 `aff97d05aba1287f3e4a05a9ccb9908bdefc6175`。新增隐藏入口 [ParseWhiffFallbackSession](../../core/BattleCore/Combat/SourceActualNeutralProgram.WhiffFallback.cs)，供京与古利查力度的真实混合首局使用。开局只接收 1000 或 1999 气。正式角色、名册、可见性和现代对战均未改变。五包完整链接仍为 **0/5**。

## 真实指令与结算

帧号从 0 开始。两席各自按朝向换算物理左右键。表中以第二次按 X 在 F518 的样本为例。宿主依赖已发生的输入、恢复时钟、双方源运动和攻击框。它没有读取原生日志。

| 阶段 | 两席原生及 Core 的结果 |
| --- | --- |
| F198 至 F385 | 第一组指令支付 1000，余 0 或 999。F246 生成 Helper 58，F248 命中，F249 付款，F298 销毁。受方恢复时生命 950、气量 150。 |
| F386 至 F493 | 京前进 50 或 51 拍，对方从 F432 前进 61 拍。京在 F480 中立，F481 至 F492 按后，F493 前。较早的前方向已过期。 |
| F494 至 F502 | 松前按 X，仅有 x。原版 −1 选 200，进入拍执行 HitDef 位点 18。AIR 第二元素 F496 至 F498 均落空，F502 回 0，没有新结算。 |
| F515 至 F518 | 前、后、前、X 各一拍。x 和 Orochinagi 都进入缓冲。−1 先在 490、511 两次读取超杀命令，气量不足，再在 1090、1101 读取 x。按原始身体距离选 200，未分配 59。 |
| 京走 50 拍 | 两次选招的身体距离依次为 42、39。第二拳仍落空，F526 回 0。受方仍是 950 生命、150 气，京仍为 0 或 999 气。 |
| 京走 51 拍 | 两次距离依次为 39、36。F520 双方 AIR 重叠，受方进入 5000，伤害待付。F521 按顺序给攻击方 16 气、受方扣 23 生命、加 13 气。京余 16 或 1015 气，受方生命 927、气量 163。F531 进入 5001，京 F534 回 0，受方 F542 回 0。 |

重输起点还覆盖首次收招后第 12、14 拍，第二次 X 对应 F517、519，接触、支付和恢复相应平移。运动长度只限制允许的输入范围。判距和是否重叠仍由实际位移、朝向与 AIR 推导。宿主保留首次指令、首次 200 的激活和退役、恢复后的步行起点及方向边沿。原始释放窗口和双前时钟复核后才把两个命令交给 −1。选中 200 后沿用原来的普通攻击与受击账本，保留 58 的已付记录。存档从恢复起点按两名角色各自的站立制动和步速复核位置及碰撞起点。新增 `Q239/C/WhiffFallback` 区分旧 `Q170/C/Retry`，旧存档不写入新增的空字段。

## 对照与拒绝

- 旧 ParseRetrySession 在两席都于 F481 报 `Unsettled source command prefix.`。新入口逐拍检查物理输入、缓冲与读取顺序、控制器选择、动作和显示时钟、位置速度、共享随机、接触及支付顺序。每场只有 58，绑定 21 次，销毁一次。
- 错拍 X、错向、错误开局气量、偷改余气或已付标记、移除首次空挥、伪造步行起点、旧存档标签和伪造新对象均须拒绝。篡改状态时重算双方摘要，再由实际 Step 校验。种子 1 另含两个旧入口拒绝。
- 保留 Q237 对照。开局 2000、F480 中立，F518 余 1000 气，原版发动超杀，59 在 F568 命中、F569 付款。开局 2000、F480 按前，F494 已发动，F518 不可再起手，F544 接触、F545 付款。后一条只计入原生对照。
- 受方前进提前到 F431 也能使第二拳命中，当前入口拒绝多出的那一拍。**下一条实际缺口**是京前进 52 拍的 1999 气路线。F496 首拳已命中，F497 余气从 999 增至 1015，F518 选 2000 并扣至 15，59 在 F568 接触。新入口在 F437 拒绝额外前进，不把首拳命中的路线并入空挥。
- 本入口只验证 F0 至 F699，第二拳后只接受中立，拒绝 F700。未扩展打防、自由追击、板边、KO 或换局。其他入口的 940 拍、六接触、两次 BB 边界保持原状。

## 证据

固定 Ikemen GO `5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0`。使用 Q237 的四个已固定观察器，每个实际对局种子有两份独立构建。每份 16 路 × 两席 × 940 拍，复用其中三路的原始采集，新增 104 场。含复用共 128 场采样、120,320 拍。按种子逐行归一化比较两个构建，去重后 64 场，其中 48 场对应新入口，16 场用于原生边界对照。

| 种子 | 归一化行数 | 原生 SHA-256 |
| --- | ---: | --- |
| 1 | 439,660 | `fbfd20eab7e65f192dfdb08ef50715ba6ea928a8073956632b88c939bb96a2a8` |
| 123 | 439,662 | `6b5fc132e3c1167a909eea2e32b5cf13b252575a14be446ce4211ee8b3b596e4` |

[SessionCheck](../../tools/Q138/SessionCheck/WhiffFallback.cs) 的物理键由独立的 C# 输入函数生成。每种子 24 场，每场 700 拍。合计 33,600 次 `BattleSession.StepExact`，每拍从步前存档重算一次，对比状态字节、事件和请求。48 次首次 Helper 付款与 24 次第二拳付款合计 72 次。另 24 场第二拳落空。存档恢复只在 Core 验证，原生采用独立启动。

| 种子 | 共享随机调用 | 拒绝检查 | 顺序追加全部步后存档的 SHA-256 |
| --- | ---: | ---: | --- |
| 1 | 437,312 | 1,170 | `915ED82EE795ADAECA7B80E00DE0A256CE50F6B4C521B6C531112D1DC72F8328` |
| 123 | 437,600 | 1,168 | `07237AF38F644D79584BD71F800553D0EB9A2FA46E2A551ACB959E4D84FC048D` |

## 历史回归

Q237 两个种子共 12 场、11,040 拍，输出逐字节匹配。种子 1 与 123 的输出文件 SHA-256 分别为 `b95ee1b0615571a4cac8e3005ba572036ec6b2ddc5d4ade4778f02cfda0392fa` 与 `af0da6103cdf49758298a8546aed3733f37c156313c8fb0f539680867a5863c4`。默认 1,280 拍、Q133、Q137、旧版受击存档摘要、Q169、Q170 及 Q170 存档摘要七份输出均逐字节匹配。默认摘要为 `6B70C53CBC6D6DFB7A58B8AE90119C11CD189B154DCFC1E7EAC4B42760323406`。

Q235、Q233、Q231 的 8,400、15,400、22,960 拍完整路线和 6,146 拍拒绝前缀均复跑，三份输出逐字节匹配。Q8 的 82 项通过，树保持 `a7595340493dc4fcea52ae92be17837ee5c3fead`。Release 构建成功，保留既有 BattleSimulation.SourceObjects.cs 第 152 行 CS8602 警告。未重跑全部 23 份旧产物、Q175 至 Q229 全部样本、旧源码变异套件或全仓测试。

## 私有环境复跑

沿用 [Q237](../integration-q237-k/README.md#私有环境复跑) 和 [Q235](../integration-q235-k/README.md#私有环境复跑) 的私有输入、路径别名、原生构建和运行库。P 为仓库外的私有目录，A 为授权 ZIP 目录，E 为固定引擎目录。需要保留 Q237 的四个固定观察器、各自的原始采样、角色和引擎文件，以及 Q235 的两个 reaction.json。采集器核对二进制和公共规则摘要，重新检查授权源中的 −1 顺序。首次运行使用新的采集目录，已有同批证据时去掉 `--capture`。两个种子的原始日志不能相互替换。

```sh
set -eu
umask 077
export PYTHONPATH="$PWD/tools/MugenImporter" PYTHONDONTWRITEBYTECODE=1
export CreateHardLinksForCopyLocalIfPossible=true CreateHardLinksForCopyFilesToOutputDirectoryIfPossible=true
N="$P/q239"
python3 -B tools/Q219/native_whiff_fallback.py --engine "$E" --archives "$A" \
  --close "$P/close0.json" --session "$P/session0.json" --peer "$P/peer.json" \
  --prior "$P/q237" --reaction "$P/native235-0" "$P/native235-123" --out "$N" --capture
dotnet build tools/Q138/SessionCheck --artifacts-path "$P/build239" -c Release \
  -p:RunAnalyzers=false -p:NuGetAudit=false -p:DebugType=None -p:UseAppHost=false -p:ProduceReferenceAssembly=false
check="$P/build239/bin/SessionCheck/release/SessionCheck.dll"
set -- "$P/pair0.json" "$P/subject.json" "$P/peer.json" "$P/cast.json" "$P/fall0.json" "$P/session0.json"
for opts in "one-a 1" "native-b 123"
do
  dir=${opts% *}
  seed=${opts#* }
  dotnet "$check" "$@" "$N/$dir" --whiff-fallback "$P/x0.json" "$P/recast0.json" "$P/q237/push.json" "$seed"
  dotnet "$check" "$@" "$P/q237/$dir" --whiff-recast "$P/x0.json" "$P/recast0.json" "$P/q237/push.json" "$seed"
done
Q8_IKEMEN="$E" python3 -B -m unittest discover -s tools/Q8
```

其他回归按各阶段报告的原参数在独立检查器目录加载本次 Release Core，逐个用 `cmp` 对比父提交保存的输出。只将脚本、Core 与脱敏说明纳入 Git。
