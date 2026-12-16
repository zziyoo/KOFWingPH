# R16 完整对战流程与体验验收（2026-12-16）

基线 `42d08998044fecc8f891e96f013a464bbdd8688d`。实际工程 `C:\Users\32360\Desktop\NewKOF`，正式交付目录 `build/windows`。工作区原先无修改；沿用现有工程、战斗规则、R13 缓存预热、R14 AI、R15 训练/出招表，不新增 EX 或角色编辑器。

## 已修复

1. **3v3 重新选人**：R15 正式包真实按键复现日志 `build/r16-before-team/game.log`：主菜单 → TeamSelect → StageSelect → Versus → Battle → 暂停 index=2 → **CharacterSelect**。`BeginSelection(Team)` 现在统一分派到 `BeginTeamSelection`，同时修复暂停与结算两入口。
2. **3v3 选图取消**：原先所有模式固定退回 CharacterSelect；现在按模式返回 TeamSelect/CharacterSelect 并解除双方确认。
3. **退出清理与重赛输入边沿**：`FreeBattle` 即使没有旧场景也清理 HUD、暂停、训练菜单、开场标记、事件去重和组队 HUD 缓存；断开旧音效委托、停止/移除/排队释放战斗节点。返回主菜单统一清理并恢复菜单模式与地图索引。结算重赛通过 `Go` 重置菜单边沿，保留角色、队伍顺序、舞台和设置规则。
4. **角色名册扩展**：原来按角色总数横向铺满两张角色面板；改为双方独立两项分页、索引/总数提示。Selectable 名册只构建一次；仅一名角色时修正三人队默认索引，空/全隐藏名册明确报错。名册不需要修改选人代码。
5. **3v3 VS 与中文提示**：VS 头像/立绘读取各队首发，队伍按出战顺序分三行显示；比分、交锋、剩余人数、时间结束/平局等使用本地化。组队操作说明分两行，消除未格式化的“位置 {0}”；动态长字段限制在标签范围内。

## 规则与接口

- 组队规则沿用原实现：胜方保留实际体力、新队员满血；KO/超时淘汰败方，双方 KO/时间平局同时淘汰一人，最后双方耗尽为 TeamDraw。能量沿用原有席位继承，不改战斗规则。
- 每次换人重新绑定 roster/AI/input/动画，重建 BattleState、InputBuffer、Scheduler；攻击、飞行道具、硬直和方向历史不跨场。
- 新增只读 `--ui-flow-audit`（屏幕/队伍/体力/能量/计时/暂停/回合/节点数）和真实按键流程驱动；不会强制 KO 或改写结算。
- `--ui-roster=<绝对路径>` 仅用于临时测试名册；1/3/41 人夹具使用唯一 ID，复用既有战斗数据和美术。正式名册与角色资源不被测试改写。
- 外部编辑器接口说明补入 [CHARACTER_AUTHORING.md](CHARACTER_AUTHORING.md)。名册 v1、角色 schema v2、AI/动态出招表 API 不变。

## 已验证

- C# 全量 **3566/3566**，0 跳过：`dotnet test tests/BattleCore.Tests/BattleCore.Tests.csproj -c Debug`，基线与最终各一次；最终日志 `build/r16-final-csharp.log`。
- Python 导入器全量 **141/141**，0 跳过：设置 `NEWKOF_TERRY_AUDIT=<repo>`、`PYTHONPATH=tools/MugenImporter` 后运行 unittest discover；日志 `build/r16-python.log`。
- R14 AI 核心审计 **60 场景、244092 帧 + 29 满气/合成场景**，对比 `docs/r14/ai-audit-new.json` 排除 elapsed/allocated/msPer/kbPer 字段后深度完全一致。KO 23、无效指令 67、不足气超杀 0、连招 316/291；证据 `build/r16-ai-consistency.json`。
- 正常 KO、双方 KO、时间判定、平局、超杀/飞行道具结算、体力继承、末员淘汰与旧飞行道具/输入清理：现有 BattleCore 全量测试回归通过。此项不等同于所有情况均完成正式包人工图形验收。

## 包验收、性能与指纹

