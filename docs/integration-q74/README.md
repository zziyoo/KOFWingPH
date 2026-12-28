# Q74 · 异主连续地面对局

云端独立候选，起点为 [Q69](../integration-q69/README.md) 的 `779e48cceb0cbc38b456333b73ea92a6569377b2`。假零和古利查力度各自的开场、全局、待机、走动、近远轻拳、防御、受击与恢复现在能在同一个 BattleSimulation 中连续运行。未改名册、默认导入、main 或正式包。完整依赖闭合、整包最终链接仍是 **0/5**。

## 从原包复验

使用 Python 3.12、.NET 8、私有授权 ZIP 目录 ARCHIVES、固定 Ikemen GO 源码树 IKEMEN（`5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0`）。PRIVATE_OUT 为仓库外尚不存在的私有目录。以下命令不运行图形界面，也不引入录制的状态、位置或按键。

```sh
umask 077
export PYTHONPATH="$PWD/tools/MugenImporter"
PYTHONHASHSEED=0 python3 tools/Q69/owned_battle.py --archives "$ARCHIVES" --engine "$IKEMEN" --out "$PRIVATE_OUT"
python3 tools/Q40/product.py --archives "$ARCHIVES" --engine "$IKEMEN" --out "$PRIVATE_OUT/peer.json" --session200
python3 tools/Q69/mixed_battle.py --archives "$ARCHIVES" --engine "$IKEMEN" --out "$PRIVATE_OUT/mixed.json"
PYTHONHASHSEED=0 python3 tools/Q74/round_session.py --archives "$ARCHIVES" --engine "$IKEMEN" --out "$PRIVATE_OUT/session.json"
PYTHONHASHSEED=123 python3 tools/Q74/round_session.py --archives "$ARCHIVES" --engine "$IKEMEN" --out "$PRIVATE_OUT/repeat.json"
cmp "$PRIVATE_OUT/session.json" "$PRIVATE_OUT/repeat.json"
python3 tools/Q74/check_duel.py --archives "$ARCHIVES" --engine "$IKEMEN"
dotnet run -c Release --project tools/Q74/SessionCheck -- "$PRIVATE_OUT"
```

两次 session 生成的 SHA-256 均为 `d10bafe30ec0e62efb607848a42fdc7aab702fcb1d1a94752d151f9419db2cbc`。原五份产品仍用 Q69 摘要。会话另外绑定真实 CMD、近身来源、两套独立的防御状态、伤害常量、HitDef、AIR 和资源。Q49 的 201 和 Q63 的 200 共用同一份 −3、−2、−1 和 0，载入时逐项核对。39 个 AIR 的几何检查共 61,566 次，13,776 次相交，另有 32 个结构拒绝和 8 个摘要漂移。几何枚举与实际对局分开统计。

## 实际运行入口

`SourceActualNeutralProgram.ParseRoundSession(battle,root,motion,mixed,peer,session)` 接收六份字节数组。用 `BattleSimulation.ForMixedOwnedBattle(program,ownedSeat,new StageDefinition(-600,600,0,0))` 构造宿主，ownedSeat 是假零的席位。调用 `CreateOwnedBattleStart(x0,x1,seed)`，逐拍只传 `FrameInput`。原有 Q69 入口没有新增的人控权限。

* 第 0 拍两根自 5900 起步。按对手身份选择 193 和 192，连续运行有序的 −3、−2、−1 及正状态。第 204 拍允许人控。保留开场音量、Helper 8000 当拍排队及显示请求。原始 DEF、状态和资源属于各自角色。
* 物理左右按当前朝向转换。走动释放后双方均可发出 x 边沿。近远选择由各自 −1 的原始触发式和 ChangeState 目标决定。假零 205 与 200 共用 AIR 200，古利查力度 201 与 200 各用本身 AIR。每次进入产生独立 HitDef，碰撞直接读取当前 AIR Clsn1/Clsn2，按 binary32 边界含等号判定。
* 双方在命中次拍结算，假零伤害 56、攻受能量 62/20，古利查力度伤害 30、攻受能量 21/18。防御不扣血，攻受能量分别 62/20 与 10/9。受击方执行 5000、5001 和 0。再次命中 5001 时先保留当拍剩余速度，再执行 5000 的清零。古利查力度的 10 拍攻击停顿含碰撞当拍，接收方独立计算震动和滑退。
* 先后退再进入 120 与在已进入防御距离后才按后有不同顺序。后者先抑制 20，再在本态执行后、位移之前进入 120。按原姿态和显示帧进入 150/151 或 152/153。古利查力度可以从站防切到蹲姿滑退。其 131 低姿会让假零该拳落空，不计为格挡。退出防御后经相应收招回到人控。
* 快照 `Q74/C/MixedGroundSession` 绑定双方库、席位、朝向、输入、共享随机流、有效攻击时钟、防御和受击来源、停顿与支付。每步复算同时比较旧状态不变、结果快照字节和事件。双根摘要用于检查损坏。特设负例重新计算公开摘要后，仍应拒绝伪造的 Control 或 MoveContact。

