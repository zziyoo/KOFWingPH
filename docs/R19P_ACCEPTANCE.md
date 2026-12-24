# R19-P：正式版特瑞素材完整性修复验收

基线为远端 `main` 的 `ee001ba`（与 `85d0932` 同树，正式包仍为 `build/windows`）。独立分支 `codex/r19p-terry-assets` 从 `ee001ba` 建立；本轮未合并 `main`、未覆盖正式包，未修改共享 BattleCore、指令或伤害规则。原包为本地授权 `local-mugen/terry.zip`（SHA-256 `299203338248952735fd33b4951aba84b39580123290abd8ac70387580ff4698`），未提交 ZIP、SFF、图集或任何提取像素。

## 1. 根因分类与处置

| 类别 | 实测（三模式绑定闭包） | 处置 |
|---|---|---|
| 原包确实缺失 | 10 个 SFF 精灵键 / 126 帧 / 113 个动作：`198,0`–`198,4`（动作 177）、`8210,30`、`8220,99`（5 动作）、`8240,99`、`8300,99`（104 动作）、`9999,0`。当前可玩三模式的已绑定剪辑对这些键引用数 **0**。另外状态 750 的 Explod 动画 751 在源 AIR 中无动作块。 | 保留缺失记录，不用其他键、其他角色或猜帧补造；见 [asset-audit.json](r19p/asset-audit.json) 的 `sourceMissingKeySummary` / `sourceMissingBoundKeys=[]`。 |
| 已导入却未绑定 | ① 两模式 binding 均已定义 `buster_burst`（Action 3201）与 `buster_burst_b`（Action 3202），但 `effects` 未引用；源 State 3200/3250 在 AnimElem 11（tick 35）生成 Explod 3201/3202。② 模式 2 弱波 `TerryPowerWave1070` 缺少 `projectileEnd_*` 绑定，而模式 2 强波已有；源 State 1075 的 Explod 1075 对弱/强波共用，模式 1（RB2）复用模式 2 绑定。 | 在正式 binding 中恢复：Buster Wolf 突进/MAX 变体在 tick 35 绑定两段爆花（源时长 20/28）；模式 2 弱波补 `projectileEnd_TerryPowerWave1070 -> Action 1075`。由 `tools/R19P/apply_asset_bindings.py` 幂等生成，仅改表现绑定。其余源 Explod（如 6061、6040 尘土）属于此前未接入的演出合同，本轮不改，避免扩大既有表演范围；状态 750 的 751 动作源内缺失，仅记录。 |
| 渲染取色错误（黑色剪影） | 旧导入按 legacy 策略把共享调色板精灵整体套用 `act01`；`act01` 只定义角色区 0–14，特效区 16–111 全部为黑。旧 `fix_effect_palette.py` 只修复了部分组且仅替换“整块全黑”的精灵，因此波浪/火焰/冲击仍是黑剪影，`sdm_flash_b`（7001）还留下大片黑洞。错误不在“目录里有没有图”，实际正式包 PCK 里的图集同样是黑图。 | 扩展 `tools/MvpEValidation/fix_effect_palette.py`：直接从原 ZIP 读取 SFF 与 `act03.act`，对效果组逐精灵按源像素重解码并只回写有变化的区域。两模式各重绘 102 个精灵区域（共 204），涉及组 1010/1020/1021/1101/1102/1410/1701/3001/7001/7010/7011；角色组（如 3210）与独立调色板组（7000）保持不动。 |
| 源内合法黑像素 | 1021,0（Action 1075 第 0 帧）使用索引 94，在所有源 ACT 中均为黑；7011,14 与 7011,15 源像素全为非透明黑。 | 明确保留，不伪造颜色、不用其他角色素材。7011,1（376 个非黑源像素）与 7011,8（67 个蓝色源像素）曾被旧 `has_color` 阈值误判为源黑；现按源可见像素直接修复（每模式 +2 区域）。 |

图集重绘前后对比见 [windows-evidence.json](r19p/windows-evidence.json) 的 `paletteRepair`；修复后审计三模式（Default / Mode 2 / RB2）绑定剪辑 0 个缺失帧、0 个空精灵、0 个可修复黑精灵、0 个投射物剪辑缺口，见 [asset-audit.json](r19p/asset-audit.json)。

### 1.1 复审后工具门禁加固（不改战斗数据）

