# 任务 J · 配色编辑与实机验收

后续[任务 5 实机复验](task5-training/README.md)沿用下述 v1 格式。损坏或版本不兼容的栏位会标出 `!` 并禁选，复制时跳过。初始栏不可读时回到只读原配。若空栏在扫描后出现文件，保存会失败并保留原文件。导出时请选择存档目录之外的 JSON 文件，编辑器会阻止直接覆盖配色库、设置和键位文件。

基线为远端 `main` 的 `28363a10e8f2c4ada817bf06c8a4b8b26b5dbd2e`。独立分支为 `codex/character-palette-editor`。本轮只面向正式可选的特瑞三种形态。正式角色包、名单、训练页、战斗内核和回放数据格式均未修改。

## 操作

1. 从主菜单「游戏设置」下方进入「配色编辑」。左上箭头按公开名单切换角色和形态。预览可切换待机、行走、攻击、受击，空格暂停。点击「对比原色」切换预览，草稿保留。
2. 原配色只读。每个形态有 01 至 08 共八栏，下方色条表示已有存档。点色格或按方向键选中源索引，Tab 在人物和特效间切换。超过五行的分组可翻页。特效页单独播放选中分组对应的实际剪辑。
3. 选择「单色阶」或「整组色阶」。拖动滑杆，或输入 RGB、HSV、六位十六进制并回车。整组以当前色阶为基准，色相整体旋转，饱和度和明度分别按锚点两侧线性缩放。拖动一次只记一条历史。可撤销、重做、恢复本组或全部颜色。快捷键为 Ctrl+Z、Ctrl+Y、Ctrl+S。
4. 在底部命名和保存。复制会使用另一空栏位，预览后再保存。导入同样只改草稿。删除需要确认。切换栏位、形态或返回主菜单前，未保存修改会触发提示。JSON 文件选择器从 Godot 用户目录打开。
5. 选人时 P1 默认用 O / P，P2 用 L / 单引号，手柄用 LB / RB，在原配色与已保存栏位间循环，跟随回避和吹飞专用键的绑定。3v3 先用上下选队员，练习模式确认 P1 后可操作假人。回主菜单清空当局选择，保存的配色保留。

P2 原有的镜像蓝调保留在原配、空配色和仅改特效时。自定义身体采用实际 RGB，去掉旧镜像乘色。共用立绘无可验证索引，选人和 VS 页面在自定义时用实战待机帧展示，头像和 HUD 保持原样。

## 范围与实现

| 形态 | 已验证的角色特效 |
| --- | --- |
| 默认 | 能量波、火焰冲拳、灌篮冲击、能量喷泉、饿狼爆破 |
| 模式 2 | 默认的五类及波动消散 |
| RB2 | 能量波、火焰冲拳、灌篮冲击、双拳气劲、灌篮喷泉、波动消散 |

身体有 14 个可编辑源索引。背心与帽鞋、牛仔裤与手套、头发与饰品分别共用色阶，另有皮肤和共用高光。源素材本身共用的部位不能逐件拆分。透明索引、歧义黑色轮廓、混合调色板闪光和扬尘锁定。通用击打火花、地图和 HUD 不读取角色表。

- [源索引与自动发现工具](../tools/CharacterPalette/README.md)复用导入器解码 SFF v1 的 PCX 原始索引，读取身体 ACT01 和特效 ACT03。按绑定、AIR 和实际招式确定每一作用域。逐帧逐像素核对已导入的 RGBA，在完整域内同时检查索引到 RGB 和 RGB 到索引的唯一性。双向核对也包含锁定色。出现歧义的索引不开放。
- [运行时描述](../data/palettes/)只记录源索引、分组、适用精灵、预览剪辑、可选形态白名单和资源摘要。图集没有重新打包。无源 SFF 也可运行已生成描述的正式包。缺描述、资源摘要不符或无可编辑特效时，页面提示不可编辑，原图仍可用。
- [查找表](../scripts/Palette/SpritePalette.cs)为每个实例按域生成两行最近邻纹理，第一行是排序后的源色，第二行是目标色。最多 255 对。着色器保持原图集 UV，精确查找并仅换 RGB。透明像素不命中，alpha 保留。角色关联的投射物与演出通过同一实例的 companion 获取特效表。残影冻结快照材质。公共材质、源图集和战斗状态不写入配色。
- [选人](../scripts/Game/GameRoot.PaletteSelection.cs)按席位、队员序号、fighterId 记录。开战复制队列，每次对局和交接按 ActiveSlot、fighterId、visualId 复核。模式 2 与 RB2 共用图集，独立读取各自的栏位与可用特效。

