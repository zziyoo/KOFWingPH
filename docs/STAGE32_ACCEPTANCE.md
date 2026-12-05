# 阶段 32 验收状态

## 2026-12-05 续：原版运动/推挤兼容层落地，强版 7/7 场严格通过

**阶段 32 仍未 PASS，32A–32G 未全部通过；未合并、未推送、未开启阶段 33。** 本轮把此前定位到的三类通用内核差异实现为**数据驱动、默认关闭**的兼容能力，仅阶段 32 新配置 `terry98-stage32-tackle-r2` 启用；历史配置继续走 D69/D73/D94/D96。强版 1210/1215 的七个基础 Vulkan 场景已在本构建上全部严格通过（sprite+plain），弱版 1200 八场在新配置下也全部通过。

### P0：可选兼容层（新配置 r2）

- `FighterDefinition.OriginalPush`（`originalPush.height`，构造期要求同时具备 `groundBodyWidths` 与 `airBodyWidths`）：双方都配置时才整场启用原版 Clsn3/Clsn2 推挤；只有一方配置时保持既有 D94，结果与 P1/P2 座位无关（对称谓词）。推挤使用当前姿态尺寸盒（空中 = `airBodyWidths`，其余 = `groundBodyWidths`，高度 = 原版 `size.height`），先做 X/Y 重叠判定，再要求双方当前 Clsn2 存在且接触，按 X 重叠等权分摊；Hitstop 冻结角色同样被推挤；墙角时未触墙方承担剩余重叠。未导入 weight/pushfactor，按等权处理。
- `MovementDefinition.VelocityBeforeGravity`（`movement.velocityBeforeGravity`）：只对标准跳跃物理（`Airborne`/`AirBlockstun`）改为「先按当帧速度移动、再施加重力」，即原版 `physics=A` 的 `posUpdate` 次序；默认 false 保持 D69。`AirHitstun` 的脚本重力路径不受影响。
- 生成器 `build_strong_tackle.py` 从固定的 `[Size]` 常量（ground 15/16、air 11/12、height 60）写入 `originalPush`，并在两种模式下写 `velocityBeforeGravity`；`terry98-stage32-tackle-r1` 与其失败证据原样保留，新版本为 `r2`（六 JSON 两次生成字节一致）。
- 新配置的 ground-guard 接触行把 `blockstunFrames` 设为 18：原版 `ground.hittime=17` 全部消耗在 State 153 的 17 个滑退 tick 上；NewKOF 在首个解冻 tick 先递减再移动，因此需要 18 才能复现 17 个滑退 tick。该改动只影响新配置的 ground-guard 行（r1 保持 17）。

### 强版 7/7 场严格通过

运行（实际执行，`local-mugen/stage32-vulkan-strong-r11`）：

```powershell
py -I tools/Stage32Validation/strong_tackle_duel.py --godot <Godot 4.7.2 Mono> `
  --profile-dir data/imported-characters/terry98-stage32-tackle-r2 `
  --fixed-resolution 320x180 --compare-plain `
  --reference local-mugen/stage32-native-pilot-r1/results `
  --reference local-mugen/stage32-native-strong-guard-r1/results `
  --reference local-mugen/stage32-native-latch-contact-r1/results `
  --output local-mugen/stage32-vulkan-strong-r11 `
  --scene 1210-whiff --scene 1210-hit --scene 1210-guard --scene 1210-crouch-guard `
  --scene 1210-latched-late-contact --scene 1210-reversal-310 --scene 1210-air-held-back
```

| 场景 | 结果 | 关键证据 |
| --- | --- | --- |
| `1210-whiff` | 通过 | 2537 条权威行；完整 68 tick、tick 51/52 边界、7 窗口/6 组/7 重置 |
| `1210-hit` | 通过 | 2754 条；F30 起的空中间距由原版 Clsn3 推挤保持，不再偏 2.13 |
| `1210-guard` | 通过 | 2548 条；站防接触、零削血、双方 HitPause |
| `1210-crouch-guard` | 通过 | 2548 条；蹲防滑退 17 tick + 落地帧地面推挤与原版一致 |
| `1210-latched-late-contact` | 通过 | 2660 条；宿主持久载荷 `strongAir5`（tick 25）raw 96 → 实扣 77；接触时重算 raw 86（对应 69） |
| `1210-reversal-310` | 通过 | 2748 条；原版 `moveReversed` 与宿主 `Reversed` 逐帧一致，310 保留取消成立 |
| `1210-air-held-back` | 通过 | 2733 条；接触组由位置/碰撞资格恢复为原版 5/6 组序列（不再 6 vs 5） |

