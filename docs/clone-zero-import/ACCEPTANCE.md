# 假零（Clone Zero / CloneZero2000）导入 · 第一阶段验收

- 工作树：`build/isolated/clone-zero`
- 分支：`codex/clone-zero-import`
- 基线：`origin/main` = `8923bbe`
- 复用：R19Q 假零素材、绑定审计、提交 `a29be06`（已 cherry-pick 到本分支，本地资产未重复解包）
- 可见性：`data/roster.json` 中 `CloneZero2000.hidden` 保持 `true`
- 候选包：`C:\Users\32360\Desktop\NewKOF\build\clone-zero-candidate-20261225`（独立暂存包，未合并 main、未覆盖正式包；`check_windows_package.py` 验证通过：1333 个资源条目、7 个角色，报告见候选包内 `resource-verification.json`）

## 1. 原包核对与修复

原包：`local-mugen/r17/raw/clone-zero-2000/V1.3克隆Zero（2000版）`
（`Zero2k0Boss.def` / `Zero2k0.cmd` / `Zero2k0.cns` / `Zero2k0_common.cns` / `Zero2k0_-2.cns` / `Zero2k0.air` / `Zero2k0.sff`）。

素材审计（复用 R19Q 像素/尺寸/哈希审计，重跑于本分支）：

- `visual.pixelMismatch = 0`、`dimensionMismatch = 0`、`rawFileMismatches = []`
- `binding.issueCount = 0`，`presentation` 无缺失/悬空动画或状态
- 证据：`docs/clone-zero-import/asset-audit.json`

本轮修复的绑定问题：

| 项目 | 修复前（R19Q） | 修复后 | 源码依据 |
| --- | --- | --- | --- |
| 蹲姿 `crouch` | action 0 + `silhouetteColor=#ff00ff`（着色器常驻紫色剪影） | action 11（源 AIR 真实帧；源包无独立蹲姿图，AIR 11 本身复用 group 0 站立帧） | `Zero2k0.air` Action 11 |
| 站立防御姿态 `guard` | action 150（防御受击抖动帧） | action 130（guard-ready 姿态） | `Zero2k0_common.cns` State 130 `ChangeAnim 130` |
| 站立防御受击 `block_hit`（新增） | 复用 `guard`（150） | 新增 action 150，`presentation.states.Blockstun = block_hit` | State 150/151 `anim=150` |
| 蹲防受击 `guard_crouch` | action 151 | 保持 action 151 | State 152/153 `anim=151` |
| 动作/招式绑定 | 12 个普通技占位 | 17 个普通技 + 2 个投技指令，逐一对应源 State/AIR Action | `tools/CloneZero/build_clone_zero.py` 表 |

## 2. 已实装并通过实测的招式

12 个普通拳脚按源 CMD 距离/空中分支展开为 17 个可触发招式（含近/远版本与 jCD），另有 C/D 两个投技指令（同一时间线）。全部通过 BattleCore 模拟测试与 Ikemen 原生对照（`tools/CloneZero/native_compare.py`，结果见 `native-probe.json`）。

