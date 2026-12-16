# 阶段 31 Godot 对局验证

在仓库根目录执行。构建与图集排除方式沿用 [阶段 30](../Stage30Validation/README.md#构建和图集)。使用 Godot 4.7.2 Mono Forward+ Vulkan。原版帧 `F` 对应 NewKOF 固定逻辑帧 `L=F+14`，提交版本 `S=L+1`。以下输出路径均须为新目录。

```powershell
$godot = 'C:/Users/32360/Desktop/Godot_v4.7.2-stable_mono_win64/Godot_v4.7.2-stable_mono_win64_console.exe'
$env:PYTHONPATH = 'tools/MugenImporter'
$refs = @('pilot','input','audit','audit-more','edges') |
    ForEach-Object { '--reference'; "local-mugen/stage31-native-$_/results" }
$profile = 'data/imported-characters/terry98-stage31-recovery-r2'
py -3.11 -m mugen_importer.state_rising_tackle local-mugen/terry.zip `
    data/imported-characters/terry98/manifest.json --base data/imported-characters/terry98-stage30-final `
    @refs --output $profile
foreach ($mode in 'default','mode2') {
    py -3.11 tools/Stage14Validation/stage_assets.py --binding "$profile/$mode.binding.json" `
       --destination "data/imported-characters/terry98-stage31-$mode"
}
& $godot --headless --editor --import --path .
$driver = 'tools/Stage31Validation/rising_tackle_duel.py'
$audit = @('audit','audit-more','edges','pilot','input') |
    ForEach-Object { '--reference'; "local-mugen/stage31-native-$_/results" }
$fixed = @('--godot',$godot,'--profile-dir',$profile,'--fixed-resolution','320x180','--compare-plain')
py -I $driver @fixed @audit --output local-mugen/stage31-repro-body --fixed-window 20 85 `
   --scene 1200-whiff --scene 1200-hit --scene 1200-guard --scene 1200-crouch-guard
py -I $driver @fixed @audit --output local-mugen/stage31-repro-reversal --fixed-window 25 52 `
   --scene 1200-reversal-cancel --scene 1200-reversal-miss --scene 1200-projectile-140-20
py -I $driver @fixed @audit --output local-mugen/stage31-repro-repeat `
   --fixed-window 20 85 --scene 1200-hit --repeat-from local-mugen/stage31-repro-body
```

`trace.json` 将实际 `FramePostDraw` PNG 与呈现提交版本、动作索引、AIR 元素、逻辑实例、冻结计数和碰撞事件对应。`candidate.json` 记录本次的两份 Debug DLL、Manifest、角色配置和 `project.godot`。沿用阶段 30 的冻结回放命令并使用新的输出目录。重跑时保留失败输出，只有相同构建的匹配记录可以用于继续上次回放。

## 2026-11-23 救援候选

使用新目录 `data/imported-characters/terry98-stage31-recovery-r2`，旧 final 配置和失败记录保留。首个 WIP 提交 `9bc743c` 保存原始候选，规则与审计修复提交 `83d7066`，均在本地 `wip/stage31-recovery`。

- 原规则失败复现两次：`local-mugen/stage31-recovery-repro-r1/r2.log`。
- 修复与审计等价：`stage31-recovery-fix-r2`、`stage31-recovery-batch-contract-r1`；后者可用上述固定帧入口加 `--repeat-from local-mugen/stage31-recovery-fix-r2` 复验。
- F/L/S 导出：`py tools/Stage31Validation/recovery_phases.py --native <签名jsonl> --before <旧duel.log> --after <新duel.log> --output <新json>`。包含原版三个相位与未改写的运行审计文本。
- 实时完整审计沿用 `--fps 30 --realtime-render 276` 或 `--fps 60 --realtime-render 294`；每次新输出目录，单独运行，勿与其他 Godot 回放并行。
- `performance_ab.py` 为独立、顺序的诊断入口，依赖本机 `psutil`（本轮 7.2.2）、`nvidia-smi`、`powercfg`。`--baseline-bin` 指向从固定阶段 30 源独立构建的两份 DLL，`--command-file` 指向上述实时入口产生的 duel.args.txt，`--candidate-profile` 指向新配置，`--output` 必须不存在。脚本先保存当前 DLL，再串行 A/B/A/B × audit ON/OFF，停止并等待其拥有的 Godot 进程树后还原 DLL；不修改电源方案。脚本拒绝已有 Godot 进程。输入 SHA 只取完整 renderkey 列表，两种配置与视觉别名分别显式记录。
- Godot 可选 `--audit-cost-probe` 记录 GD.Print/参数读取总耗时和调用数；`--sprite-audit-unbatched` 使用原逐行输出，供相同构建等价比较。系统 write/flush 次数未作推断。
- R13（2026-12-16）性能入口：`performance_first_entry.py --package-dir build/windows --output <新目录> [--expected-fingerprint <json>] [--only first-60]`，对真实导出包跑首次进战、再次进战（`--ui-training-cycles=2`）与连续对战（移动+超杀）× 30/60/高刷新率，采集 `--perf-probe` 阶段/首 90 帧、FPS、逻辑积压、卡顿并核对 EXE/PCK/两个核心 DLL 四文件指纹；脚本不改动用户 `user://settings.json`、`user://input_bindings.json`（运行前后哈希校验）。`performance_ab.py` 同步记录首次进战统计，新增 `--package-dir`／`--expected-fingerprint` 核对包四文件一致性。

- R15（2026-12-16）练习模式验收：`r15_practice_check.py --package-dir build/windows --output <新目录>`，在真实导出包上用冻结默认键位与真实按键驱动练习入口、训练设置/AI 难度/能量回复/录制方向、重置位置与状态直接续练、暂停重置与重复进入、F7/F8/F9 录制与循环回放、R14 AI 假人、Smart/Crouch/Never/Always 防御实测、动态出招表分类/翻页上限/切换席位、输入测试退出安全及 960×540/1600×900 窗口，并校验四文件指纹与用户设置哈希。

当前修复原理和验收状态以 `docs/STAGE31_ACCEPTANCE.md` 最新救援轮章节为准；记录的旧阶段成功不能跨核心 DLL 指纹沿用。

### 已删除历史归档的保留参考

`verified_mirror_replay.py --verify-only --output <新目录>` 核验固定旧候选成功证明、13 个 Matched、1,084 个参考变体、冻结配置/输入哈希和精确总数。执行新候选时使用 `--godot <Mono exe>`；可分别用 `--resume` 指向同候选的原 r1 和镜像续跑目录，仅核对成功项后复用。输出清楚区分参考旧构建与当前候选，原图形目录不伪造、不还原。所有字段、行筛选器、时机和数量保持原契约。

`mirror_regressions.py --verify-only --output <新目录>` 核验阶段30正式候选保存的 Stage29/旧Wave参考链；`--godot <Mono exe> --output <新目录>` 重新运行当前候选，保持 7/9473 和 13/1965/19218 的完整比较。当前脚本固定本轮候选与正式阶段30来源指纹，参考审计不计为当前回放通过。依赖 psutil；子进程超时或中断必须等待本脚本拥有的 Godot 进程树退出后再记录和继续。

阶段30全局暂停复验仅选 `stage30-native-input/results` 的 F120 长签名；`audit-more` 同名 F105 短采集不足以核对恢复，不应按通用优先顺序误选。保留短轨迹失败记录，选择较长的同物理输入签名不改变任何输入、规则或比较口径。