- 候选指纹：`NewKOF.BattleCore.dll` `85872bf8…`、`NewKOF.dll` `98c3d095…`、`project.godot` `2f4d1c2c…`、`default.fighter.json` `35227dd0…`、binding `22ca0df7…`、source `aeb27f4f…`。
- 镜像/双席：新增 `default-standing-heavy-kick-mirror-1210-whiff/hit`（P2 执行 1210，P1 在右侧朝左），真实 Vulkan `mirror-1210-whiff` 2537 条、`mirror-1210-hit` 2754 条，sprite+plain 严格通过（`local-mugen/stage32-vulkan-strong-mirror-r1`）。
- 同帧轻重拳：原版 `x+y` 选择弱 1200；宿主真实 Vulkan `1200-competition-xy` 2215 条通过（`local-mugen/stage32-legacy-competition-r2`）。
- 模式 2 隔离：`1210-fallback` 真实 Vulkan 2213 条通过，同一手势不进入强版（`local-mugen/stage32-vulkan-strong-mode2-r1`）。
- 原版参考：pilot-r1（whiff/hit/guard/air-held-back/reversal-310）、strong-guard-r1（crouch-guard）、latch-contact-r1（latched-late-contact）、mirror-r1（镜像）。`1210-reversal-310` 的 `moveReversed` 由固定的 1200 前缀别名物理输入取证；别名 trace 与 1210 trace 在每个反制帧的 state/time/hitPause/pos 逐项一致且该段无扣血，验证后才采用。

### 验证器严谨性（P4）

- 运动容差不再按失败场景调参，而是从一阶误差界推导：水平保留 `v' = trunc(v·9/10)` 的逐 tick 误差上界 1 raw，几何递推 `e' ≤ 0.9e + 1` 得 `e ≤ 10 raw`；52 个位置累加 ≤ `52·10/65536 = 0.00794`；原版 float32 位置累加 ≤ `52·120/2^24 = 0.00037`；trace 六位小数 ≤ `5e-7`。总上界 < 0.0084，因此 `MOTION_TOLERANCE = 0.01` 是证明出的上界（驱动内 `assert MOTION_TOLERANCE > MOTION_ERROR_BOUND`）。弱版保持 0.005。
- 伤害改为两轨独立复算：原版用 native 生成期操作数与 `attackMul`/`finalDefense` 复算并核对实扣；宿主用新增 `[HitDefPayloadAudit]` 的**宿主自身持久载荷**与宿主伤害规则复算并核对实扣。只有操作数/倍率一致时才要求两轨结果相同（latched 场景严格 77）；不再用原版实扣覆盖宿主期望。
- `1210-latched-late-contact` 实测：native raw 96 / computed 86 / latched true / amount 77；host payload `strongAir5` damage 96 / amount 77 / defense 1.0；两侧独立复算均得 77。

### 弱版共存（32E 部分）

新配置 r2 下真实 Vulkan 重跑八场，全部 sprite+plain 通过（`local-mugen/stage32-legacy-r2-r3`）：`1200-whiff` 2215、`1200-hit` 2355、`1200-guard` 2215、`1200-air-held-back` 2343、`1200-205-window-23` 2219、`1200-reversal-cancel` 2359、`1200-reversal-miss` 2220、`1200-projectile-140-20` 2434 条权威行。原版参考必须使用带 `moveReversed` 的 `stage31-native-audit` trace；不带该字段的旧反制目录会使路由校验失败。

### 强版 Helper var(15) 原版动态取证（32A 部分）

- 在保留原 93MB 只读引擎的同时复制出 `local-mugen/stage32-native-engine`，仅扩展 `combat_research.go` 记录 `helperRisingTackleStrong`（var15）与 `rootRisingTackleStrong`；重建后的 `Ikemen_GO.exe` SHA-256 为 `f461cff3…`。原引擎 `cc101cd8…` 与其全部旧证据未改动。
- 新增物理用例 `...-helper-strong-release/held/weak-only/strong-expiry/strong-hitpause`，原版实测（`local-mugen/stage32-native-helper-probe-r1`）：
  - 强命令写入 var15=12；松开每 tick −4（11/7/3/−1），按住每 tick −1（11…0 后保持 0）；var14 恒 0。
  - 弱命令只写 var14（11/7/3/−1），var15 恒 0：强弱 Helper 独立。
  - 过期后（var15=−1）再次完成强手势会重新写入 12；根 1210 不重入。
  - HitPause 期间 var15 继续按 −4 衰减（11/7/3），而根命令缓冲保持（rootStrong 在停顿内持续为真）；NewKOF 的 `PreserveDuringHitPause`（根）+ 不冻结 Helper 的名义一致。