| 源 State | 招式 | 指令 | 起手/生效/收招 | 伤害（普通/反击） | 硬直 | 防御硬直 | 停顿（命中/防御） | 击退 | 回气（攻/受） | 防御高度 | 原生伤害 |
| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |
| 200 | 5A 远 | 5A | 3/4/7 | 56 / 69 | 11 | 9 | 0,1 / 0,1 | 5.75 | 62 / 20 | Mid | 56 |
| 205 | 5A 近 | 5A | 3/4/7 | 56 / 69 | 11 | 9 | 0,1 / 0,1 | 5.75 | 62 / 20 | Mid | 56 |
| 210 | 5C 远 | 5C | 13/5/16 | 125 / 146* | 19 | 18 | 44,44 / 32,30 | 10.35 | 125 / 20 | Mid | 125 |
| 215 | 5C 近 | 5C | 6/5/16 | 125 / 146* | 19 | 18 | 44,44 / 32,30 | 10.35 | 125 / 20 | Mid | 125 |
| 220 | 5B 远 | 5B | 3/4/14 | 56 / 69 | 11 | 9 | 0,1 / 0,1 | 5.75 | 62 / 20 | Mid | 56 |
| 225 | 5B 近 | 5B | 3/3/13 | 56 / 69 | 11 | 9 | 0,1 / 0,1 | 5.75 | 62 / 20 | Mid | 56 |
| 230 | 5D 远 | 5D | 7/11/30 | 118 / 132 | 击飞 | 18 | 11,11 / 11,9 | 击飞 8/4.5/0.4 → 倒地29/起身27 | 125 / 20 | Mid | 118 |
| 235 | 5D 近 | 5D | 5/10/24 | 118 / 132 | 19 | 18 | 11,11 / 11,9 | 10.35 | 125 / 20 | Mid | 118 |
| 400 | 2A | 2A | 3/4/25 | 56 / 69 | 11 | 10 | 11,11 / 11,9 | 5.75 | 62 / 20 | Low | 56 |
| 410 | 2C | 2C | 13/5/16 | 125 / 146* | 19 | 18 | 44,44 / 32,30 | 10.35 | 125 / 20 | Mid | 125 |
| 420 | 2B | 2B | 3/4/25 | 49 / 63 | 11 | 10 | 11,11 / 11,9 | 5.75 | 62 / 20 | Low | 49 |
| 430 | 2D | 2D | 9/5/27 | 118 / 132 | 击飞 | 18 | 11,11 / 11,9 | 击飞 2/8.5/0.55 → 倒地31/起身27；防御击退 10.35 | 125 / 20 | Low | 118 |
| 600 | jA | jA | 3/12/1 | 69 / 83 | 11 | 10 | 11,11 / 11,9 | 5.75 | 62 / 20 | High | 69 |
| 610 | jC | jC | 3/12/1 | 118 / 132 | 19 | 10 | 11,11 / 11,9 | 5.75 | 125 / 20 | High | 118 |
| 620 | jB | jB | 3/12/1 | 69 / 83 | 11 | 10 | 11,11 / 11,9 | 5.75 | 62 / 20 | High | 69 |
| 630 | jD | jD | 3/12/1 | 125 / 125 | 19 | 10 | 11,11 / 11,9 | 5.75 | 125 / 20 | High | 125 |
| 640 | jCD | C+D（空中） | 3/12/1 | 132 / 132 | 击飞 | 22 | 11,11 / 11,9 | 击飞 8/4.5/0.4 → 倒地29/起身27；防御击退 4 | 166 / 20 | Mid | 132 |
| 800 | 投技 C | 前/后 + C | 1/1/52（总 54） | 187（第 49 tick） | 捕获 53 tick | — | 0 | 释放 (4,6)/重力0.4，世界方向朝投技者身后 | 0 / 0 | 不可防御 | 187 |
| 800 | 投技 D | 前/后 + D | 1/1/52（总 54） | 187（第 49 tick） | 捕获 53 tick | — | 0 | 同上 | 0 / 0 | 不可防御 | — |

`*` 5C/2C 反击伤害引擎为 146，源公式 `Ceil((18+3)*1000/145)=145`，差 1 点；原因与最小运行时能力见 `BLOCKED_CAPABILITIES.md` 第 1 条，未用常量写死掩盖。

### 移动 / 防御 / 受击 / 倒地 / 起身

