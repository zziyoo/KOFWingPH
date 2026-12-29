# 打康、Hurt6 与受身联合门禁

## 基线与范围

本次从 `origin/main` 的 `2899adfc` 建立独立分支。候选 `origin/codex/guard-counter-airtech` 为 `7130432f`，共同祖先为 `eefc11b4`。按提交看，`git cherry -v` 的六项均为 `+`。按文件和运行路径核对，main 上的 `60f80854` 已选择性集成相关功能，`5f6c61c1` 还单独核对了新增事件字段。

| 候选 | main 上的实际情况 |
| --- | --- |
| `b58a781b`、`7fbd3410` | 已有命中阶段、可选伤害／硬直／定格／击飞、HUD 和格挡框。保留 main 的原生脚本、对象限制、格挡与打防规则。 |
| `73d1012f` | 受身入口和定点初速算法已在。main 把默认抬升从候选的 20 改为 0，保留了原有的空防配置。只有显式填写受击方的 `movement.automaticAirTechRise` 才改变轨迹。 |
| `96f1ab5e`、`d6ac5cce`、`7130432f` | 已有 Godot 探针、截图与轨迹证据。main 使用本地检查点代替候选的外部分支回滚依赖，用 Q5 双轨迹工具替代候选的名册回放改动。未移植候选的旧执行说明或默认抬升。 |

本次唯一的生产改动在 [CounterHitRules.cs](../../core/BattleCore/Combat/CounterHitRules.cs)。特瑞 ABC 发动动作本身无攻击，闪光后仍会进入可受击的 Active。基线会把这段动画当成攻击。近 5A 在 F14 命中时，测试内加 7 点伤害会使旧脚本结算的 46 变成 53，还会错误触发其他加成。Mode 2 的 236A 在 F37 命中时会把 84 算成 91，定格从 13 增到 16。修复后两者均无打康。旧 `CounterAge`、HitDef 和生成时锁存、伤害倍率、快照格式、角色资产均未改动。

## 实际门禁

生产和门禁代码为 `e020ae85`。BattleCore Release 按 [Q6 六批过滤条件](../../tools/Q6/run.ps1) 跑完，共 **7,155 项通过，0 失败，0 跳过**。legacy、shared、e、c、f、f55 分别为 4,826、753、518、79、921、58 项。按 TRX 中的完整用例名、参数、结果和出现次数核对，保留历史清单 7,107 项，新增 48 项。另跑的 168 项专项与 48 项角色门禁均已包含在总数中。

独立工作树起初缺少旧特瑞生成数据、原生程序路径和 R19F 测试素材。补齐本机 O2 历史夹具、原程序环境和 `5bc102c3` 的两份测试素材后，重跑受影响的整批。未提交本机导入缓存。Godot 的 Debug 探针实际运行，关闭验收开关后另建 ExportRelease，编译通过。仍有原有的可空引用和 xUnit 分析警告。

[测试公共入口](../../tests/BattleCore.Tests/PlayableDuelGate.cs) 从名册确认可选状态，再由正式加载器读取特瑞默认、Mode 2、RB2。可选字段只在内存副本修改。48 个新增用例共 84 段、4,848 个 60 Hz 步进。每步用连续 `BattleSession` 对照前一帧序列化后读回的新 `BattleSimulation`，比较输入、帧号、完整检查点字节、事件顺序和阶段、锚点、接触和目标记录。

| 门禁 | 验证内容 |
| --- | --- |
| [近战 20 项](../../tests/BattleCore.Tests/MeleeCounterGateTests.cs) | 双席及两个朝向。双方 5A 互中，单侧加成，定格取最大值，实扣、气和连段各算一次。原配置 RB2 与 Mode 2 双 KO。迟到输入在打康 KO 和打防间双向修正，从预测分支的最后一致帧重演。空中打康击飞替代自动受身。 |
| [道具 12 项](../../tests/BattleCore.Tests/ProjectileCounterGateTests.cs) | 236A 的出生锁存与实时判定交叉，起手、末有效、首收招、6A 两段间隙、打防、MAX 和可选击飞。仅冻结受击方。另有四段将实际在飞的波与实战近拳快照对齐，构造同帧双接触。近拳先中断，波独立结算，合计两击且仅一次打康。此项为组合边界。 |
| [受身 16 项](../../tests/BattleCore.Tests/Hurt6RecoveryGateTests.cs) | 5A 破跳 C，缺省与显式 0 逐帧相同。显式 20 的接触帧坐标不变，竖速原始值 328990，8 个运动帧净升 20。覆盖墙角、HitStop、28 帧超杀闪光、9 帧 MAX、致死、强倒、AB、手动空受身及 5C 仅显式万能追加可打断受身。 |
| [本地回滚](../../tests/MechanicsRollback/Program.cs) | 原有 16 个夹具场景，768 个确认帧、232 帧重演。普通对局两种检查点写入口共用字节格式。 |
| [Godot HUD](../../tests/GodotHudAcceptance/MechanicsProbe.cs) | 4.7.2 .NET、OpenGL Compatibility、1280×720，使用本机已有图集与导入缓存。原夹具 12 张 PNG 匹配历史哈希。新增两张真实特瑞 5A 互中换边截图单放在 `live/`。核查 13 帧定格、42 帧保留与淡出、同帧重复消费、跨回合旧事件、打防与 MAX。基线 F12 错亮，修后均不亮。 |

