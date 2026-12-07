# MVP-B 本地参考审查与兼容记录

## Ikemen GO 练习模式

审查位置：`C:\Users\32360\Desktop\Ikemen-GO`、`C:\Users\32360\Desktop\Ikemen_GO-v1.0.0-windows`。

参考能力与 NewKOF 对应：

| Ikemen 概念 | NewKOF 实现 |
| --- | --- |
| Training mode 菜单 | `GameRoot` 练习流程 + 训练菜单 |
| Dummy stand/crouch/jump/walk | `TrainingDirector` 生成普通 `InputBits` |
| Dummy guard modes | 永不防御 / 始终 Back / 首次掉血后 Back |
| Infinite time / no KO | `MatchRules(enableTimeout:false)` + `TrainingRules.PreventKnockout` |
| Health restore | `TrainingRules.HealthRecoveryPerFrame` + 正式重开回合 |
| Reset position | `BattleScene.ResetTrainingPositions(left/center/right)` |
| Move list | `FighterDefinition.Moves/Commands` 数据生成 |
| Input display | 已提交 `FrameInput` 历史 + 权威状态 |
| Device select / test | `InputBindings` + Input Test 屏幕 |

未复制 Ikemen 的战斗模拟、状态控制器或输入识别；仅借鉴训练流程和展示项目。

## 地图与动画

新增舞台来源：

- DEF/SFF：`local-mugen/stage32-native-engine/stages/interactivestage.def` / `.sff`
- 作者：Lasombra Demon、Phantom.of.the.Server
- 动画图层：`stages/interactivestage/interactivestageChar.air` 的 `Action 1006`（真实多帧 AIR，舞台 attached character 的走猫动画）
- 导入命令：

```text
python tools/MvpAImport/import_stage.py \
  --def local-mugen/stage32-native-engine/stages/interactivestage.def \
  --out data/stages --id interactive-training \
  --display-name "Interactive Training Stage" \
  --overlay-air local-mugen/stage32-native-engine/stages/interactivestage/interactivestageChar.air \
  --overlay-sff local-mugen/stage32-native-engine/stages/interactivestage/interactivestageChar.sff \
  --overlay-action 1006 --overlay-x 80 --overlay-y 177 \
  --overlay-layer 0 --overlay-name "Z Animated Stage Cat (AIR 1006)"
```

兼容性如实记录：

- 支持 normal/parallax/anim、tile、start/delta、trans、AIR 帧与时间循环。
- 不支持 `BGCtrl`、attached-char 逻辑/碰撞/条件、Video、复杂 xscale/width 视差、EnvShake/EnvColor。
- 该舞台原始 BG 没有多帧 AIR；动画验证使用同一舞台包的 attached-character AIR，而非伪造 AIR。
- 选择缩略图使用动画图层首帧，包含猫。

## 音频

真实采样提取工具：`tools/MvpAImport/extract_snd.py`（Elecbyte SND v1）。

| 输出 | 来源 |
| --- | --- |
| `data/audio/battle/hit.wav` | `common.snd` group 5 index 0 |
| `data/audio/battle/guard.wav` | `common.snd` group 6 index 0 |
| `data/audio/battle/ko.wav` | `common.snd` group 20 index 0 |
| `data/audio/voice/terry-attack.wav` | `Terry.snd` group 9 index 0 |

保留的合成占位：`round.wav`、`fight.wav`、全部 BGM（`tools/MvpAImport/generate_audio.py`）。新舞台 BGM 使用现有合成的 `stage0.wav` 副本，等待正式授权/音乐资源。

授权状态：Terry 与 Ikemen/MUGEN 采样授权未确认，只允许内部测试；详见 `THIRD_PARTY_NOTICES.txt`。

## 输入设备

- 键盘：保留历史默认布局，历史自动化工具不需要修改。
- 手柄：按 `Input.GetJoyGuid` 识别；设备序号变化不影响分配；每个座位只使用自己绑定的设备。
- 默认手柄：D-Pad 方向，A/B/X/Y 与 P1/P2 不同的攻击布局；左手柄左摇杆方向 + 可调死区。
- 菜单手柄：Confirm/Back/Pause 单独持久化；战斗与菜单上下文分开检查冲突。
- 模拟测试：`--sim-pad` + `--sim-pad-p1/p2` + `--ui-pad` / `--ui-axis` 仅用于自动化，不是硬件验收。

## 未支持/未测试

- 真实 Xbox/PS/街机摇杆/Hitbox 热插拔未在本机验证；只验证了模拟事件、GUID 映射代码与键盘/模拟 P2 混合。
- Ikemen GO 的完整 system.def Screenpack/Motif 运行时没有引入。
- 能量、MAX、超必杀、练习录音/回放不在本轮范围。
