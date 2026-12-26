# 假零第八阶段独立复审

基线为 `codex/clone-zero-import` 的 `217bcc35c78de72c86cd2c64bf03e70ea69f6450`。复审分支为 `audit/clone-zero-stage8-review`，角色名单保持 `hidden=true`。

## 证据和采样口径

使用本机授权原包和固定的 R19T 插桩 Ikemen-GO，在隔离副本中实际启动 **81** 个场景。主表包括第八阶段 23 个既有证据场景和 48 个气量及输入边界新场景。补充表包括较晚的全局暂停、640 空挥和 6 个 CD 输入边界。移动表覆盖 100 和 101 两条地面 CD 入口。

- [主逐帧表](native-frames.csv) · [场景及指纹](native-manifest.json)
- [补充逐帧表](supplement-frames.csv) · [场景及指纹](supplement-manifest.json)
- [移动取消逐帧表](movement-frames.csv) · [场景及指纹](movement-manifest.json)
- [BattleCore 640 及 610 对照](local-air-frames.csv)

CSV 的 `rs2` 从 RoundState 2 首个 `before-command` 快照开始计数。输入 k 会在 k 到 k+1 的推进中执行。`st/tm` 是状态号和状态时间，`hp/sh` 是 HitPause 和 hitshake，`spt` 对应原生 `Pause`，`pm/sm/pz` 是 Pause 可动帧、SuperPause 可动帧和暂停标志，`not_hit_by` 的每项是掩码和剩余帧。原生 Y 向下为正，BattleCore Y 向上为正。证明文件包含收缩后的双方根角色数字字段、场景和指纹。完整 trace、原包、运行时和私有素材保存在本地忽略目录。

采集脚本 `tools/CloneZero/stage8_review_probe.py` 默认实际运行引擎。用同一份可写隔离运行时和授权原包父目录分别执行三组，`--output` 为各组独立目录。

```powershell
python tools/CloneZero/stage8_review_probe.py --runtime <runtime> --raw <raw-parent> --output <main-output>
python tools/CloneZero/stage8_review_probe.py --runtime <runtime> --raw <raw-parent> --output <supplement-output> --supplement
python tools/CloneZero/stage8_review_probe.py --runtime <runtime> --raw <raw-parent> --output <movement-output> --movement
```

`--repack` 使用已有原始 trace，核对其已记录的 SHA-256 并重建逐帧表。门禁还检查引擎、探针、授权源指纹、运行时角色脚本及素材一致性、场景载荷、连续帧、双方根角色和结束标志。

## 防御取消 CD255

| 原生输入 | 观察结果 |
| --- | --- |
| k12，站防 120 或蹲防 131 | rel13 进入 150 或 152，250、255 均未发动，生命保持 1500。补充场景的 k10、k11 同样保留防御。 |
| k13，980 至 999 气的采样档 | rel13 进入 shake 时气量仍为初值。rel14 加 20，单拍输入未延后发动。 |
| k13，1000 气 | rel14 进入 255，同一结果显示 20 气。扣 1000 一次，之后命中才加 166。 |
| k14，980 或 999 气 | rel15 进入 255，分别为 0 或 19 气。 |
| k22，980 至 999 气的采样档 | 此时 150 或 152 的 `sh=0`，仍可取消，rel23 进入 255。979 气加 20 后仍不足。 |
| k23 | 此拍已经进入 151 或 153，不能取消。 |

原生新矩阵采样 979、980、981、990、999、1000，分别覆盖站蹲两姿态和四个边界输入。BattleCore 回归对 979–1000 的每个整数遍历 k13、k14、k22、k23，互换防守席，并从首次 shake 快照恢复重放。

基线的三个失败路径是先用已结算回气判定首拍资格、已拒绝的 C+D 隔帧再次被识别，以及在预防御时把 C+D 当 250 发动。第三条的基线路径在本地造成 118 点本应防住的伤害。修复在已有 shake 路由保存首拍判定气量，要求当拍按钮边沿，并用已有前向防御威胁判定消耗预防御中的共用和弦。本地仍在接触快照展示回气。已超首拍的输入使用实时气量。独立投射物格挡也使用相同的首拍资格规则，已有普通防御取消保留结束 HitPause 后消费的时钟。合成投射物和 `minimumBlockstunTicks=0` 的失败回归分别覆盖这两条本地路径。