## 实测结果

* Core 共 24 个 5900 开局，另从已恢复的控制点分出 28 路。双席与左右初位独立排列。7,728 步逐步恢复，80 次起手中近身 8、远身 72，普通命中 32、防住 28（蹲防 12）、低姿躲过 8、距离落空 8、取消 12。214 个拒绝。古利查力度测试中心距 95/96 的命中与落空，假零为 112/112.25。
* 四场连续对局均从中心距 45 开始，无重置、无搬动角色。假零 205 → 200 → 200，古利查力度走近后 200 → 200，接着双方走近交替站防、蹲防和站防。八次接触后生命为假零 1440、古利查力度 1032，能量 302/142，双方回到可控 0。第九次接触明确拒绝。
* [原生无界面对照与命令](../../tools/Q74/native/README.md) 使用固定引擎的真实加载、编译、命令缓冲、动作队列、碰撞与结算。含默认额外公共脚本和不含额外脚本两种配置，各 16 组、4,434 拍，包含双席 467 拍连续对局。每种配置与 Core 核对 95,916 个字段，差异为 0。原生与 Core 各自用实时距离决定步数，观测只在 Step 之后用于比对。没有启动完整客户端、渲染或混音。原包仍有加载警告，包括 AIR 7000 缺精灵 7000,11。

## 边界及回归

基础入口仅接受首轮 600 拍内、中心距至少 34、无角落推挤和非致死的已核验输入。没有解决跳跃、自由蹲防的所有退出、受击期间任意输入、连续双击方向、同时攻击优先级、超必杀、KO 和完整画面音频。未证明所有命令组合或整包可玩。

| 角色 | 本分支有证据的范围 | 尚未闭合 |
|---|---|---|
| 假零 | 本地 common、真实异主开场、近远、连续攻击、防御及受击恢复 | 其余动作、对象与完整资源 |
| 古利查力度 | 公共 common、真实异主开场、近远、连续攻击、防御及受击恢复 | 其余动作、对象与完整资源 |
| 京 | Q63 异主旧路线 | 未加入本首轮对局 |
| 特瑞 | 保留 Q69 的两种 Q65 摘要准入 | 未加入本首轮对局 |
| 卢卡尔 | 保留既有隐藏能力 | 根端独立候选的全局和动态 Helper 未合入 |

同一工作树复跑 [Q69](../integration-q69/README.md) 两组 5,248 / 4,428 步，分别拒绝 30 / 27 例，编译拒绝 12 / 9 例。[Q66](../integration-q66/README.md) 4,192 步、72 个拒绝，[Q63](../integration-q63/README.md) 5,880 步、64 次命中、80 个拒绝。Q8 用 `Q8_IKEMEN="$IKEMEN" python3 -B -m unittest discover -s tools/Q8` 通过 82/82。保留原有 CS8602 警告。未复跑历史 O2 324,755 帧七文件、全量 Core / Python 基线、Windows 或 Godot，既有缺项与失败状态不变。

## 可选的同局换边

在 `d1d6097e47cece24479506c4160bddb8ead2ee3d` 的六产品入口上增加一份独立的前滚产品。沿用上面的 PRIVATE_OUT、ARCHIVES、IKEMEN 和 PYTHONPATH。原生复验还要准备 [无界面构建环境](../../tools/Q74/native/README.md)、干净的同版本 CLEAN_IKEMEN 和仓库外的新目录 PRIVATE_NATIVE。