- **共享图集区域/链接归属**：`fix_effect_palette.py` 先解析 SFF `linked_to` 最终归属，要求链上每一跳都属于效果组且 `same_palette=True`；并检查同一 atlas 区域的所有 manifest 属主，若共享给角色组（如 3210）或独立调色板组，整份 profile 直接拒绝，不写任何图集文件。
- **源索引/指纹/区域核对**：修复前校验 ZIP/SFF SHA-256 与 `manifest.sources` 一致，逐项核对精灵键、首个索引、`link`、`same_palette`、源解码尺寸、图集页与区域边界；任何不匹配抛出 `AssetIntegrityError` 拒绝写入（已用原创小图集回归覆盖）。
- **审计补漏**：`audit_terry_assets.py` 对 binding 引用但 `clips` 未定义的剪辑报告 `missing_clip`；对每个绑定精灵按最终归属选择 `act03`（效果）/ `act01`（角色）/内置调色板，逐可见像素与源解码比对，半黑、部分错色、空精灵、源键错配都会报出，不再只判断“整块全黑”。透明像素 RGB 不参与比较。
- **跨平台换行**：`apply_asset_bindings.format_binding()` 按实际输入保留 LF/CRLF 与末尾换行；LF 检出版本与 Windows CRLF 工作区均通过字节往返与幂等测试。
- **任意部分重叠**：除坐标完全一致的合法链接共享外，同一图集页上任何矩形相交的不同区域（即使不是同一个矩形）一律拒绝写入，避免效果区域擦到角色区域。
- **帧索引核对**：审计逐帧校验 `sprite_index` 对应精灵的键必须等于帧声明的 `group,image`，并且必须是该键在 manifest 中的首次定义索引；声明 `1010,0` 却指向 `1010,1` 或第二个重复定义都会进入 `clipIssues.frameIssues`。
- **解包回退调色板指纹**：无 ZIP 的 SFF/ACT 回退路径必须通过 `--act03-sha256` 提供可信 `act03.act` 指纹，缺失或不匹配时直接拒绝，不能只凭 SFF 匹配使用来路不明的调色板。
- **直接按源可见像素比较**：修复工具移除了 `has_color` 阈值跳过逻辑，任何可见 RGBA 差异（包含 RGB(8,9,10) 这类暗色）都会重写；源全黑区域与图集一致时自然保持 `0 changes`。
- 真实数据复核：加固后修复写入新增 4 个区域（两模式各 7011,1 与 7011,8），再次 dry-run 为 `0 changes`；新候选包重导后 43 场验收再次 43/43，三模式审计仍为 0 问题；小图集合成用例验证了 4 个反例（部分重叠被拒、帧键/首定义错配被报、回退无指纹被拒、暗色像素被修复）及此前全部用例。

## 2. Windows Vulkan 实测（修复前正式包 → 修复后候选包）

修复前使用正式包 `build/windows`；修复后使用由修复源码导出的独立候选 `build/r19p-candidate/NewKOF.exe`（PCK 资源门禁 1290 条目、389 引用、7 角色全部通过；资源报告 `resource-verification.json`）。候选包在 7011,1/7011,8 像素级补齐后已重新导出并复跑 43 场（仍 43/43）。两个包的四文件 SHA-256 与大小记录在 [windows-evidence.json](r19p/windows-evidence.json) 的 `packages`。所有运行使用隔离用户目录、固定 60 Hz 逻辑步长，仅用于功能/画面验证，不作为性能成绩。

共 **43 个真实输入场景**，修复前后均完成日志与截图采集：

- 能量波矩阵 **33**：Default / Mode 2 × P1/P2 席 × 26A/26C × 命中/防御/空挥（24）；Default / Mode 2 换边后向左 26A/26C（4）；模式 1（RB2）5 场：P1 弱命中、弱空挥、强命中、强空挥、P2 强防御。
- 其他异常特效 **10**：Default / Mode 2 各一组 Burn Knuckle 火焰（1101）、Power Dunk 冲击（1402）、Buster Wolf 爆花/爆炸（3201/3202 + 3206/3207）、**MAX Buster Wolf 3250→3255**（气槽 3000，输入 236236+J+K，tick 35 爆花 3201/3202 + 3255 的 3206/3207）；模式 1 Double Kong 特效（1701）与 Dunk Geyser 冲击（1402）/波（3021）。
- 空挥均验证投射物从 age 0 连续推进至消失：Default 弱波走到寿命上限 age 24；Mode 2/1 弱波跳到 age 70 自然出界消失、强波 age 40 自然出界消失；不出现几何回退（`fallback=False`），也不在自然出界时补播 1075（保持原合同）。
- 逐项日志摘要（状态、投射物年龄、`endAudit`、`burstBound`、剪辑与命中血量）在 [windows-evidence.json](r19p/windows-evidence.json) 的 `windows.cases`；原始日志与全量截图保存在本地 `build/r19p/{before-recheck,after-recheck2}`（不入库）。