- `tools/Stage32Validation/test_strong_tackle_audit.py` 新增 5 项 Helper 动态断言、1 项晚 310 反制失败断言、1 项同帧轻重拳竞争断言与 1 项“1210 无 Helper/Projectile 控制器”断言；设置 `NEWKOF_TERRY_AUDIT` 后 13/13 通过。
- 反制失败探针：`local-mugen/stage32-native-reversal-miss-probe-r1`（F10/F16 两次晚 310），全程 `moveReversed=0`，1210 六段伤害 69/29/15/15/15/7 全部落地。

### 本轮测试

- C# 全量 **1689/1689**，0 失败 0 跳过（新增 14 项原版推挤/跳跃次序专项；旧配置 D69/D73/D94 断言未改）。
- 导入器 Python **141/141、0 跳过**（`NEWKOF_TERRY_AUDIT` 指向仓库根）。
- 阶段 32 原版审计 **12/12**（新增 5 项 Helper 动态证据、1 项强版反制失败证据与 1 项同帧轻重拳竞争证据）。
- 同种子复跑：`1210-hit` 2754 条、`1210-latched-late-contact` 2660 条权威记录逐条相同（`local-mugen/stage32-vulkan-strong-r12` 对 `-r11`）。
- 13C Vulkan：323 角色/实体帧 + 69 取消帧逐条匹配（`local-mugen/stage32-13c-r1`）。
- Vulkan 像素夹具：`MUGEN_GPU_PIXELS_PASS`（六个缺图警告为源码故意负例，几何回退；无 ERROR）。
- 实时 30/60 FPS（`1210-whiff`，稀疏捕获在动作内）：60 FPS 样本 `[56,57,56]`（`local-mugen/stage32-realtime60-r2`）、30 FPS 样本 `[27,30,30]`（`local-mugen/stage32-realtime30-r1`），均通过。首次 `--realtime-render 60` 捕获早于动作启动，日志保留为失败证据。
- 生成器确定性：r2 六 JSON 两次独立输出 SHA-256 完全一致；父级 `terry98-stage31-recovery-r2` 未改写。
- `project.godot` 保持 `2f4d1c2c…`。

### 仍未通过

- 32A：强版反制成功（`1210-reversal-310` 的签名 `moveReversed`）与失败（两次晚 310 尝试的独立探针：无 `moveReversed`，1210 全六段 69/29/15/15/15/7）均已取证；Helper var(15) 动态证据完整。State 1210 没有 Helper/Projectile 控制器，因此“Helper 反制”在强 1210 上不适用；道具反制沿用阶段 31 既有门禁。
- 32C：镜像/双席两场、同帧轻重拳弱版 1200 与模式 2 隔离均已真实 Vulkan 通过；强弱/波/普通技竞争（除同帧轻重拳外）、换边、300/310 输入竞争仍只有 C# 矩阵。
- 32D：持久载荷、边界、反制生命周期已在七场覆盖；KO/打断/取消的完整图形夹具未单独跑。
- 32E：新配置下弱版八场通过；阶段 14–26 冻结回放（542 对／65,069 逻辑帧／538,586 条权威记录）已启动（`local-mugen/stage32-frozen-542-r1`），尚未完成，不得提前计通过。
- 32F：同种子两场、13C、像素夹具与实时 30/60（1210-whiff）通过；快照图形夹具仍未单独跑。
- 32G：C# 1689、Python 141、审计 13、13C 与实时 30/60 已完成；全量 32A–32G 门禁与冻结回放未收口。

以下为上一轮历史记录，不计本轮通过数。

## 2026-12-05 强版 Vulkan 已接入并实际运行：2 场严格通过，5 场定位到首个权威差异

