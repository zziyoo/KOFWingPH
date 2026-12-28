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