```sh
PYTHONHASHSEED=0 python3 tools/Q74/peer_roll.py --archives "$ARCHIVES" --engine "$IKEMEN" --out "$PRIVATE_OUT/roll.json"
PYTHONHASHSEED=123 python3 tools/Q74/peer_roll.py --archives "$ARCHIVES" --engine "$IKEMEN" --out "$PRIVATE_OUT/roll-repeat.json"
cmp "$PRIVATE_OUT/roll.json" "$PRIVATE_OUT/roll-repeat.json"
dotnet run -c Release --project tools/Q74/CrossingCheck -- "$PRIVATE_OUT"

python3 tools/Q74/native/check.py --roll --engine "$CLEAN_IKEMEN" --archives "$ARCHIVES" --out "$PRIVATE_NATIVE"
for mode in full noextra; do
  dotnet run -c Release --project tools/Q74/NativeCompare -- "$PRIVATE_OUT" "$PRIVATE_NATIVE/$mode"
  dotnet run -c Release --project tools/Q74/CrossingCheck -- "$PRIVATE_OUT" "$PRIVATE_NATIVE/turn/$mode"
  dotnet run -c Release --project tools/Q74/NativeCompare -- "$PRIVATE_OUT" "$PRIVATE_NATIVE/combined/$mode" --cross
done
```

* 两个种子的 roll SHA-256 均为 `977bc78c43c462af07d9b1089de077a82e796c4d21e1df0eb7ca69aef451e1e0`。调用 `ParseCrossingSession(battle,root,motion,mixed,peer,session,roll)`，宿主和输入 API 不变。快照标识 `Q74/C/MixedGroundCrossing`，禁止与六产品入口互读。共享会话校验两方归属、原始 −1 目标、AIR 5、前滚起点和推挤权限。恢复时只复核当前动作的局部时钟和位移，不向实时队列重复发出事件。
* 双方均可控且静止、中心距 34 至 59 时，古利查力度同拍按 LightKick 和 LightPunch，或单独给出源逻辑键 SourceZ。真实 CMD 先匹配组合、恢复和单键名字，按原 −1 顺序选到 850。执行七个控制器及 AIR 850。前 24 拍请求免疫并关闭推挤，第二元素每拍 PosAdd 5.5，共 17 次。第三元素的第一拍 VelAdd 1，按源摩擦和速度阈值归零。总位移 94.5。保留声音、残影和调色参数请求。未渲染。
* 各自恢复控制后才有资格自动转身，随后的按键按新朝向解释。转身读取双方各自的 AIR 5。恢复命令前保留转身动画。前滚与转身阶段只接受空输入，限定两方静止起步，不模拟滚动中对打、角落挤压或自由转身取消。
* Core 独立测试 12 场，中心距 34、49、59，双席与两种初始朝向。每场第一次前滚后由假零反向命中，古利查力度重新走近出拳，假零按新方向站防。第二次用源逻辑 z 滚回，古利查力度再主动命中。5,232 步全部恢复，24 次穿身，192 拍转身动画，24 次声音和残影，576 拍免疫与推挤关闭，24 次命中、12 次格挡、301 个拒绝。第二次滚回只做了 Core 验证。
* 原生联合长局从 5900 起，t209 同拍按轻脚、轻拳，t224 穿过对方 0.5。旧版距离转整数后为 0，t225 朝向未变，t226 假零才转身，t242 古利查力度转身。t249 假零起近拳，随后走完双向取消、双方受击恢复、站防和蹲防。t506 双方均可控，五次命中、三次防御、三次取消，生命与能量同前述八接触对局。两席共 1,014 次快照复算。

每种原生配置的统计如下。两种配置各用独立的原生运行记录。数字不涵盖完整命令缓冲、随机流、所有变量、提示音或全部显示请求的逐字段原生对照。Core 回滚另比状态字节与事件。

| 原生无界面与 Core | 局数 | 拍数 | 核对字段 | 差异 |
|---|---:|---:|---:|---:|
| 基础对局与边界 | 16 | 4,434 | 95,916 | 0 |
| 换边、实际显示元素及反向命中 | 2 | 582 | 12,884 | 0 |
| 同局换边、双向取消、防御与恢复 | 2 | 1,014 | 26,364 | 0 |
| 每个配置合计 | 20 | 6,030 | 135,164 | 0 |

前滚额外绑定同一 DEF 的 850、CMD、SFF、SND 和转身资源。两名角色均增加了已覆盖动作范围。此项不改变前述整包矩阵。