**阶段 32 仍未 PASS，32A–32G 计 0/7；未合并、未推送、未开启阶段 33。** 本轮把强版 1210/1215 接入阶段 31 的 Vulkan 驱动（参数化而非复制框架），实际运行 Godot 4.7.2 Mono Forward+ Vulkan，取得精灵提交、逻辑/接触记录与 sprite/plain 双通道。空挥与站防两场严格通过；其余五场定位到具体首个差异帧，均为既有内核契约与原版的差异，不是强版本体错误。

### 新增入口与运行

```powershell
$godot = 'C:/Users/32360/Desktop/Godot_v4.7.2-stable_mono_win64/Godot_v4.7.2-stable_mono_win64_console.exe'
py -I tools/Stage32Validation/strong_tackle_duel.py --godot $godot `
  --profile-dir data/imported-characters/terry98-stage32-tackle-r1 `
  --fixed-resolution 320x180 --compare-plain `
  --reference local-mugen/stage32-native-pilot-r1/results `
  --output local-mugen/stage32-vulkan-strong-r5 --scene 1210-whiff --scene 1210-guard
```

- 驱动只参数化 State/Action/招式 ID/动作时钟/接触预言，复用 `fixture`、`run_case`、`capture/pose/route/reversal/helper` 合同；弱版 `rising_tackle_duel.py` 的 0.005 容差保持默认，强版因 52 tick 定点截断显式声明 0.01（1/100 像素），未改动弱版比较。
- 新图集别名 `terry98-stage32-default/mode2` 由 `stage_assets.py` 生成并通过 `--import` 导入；输出 `local-mugen/stage32-vulkan-strong-r{1..5}`。
- 新增原版蹲防探针 `default-standing-heavy-kick-1210-crouch-guard`（`Cases.json` + `local-mugen/stage32-native-strong-guard-r1`），由固定只读引擎生成。

### 严格通过（sprite+plain，2215 条权威行/场）

- `1210-whiff`：完整 68 tick 本体、1210→1215→Standing、tick 51（Y=0、保留下降速度、逻辑空中）、tick 52 落地归零、7 个 HitDef 窗口/6 个接触组/7 个 MoveHitReset、AIR 姿态与提交精灵。
- `1210-guard`：站防接触、零削血、双方 HitPause、完整本体与落地。

### 真实晚接触（Vulkan 证据）

`1210-latched-late-contact` 在 L48（原版 F34）命中：宿主实扣 **77**，原版截获的 HitDef raw = **96**，接触时重算操作数 = **86**（对应 69）。即真实 Vulkan 路径使用的是生成期载荷，不是接触期重算，符合 77/69 专项。该场因下方时序差异未计严格通过。

### 首个权威差异（按帧）

| 场景 | 首个差异 | 现象 | 根因 |
| --- | --- | --- | --- |
| `1210-hit` | F30 | 宿主 X 比原版多 2.13 | 原版 Clsn3/Clsn2 玩家推挤把双方空中间距钳在 `air.front+air.front = 11+11 = 22`；NewKOF D94 规定任一方空中即不推挤（`AirSeparationTests` 明确断言） |
| `1210-latched-late-contact` | F34 | 宿主 X 多 0.726（= 该 tick 的 vx） | 原版在接触 tick 立即开始 HitPause，该 tick 不推进运动；NewKOF 先积分运动、再对后续 tick 施加减停 |
| `1210-reversal-310` | F47 | 宿主 X 多 0.64 并累积 | 同上：反制冻结后的接触 tick 运动/减停次序 |
| `1210-crouch-guard` | F68 | 宿主 X 少 0.224，落地后保持 | 落地帧推挤/间距与原版 Clsn3 推挤不同族 |
| `1210-air-held-back` | 接触计数 | 宿主 6 次 vs 原版 5 次 | 上面的位置差改变了 tick 28 MoveHitReset 后共享第 6 组窗口是否再次接触 |

这两类根因都是**既有内核契约**：无空中推挤（D94，含专门测试）与「停顿冻结后续帧」的 Hitstop 语义。修正它们会改变阶段 08 以来所有命中时序与 14–26 冻结回放的黄金记录（542 对／65,069 帧／538,586 行），属于独立的内核等价性阶段，不能在阶段 32 内以牺牲既有黄金数据为代价完成。因此本轮不修改内核、不把上述五场计为通过。

### 本轮复跑的弱版共存（仍有效）

强版候选 + 同一 DLL 下，弱版 7 场 Vulkan 全部通过（2215/2355/2219/2343/2359/2220/2434 行），证明 1210 的加入没有破坏 1200/1205 与阶段 27–31 行为。

