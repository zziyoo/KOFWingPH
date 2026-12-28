# Q92 · 双方站蹲普通技与连续实战

父提交为 [Q86](../integration-q86/README.md) 的 `90fae9c448bf682f0e10f498c1f9c3a4fd8fafea`。入口保持隐藏。授权原包、私有产品、日志和编译输出均留在仓库外。默认导入、正式名册及五包整包结果不变，完整依赖闭合与最终链接仍为 **0/5**。

## 实际新增的 14 个攻击状态

按来源和状态号计数，假零 8 个，古利查力度 6 个。表内距离是开拍时的世界坐标间距。区间分界来自站定、对手空按时的原生对照。仅列已实测的边界，不推断墙边或运动中的通用范围。伤害为普通站立受方实际扣血。停顿列为命中拍结束后的攻击方剩余拍，已经扣除原生当拍消耗。

| 来源 | 物理输入 | 状态 | 无防守选招或命中边界 | 扣血 | 余停 | 命中 / 防住 / 落空 |
| --- | --- | ---: | --- | ---: | ---: | --- |
| 假零 | 轻脚 A | 225 | 56 近 | 56 | 0 | 6 / 4 / 0 |
| 假零 | 轻脚 A | 220 | 57 远，135 中，136 空 | 56 | 0 | 8 / 0 / 2 |
| 假零 | 重拳 Y | 215 | 50 近 | 125 | 43 | 4 / 4 / 0 |
| 假零 | 重拳 Y | 210 | 51 远，79 中，80 空 | 125 | 43 | 6 / 0 / 4 |
| 假零 | 重脚 B | 235 | 60 近，61 转未接通的 230 | 118 | 10 | 6 / 4 / 0 |
| 假零 | 下 + 轻拳 X | 400 | 95 中，96 空 | 56 | 10 | 8 / 2 / 4 |
| 假零 | 下 + 轻脚 A | 420 | 95 中，96 空 | 49 | 10 | 8 / 2 / 4 |
| 假零 | 下 + 重拳 Y | 410 | 81 中，82 空 | 125 | 43 | 6 / 4 / 4 |
| 古利查力度 | 轻脚 A | 230 | 40 近招未接，52 远，140 中，141 空 | 35 | 9 | 8 / 4 / 2 |
| 古利查力度 | 重拳 Y | 211 | 51 近，52 转未接通的 210 | 70 | 11 | 6 / 6 / 0 |
| 古利查力度 | 重脚 B | 241 | 51 近，52 转未接通的 240 | 70 | 11 | 9 / 3 / 0 |
| 古利查力度 | 下 + 轻拳 X | 400 | 99 中，100 空 | 25 | 9 | 6 / 4 / 4 |
| 古利查力度 | 下 + 轻脚 A | 430 | 103 中，104 空 | 30 | 11 | 8 / 2 / 4 |
| 古利查力度 | 下 + 重拳 Y | 410 | 126 中，127 空 | 65 | 11 | 8 / 4 / 2 |

两份 CMD 各有 12 个地面普通技入口。除表内 14 个外，4 个站轻拳已由旧路径处理，其余 6 个继续拒绝。原包控制器正文共 84 项，实际执行只有到达且触发的项目。按下从 0 经 10 进入 11，松开经 12 回 0。按键测试先进入稳定蹲姿再按一拍按钮。假零 400 的 StateType 是 S，420 使用 AIR 400 且 StateType 是 C。CtrlSet 提前交还控制时，宿主先执行姿态切换，能抢在最后一个正文控制器之前转移。

## 入口和结算

- 调用 `SourceActualNeutralProgram.ParseGroundNormalSession`。在原 14 个参数后依次传入 commands、normals、crouch 的原始字节，再使用 `BattleSimulation.ForMixedOwnedBattle`、`CreateOwnedBattleStart` 和物理 `FrameInput`。两个席位都从真实 5900 启动。实测使用 `new StageDefinition(-160,160,0,0)`、种子 1。席位参数标识假零所在席。
- 本次绑定编译后的 CMD 行号、原始触发树、动作来源、AIR 和 HitDef。选招由原 -3/-2/-1 调度，距离取当前执行顺序下的实时位置。古利查力度在间距 50 按 Y/B 时，若假零在第 0 席同拍先后退，选招会转入远技并明确拒绝。互换席位可进入近技。
- 单一 HitDef 按真实碰撞框、守方姿态和 guardflag 结算。接触后的下一次各自主动作分别支付能量、扣血。普通命中执行受方 5000、5001 及站立返回正文。格挡执行 150/151 或 152/153，允许控制权恢复后直接后退或松下起身。保留无限末帧的原动画时间。
- `Q92/C/MixedGroundNormals` 另存产品身份、按钮边沿、实际姿态及逐次接触记录。重算从记录的来源和 HitDef 核对扣血、双方能量、攻击停顿和受击时钟。没有提高 Q86 的回合、接触总数、随机或舞台界限。