### 修复前后发生变化的 9 项观测

| 场景 | 修复前正式包 | 修复后候选包 |
|---|---|---|
| Mode 2 P1/P2 弱波命中、防御（4 项） | `endAudit=false`（缺少 1075 消散） | `endAudit=true`，播放 Action 1075 |
| Mode 1 P1 弱波命中（复用 Mode 2 绑定） | `endAudit=false` | `endAudit=true` |
| Default / Mode 2 Buster Wolf 3200（2 项） | 只有 `buster_explosion`/`buster_shock`，`burstBound=false` | 增加 `buster_burst`/`buster_burst_b`（tick 35），`burstBound=true` |
| Default / Mode 2 MAX Buster Wolf 3250→3255（2 项） | `move=TerryMaxBusterWolf3250`/`3255` 均启动并命中（目标血量 486），但 `burstBound=false` | 增加 `buster_burst`/`buster_burst_b`（tick 35），`burstBound=true`，其余爆炸/血量不变 |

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
| MAX Buster Wolf 爆花（Default） | effect-max-buster-default / 96 | 45763 | (61,65,72) | (253,216,139) | [max-buster-default](r19p/screenshots/max-buster-default-before-after.png) |
| MAX Buster Wolf 爆花（Mode 2） | effect-max-buster-mode2 / 96 | 45763 | (61,65,72) | (253,216,139) | [max-buster-mode2](r19p/screenshots/max-buster-mode2-before-after.png) |

Mode 2 Burn Knuckle 与 Power Dunk 同样在相同帧出现一致的蓝色火焰/橙色冲击替换（见 `windows-evidence.json` 的逐场景记录）；Mode 2 Buster Wolf 与 Default 同样由无爆花变为有爆花。换边（Default / Mode 2 × 弱/强）均为左向投射物、`left=True`、命中对手，截图像素差同样由黑/空变为橙色火焰。

## 3. 验证与可复现路径

- `dotnet test tests/BattleCore.Tests/BattleCore.Tests.csproj -c Release`：**4252 通过 / 0 失败 / 0 跳过**（未改 C# 与数据战斗字段）。
- `python -m unittest discover -s tools/R19P -p "test_*.py" -v`：**17/17**（绑定字节布局含 LF/CRLF、绑定点、幂等、调色板组、合成小图集修复拒绝/有效重绘/暗色像素/部分重叠/回退指纹、合成审计缺失 clip/半黑/帧键/首定义检测、三模式真实素材审计）。直接在 LF 检出版本复跑为 16 通过 + 1 因缺授权本机资源跳过（与 Windows CRLF 工作区一致）。
- 图集修复工具二次 dry-run：`0 changes`；资源审计：三模式 `totalClipIssues=0 / totalProjectileCoverageIssues=0 / totalAirActionIssues=0`，源缺失键仍为 10 键/126 帧/113 动作且 `sourceMissingBoundKeys=[]`。
- 候选包导出后门禁 `python tools/check_windows_package.py build/r19p-candidate --source . --report ...`：通过（1290 条目 / 7 角色）；正式包 `build/windows` 四文件指纹复核对未变，候选包 `NewKOF.pck` 新指纹 `5cc9024176e4d8d577c292070c3d3328ac42939fb0574b0a1eae047231ecb1fb`（168,538,992 字节）。两份 binding 的实际差异仍仅限 `effects[3200/3250] += buster_burst/buster_burst_b` 与模式 2 `clips[projectileEnd_TerryPowerWave1070]`。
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

本轮独立提交位于分支 `codex/r19p-terry-assets`（基线 `ee001ba`），可独立应用的累计补丁由 `git format-patch ee001ba..HEAD --stdout` 生成；未合并 `main`，正式包 `build/windows` 四文件指纹保持不变。