- 移动（`movement`）：前进/后退 789/256；预跳 5；小跳 6.6；大跳 8.8；重力 0.55；水平跳速 2.65；跑步 1621/256、起步 3、收步 3、最短 13、双击窗口 10；后撤 9.2/4.2、重力 0.6、衰减 0.946、起步 3、落地 5；下+跳前缀窗口 18；影跳水平倍率 84/53；地面受击/防御摩擦 17/20、末帧 3/5、蹲防/蹲受 41/50；`forwardGuardDistance=150`；各招式 `guardThreatFrames` 按源 `AttackDist(0)` 的 `AnimElem` 换算。
- 防御：站防/蹲防/空中受击姿态绑定与 Low/Mid/High 判定按源 `guardflag`；原生验证 2A 破站防、jA 破蹲防、其余对应姿态可防；防御硬直与原生逐帧一致。
- 受击/倒地/起身：命中→5000/5001（或击飞）→倒地→起身，BattleCore 通用状态时长与原生一致（见第 3 节）；绑定 `hurt=5000`、`air_hurt=5050`、`knockdown=5110`、`wakeup=5120`。
- 投技：`Throw800C/D` 使用 `ThrowTimeline`（捕获 53 tick、第 49 tick 伤害 187、偏移表按 810 TargetBind + 820 击飞位移、释放进入 AirHitstun），原生时序对照见下。

### 取消

- 按 `Zero2k0.cmd` 普通技互相取消路由实现：5A（200/205）→ 5A/5B（近/远版本按距离优先）、接触后 5A/5B/2A/2B；命中/防御确认窗口用 `maximumContactAge=8`，空挥窗口 7..13。
- 5B/5C/5D/2C/2D/全部空中技无普通技取消（与 CMD 一致）。
- 2A/2B 的 `!MoveContact` 空挥专用再取消无法表达，未伪造；见 `BLOCKED_CAPABILITIES.md` 第 8 条。

## 3. Ikemen 原生实测对照

工具：`tools/CloneZero/native_probe.py` + `native_compare.py` + `analyze_native.py`，复用 R19T 带插桩的隔离 Ikemen 运行时；P1/P2 均为原版假零（P2 无输入或仅防御），由临时 stage 的 `p2startx` 控制距离，不修改正式引擎与 R19 工作树源码。原始摘要：`docs/clone-zero-import/native-probe.json`。

已逐项核对通过：

- 17 个普通技的命中伤害（见上表“原生伤害”列）全部与引擎一致；命中/防御/空挥入口、距离分支、近/远版本选择一致。
- 逐帧时序一致（从命中帧到恢复，以及从防御帧到解除）：
  - 5A 200 命中 12 帧 / 防御 10 帧；5C 210 命中 63 / 防御 48；2A 400 命中 22 / 防御 19；5D 235 命中 30 / 防御 27；2D 430 防御 27。
  - 击飞总时长：5D 230 命中→站立 91 帧；2D 430 101 帧；jCD 640 91 帧。
  - 投技：抓取后第 49 帧伤害 187、第 53 帧释放、抓取→站立 162 帧。
- 左右换边（P1 朝左镜像命中与击退方向）、墙角钳制、死亡结算（血量归零触发 KO/RoundEnded）、命中/防御/空挥覆盖由 `tests/BattleCore.Tests/CloneZeroImportTests.cs` 验证。
- 移动实测：步行位移 3.082/帧；小跳初速 6.6、大跳 8.8；跑步与后撤状态序列由测试覆盖。

与原生仍存在的已知差异（均已登记，未伪造为一致）：

- 5C/2C 反击伤害 146 vs 原生 145（Ceil 取整）。
- 5D/jCD 的源 `p2stateno 231/232` 自定义受击动画被引擎通用击飞/倒地/起身替代；总时长与初速/重力已对齐，但 232 的 29 帧滑行与对应 AIR 动画未播放，水平位移略小。
- 2D 的 5070/5071→5110 流程用通用击飞/倒地近似，总时长 101 帧对齐，落地后无 5110 滑行位移。
- 投技 810 后半段（第 54..77 tick）在锁定结束后不再播放；源 800 空挥转入 215/235 由输入保留回退直接进入普通技近似（少 1 tick 状态 800）。
- 蹲防待机姿态（源 State 131）与防御进出状态（120/140）未在引擎中单独呈现；站防待机、受击、蹲防受击已绑定 130/150/151。
- 受击动画不区分源 `animtype`（统一使用 5000 的 `hurt` 绑定）。
- 其余变量/模式/优先级/墙角反推等见 `BLOCKED_CAPABILITIES.md`。