源位置为 `Zero2k0.cmd:353–360、815–843`、`Zero2k0.cns:1194–1209`、`Zero2k0_common.cns:739、810、940、998、1062、1115`。Ikemen `char.go:12266–12274` 先执行预防御，`12685–12693` 后处理 `ghv.power` 和 `mhv.power`。BattleCore 对应 `FighterStateMachine.cs:1021、1058`、`BattleSimulation.cs:415、532、2198、3521`，快照字段在 `FighterState.cs:133、576`。

## AirCombo 231 → 232 → 5120

- **普通 HitPause 与位置**。230、250、255、640 的新原生采样保留命中者 `hp=10..0` 和受击者 231 的连续时钟。原有 23 个原生逐帧回放门禁比对本地时钟、位置、姿态、`var(9)` 和伤害采样相位。原生两侧站位镜像与本地换席均覆盖。255 的入口免疫仍为本地动作 tick 0–12。
- **当前暂停和后续暂停**。原生 255 命中正在暂停中的目标时授予该次暂停的 hitshake 可动时间。另用原包 900 在 250 已结束后触发 SuperPause，受击者在 rel91–108 保持 `5120/time=12`，rel109 恢复。基线的全阶段豁免会错误推进。修复将可动帧放进当前暂停快照，随暂停倒计时；后续暂停从自己的可动时间开始。本地分别从 231、232、5120 的后续暂停快照恢复。对照用的 900 只在原生运行。
- **起身免疫**。原生 250 普通对照在 rel105–109 的 SCA 剩余计时为 `4,3,2,1,0`，rel106 已站立。`char.go` 在当拍碰撞前递减已有计时，因此应保护 5120 退出的碰撞步和之后两步。基线在退出步即受投射物伤害。修复复用已有恢复保护计时，保护打击、投射物和投技，第四步的投射物命中由本地回归精确锁定。`5120` 的 `AnimTime=-1` 另写一个投技掩码，原生 rel106 已由同槽 SCA 更新覆盖；追踪表保留两槽实测。
- **KO 和配置入口**。新原生 KO 由 231、232 进入 5150，本地保留正式回合演出和非演出终局冻结的既有生命周期。校验拒绝将 AirCombo 放入普通投射物命中或时间线的通用及空中反应字段。基线可接收这类载荷，投射物结算没有对应的 231 初始化。

源位置为 `Zero2k0.cns:927–994、1270`、`Zero2k0_common.cns:2200–2256、2260`、`Ikemen char.go:11916–11921、12250–12258、12332–12337`。本地对应 `ScriptedLaunchLanding.cs:171、211`、`BattleSimulation.cs:329、1048–1065、1574–1584`、`SuperPauseState.cs:13–37`、`ProjectileDefinition.cs:50–52`、`ProjectileTimeline.cs:15–19、69–74`。

## 空中 CD640 的一帧落地差

| 场景 | 原生 52 / 站立 | 本地 Landing / Standing |
| --- | --- | --- |
| 640 命中，双方同高度起步 | rel53 / 58 | rel54 / 59 |
| 640 空挥 | rel43 / 48 | rel44 / 49 |

第 33 次位置积分的理想高度为 `33 × 8.8 − 528 × 0.55 = 0`。本地 Q16.16 向零截断，初速为 `576716`，重力为 `36044`，所以同一步还有 `33 × 576716 − 528 × 36044 = 396` 个原始单位，即 `0.00604248046875`。共同的空中积分用 `nextY <= 0` 判定，下一步才触地。原生 `posUpdate` 先位移后施加重力，随后检查穿越地面。命中增加的 10 帧 HitPause 在原生和本地都完整出现，空挥仍相差一帧。本地 610 空挥取得同一 `396` 的残值和落地拍。保留共享积分，并把精准重合留给共享定点积分决策。