- 流程自动化 **19/19**：四模式暂停重开/重新选人/选图取消/换图重入/主菜单，三对战模式 × 三结算出口，1/3/41 人名册 × 普通/组队完整入场。全为真实 Vulkan 导出包、正常按键事件；测试导航用固定 60 Hz 时间步并关闭测试进程 VSync，不改变正式游戏帧率。候选提升至正式目录后四文件保持完全一致。
- 正式目录追加导航 **2/2**：41 人末页与首尾循环、P1/P2 独立焦点、同角色镜像、确认后取消清除 ready；3v3 指定槽位变更与合法重复队员、原样保存出场顺序。960×540 / 1280×720 / 1600×900 有界截图，人工查看 960 与 1600 名册截图无溢出；长卡片文字可能截断。
- 正式目录 KO **4/4**：普通轻拳、飞行道具能量波、超杀能量喷泉、一人连续击败对队三人。使用现有 `--hp=1` 加快结算，超杀 `--power=1000`；运动/指令/命中/演出/淘汰均走真实战斗路径，不直接设置结果。双方 KO 仍仅由核心测试覆盖。
- Python 额外回归：Stage32 **13/13**；Stage31 **8/8**。首次 Stage31 2 项因旧 D 盘路径缺失失败，改为真实本地记录或 `NEWKOF_MIRROR_REFERENCE`，没有跳过测试、放宽断言或伪造原版日志。Python 合计 **162/162**。
- R15 正式包回归 **16/16**：练习基础/训练菜单/位置状态重置/直接续练/连续进入/录制回放/假人 AI/四种防御/出招表/输入测试退出/960 与 1600 分辨率。`docs/r16/r15-regression-summary.json`，设置与键位哈希前后一致。
- 正式包键位自检 **failures=0**，退出码 0；自检持久化使用独立临时文件。重验用户两个配置文件与本轮基线完全一致。
- 首轮有界 123 秒采集实际完成 12 次连续进入；旧驱动在达到 cycles 后直接 return，永远不输出它的 done 分支，导致新增验证器首轮误报。原失败与数据保存在 `build/r16-final-lifecycle`，新验证器要求逐一出现 cycle=1..12 / running=True，不改游戏源代码、不忽略缺失周期。后续独立 **603.5 秒观察通过**：包含 12 次连续进入和后段持续假人 AI 实战，退出码 0、设置不变、积压 0、卡顿 0、错误 0；菜单节点 73–75，未随循环递增。120–180 秒与 540–600 秒窗口：私有内存中位数 **1557.04 → 1555.80 MiB**，工作集中位数 **899.36 → 857.18 MiB**，句柄 **1023–1036 → 1023–1025**。峰值工作集 909.97 MiB、峰值私有内存 1569.98 MiB。采样见 `docs/r16/lifecycle-summary.json`、`resource-trend.json`。这是有界观察，不能推断多小时无泄漏。
- 最后追加正式目录 **同一进程跨模式 1/1**：双人 → 主菜单 → 单人 → 主菜单 → 3v3 → 主菜单 → 练习 → 主菜单，含换图；每次 Battle 都实际推进、未暂停，各主菜单检查旧 battle/intro/pause 均清除。总计本轮包用例 **42/42**（19+2+4+16+1），另外有 12 次连续进入和键位自检。
- 纹理、预热音效和表现定义缓存按 R13 设计跨场保留；退出不要求进程内存回到启动前。观察未发现旧场景节点累积，但尚未验证 41 套不同正式美术同时加载的内存峰值（合成名册复用现有美术）。

### 性能：保留失败样本，不扩大门槛

| 样本 | 进战 ms（含重复入场） | 首 90 帧最大 ms | 战斗最低 FPS | 积压 | >阈值卡顿 | 原门禁 |
|---|---|---|---|---|---|---|
| R16 正式目录首次 first-60 | 190.028 | 24.395 | 50 | 0 | 40.086 ms ×1 | 通过 |
| R16 首批 reenter-60 | 202.368 / 20.566 / 21.093 | 29.106 | 45 | 0 | 42.507 ms ×1 | **失败** |
| R16 首批 first-high | 181.273 | 13.391 | 140 | 0 | 49.048 ms ×1 | 通过 |
| R15 保留包对照 first-60 | 212.842 | 24.404 | 48 | 0 | 42.349 ms ×1 | **失败** |
| R15 对照 reenter-60 | 83.910 / 6.907 / 7.242 | 16.780 | 55 | 0 | 0 | 通过 |
| R16 后续 first-60 | 83.334 | 16.752 | 56 | 0 | 0 | 通过 |
| R16 后续 reenter-60 | 83.758 / 6.903 / 8.194 | 16.704 | 55 | 0 | 0 | 通过 |

同机 R15 对照也出现初始波动，R16 后续稳定表现与 R15 接近；不足以证明波动的唯一原因，更不能称首次样本全部通过。三份原始摘要见 `docs/r16/performance-*.json`，完整日志在对应 `build/r16-*` 目录。未降低画质、逻辑帧率或扩大丢帧/性能门槛。首批正式目录启动前已执行候选包测试，因此这些是首次进程/目录样本，**不宣称已清空系统文件缓存**。

### 正式包四文件 SHA-256

正式目录 `build/windows`；唯一活动回退目录 `build/windows-rollback` 是本轮开始时的 R15 正式包（PCK `2abd1add…`），用户设置与键位不搬动、不覆盖。