## 本地文件与交换格式

每个已保存栏位独立写入 `user://palettes/v1/<fighterId 的 UTF-8 SHA-256 小写十六进制>/<1至8>.json`。同目录临时文件写完再替换。原配无文件。导出沿用相同结构，文件内不带路径和槽号。例如本轮默认形态的最小改色示例如下。

```json
{
  "schemaVersion": 1,
  "fighterId": "TerryStrongRisingTackle",
  "visualId": "terry98-mvp-d-default",
  "resourceVersion": "a5fd4ddd2f98cca0fadc2ab351351e23c7d8e4210b22e60e3350cd188e818cfb",
  "name": "Lagoon",
  "changes": {
    "body": { "10": "#14BCCF", "11": "#006874" },
    "wave": { "58": "#40F8C0" }
  }
}
```

`resourceVersion` 为对应描述文件的 SHA-256，描述固定 LF。源清单按原始字节校验，绑定先将 CRLF 转为 LF。相关图集页按完整 RGBA8 校验，只有 alpha 为零的隐藏 RGB 归零，以兼容 Godot 的边缘处理。任一不匹配都不猜测新映射。

单文件不超过 32 KiB，名称去首尾空格后 1 至 24 个 UTF-16 单元，禁止控制字符。仅接受指定字段，拒绝重复键、异形态、版本不符、未知或本形态不可用的分组、未开放索引、非规范十进制键和非 `#RRGGBB` 值。只记录与源色不同的项，恢复默认后可为空。非法导入不覆盖草稿，损坏存档跳过并记录警告。

## 实机验收记录

Windows，Godot 4.7.2 .NET，RTX 3060 Laptop，1280 × 720。源码、基线、引擎副本、测试用户目录、构建缓存及证据均在 `D:\KOF-J` 下。截图、日志、原始角色文件和二进制留在本机。打开 `D:\KOF-J\evidence\final\index.html` 可拖动滑杆查看同帧对照。下列路径均相对 `D:\KOF-J\evidence`。

| 检查 | 结果 | 证据 |
| --- | --- | --- |
| Core 基线与 J | 两边各 4,487 通过，失败及跳过均为 0，逐条测试名称与结果一致 | `baseline.trx`、`j.trx` |
| 原创多索引和发现 | 9 项通过。含同色不同索引、链接、透明、跨帧冲突、源指纹漂移及形态隔离。两份描述重新生成比对一致 | `discovery-tests.txt`、`discovery-verify.txt` |
| 配色 JSON | 28 项通过，包括锁定色、未知键、重复键、错误版本、超大输入、跨形态拒绝和往返 | `palette.trx` |
| 全部可编辑精灵 | 409 + 503 个精灵，逐一核对源像素与上传的 LUT，共 13,876,904 像素，含 11,322,511 透明像素 | `render-headless.log` |
| GPU 实测 | Vulkan Forward+ 和 OpenGL Compatibility 均通过。两套资源各抽待机、攻击、受击、火焰、能量波，2.5 倍逐像素核对 RGB、alpha 和恢复原图，另测席位隔离、闪白、MAX、残影、加算 | `render-gpu.log`、`render-gl.log` |
| 编辑和持久化 | 三个独立 Godot 进程。验证单阶 RGB/HSV、整组 HEX、命名、撤销、重做、复制、重启读取、恢复、删除。文件对话框以自动选择信号提供路径。非法八位颜色产生预期警告，草稿不变 | `final/ui/`、`verified.log` |
| 实战对照 | 同一键序和逻辑帧，各取 30 帧。默认对基线 30/30 完全相同。P1 仅身体恰好 2 对替换，单改能量波只有 10 帧变化、共 7 对替换，组合时共 9 对，其他像素无变化。P2 仅改特效且未发招时 30/30 原样 | `final/reference/`、`final/original/`、`final/body/`、`final/fx/`、`final/p1/`、`final/p2fx/` |
| 同角色双席 | P1 Lagoon、P2 Orchid。在第 12、37、64 逻辑帧核对两套身体色阶互不串色 | `final/mirror/` |
| 3v3 | 六席同形态，依次 02/08、08/02、原配/原配。键盘与模拟手柄、选图返回、两次超时交接、第三场恢复旧蓝调均通过 | `final/team/result.txt` |
| 共用视觉包 | RB2 和模式 2 同用 03 栏，各自两级颜色可见，另一席对应自定义色像素数为 0 | `final/practice/result.txt` |

