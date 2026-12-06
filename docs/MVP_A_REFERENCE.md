# MVP-A 参考与兼容说明

## 本地参考项目

- `C:\Users\32360\Desktop\Ikemen-GO`：引擎源码（Go）与文档。
- `C:\Users\32360\Desktop\Ikemen-GO\test-runtime\v1.0.0`：完整运行目录，含 `data/system.def`、`data/fight.def`、`data/select.def`、`stages/*.def`、`chars/kfm`。
- NewKOF 只借鉴界面流程、Stage/SFF/AIR 资源组织与键位设置方式；未引入 Ikemen GO 运行时或战斗模拟。

## 数据格式

### roster.json

```json
{
  "schemaVersion": 1,
  "characters": [{
    "fighterId": "TerryStrongRisingTackle",
    "displayName": "TERRY",
    "subtitle": "KOF '98 · DEFAULT",
    "mode": "Default",
    "fighterPath": "res://data/characters/terry98-stage32-default/default.fighter.json",
    "portrait": "res://data/ui/terry-portrait.png",
    "fullBody": "res://data/ui/terry-full.png",
    "visualId": "terry98-stage32-default",
    "hidden": false
  }]
}
```

角色目录完全数据驱动；新增角色只需要新增 JSON 与目录，不改 C# 选人逻辑。`hidden=true` 的条目仍可用于测试但不进入玩家网格。

### presentation visualId

`data/presentation/*.json` 新增可选 `visualId`。展示层用它定位 `data/characters/<visualId>/binding.json + manifest.json + atlas-*.png`。历史测试若传 `--p1-visual`，仍优先使用命令行覆盖，行为不变。

### Stage JSON（由导入器生成）

关键字段：

| 字段 | 含义 |
| --- | --- |
| `localCoord` / `worldScale` | Stage 原始分辨率与归一化到 320 宽逻辑视野的比例 |
| `zOffset` | 地面在 Stage 本地坐标中的 Y |
| `camera` | start/bound/tension/verticalFollow（已按 worldScale 归一化） |
| `player` | P1/P2 起始位置（战斗初态用其半距） |
| `bounds` | 原 Stage 的 left/right/screenleft/screenright（审计用） |
| `playBounds` | MVP 实际使用的物理边界（摄像机可见安全范围） |
| `layers` | normal/parallax/anim，start/delta/tile/tileSpacing/trans/alpha/mask/sprite/frames |
| `unsupported` | 导入器未能等价实现的高级特性（显式记录，不静默忽略） |

Stage 导入限制：

- SFF v2 仅支持 PNG 存储（format 10/11/12）；v1/RLE5/LZ5 会显式报错。
- 支持静态图、平铺、视差（按 delta 近似，width/xscale 记入 unsupported）、基础 anim 动作帧。
- **未实现** BGCtrl（显隐/动画控制）、Video BG、EnvShake/EnvColor、特殊着色器、Zoom、反射、复杂 window。
- 当前随包 3 张地图均为静态/多层/视差，没有 BG 动作图层；动画播放代码已实现但未作为验收地图。

## 操作

| 场景 | 操作 |
| --- | --- |
| 菜单 | P1/P2 的上/下/左/右均可导航；Enter / J / , 确认；Esc 返回 |
| 主菜单 | 上下选择；练习模式显示 NOT AVAILABLE |
| 选人 | P1 A/D + J；P2 ←/→ + , / KP1；Enter 在双方 READY 后进入选图 |
| 选队 | P1 W/S 槽位、A/D 角色、J 就绪；P2 ↑/↓、←/→、, 就绪 |
| 选图 | ←/→ 选择，Enter/J/, 开始 |
| 战斗 | 使用当前 P1/P2 键位；F1 或 Esc 暂停；F2 碰撞框 |
| 暂停 | 上下 + Enter；ESC/F1 恢复 |
| 设置 | 上下选择，左右调整，Enter 进入/重置/返回 |
| 键位 | 上下选择，Enter 监听新键，R 恢复默认，Esc 取消/返回 |

菜单输入在 GameRoot 中拦截，战斗输入才传给 `KeyboardInputMap`，避免确认菜单时触发攻击。

## 键位与设备

默认键位保持历史布局：

- P1：W/A/S/D + J/K/U/I。
- P2：方向键 + `, . / ;`（同时保留小键盘 1/2/4/5）。
- 菜单：Enter 确认、Esc 返回、F1 暂停。
- 重绑会替换该动作当前键列表（P2 的逗号/小键盘双绑定在首次重绑后变为单键），并做全局冲突检测。
- 持久化：`user://input_bindings.json`，重启自动加载；恢复默认立即保存。
- 窗口失焦：战斗中清空按住状态，避免“永远按住”。

**手柄/Hitbox 接口**：`KeyboardInputMap` 现在同时消费 `InputEventJoypadButton` 与 `InputEventJoypadMotion`：

