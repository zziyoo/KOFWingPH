# R19-P：正式版特瑞素材完整性修复验收

基线为远端 `main` 的 `ee001ba`（与 `85d0932` 同树，正式包仍为 `build/windows`）。独立分支 `codex/r19p-terry-assets` 从 `ee001ba` 建立；本轮未合并 `main`、未覆盖正式包，未修改共享 BattleCore、指令或伤害规则。原包为本地授权 `local-mugen/terry.zip`（SHA-256 `299203338248952735fd33b4951aba84b39580123290abd8ac70387580ff4698`），未提交 ZIP、SFF、图集或任何提取像素。

## 1. 根因分类与处置

| 类别 | 实测（三模式绑定闭包） | 处置 |
|---|---|---|
| 原包确实缺失 | 10 个 SFF 精灵键 / 126 帧 / 113 个动作：`198,0`–`198,4`（动作 177）、`8210,30`、`8220,99`（5 动作）、`8240,99`、`8300,99`（104 动作）、`9999,0`。当前可玩三模式的已绑定剪辑对这些键引用数 **0**。另外状态 750 的 Explod 动画 751 在源 AIR 中无动作块。 | 保留缺失记录，不用其他键、其他角色或猜帧补造；见 [asset-audit.json](r19p/asset-audit.json) 的 `sourceMissingKeySummary` / `sourceMissingBoundKeys=[]`。 |
| 已导入却未绑定 | ① 两模式 binding 均已定义 `buster_burst`（Action 3201）与 `buster_burst_b`（Action 3202），但 `effects` 未引用；源 State 3200/3250 在 AnimElem 11（tick 35）生成 Explod 3201/3202。② 模式 2 弱波 `TerryPowerWave1070` 缺少 `projectileEnd_*` 绑定，而模式 2 强波已有；源 State 1075 的 Explod 1075 对弱/强波共用，模式 1（RB2）复用模式 2 绑定。 | 在正式 binding 中恢复：Buster Wolf 突进/MAX 变体在 tick 35 绑定两段爆花（源时长 20/28）；模式 2 弱波补 `projectileEnd_TerryPowerWave1070 -> Action 1075`。由 `tools/R19P/apply_asset_bindings.py` 幂等生成，仅改表现绑定。其余源 Explod（如 6061、6040 尘土）属于此前未接入的演出合同，本轮不改，避免扩大既有表演范围；状态 750 的 751 动作源内缺失，仅记录。 |
| 渲染取色错误（黑色剪影） | 旧导入按 legacy 策略把共享调色板精灵整体套用 `act01`；`act01` 只定义角色区 0–14，特效区 16–111 全部为黑。旧 `fix_effect_palette.py` 只修复了部分组且仅替换“整块全黑”的精灵，因此波浪/火焰/冲击仍是黑剪影，`sdm_flash_b`（7001）还留下大片黑洞。错误不在“目录里有没有图”，实际正式包 PCK 里的图集同样是黑图。 | 扩展 `tools/MvpEValidation/fix_effect_palette.py`：直接从原 ZIP 读取 SFF 与 `act03.act`，对效果组逐精灵按源像素重解码并只回写有变化的区域。两模式各重绘 100 个精灵区域（共 200），涉及组 1010/1020/1021/1101/1102/1410/1701/3001/7001/7010/7011；角色组（如 3210）与独立调色板组（7000）保持不动。 |
| 源内合法黑像素 | 1021,0（Action 1075 第 0 帧）使用索引 94，在所有源 ACT 中均为黑；7011 的 8/14/15 同样在 `act03` 中没有彩色替代。 | 明确保留，不伪造颜色、不用其他角色素材。 |

图集重绘前后对比见 [windows-evidence.json](r19p/windows-evidence.json) 的 `paletteRepair`；修复后审计三模式（Default / Mode 2 / RB2）绑定剪辑 0 个缺失帧、0 个空精灵、0 个可修复黑精灵、0 个投射物剪辑缺口，见 [asset-audit.json](r19p/asset-audit.json)。

## 2. Windows Vulkan 实测（修复前正式包 → 修复后候选包）

修复前使用正式包 `build/windows`；修复后使用由修复源码导出的独立候选 `build/r19p-candidate/NewKOF.exe`（PCK 资源门禁 1290 条目、389 引用、7 角色全部通过；资源报告 `resource-verification.json`）。两个包的四文件 SHA-256 与大小记录在 [windows-evidence.json](r19p/windows-evidence.json) 的 `packages`。所有运行使用隔离用户目录、固定 60 Hz 逻辑步长，仅用于功能/画面验证，不作为性能成绩。

共 **41 个真实输入场景**，修复前后均完成日志与截图采集：

- 能量波矩阵 **33**：Default / Mode 2 × P1/P2 席 × 26A/26C × 命中/防御/空挥（24）；Default / Mode 2 换边后向左 26A/26C（4）；模式 1（RB2）5 场：P1 弱命中、弱空挥、强命中、强空挥、P2 强防御。
- 其他异常特效 **8**：Default / Mode 2 各一组 Burn Knuckle 火焰（1101）、Power Dunk 冲击（1402）、Buster Wolf 爆花/爆炸（3201/3202 + 3206/3207）；模式 1 Double Kong 特效（1701）与 Dunk Geyser 冲击（1402）/波（3021）。
- 空挥均验证投射物从 age 0 连续推进至消失：Default 弱波走到寿命上限 age 24；Mode 2/1 弱波跳到 age 70 自然出界消失、强波 age 40 自然出界消失；不出现几何回退（`fallback=False`），也不在自然出界时补播 1075（保持原合同）。
- 逐项日志摘要（状态、投射物年龄、`endAudit`、`burstBound`、剪辑与命中血量）在 [windows-evidence.json](r19p/windows-evidence.json) 的 `windows.cases`；原始日志与全量截图保存在本地 `build/r19p/{before-final,after-final}`（不入库）。