## 双席对照和回放

固定 Ikemen GO `5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0` 的 Go 包内探针执行原生输入、状态、碰撞与结算，详见[原生复现说明](../../tools/Q92/native/README.md)。Core 只读取物理输入方案与开局参数。原生观测只用于断言，未回灌招式、坐标、随机数、碰撞或生命值。

独立出招矩阵含 194 场，每场 320 拍。带声音观察器与无观察器各跑 full、noextra 两套，共 248,320 拍。移除观察字段后四套完全一致。下表列出 Core 对 full 有观察器构建的支持场次。24 个拒绝样例仍用相同原生输入，要求在实际选中目标的 CMD 行失败。

| 假零席位 | 实测通过 | 命中 | 防住 | 落空 | 未接通 | 核对项 | 存档复算步 | 篡改与输入负例 | 声音请求 |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| 0 | 83 | 48 | 20 | 15 | 14 | 1,764,726 | 14,647 | 66 | 417 |
| 1 | 87 | 49 | 23 | 15 | 10 | 1,849,777 | 15,091 | 66 | 438 |

- 170 场共对照 **54,400 拍**，97 场命中、43 场防成、30 场落空。命中中有 9 场站防被打穿。26 个间距、两个席位分别共享第 0 至 208 拍的确定性开局。共逐拍写出、读取、独立重算 **29,738 步**，含拒绝样例的开局。每个后继快照逐字节核对，事件按顺序核对。复算步与原生观测拍分列。
- 对照包含输入、双方状态与前态、时钟、朝向、姿态、AIR 动作、控制权、坐标和速度、激活与命中事件、攻击和受击停顿、双方生命与能量、随机推进、计量 Helper 与火花寿命。855 个声音请求的来源、组、样本、通道一致。Core 未承载完整声库和音量，这里不声明音频播放一致。
- 独立连续对局 `--series` 从间距 40 开始，t209 假零 A → 225，t281 古利查力度 A → 230，t353 和 t425 分别开始持下，8 拍后各按 X 和 A。前两次分别于 t212、285 命中，后两次选中 400、430 并落空。无走近、生命重置或分段恢复。每席 497 拍及同数快照复算，33,134 项对照，各 1,064 次随机推进。双方回到可控 0，假零生命 1465、能量 83，古利查力度生命 1144、能量 44。

## 未闭合入口

- 假零远 B 230 要求专属受方状态 231。古利查力度近 A 231、远 Y 210、远 B 240 需要处理额外 HitDef 或宽度变化。上述 4 个状态对应 24 场定点拒绝。两人的蹲 B 430、440 也不在已接通的单次地面结算范围内。未把这些动作改派给站轻拳。
- 真实取消对照 `--cancel` 使用间距 70。古利查力度 t209 按 A，t213 命中。t219 至 222 分别输入下、下前、前、A。两席原生均在 t222 识别 hado_a，t223 在无控制、MoveContact 为 1 时从 230 进入 1010，t224 首次接触后双方进入 1012 与 1013，t314 假零再扣 95 并进入 5100，t394 双方恢复。这条原生分支未触发 7050 Explod。
- Core 在两席各验证并复算 t0 至 219 共 220 拍、14,571 项，t220 的下前同时被实时与恢复入口拒绝，输入前快照不变。要接通此取消还需要命令缓冲、1010 有序攻击与转移、异主受方正文、目标绑定、扣血和倒地恢复。**未开放特殊技。**
- 当前支持静止单按钮边沿、稳定蹲姿出招和所测防御输入。为隔离尚未实现的方向组合，新按钮入口在前 20 拍含水平输入时拒绝。此限制属于 Core 的接入范围。多段技、扫倒、出招中自由方向、同时攻击、墙边推挤及以新增攻击致死均无完整证明。假零与古利查力度的整包资源仍未闭合。古利查力度的 7000、7005 火花各缺一张末帧精灵，保留原生 AIR 寿命。未替换素材，未验证实际声画。
- 京维持 Q63 异主会话边界。特瑞维持两种既有摘要。卢卡尔沿用父提交，未合入独立候选。这三名角色未进入本比赛入口。

## 旧门禁

使用冻结 Q86 私有日志复算两个席位，覆盖双方满血获胜、KO、胜利动作、淡出、第二局 5900 和控制恢复。Q86 原入口的回归摘要与冻结输出逐字节一致。将同一套输入交给 Q92 新入口后，所有比赛和复算计数仍然一致，每个检查程序各多拒绝三个变更的产品。