- Controller 0 → P1，其余 Controller → P2。
- D-Pad 方向，A/B/X/Y = LP/HP/LK/HK，左摇杆 ±0.55 阈值。
- 菜单 Start = 暂停/返回；D-Pad + A/B 可导航菜单。
- 未做按键重映射 UI；**没有真实手柄，因此未进行实机兼容性验收**，只完成代码路径与统一设备抽象。

## 音频

- 总线：Master、BGM、SFX；音量持久化。
- 菜单 move/confirm/back；战斗 hit/guard/ko/round/fight；每张地图 BGM。
- 所有战斗音效由已提交 `BattleEvent`（含队伍事件）驱动，GameRoot 用 `(round/bout, EventId, Type)` 去重；渲染重复不会重复播放。
- 现有本地 Ikemen 运行目录没有 `sound/` 素材，因此 `data/audio/*.wav` 是用 `tools/MvpAImport/generate_audio.py` 生成的原创占位音；ROUND/FIGHT/KO 目前是合成提示音而非语音。接口可直接替换资源。
- 退出时停止并释放 BGM/SFX 播放器，避免 AudioStreamPlayback 泄漏。

## 摄像机/分辨率

- 基准 1280x720，`stretch/mode=canvas_items`（保持比例）。
- Camera2D zoom=4，逻辑视野 320x180；高于 16:9 的分辨率由 Godot 拉伸/黑边处理，本轮未实现动态 Safe Area。
- 相机只影响 Node2D 世界（Stage/Fighter/Projectile/FX）；HUD 与菜单均在 CanvasLayer。
- Camera 不写回任何战斗状态；阶段 14–33 的 `Battle.tscn` 非托管路径不启用 Camera2D，历史坐标不变。

## 素材与授权

| 素材 | 来源 | 授权/状态 |
| --- | --- | --- |
| `stages/kfm`（Mountainside Temple） | 本地 Ikemen/MUGEN stage0 套件，作者 Elecbyte | 原 MUGEN 素材条款；仅内部测试包 |
| `stages/stage1`（Training Stage） | 本地 Ikemen stage1.def，作者 Gacel，DEF 标注 CC BY 3.0 | 保留作者署名；分发前复核 |
| `stages/training-hd`（Training Room HD） | 本地 stage0-720.def，作者 Elecbyte | 原 MUGEN 素材条款；仅内部测试包 |
| Terry 图集/头像/立绘 | 本地 `terry98` SFF/AIR 导入，KOF '98 角色素材 | **授权未确认**；仅本地内部测试，不公开分发 |
| Open Sans | Ikemen GO `font/Open_Sans`，Apache License 2.0 | `data/ui/fonts/LICENSE.txt` |
| UI/BGM/战斗占位音 | `tools/MvpAImport/generate_audio.py` 原创合成 | 本项目原创 |

发布包必须附带 `THIRD_PARTY_NOTICES.txt`；授权未确认前不得标记为公开可分发版本。

## 常用命令

```powershell
$godot = 'C:/Users/32360/Desktop/Godot_v4.7.2-stable_mono_win64/Godot_v4.7.2-stable_mono_win64_console.exe'

# 正常启动（无开发参数）：Boot.tscn -> Game.tscn
& $godot --path . --rendering-method forward_plus --rendering-driver vulkan

# 历史研究参数（--shot/--p1-fighter-file/--capture-input-only 等）：
# Boot.tscn 自动转入 Battle.tscn，不启动游戏外壳。

# 重新导入地图/角色素材
py -3.11 tools/MvpAImport/import_stage.py --def local-mugen/stage32-native-engine/stages/kfm.def --id kfm
py -3.11 tools/MvpAImport/import_character_ui.py
py -3.11 tools/MvpAImport/generate_audio.py
& $godot --headless --path . --editor --import

# UI/流程/键位/实时帧率验收
py -3.11 tools/MvpAValidation/ui_smoke.py --godot $godot

# 阶段 33 战斗回归（托管 UI 不影响该路径）
py -3.11 tools/Stage33Validation/audit_mode2_wave.py
```

开发参数（`--` 之后）：

- `--ui-shot-dir=<abs>` / `--ui-shot-frames=60,120` / `--ui-key=<frame>:down|up:Key` / `--ui-quit-frame=<n>`：UI 截图驱动（渲染帧）。
- `--ui-rounds=` / `--ui-round-time=` / `--ui-ai=`：仅覆盖本局规则，用于验收。
- `--ui-maxfps=` / `--ui-fps-audit`：实时帧率与 backlog 审计。
- `--audio-audit`：打印去重后的 `[AudioCue]`。
- `--hp=`：现有战斗调试体力（两席上限）。
- 原 `--p1-fighter-file/--p2-fighter-file/--p1-visual/--p2-visual` 等研究参数保持可用；正常游戏界面不需要它们。