### 32A–32G 状态

- 32A：未通过（强版 Helper var(15) 与反制的原版专用动态字段仍未取证）。
- 32B：**部分**（2/7 场严格通过；5 场有逐帧证据的既有差异）。
- 32C：C# 矩阵通过；真实对战的强弱/波/普通技竞争与镜像未做。
- 32D：持久载荷与边界有 C# + Vulkan 接触证据；取消/反制/KO 的 Vulkan 生命周期受上述时序差异阻塞。
- 32E：7 场弱版 Vulkan 通过；本构建未重跑 13C/冻结回放。
- 32F/32G：未运行（实时 30/60、同种子、像素夹具、13C、14–26）。

本轮 DLL：`NewKOF.BattleCore.dll` `49f6c20d…`、`NewKOF.dll` `5c8a9917…`；项目与父级哈希未变。WIP 保存在 `codex/stage32-hitdef-wip`。

以下为上一轮历史记录，不计本轮通过数。

## 2026-12-03 续轮：边界校验复核、输入矩阵、确定性与弱版 Vulkan 共存

**阶段 32 仍未 PASS，32A–32G 正式通过 0/7；未合并、未推送、未开启阶段 33。** 本轮完成 P0 边界许可复核与标记生命周期修正、P2 强版输入/取消矩阵、六 JSON 确定性与 Python 跳过项恢复，并在强版候选上通过两场弱版真实 Vulkan 回归；强版 Vulkan 本体、实时帧率、13C 与 14–26 冻结回放仍未运行。

### 本轮实际通过（全部为本轮重新执行）

- C# 全量 **1675/1675**，失败 0、跳过 0（上一轮 1655 + 3 项边界反向/快照专项 + 17 项强版输入矩阵）。专项：`Stage32AirBoundaryTests` 13、`Stage32StrongTackleTests` 6、`Stage32DependencyTests` 2、`Stage32StrongInputTests` 17。
- 导入器 Python **141/141、0 跳过**。上一轮记录的 `skipped=41` 是因为未设置跳过的唯一判据 `NEWKOF_TERRY_AUDIT`；本地 `local-mugen/terry.zip` 与 `terry98/manifest.json` 均在，设置后实际执行全部 41 项。未修改跳过条件、未伪造素材。
- 阶段 32 审计 **5/5**（`NEWKOF_TERRY_AUDIT` 指向仓库根）。
- 构建：`BattleCore`/测试工程 Debug 仅既有 CS8600、xUnit2029；宿主 `NewKOF.csproj` Debug **0 警告 0 错误**。`git diff --check` 通过。
- `project.godot` 仍为 `2f4d1c2c5c1b088ce2607698690f176e10e34e50101c95633fee26cf4e95859b`；父级 `terry98-stage31-recovery-r2` 六份 JSON 未变（`default.fighter` `52a4b108a32d`）。
- 确定性：生成器两次独立输出与已提交候选的六份 JSON 字节及 SHA-256 完全一致。
- 真实 Vulkan（新内核 + 强版候选配置）：`1200-whiff` 2215 条、`1200-hit` 2355 条（`local-mugen/stage32-legacy-coexist-r1`）；受保护场景 `1200-205-window-23` 2219 条、`1200-air-held-back` 2343 条（`local-mugen/stage32-legacy-guarded-r1`）；反制/道具场景 `1200-reversal-cancel` 2359 条、`1200-reversal-miss` 2220 条、`1200-projectile-140-20` 2434 条（`local-mugen/stage32-legacy-reversal-r1`）。全部 sprite/plain 双通道通过，共 7 场。这是 32E 的共存子项，不是 32B。

### P0 复核结论

- `AirHitstun` 的 `Y=0` 许可收紧为仅允许“仍在下落”（`vy<0`）的一帧过渡；零垂直速度、负高度、跳跃类型、地面摩擦、脚本空中标记错配、`GroundCrossed` 与几何不一致继续拒绝。该状态必然在下一有效 tick 落地，无持久化路径，无需新字段或 Terry 特判。
- `AuthoredAirMotion` 改为每帧由当前招式实例重新推导，不再沿用上一帧值；注入陈旧标记后下一有效 tick 清除（`AuthoredMarkerIsRederivedFromTheRunningMove`）。
- 边界受击快照往返后逐帧一致（`BoundaryAirHitstunSnapshotRestoresAndReplaysIdentically`），持久 HitDef 的生命周期测试未受影响。