初次基线缺少历史生成数据。为两棵工作树补齐相同的本地测试 JSON 后重新全量执行，表中列的是补齐后的结果。另一次非整数缩放试验中，裁片纹理的最近邻取样与原图集存在偏差。最终版保留原 UV 并已重跑上述图形测试。覆盖范围是本轮正式形态与所列样本，未对隐藏角色、其他 SFF 版本或打包发行版作验收。

## 复现

两棵工作树都需要本机已有的角色资源和相同 Godot 导入结果。Core 的历史测试另需 `data/imported-characters` 下的 `terry98-mvp-d-throws-r1`、`terry98-stage28-final`、`terry98-stage32-tackle-r1`、`terry98-stage33-wave-r1` 相关 JSON。以下命令在 J 仓库根目录运行，`$gd` 指向本地 Godot .NET 控制台程序，`$base` 为已构建的基线。比较脚本需要一个全新输出目录，使用独立的 Windows APPDATA，不覆盖玩家配色。

```powershell
dotnet test tests/BattleCore.Tests/BattleCore.Tests.csproj
dotnet test tests/PaletteData.Tests/PaletteData.Tests.csproj
python -m unittest discover -s tools/CharacterPalette -v
python tools/CharacterPalette/discover.py D:\KOF-J\source
dotnet build NewKOF.csproj -p:NewKofPaletteAcceptance=true
& $gd --headless --path . res://tests/GodotPaletteAcceptance/PaletteRenderProbe.tscn
& $gd --path . res://tests/GodotPaletteAcceptance/PaletteRenderProbe.tscn -- --gpu-pixels
& $gd --path . --rendering-method gl_compatibility res://tests/GodotPaletteAcceptance/PaletteRenderProbe.tscn -- --gpu-pixels
dotnet build NewKOF.csproj
python tests/GodotPaletteAcceptance/compare.py --godot $gd --baseline $base --out D:\KOF-J\recheck
python tests/PaletteSelection/team.py --godot $gd --output D:\KOF-J\team-recheck
python tests/PaletteSelection/team.py --godot $gd --output D:\KOF-J\team-recheck --practice
```

## 与任务 I 的集成边界

本分支未合并任务 I。按顺序，`b8328f2` 为源索引发现和描述，`ab90a67` 为数据及渲染，`0ba5181` 为编辑页和双语文本，`0a79f11` 为选人和对战绑定，`069e4a6` 为验收与脚本 UID。共用主菜单入口单列为 **`f6df049`**，只涉及 `scripts/Game/GameRoot.cs` 的 Screen 枚举、Rebuild 分派、MainItems 插入项。位于设置后、退出前，未改变前五项索引。

合入 I 时保留双方新增枚举和页面分派，在最终菜单顺序确定后再择取入口。若同时新增菜单项，检查 `BuildMainMenu` 的高度与 `editor.gd` 的导航按键数。选人提交另涉及同文件的两处选人输入分派、返回清理及 StartBattle，保留 I 的训练菜单和出招表逻辑。
