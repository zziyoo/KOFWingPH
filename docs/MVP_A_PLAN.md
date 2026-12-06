# MVP-A 开发计划与架构

## 目标

在不改动阶段 33 战斗合同和黄金证据的前提下，把 NewKOF 从“文字调试入口 + Battle.tscn”升级为可通过正常游戏界面启动、选人、选图、设置键位并完整对战的游戏框架。

正式战斗基线：`a0137f0b18a2c74cb9aa4882e0c05fd4b018e388`（阶段 33 PASS）。阶段 34 暂缓。

## 与 Ikemen GO 的关系

先审查了本机 `C:\Users\32360\Desktop\Ikemen-GO`（以及 `test-runtime/v1.0.0`）：

- **菜单/模式**：system.def 提供 title/select/vs/option 等 BGM 与 motif 资源；主菜单、角色网格、Stage 选择、Versus、Victory 是独立界面。
- **选人**：`data/select.def` 以“角色, 舞台...”行组织，支持随机舞台、角色参数、隐藏/排除；实际网格由 Screenpack 的 system.sff 决定。
- **战斗 HUD**：`data/fight.def` 描述生命条、计时器、胜利标记、连击、Round/FIGHT/KO 字体与音效；`fight.sff/fight.snd` 为表现资源。
- **Stage**：Stage DEF 的 `[Camera]/[PlayerInfo]/[Bound]/[StageInfo]/[BGdef]` 与 SFF/AIR/BGM 分离；BG 图层支持 normal/parallax/anim、delta、tile、trans。
- **键位**：Ikemen 使用统一的按键表与设置界面；默认提供 1P/2P 独立映射。
- **资源**：SFF（图集）、AIR（动作帧）、SND（音效）、DEF（INI 配置）、Screenpack/Motif。

NewKOF **借鉴流程和资源组织**，但没有把 Ikemen GO 作为运行时依赖，也没有复制其战斗模拟。BattleCore 仍是唯一权威模拟。

## 架构

```
Boot.tscn (Node, 主场景，按参数路由)
├── Game.tscn (Control)
└── GameRoot (C#)
    ├── CanvasLayer -10? / 4  GameBackdrop   （屏幕空间背景）
    ├── CanvasLayer 5        Screens        （标题/主菜单/选人/选图/设置/键位/结算）
    ├── Battle.tscn          BattleScene    （仅在战斗时创建）
    │   ├── StageVisualLayer (导入地图图层，Node2D，随 Camera2D)
    │   ├── Fighter1/2       FighterVisual  （现有 AIR 图集投影）
    │   ├── ManagedCamera    Camera2D 4x    （320x180 逻辑视野）
    │   └── Projectile/FX/DebugBox          （现有表现层）
    ├── CanvasLayer 10       GameHud        （生命/计时/胜场/连击/队伍/Round/暂停）
    └── GameAudio           （Master/BGM/SFX 总线）
```

### 坐标与摄像机

1. **战斗世界坐标**：BattleCore X 向右、Y 向上，地面 0。历史行为不变。
2. **舞台物理边界**：`StageRuntime.Definition` → `StageDefinition`。MVP 地图使用“摄像机能看到的可玩范围”（如 ±135/±110），原始 `leftbound/rightbound` 保留在 JSON 的 `bounds` 供审计。
3. **摄像机可视范围**：Camera2D 位于世界 `(160,90)`，zoom=4，逻辑视野 320x180；水平跟随双方中点并按 `[Camera] boundLeft..boundRight` 限制；垂直按最高角色轻微上移并受 `boundHigh/boundLow` 限制。
4. **屏幕渲染坐标**：Godot 1280x720；战斗节点、地图、飞行道具和 FX 使用同一相机变换；HUD/菜单在 CanvasLayer 中，不受相机影响。

历史验证仍使用 `Battle.tscn` 的 1280x720 屏幕空间路径（`ManagedMode=false`），因此阶段 14–33 的坐标与证据不变。

### 数据

- `data/roster.json`：角色目录（fighterPath / visualId / 头像 / 立绘 / 模式名）。实际战斗 JSON 从 `data/characters/...` 读取。
- `data/presentation/*.json`：状态/招式 → 动画；新增可选 `visualId` 指向导入图集目录。
- `data/stages/*.json` + `assets/` + `thumbs/`：由 `tools/MvpAImport/import_stage.py` 从本地 Ikemen/MUGEN Stage 生成。
- `data/ui/`：Open Sans 字体、Terry 头像/立绘裁剪。
- `data/audio/`：原创合成占位 UI/BGM/战斗音效（可替换，不影响事件合同）。
- `user://settings.json`：音量、回合数、时间、AI 难度。
- `user://input_bindings.json`：P1/P2/菜单键位。

## 验收矩阵（按修改类型）

| 类型 | 验证 |
| --- | --- |
| UI | 真实 Vulkan 窗口，按渲染帧注入按键，截图检查标题/主菜单/选人/选图/VS/HUD/暂停/结算 |
| 输入 | 键位冲突、重绑后跨进程持久化、恢复默认、窗口失焦释放；手柄映射仅代码/合成事件，未宣称实机验收 |
| 地图/摄像机 | StageRuntime 解析、边界、缩略图、Camera2D 跟随、逻辑状态不变；历史 Battle.tscn 回归 |
| 音频 | 事件 ID 去重、总线音量、退出释放；BGM/SFX 为可替换占位资源 |
| 战斗配置接入 | 阶段 33 定向验证（C#/Python/Stage33 audit） |
| 共享内核修改 | 仅在最终封版执行完整 C#/Python/Stage33/历史冻结门禁 |

## 交付步骤

1. A1 主菜单与模式选择。
2. A2 数据驱动选人（Terry 默认/模式 2、镜像、CPU）。
3. A3 正式 HUD 与 Round/KO/结算。
4. A4 Stage DEF/SFFv2 导入（3 张地图）。
5. A5 Camera2D、视差、分辨率适配。
6. A6 键位设置、持久化、设备映射接口。
7. A7 菜单/战斗/地图音频与音量。
8. A8 完整流程、实时帧率、Windows 导出包。