源位置为 `Zero2k0.cns:2345–2373`、`Zero2k0_common.cns:562–588`、`Ikemen char.go:10111–10162、12550–12556`，本地为 `FixedPoint.cs:72–79`、`AirborneMovement.cs:69–85`、`BattleSimulation.cs:737–769`。C# 测试输出与两个原生场景的原始抽样帧可直接对照。

## 路由、触发组与门禁

- 250 的源 `Ctrl || StateNo=[100,101]` 由同一普通 CD 路由进入。原生 100 输入 k14，250 在 rel15；101 输入 k22，250 在 rel23。本地同拍输入也得到 250，且本地实际处于 `RunStop` 的输入可以启动 250。无输入时，本地 `RunStop` 比原生 101 晚一拍。这个共同移动时钟差异未扩大到 250 选招。
- 255 的两条 `Trigger1` 是同组 AND。230、250、255、640 的首拍 HitDef 按 `!var(9) && Time=0` 核验，多个 Clsn1 段共享同一锁存身份。导入测试拒绝把同组 AND 拆成 OR、插入额外 OR 分支和重复执行条件。生成器重跑只保留 `gcCD` 生命周期改动，表现配置和绑定 JSON 语义一致。
- 原生旧 GC 门禁接受被删除的逐帧表、虚假的 rel12 状态 250、提前到账的 20 气及提前离开的 shake。新增四条篡改负例，门禁固定 rel12–23 中实际需要的状态、气量和边界，接收例仍校验暂停、扣气、无伤害和完整 `var(9)` 时间线。
- 状态 255 的完整通用 AttackDist、优先级、模式、血量防御修正和其余 14 条必杀路由依旧按阻塞清单管理。当前安全可用的预防御威胁来自已有 `GuardThreat`，新规则只作用于 shake 型取消和弦。旧角色的普通动作选择和共享空中积分沿用原路径。

## 验证结果

- `dotnet test tests/BattleCore.Tests/BattleCore.Tests.csproj -c Release --nologo` 通过 4753 项，失败和跳过均为 0。隔离目录从本地测试资料补齐了 Git 忽略的 Terry 生成夹具。编译记录仍有测试工程已有的 `CS8600` 和 `xUnit2029` 警告。
- `python -m unittest discover -s tools/CloneZero -p 'test_*.py'` 通过 25 项，其中历史报告的 116 个场景通过严格的事件和 `var(9)` 校验。`audit_hitdefs.py --check` 与原包一致，`audit_specials.py` 重跑后结果与提交的依赖图一致。
- 固定原生 81 项实际运行成功。采集输出含原包和测试舞台的加载警告，全部场景均获得完成标志并通过 trace 完整性及对应的边界门禁。

## 快照版本补验（版本 31）

- `BlockShakeEntryPower` 与 `SuperPauseState.Player1AirComboMovetime`/`Player2AirComboMovetime` 纳入权威快照并公开；`BattleState.CurrentStateVersion = 31`。携带新增字段的 v30 及更旧快照在构造期拒绝；未携带字段的干净 v30 旧快照仍兼容，模拟器在字段实际出现时才把推进快照升至 31。
- `CloneZeroStage8SnapshotTests` 仅用手工测试 record + JSON 文本往返**选定字段**并重建全新 `BattleState`/新数组（不复用原对象引用）；当前分支没有完整 `BattleState` 快照编解码器，本测试不验证/不声称全量对象序列化。回放比较：含 980/1000 气、站/蹲姿、两席防御的首次 shake 快照保持首拍原气量并正确拒绝或发动 255；发起方位于两席的 SuperPause 在 AirCombo231 命中后仅受击席获得 11 拍可动帧，逐拍递减至 0 后恢复冻结，越界 movetime 被拒。
- 全量核心 4760 通过 / 0 失败 / 0 跳过；Python 25 项通过；116 例原生门禁缓存命中全部通过；81 场原生审计重跑三组 manifest/trace SHA-256 均一致，逐帧 CSV 归一化换行后逐字节一致。640/610 共用积分残值保持原样，未改统一积分规则。