### 修复前后发生变化的 7 项观测

| 场景 | 修复前正式包 | 修复后候选包 |
|---|---|---|
| Mode 2 P1/P2 弱波命中、防御（4 项） | `endAudit=false`（缺少 1075 消散） | `endAudit=true`，播放 Action 1075 |
| Mode 1 P1 弱波命中（复用 Mode 2 绑定） | `endAudit=false` | `endAudit=true` |
| Default / Mode 2 Buster Wolf 3200（2 项） | 只有 `buster_explosion`/`buster_shock`，`burstBound=false` | 增加 `buster_burst`/`buster_burst_b`（tick 35），`burstBound=true` |

### 画面前后像素证据（同逻辑帧对齐，差异像素平均 RGB）

| 项目 | 场景/逻辑帧 | 差异像素 | 修复前平均 RGB | 修复后平均 RGB | 对比图 |
|---|---|---:|---|---|---|
| Default 弱波 26A | wave-default-p1-weak-hit / 80 | 20941 | (0,0,0) | (239,180,105) | [wave-default-weak-hit](r19p/screenshots/wave-default-weak-hit-before-after.png) |
| Default 强波 26C | wave-default-p1-strong-hit / 78 | 14464 | (0,0,0) | (237,169,92) | [wave-default-strong-hit](r19p/screenshots/wave-default-strong-hit-before-after.png) |
| Mode 2 弱波 26A | wave-mode2-p1-weak-hit / 80 | 13919 | (0,0,0) | (229,165,80) | [wave-mode2-weak-hit](r19p/screenshots/wave-mode2-weak-hit-before-after.png) |
| Mode 2 强波防御 | wave-mode2-p1-strong-guard / 80 | 15847 | (0,0,0) | (225,156,69) | [wave-mode2-strong-guard](r19p/screenshots/wave-mode2-strong-guard-before-after.png) |
| Mode 2 弱波结束消散 | wave-mode2-p1-weak-hit / 90 | 11974 | (35,38,44) 背景 | (193,112,20) | [wave-mode2-weak-end](r19p/screenshots/wave-mode2-weak-end-before-after.png) |
| Burn Knuckle 火焰（Default） | effect-burn-default / 78 | 6197 | (0,0,0) | (148,214,243) | [burn-default](r19p/screenshots/burn-default-before-after.png) |
| Power Dunk 冲击（Default） | effect-dunk-default / 104 | 25300 | (0,0,0) | (237,191,127) | [dunk-default](r19p/screenshots/dunk-default-before-after.png) |
| RB2 Double Kong 特效 | effect-rb2-kong / 64 | 8393 | (0,0,0) | (140,215,244) | [rb2-kong](r19p/screenshots/rb2-kong-before-after.png) |
| Buster Wolf 3200 爆花 | effect-buster-default / 90 | 12354 | (77,67,68) | (253,205,112) | [buster-default](r19p/screenshots/buster-default-before-after.png) |

Mode 2 Burn Knuckle 与 Power Dunk 同样在相同帧出现一致的蓝色火焰/橙色冲击替换（见 `windows-evidence.json` 的逐场景记录）；Mode 2 Buster Wolf 与 Default 同样由无爆花变为有爆花。换边（Default / Mode 2 × 弱/强）均为左向投射物、`left=True`、命中对手，截图像素差同样由黑/空变为橙色火焰。

## 3. 验证与可复现路径

- `dotnet test tests/BattleCore.Tests/BattleCore.Tests.csproj -c Release`：**4252 通过 / 0 失败 / 0 跳过**（未改 C# 与数据战斗字段）。
- `python -m unittest discover -s tools/R19P -p "test_*.py" -v`：**6/6**（绑定字节布局、绑定点、幂等、调色板组、三模式真实素材审计）。
- 图集修复工具二次 dry-run：`0 changes`；资源审计：三模式 `totalClipIssues=0 / totalProjectileCoverageIssues=0 / totalAirActionIssues=0`，源缺失键仍为 10 键/126 帧/113 动作且 `sourceMissingBoundKeys=[]`。
- 候选包导出后门禁 `python tools/check_windows_package.py build/r19p-candidate --source . --report ...`：通过（1290 条目 / 7 角色）。
- 复现顺序（需要本机授权 `local-mugen/terry.zip`；图集与 manifest 仍不提交）：

```sh
python tools/R19P/apply_asset_bindings.py --write
python tools/MvpEValidation/fix_effect_palette.py --write
python tools/R19P/audit_terry_assets.py --output docs/r19p/asset-audit.json
python -m unittest discover -s tools/R19P -p "test_*.py" -v
dotnet test tests/BattleCore.Tests/BattleCore.Tests.csproj -c Release
# 导出候选后：
python tools/R19P/windows_asset_acceptance.py --package-dir <候选目录> --output <新目录> --fixed
# 修复前对照：
python tools/R19P/windows_asset_acceptance.py --package-dir <正式包目录> --output <新目录>
```

本轮独立提交位于分支 `codex/r19p-terry-assets`（父提交 `ee001ba`），可独立应用的补丁由 `git format-patch -1` 生成；未合并 `main`，正式包 `build/windows` 四文件指纹保持不变。