| 校验程序 | 逻辑拍及快照复算 | Q86 拒绝 | Q92 拒绝 |
| --- | ---: | ---: | ---: |
| ContactCheck，假零 600 在 70、75 命中，在 76 落空，落地后取胜 | 16,612 | 179 | 182 |
| ReverseCheck，古利查力度满血两局取胜 | 11,588 | 73 | 76 |

这些比赛沿用原出招方案。新增普通技和受方恢复的证据来自上文的单次矩阵和连续对局。两者不合计为使用新技取胜的完整比赛。

## 私有复跑

使用 Linux、.NET 8、Python 3.12 和上述固定引擎。依照 [Q86](../integration-q86/README.md) 及其上游文档准备原 14 个产品与原生 contacts、reverse 目录。所有路径在仓库外。每个编译输出和每组新原生日志均使用新路径。

```sh
export PYTHONPATH="$PWD/tools/MugenImporter"
for item in commands normals crouch
do
  for seed in 13 123
  do
    PYTHONHASHSEED=$seed python3 tools/Q92/"$item".py --archives "$ARCHIVES" \
      --engine "$CLEAN_IKEMEN" --out "$PRIVATE_OUT/$item-$seed.json"
  done
  cmp "$PRIVATE_OUT/$item-13.json" "$PRIVATE_OUT/$item-123.json"
  cp "$PRIVATE_OUT/$item-13.json" "$PRIVATE_OUT/$item.json"
done
for probe in check series cancel
do
  python3 tools/Q92/native/"$probe".py --engine "$CLEAN_IKEMEN" --archives "$ARCHIVES" \
    --out "$PRIVATE_NATIVE/q92-$probe"
done
python3 tools/Q92/native/check.py --engine "$CLEAN_IKEMEN" --archives "$ARCHIVES" \
  --out "$PRIVATE_NATIVE/q92-plain" --plain

dotnet build -c Release tools/Q92/NormalCheck
for mode in --seat0 --seat1
do
  dotnet run --no-build -c Release --project tools/Q92/NormalCheck -- \
    "$PRIVATE_OUT" "$PRIVATE_NATIVE/q92-check/full" "$mode"
done
for probe in series cancel
do
  dotnet run --no-build -c Release --project tools/Q92/NormalCheck -- \
    "$PRIVATE_OUT" "$PRIVATE_NATIVE/q92-$probe/full" --"$probe"
done
dotnet run -c Release --project tools/Q86/ContactCheck -- "$PRIVATE_OUT" "$PRIVATE_NATIVE/contacts" --peer-victory
dotnet run -c Release --project tools/Q86/ReverseCheck -- "$PRIVATE_OUT" "$PRIVATE_NATIVE/reverse"
dotnet run -c Release --project tools/Q86/ContactCheck -- "$PRIVATE_OUT" "$PRIVATE_NATIVE/contacts" --ground-normals
dotnet run -c Release --project tools/Q86/ReverseCheck -- "$PRIVATE_OUT" "$PRIVATE_NATIVE/reverse" --ground-normals
Q8_IKEMEN="$CLEAN_IKEMEN" python3 -m unittest discover -s tools/Q8
```

| 私有产品 | SHA-256，两种哈希种子逐字节相同 |
| --- | --- |
| commands | `c4d234dcf5fb1db7b381ab73d35c27bcbc3e6aed8a5ef57887e763f69fe877df` |
| normals | `0e96fc4ac9b730f6c6b04b4d9a5fddd7d11a202c356c98781b5d874b489756e2` |
| crouch | `c9ede99137a577c72cb0956e2ac3502b191582df6637e73ff446ac49fd6290fb` |

原生 series 的 full、noextra 双席各 994 拍，逐拍摘要为 `0cbb4af3372865c5a713e272f19266f1cb34fe543c270ab08994b141de312d0b`。cancel 两种配置双席各 840 拍，摘要为 `cfcca5aebc7bd589824b59518888cc4ea7dec98695178eb3c0d845e5ea5ee5bf`。单独校验旧日志可用对应脚本的 `--verify --out`，无声音观察器的检查需同时传 `--plain`。

Q8 的 82 项 Python 测试全部通过。Q69 同主与异主入口分别通过 5,248 和 4,428 个复算步骤，拒绝 30 和 27 个负例。

本次未重跑 O2 的 324,755 帧七文件或全量 Core 与 Python 套件，原有基线失败与缺件仍保留。Core 编译仍报告 `BattleSimulation.SourceObjects.cs` 第 152 行的已有 CS8602 警告。没有运行 Windows 或 Godot 客户端。
