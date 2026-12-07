# MVP-C 参考与原版合同

## 本地参考源

- Terry（stage33 dual engine）：`local-mugen/stage33-dual-engine/chars/terry/`
  - `Terry.cmd`：`recovery = x+a`（AB）、`y+b`（CD）。
  - `Terry-N.cns`：State 600 / 610 / 630 / 640 空中普通技；State 700 / 710 紧急回避。
  - `Terry.cns`：State 650 空中吹飞。
  - `Terry.air`：动作 600/610/630/640/650/700/710 的帧时长、Clsn1/Clsn2。
  - `common_kof.cns`：State 52/53 落地动作 47（2+3 帧）。
- 拳皇 Wing：`C:\Users\32360\Desktop\wingEX1.2前瞻版_拆分版\WingEX1.2_Flash闭包版_多模式测试版`
  - UI 背景/头像/舞台预览从本地 SWF 的位图标签提取；未引入 Flash/AS2 运行时。
  - BGM：`sound/main.mp3`、`order.mp3`、`Battle.mp3`、`Battle1.MP3`。
- 中文字体：`C:\Windows\Fonts\NotoSansSC-VF.ttf`，SIL OFL 1.1，许可证随字体放入 `data/ui/fonts/NotoSansSC-OFL.txt`。

## 空中普通技合同（从原版 AIR/HitDef 推导）

| 动作 | 原版 State | Startup | Active | 地面硬直 | 防御硬直 | 备注 |
| --- | --- | --- | --- | --- | --- | --- |
| JA | 600 | 4 | 7 | 9 | 11 | High/Air guard |
| JB | 610 | 4 | 9 | 9 | 11 | High/Air guard |
| JC | 630 | 3 | 8 | 9 | 11 | High/Air guard |
| JD | 640 | 4 | 7 | 9 | 11 | High/Air guard |
| JCD | 650 | 16 | 4 | 12 | 11 | Mid/Air guard，吹飞/倒地 |

- 空中攻击使用 `FighterLogicState.AirAttack`，`MoveElapsedFrames` 决定生效窗口；重力照常积分，攻击持续到落地。
- 落地统一进入 `Landing` 5 帧（原版 State 52/53 + 动画 47 的 2+3 帧），期间不可行动。
- 每次跳跃最多一次空中攻击；落地或被击中后重置。
- 攻击框转换为世界单位（offsetForward/Up、halfWidth/Height），受击框使用原版 Clsn2 时段。
- 伤害使用 `dynamicDamage` 基础值；空中轻/重攻击按原版 State 变量与现有 ground 合同比例取值，未修改随机数或基础倍率。

## 地面 CD 与 AB

- 地面 CD：`HeavyPunch + HeavyKick` 同帧；`GroundBlowback` 优先级 6，高于单键 HeavyKick（-2）。原版合同为 State 250。
- AB：`LightPunch + LightKick`；Neutral/Forward → State 700，Back → State 710。
  - 8 帧 Startup、17 帧移动（5 单位/帧）、8 帧 Recovery。
  - 打击无敌 25 帧；投技判定未修改，仍可被抓。
  - 越身由世界坐标直接位移完成；地图边缘由 `StageDefinition.ClampX` 限制。
- 快捷键：`Blowback` → `HeavyPunch|HeavyKick`；`Avoid` → `LightPunch|LightKick`，均在输入层产生等价组合位，仍走 Command 识别。

## 换边斜跳根因

`FighterStateMachine` 起跳时把相对方向 `Forward/Back` 直接当作世界 `±X`，没有乘 Facing。朝左时 `Forward` 是屏幕左，却被加到了 +X，导致 ↖/↗ 反向。修复为 `forwardSign = facing == Left ? -1 : +1`，并将其作为 `Tick` 参数传入；P1/P2 朝左的世界位移已有测试。

## 地图边界合同

旧配置把 `[Camera] boundLeft/right` 直接当作玩家边界（stage1 ±110）。MUGEN 的玩家可移动范围应是：

```
left  = camera.boundLeft  − (localCoord.width * worldScale / 2 − screenLeft)
right = camera.boundRight + (localCoord.width * worldScale / 2 − screenRight)
```

`StageCatalog` 在游戏侧推导该值，不修改历史 stage JSON 或研究夹具。结果：

| 舞台 | camera | 推导玩家边界 |
| --- | --- | --- |
| stage1 | ±125 | ±270 |
| kfm | ±150 | ±295 |
| interactive-training | ±30 | ±160 |
| training-hd | ±125（已 scale） | ±270 |
| wing-galaxy | ±220 | ±365 |
| wing-gears | ±180 | ±325 |

摄像机逻辑视野固定 290 世界单位高，站立角色约 38% 画面高；`canvas_items` 拉伸保证 960/1280/1600/1920 比例一致。

## Wing 素材使用范围

- `data/ui/wing/title-galaxy.png`：Wing game.swf 位图标签提取的星系背景。
- `data/ui/wing/menu-gears.png`：紫色机关背景。
- `data/ui/wing/select-brush.png`：绿色笔触背景。
- `data/ui/wing/enemy-portrait.png`：Wing 角色头像位图（暂未在正式 UI 使用）。
- 新舞台背景由上述位图放大/裁切生成；不是原版多图层 BG，也不声称像素级复刻。
- Wing 中文字体未直接复用；使用 Noto Sans SC 以保证导出包字形完整。

## 不适合复用的内容

- Flash/SWF 矢量 UI、遮罩与 AS2 逻辑未重写。
- BGCtrl / Video / 复杂 xscale 舞台未支持。
- 无真实手柄/Hitbox 实机验收，仅 GUID 分配与模拟事件。
- 第三方 Terry、Wing、MUGEN 素材授权未确认，导出包仅内部测试。