## 4. 必杀 / 超必杀 / MAX 路由审计

按 `Zero2k0.cmd` State -1 实际路由逐条审计 16 条非普通技路由（250 吹飞、255 防御取消吹飞、260/265 幻魔刻翔、700/750 紧急回避、900 反击模式、950 装甲模式、1000 斬風燕破・叛鏡、1100 斬風燕破・殺魔、1200 斬風燕破・凰牙、1300 斬風燕破・翔覇、1400 疾火煌陣、1500 魔舞紅躁、2000 獄鎖斬陣、2100 白羅滅精），全部判定为阻塞并记录源码行号证据与所需最小运行时能力：

- 证据：`docs/clone-zero-import/specials-audit.json`
- 结论：第一阶段未为任何必杀/超必杀/MAX 伪造占位招式；`CloneZeroImportTests.UnsupportedSourceMechanicsArePinnedNotSilentlyFaked` 断言不存在伪造的 PowerCost/MaxMode/SuperTier/Projectile 招式。

## 5. 阻塞能力、精确源码证据与可执行回归

详见 `docs/clone-zero-import/BLOCKED_CAPABILITIES.md`。每条均包含源码文件/行号、所需最小运行时能力与对应回归测试名；共享 BattleCore/导入器改动需求已按约定留给小月对接，本分支未修改 BattleCore 共享内核。

## 6. 复现步骤

在 `build/isolated/clone-zero` 下执行：

```powershell
# 1) 由只读原包解析/AIR 重新生成角色配置、绑定、表现与 profile 副本
python tools\CloneZero\build_clone_zero.py

# 2) 素材/绑定/表现审计（复用 R19Q 审计器）
python -c "import sys,json; sys.path.insert(0,r'tools\R19Q'); sys.path.insert(0,r'tools\R17'); sys.path.insert(0,r'tools\MugenImporter'); import audit_characters as a; from pathlib import Path; r=a.audit_character('clone-zero-2000','CloneZero2000','克隆零',Path('.').resolve()); Path('docs/clone-zero-import/asset-audit.json').write_text(json.dumps(r,ensure_ascii=False,indent=1)+'\n',encoding='utf-8'); print(r['visual']['pixelMismatch'], r['binding']['issueCount'])"

# 3) 必杀/超必杀/MAX 路由审计
python tools\CloneZero\audit_specials.py

# 4) 单元/模拟回归（含 CloneZero 专项与全量 BattleCore）
dotnet test tests\BattleCore.Tests\BattleCore.Tests.csproj -c Release --nologo

# 5) Ikemen 原生对照（复用 R19T 隔离运行时，首次会写入临时 stage/char 副本）
python tools\CloneZero\native_compare.py
python tools\CloneZero\analyze_native.py

# 6) 导出独立候选包（不覆盖正式包）
.\tools\CloneZero\export_candidate.ps1 -Godot 'C:\Users\32360\Desktop\Godot_v4.7.2-stable_mono_win64\Godot_v4.7.2-stable_mono_win64_console.exe' -OutputDirectory 'C:\Users\32360\Desktop\NewKOF\build\clone-zero-candidate-20261225'
```

测试结果：`BattleCore.Tests` 全量 4512 通过（含新增 `CloneZeroImportTests` 53 项、更新后的 `R17CharacterIntegrationTests` 13 项）。

## 7. 提交记录

见 `git log --oneline origin/main..codex/clone-zero-import`（提交信息内注明各阶段内容）。