### P2 输入/取消矩阵结论

强版命令合同、同帧双键竞争、14 帧完成窗口、Helper 12/1/4（松开/全局暂停/HitPause/解冻提交）、模式 2 隔离、九个普通技/特殊技出边窗口、300 命中或格挡确认、310 被反制后的保留取消、205 与 300 的窗口首末边界、tick 51/52 不消费地面指令全部由 C# 实测固定。430/210/230/240/310 与两个 Tackle 本体没有强版普通出边，未新增原版不存在的路线。

### 仍未通过（阻塞）

- 32A：强版 Helper（var(15)）与反制的专用动态字段仍未在原版引擎取证；目前是静态规则 + 通用审计字段。
- 32B：强版 1210/1215 没有 NewKOF Vulkan 场景与逐帧原版对照；晚接触只在 C# 真实模拟中证明。
- 32C：双席/镜像/换边、强弱与 Power Wave/310 的真实对战竞争、输入过期的图形证据未做。
- 32D：Vulkan 级持久 HitDef、运动边界、取消/反制生命周期未做。
- 32E：仅通过两场弱版 Vulkan 共存；`1200-205-window-23`、`1200-air-held-back`、普通高跳空防与小跳限制等定向回归未在本构建重跑。
- 32F/32G：实时 30/60 FPS、同种子复跑、像素夹具、13C、14–26 冻结回放（542 对／65,069 逻辑帧／538,586 条权威记录）全部未运行；不得以旧日志或 `--verify-only` 代替。

本轮 DLL：`NewKOF.BattleCore.dll` `49f6c20d…`、`NewKOF.dll` `5c8a9917…`（Debug，含本轮内核改动）。WIP 保存在 `codex/stage32-hitdef-wip`，`5091f1a`/`61b8e0e`/`000380d`/`ea31a12` 保留为回滚点。

以下为上一轮历史记录，不计本轮通过数（其中“41 项为既有素材跳过”的表述已由本轮更正）。

## 2026-12-03 接续：空中边界已修复，强版本体已接入，正式门禁仍未跑完

**阶段32尚未PASS，32A–32G 正式通过 0/7；未推送，未开启阶段33。** 本轮完成 P0 共享运动边界修复与 P1 强版本体生成，并有真实 `BattleSimulation` 证据；仍未运行 Vulkan、实时 30/60 FPS、14–26 冻结回放与完整强版输入矩阵。

### 本轮实际通过

- C# 全量 **1655/1655**（上一轮 1639 + 新增 10 项边界专项 + 6 项强版本体专项，另有 1 项依赖诊断转为正向断言），失败 0、跳过 0。`dotnet test` 实测输出 `通过: 1655`。
- 导入器 Python **141/141**（`python -m unittest discover -s tests`，输出 `OK (skipped=41)`；41 项为既有的本地素材条件跳过，本轮未改导入器）。
- 阶段 32 原版审计 **5/5**（`NEWKOF_TERRY_AUDIT` 指向仓库根，`Ran 5 tests ... OK`）。
- 构建：`BattleCore` Debug 0 警告 0 错误；`NewKOF.csproj`（Godot 宿主）Debug 0 警告 0 错误。
- `git diff --check` 通过；`project.godot` 仍为 `2f4d1c2c5c1b088ce2607698690f176e10e34e50101c95633fee26cf4e95859b`；父级 `terry98-stage31-recovery-r2/default.fighter.json` 仍为 `52a4b108…f61586`（未覆写）。

### P0：1210 最后一个空中 tick

- `MoveAirMotion` 构造校验由 `2u̇ ≤ g·n` 改为 `2u̇ < g·n`：等号即最后一个空中 tick 恰好 Y=0（原版 F57 / tick 51），只有严格小于才是提前穿地。负高度、提前触地、零上速、零重力、倒置窗口仍逐项拒绝（专项 `AuthoredFlightContractAcceptsExactGroundTouchOnly`）。
- `FighterState.IsAirborne` 改为逻辑资格判定（空中/空中受击/空中防御，或招式内脚本空中运动）；`Validate()` 新增招式内脚本空中分支，并把空中受击在地面坐标的拒绝条件收紧为“垂直速度为 0”。
- `BattleSimulation.ApplySeparation` 的空中判定加入 `AuthoredAirMotion`；投技资格与待决投技检查改用逻辑空中资格；帧末统一清除离开招式的脚本空中标记。
- 10 项边界专项（`Stage32AirBoundaryTests`）覆盖：合法等号/非法穿地、完整 68 tick 轨迹与 tick 51/52 合同、边界 HitPause 不提前落地、全局 Pause 保持运动与时钟、近战与击飞两种受击反应、边界不推挤且不可投、边界快照重放逐帧一致、KO 冻结合法、普通跳跃/小跳不变式不变。