| 文件 | SHA-256 |
|---|---|
| NewKOF.exe | `3536f30bd2c88886202bbc2d5b487d808d97b9f3d2c05434f357709c18ec234b` |
| NewKOF.pck | `344f225ece967baf0c13d9b66e80dd195303568b2dfa60caaf43d8459eaa4e53` |
| data_NewKOF_windows_x86_64/NewKOF.dll | `58a794d9172d4378e54106602f4bef07c22d9ac143b985350cabb5563c27060c` |
| data_NewKOF_windows_x86_64/NewKOF.BattleCore.dll | `c9cbd2bd55983acea7dac751273fbb3eb8b221d12a5a11e804b495d855840209` |

联合指纹 `6ed5ae1ef03f7a0dadb47df9fe527a483799406daf6fe677a6aff1ffd296d008`，采用 `performance_first_entry.py` 的按文件顺序拼接 `文件名:哈希`、行间换行再 SHA-256。R15 练习验收脚本使用另一种仅拼哈希的联合算法，交叉校验以四个原始哈希为准。

自动审批拒绝删除旧 R14 回退目录；为保护现有包，将它保留为 `build/r14-rollback-archive-r16` 历史归档。本轮未完成删除所有额外历史包的清理要求；没有把历史归档冒充唯一物理副本。


## 未验证与仍存在的限制

- 尚未完成多小时/整夜游戏压力测试；有界重复进入测试不能证明长期内存稳定。
- 未对全部角色、全部超杀/飞行道具 KO 组合进行正式包逐项人工音画验收；这部分只有既有核心回归和本轮自动化覆盖到的路径证据。
- 未对所有键盘硬件/手柄、非标准超宽屏、DPI 缩放组合进行人工测试；截图仅代表记录的分辨率与名册。
- **仍存在**：首次进程/目录运行有 40–49 ms 卡顿及 45 FPS 的失败样本，R15 同机对照也出现；本轮没有确定唯一根因，不能宣称性能门禁全通过。
- 首次启动测量保留原始数据，但未清除操作系统文件缓存，也未取得安全扫描/磁盘 ETW 跟踪，不能将波动确证归因于安全扫描。R15 移包后的 **197–308 ms** 历史数据保留，不用本轮热结果替换。
- R15 既有限制保留：录制上限 3600 逻辑帧、出招表条件最多两行。极长自定义名称在固定标签内截断，防止遮挡；未知角色若未提供表现配置，战斗动画使用既有占位回退。

### 复验命令

```powershell
dotnet test tests/BattleCore.Tests/BattleCore.Tests.csproj -c Debug
$env:NEWKOF_TERRY_AUDIT=(Get-Location).Path
$env:PYTHONPATH='tools/MugenImporter'
py -3.11 -m unittest discover -s tools/MugenImporter/tests -p 'test_*.py'
py -3.11 -m unittest discover -s tools/Stage31Validation -p 'test_*.py'
py -3.11 -m unittest discover -s tools/Stage32Validation -p 'test_*.py'
py -3.11 tools/Stage31Validation/r16_flow_check.py --package-dir build/windows --output build/r16-new-flow
py -3.11 tools/Stage31Validation/r16_navigation_check.py --package-dir build/windows --roster build/r16-new-flow/fixture-41/roster.json --output build/r16-new-navigation
py -3.11 tools/Stage31Validation/r16_mode_cycle_check.py --package-dir build/windows --output build/r16-new-modes
py -3.11 tools/Stage31Validation/r16_ko_check.py --package-dir build/windows --output build/r16-new-ko
py -3.11 tools/Stage31Validation/r15_practice_check.py --package-dir build/windows --output build/r16-new-practice
py -3.11 tools/Stage31Validation/r16_lifecycle_check.py --package-dir build/windows --output build/r16-new-soak --seconds 600 --active-ai
py -3.11 tools/Stage31Validation/performance_first_entry.py --package-dir build/windows --output build/r16-new-performance --expected-fingerprint docs/r16/package-fingerprint.json --only first-60 --only reenter-60 --only first-high
```

输出目录必须为新目录。Stage31 的记录输入路径可通过 `NEWKOF_MIRROR_REFERENCE` 指向真实 headless `duel.log`（同目录须有 `.args.txt`）；缺失记录仍报错，不跳过测试。内存探针依赖现有 `psutil`。

## 提交与下一阶段

源代码提交 `2d6391d`；验收记录、证据与跨模式测试由本文件所在后续提交归档。交付推送到 `origin/main`，远端 HEAD 在推送后通过 `git ls-remote` 核对。下一阶段为角色扩展流程验证与接口定型：以新角色端到端接入验证名册、表现配置、AI 和动态出招表，不另建编辑器 UI。
