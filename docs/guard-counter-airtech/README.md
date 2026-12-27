# 格挡、打康与自动空中受身验收

以远端 main 的 `eefc11b4` 为起点。三项机制分别提交，未改原角色数据。调试框和 HUD 只消费模拟结果。唯一有意改变旧角色默认运动的规则是玩家自动 hurt6 受身。

| 提交 | 入口与行为 |
| --- | --- |
| `b58a781b` | [打康](../COUNTER_HIT.md)沿用原伤害和追打规则。即时判定用于已有命中事件上的阶段、HUD 及显式加成。 |
| `7fbd3410` | [格挡触发框](../GUARD_THREAT_BOX.md)扩展 GuardThreat，沿用原拉后和时钟规则。未配框时仍使用 attack.dist 对应的水平距离。 |
| `73d1012f` | [自动 hurt6](../R18_PLAYER_RECOVERY.md)仅在受身成立时设一次初速。默认净升约 20，受击者配置为 0 时沿用旧速度。 |
| `96f1ab5e` | Godot 实际渲染检查、打康提示描边与字体。 |
| `d6ac5cce` | 输入延迟修正及旧版回放复验。 |

## 兼容性

先核对 ProximityGuardTests、GuardThreat、CounterDamage、保留 HitDef、CounterAge 和 PlayerHitRecovery。旧角色的脚本宽限和锁存可能影响伤害及后续追打权限，因此保留原采样时机。额外打康值均需显式配置。没有从原生水平距离猜测纵向尺寸，也没有把伤害计时器当成额外硬直或定格证据。

- BattleCore Release 4,626 项全通过，零跳过。首次未复制本地历史导入数据，Stage32、Stage33 与 ThrowTimeline 有 33 项缺档。补齐 O2 历史夹具后整套重跑。测试编译保留既有 CS8600、xUnit2029 两条警告。Godot Debug 探针和无探针 ExportRelease 均零警告、零错误。
- N 的 1,466 帧与 N2 的 7,202 帧在表现开关两路分别匹配旧档。N2 含 6 次 KO，检查点与表现姿态也相同。
- O2 名册 9 人共 162 局。[逐局首差和汇总](replay.json)中，旧整步反射摘要只排除新增的 BattleEvent.CounterPhase。默认轨迹有 155 局全程一致，包括全部 81 局研究规则。其余 7 局首差均在自动受身进入帧，将该席 VelocityY 换回旧值后该步完整摘要一致，包括位置。新旧分支在首差帧的事件也相同。随后 AI 和落地时机可以分岔，默认模拟共 316,839 帧。
- 旧轨迹复验使用 `--o2`，只在内存中为未指定抬升的角色设 0，并按旧事件字段计算摘要。316,087 帧全部复现，输出文件 SHA-256 为 `982F706D9BF3B9D25AF237C2D30E73AE016D6EE6B2DD1C41E4DCF0B99A6ECED0`，与 O2 输入档相同。常规新回放仍校验新增事件字段。
- 两席、两个方向各验证预测 KO 撤回、迟到的起手打康、定格中的自动受身和拉后停步，共 16 例，232 帧重演。768 个确认帧的输入、角色、事件和状态哈希与直接模拟一致。仅在测试工程引用 L 的 RollbackSession 和 BattleCheckpoint，未接入传输层，未做跨机器联机测试。

## Godot 实际画面

Windows，Godot 4.7.2 .NET，OpenGL 3.3 Compatibility，1280×720。训练菜单 22 项和双开关四种组合通过，录制 85 帧并检查单次、循环、方向切换及清空。另用 MechanicsProbe 驱动真实 BattleSession，使用本地特瑞图集、训练场、FighterVisual、DebugBoxDrawer 及 GameHud。触发框和拳脚是测试配置。两席共 12 张原图留在本地，仓库仅保留[像素范围与截图摘要](frames.json)。

| 快照帧 | 双席实测 |
| --- | --- |
| 3 | 触发框开启与关闭使用同一快照。双方满血，防守者 guard，未进硬直。两组截图各有 123,093 个像素不同，框的水平范围左右镜像。 |
| 4、7 | 打康提示在攻击席，受击席为 launch_AirTech 第 0 帧，Y 为 34。经过 3 帧 HitPause，整幅截图的摘要相同。 |
| 16 | 第 9 个有效运动帧，Y 为 54.00006，净抬升 20.00006。 |
| 58 | 双方均回待机，Y 为 0，提示消失，受身已清除。 |

## 复跑

在隔离工程根目录准备与 O2 相同的本地资产、导入缓存和历史夹具。下例中 `$gd` 为 Godot 控制台程序，`$out` 为独立输出目录，`$record` 为 O2 名册历史二进制，`$lRoot` 为本地 `338caaad` 源目录。复比 N/N2 沿用 [O 的 CompareOffline](../feature-integration-o/README.md)。

```powershell
dotnet test tests/BattleCore.Tests -c Release
dotnet build tests/MechanicsRollback -c Release "-p:LRoot=$lRoot"
dotnet tests/MechanicsRollback/bin/Release/net8.0/MechanicsRollback.dll
dotnet run --project tools/RosterReplay -c Release -- . "$out/o2.bin" $record --o2
dotnet build NewKOF.csproj -p:NewKofMechanicsAcceptance=true
python tools/GodotUiAcceptance/training_menu.py --godot $gd --out "$out/menu"
& $gd --path . --audio-driver Dummy --disable-vsync --rendering-method gl_compatibility --rendering-driver opengl3 res://tests/GodotHudAcceptance/MechanicsProbe.tscn -- "--output=$out/frames"
```