### P1：强版 1210/1215 本体

- `tools/Stage32Validation/build_strong_tackle.py` 由签名空挥/命中轨迹、固定 AIR 与父级配置生成 `data/imported-characters/terry98-stage32-tackle-r1`（默认 `default.fighter.json` `05ac9ae2…120e`、`default.binding.json` `22ca0df7…793d`；模式 2 `eca6f3ac…8c7`、`2985848a…a853`）。生成期断言原版 State/Action 时长、tick 51 高度与速度、7 个攻击窗口、Clsn1 区间、接触伤害序列 69/29/15/15/15/7。
- 6 项强版本体专项（`Stage32StrongTackleTests`）：配置合同、模式 2 隔离、原生指令进入 1210、飞行边界逐 tick、边界 tick 与 1215 首帧都不消费地面指令（缓冲保留）、末段窗口晚接触使用 `strongAir5` 的生成期载荷（`ExecutedTick=25`，接触时波动已变化）。

### 仍未通过

- 32A：强版 Helper（var(15)）与反制的专用动态字段未取证；本轮只有静态审计与既有通用快照字段。
- 32B：未做 NewKOF Vulkan 强版对照；晚接触只在 C# 真实模拟中证明，没有图形/实时证据。
- 32C：输入矩阵只验证“原生指令序列可进入 1210”、“边界 tick 与 1215 首帧都不提前消费地面指令（缓冲未消费）”与模式 2 隔离；强弱竞争、Power Wave/普通技/310 竞争、Helper 缓冲、输入过期、双席/镜像/换边均未逐项验收。
- 32D：运动边界与持久载荷有 C# 专项，但没有 Vulkan 级取消/反制/KO 生命周期。
- 32E/32F/32G：阶段 31 共存、真实 Vulkan、同种子、快照恢复图形夹具、六 JSON 确定性、像素夹具、完整审计实时 30/60 FPS、13C、14–26 冻结回放（542 对／65,069 逻辑帧／538,586 条权威记录）**全部未运行**。不得用旧日志或 verify-only 冒充。

本轮 DLL：`NewKOF.BattleCore.dll` `1382f508…025b`（Debug）。本地 WIP 提交在 `codex/stage32-hitdef-wip`，上一轮 `5091f1a` 保留为回滚点。

以下为上一轮历史记录，不计本轮通过数。

**阶段32尚未PASS，32A–32G正式通过0/7；未生成1210/1215预设，未推送，未开启阶段33。** 已在BattleCore真实接触路径修复执行时载荷，合成晚接触事件得到77，未启用配置仍得69；普通/削血分别锁存原始表达式，攻防和目标受击倍率在接触应用。Core/快照版本18。独立审查发现的确认/去重混用、固定反击上下文、恢复校验和反制后重执行问题均已修复并有回归测试。

本轮新运行：C# **1639/1639**、持久载荷+加载专项 **31/31**、导入器 **141/141**、原版审计 **5/5**、阶段31旧验证器 **8/8**；全部0失败0跳过。测试构建仅既有CS8600/xUnit2029警告。Godot Debug 0警告0错误。首次Python命令漏PYTHONPATH导致导入失败，日志保留；修正后全量141项通过，未将失败命令算成功。

直接阶段31 Vulkan：`1200-205-window-23` 和 `1200-air-held-back` 两场、sprite/plain各一次均通过（2219、2343权威行）；前者第二次接触L41，后者L28/34/41/48四次Hit保持。输出 `local-mugen/stage32-p0-stage31-direct-20261202`；不是headless，也不是完整阶段31门禁。固定13场原版签名、物理输入、ZIP/Manifest/父六JSON重新核验通过，project.godot保持指定SHA。新证据与候选DLL指纹见 `tools/Stage32Validation/continuation-p0-evidence.json`，12-01索引未覆盖。