## 兼容性与差异

* O2 原有 7 份产物逐字节相同。N 1,466 帧、N2 7,202 帧、9 人名册 162 局 316,087 帧，共 324,755 帧。O2 旧摘要本来就不含新阶段，故另核对命中事件。
* 用基线程序集写出 24 段、每段 80 个普通对局检查点，修复版逐步读回。1,920 帧状态字节相同，包含 312 帧受身。覆盖互中、爆气、缺省及显式空受身、打防与波。此为本次本机对照，二进制留在本地。新用例中的普通对局两种写入口同码，单凭这两种入口不作为跨版本证据。
* [双轨迹工具](../../tools/Q5/Trajectory/Program.cs) 同时跑缺省 0 和显式 20。后者 316,839 帧，155 局一致，其余 7 局首差均仅为受身入口的竖速，P1 四局、P2 三局。保留 Q6 校验的历史报告，SHA-256 为 `b52c00ba8070738e2f35da87a9d2acd493b72dc0edd1d52ee42c6e6dd18b8cce`。同名追加 `.live.json` 的文件记录当前提示、逐次命中摘要和被打断的爆气清单。
* 分别导出 `2899adfc` 与修复版的全部 Hit / ProjectileHit，缺省 2,020 条、显式 2,030 条。两路均仅下表的四个事件从 Active 改为 None。旧口径 345 / 344，实际 341 / 340。历史口径仅在工具内按原有效阶段记录。两组按序摘要都包含非打康，逐行核验对局、帧、事件 ID、来源、种类、数额、招式、受击方上帧动作与时钟、判定阶段。改帧或同席交换阶段也会失败。

| 路径 | 对局（P1 / P2） | 玩家受身规则 | 输入帧 | 伤害 |
| --- | --- | --- | ---: | ---: |
| 两路 | 特瑞默认 / Kai | 关 | 621 | 60 |
| 两路 | 特瑞默认 / Rei | 关 | 708 | 40 |
| 两路 | Rei / 特瑞 Mode 2 | 开 | 642 | 45 |
| 仅缺省 | Kai / 特瑞 RB2 | 开 | 933 | 50 |
| 仅抬升 20 | 特瑞 Mode 2 / Kai | 开 | 740 | 60 |

## 复跑

在仓库根目录运行。O2 用本机同一份历史夹具目录，输出路径需尚未使用。Godot 探针需要本机已有的资源、图集和缓存。固定渲染速率用于复核 PNG，逻辑按帧推进。

```powershell
dotnet test tests/BattleCore.Tests -c Release --filter "FullyQualifiedName~CounterGateTests|FullyQualifiedName~Hurt6RecoveryGateTests"
dotnet run --project tests/MechanicsRollback -c Release
pwsh -File tools/Q4/replay_o2.ps1 -Work $out -Reference $ref
dotnet run --project tools/Q5/Trajectory -c Release -- . "$ref/history/record.bin" "$out/trajectory.json"
dotnet build NewKOF.csproj -p:NewKofMechanicsAcceptance=true
& $gd --path . --audio-driver Dummy --fixed-fps 10 --disable-vsync --rendering-method gl_compatibility --rendering-driver opengl3 res://tests/GodotHudAcceptance/MechanicsProbe.tscn -- "--output=$out/frames"
```

未运行跨机联机和导出的发布包，未验证不同 GPU 或渲染帧率的像素一致性。未穷举所有角色、反射改主与自定义原生对象组合。名册回放包含隐藏预览和测试角色，不能据此推断它们可选。