新阻塞已由原版签名与依赖测试复现：1210最后有效tick51在Y=0仍为空中，tick52才进1215。当前MoveAirMotion拒绝终点等号，FighterState也拒绝该姿态。不得提前落地或改短动作；详情见STAGE32_REFERENCE.md末节。此依赖诊断通过不代表运动已支持。强版专用Helper/反制动态字段和完整输入/取消矩阵仍缺失；静态指令仍为默认~F,D,DF,y，独立Helper var15，模式2不进1210，不能把这些静态事实冒充动态验收。

32A部分（求值合同/来源），32D部分（合成生命周期）及32G单测构建有进展；32B/32C完整强版、32E完整共存矩阵、32F全部以及最终32G历史回放尚未通过。本轮未运行542对/65069帧/538586行冻结回放、六JSON、像素夹具、同种子和实时30/60，不计旧日志、不用verify-only代替。下一步先解决脚本空中终点合同，再接入1210/1215、补专用原版取证与强弱共存，最终稳定候选集中运行32A–32G。

本地WIP保存在 `codex/stage32-hitdef-wip`，正式main及origin/main tracking仍为指定b565d5f基线。本轮直连 `git ls-remote origin refs/heads/main` 返回 Connection reset，不能声明已重新验证远端main；没有执行推送。最终WIP提交见该分支HEAD。

以下为上一轮历史记录，不计本轮通过数。

2026-12-01：**尚未 PASS，32A–32G 正式通过 0/7。** 阶段 31 的正式 PASS 不变。本轮交付为强版 1210/1215 依赖审计与最小复现，没有强版本体预设，没有提交或推送正式候选。

- 32A 部分完成：固定原包、CMD、Helper、全部三个相关 Action、入边/出边静态权限及 13 场新原版运行已核验。强版根/Helper 只读字段、完整反制与取消窗口仍未完成取证。
- 32B–32E 未验收：发现通用持久 HitDef 参数快照和命中资格生命周期缺口；当前接触时动态求值在真实晚接触复现中得到不同伤害。未以删段、固定伤害、修改原脚本或降低比较要求替代。
- 32F 未运行：没有阶段 32 NewKOF Vulkan、双视觉、像素夹具、同种子及完整审计实时 30/60 FPS 通过记录。
- 32G 仅构建/单测部分完成；13C、14–26 冻结回放、阶段 27–31 定向图形回归未运行，不能使用旧日志计入本轮。

实际命令、结果与哈希见 `local-mugen/stage32-*` 及 [原版参考](STAGE32_REFERENCE.md)。后续收口必须在最终实现和配置稳定后重新运行门禁。本轮新生成 DLL 与阶段 31 封存 DLL 指纹不同，不按源代码未变而复用旧构建的通过记录。

本轮实际验证：BattleCore Debug、Godot Debug 均 0 警告/0 错误；测试工程 0 错误，仅既有 ThrowTests.cs:284 的 CS8600 和 CombatEventTests.cs:207 的 xUnit2029。C# 全量 **1607/1607**（其中新增1项依赖诊断）、导入器 Python **141/141**、阶段31验证器 **8/8**、本轮审计专项 **5/5**，均实际执行，无跳过。13个原版探针重新校验通过。PowerShell驱动语法和 `git diff --check` 通过。指纹及逐场轨迹SHA见 `tools/Stage32Validation/evidence-index.json`。

本轮 Godot DLL SHA-256 `3dc81b6e1657956ea21d8299ca0a0a90a59d88a20cc239da77744d7071d5985a`，核心 `d605df63df0f5628f1457c3b8fe0df775443a344db7e8dcb1547a72e911e7b07`。`project.godot` 仍为 `2f4d1c2c5c1b088ce2607698690f176e10e34e50101c95633fee26cf4e95859b`，父级六份JSON未变。

开工时本地分支main、HEAD、origin/main与直连查询的GitHub main均为 `b565d5f294ffe36d69c24519016752100a27d709`，无增量、无待保存的用户改动。结束时本地HEAD与origin/main仍为同一SHA；末次GitHub直连重查发生 Connection reset，未把本地tracking ref冒充该次远端重核成功。当前工作区保留本轮审计、文档、诊断测试和通用采集驱动的可选物理场景参数；未提交、未推送，未进入下一阶段。

依赖诊断 C# 测试验证“现有计算得到 69，原版保留操作数得到 77”，没有断言当前系统已经支持强版。测试通过不能消除该依赖，也不能将任何正式门禁改为 PASS。
