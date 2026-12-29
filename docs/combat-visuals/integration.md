# N 与 I/J 的表现接口

> 本文记录 N 基线 ab36d7a。N2 已集成 I2 和 H2，调整了预览色阶、轮廓与暂停处理。当前参数和实机结果见 [N2 集成验收](N2.md)。

N 从 main 28363a1 独立开发。对照只读 I/J 联调版本 cc5f578。此分支不引入选人、编辑器、存档或 UI 资源。

- I 的换人、回合重绑仍由 BattleScene.BindPalette 管理。J 的 SpritePalette.Lookup(false, spriteIndex, page, atlas) 负责 atlas 摘要和每席的 bank 选择。它给当前本体 ShaderMaterial 绑定 painted，按宽度至多 255、两行、最近邻、首行原 RGB 升序、次行替换 RGB 精确查表。没有匹配的帧或色值沿用原样。N 不自行选 bank。
- 本体 MugenSpriteVisual.Apply 先完成上述绑定和姿态。N 只借用本帧的 painted 纹理，在本席临时材质里先精确查表再做 PalFX，最后乘顶点色。每次重新投影前恢复原材质，J 的缓存、原图、同角色另一席、分身、独立特效、残影都不会被写入本体变色。没有 J 时直接使用原 RGB。同一帧的受击闪白让位给 PalFX。
- 表现时钟消费完整、有序、已确认的 PresentationFrame。L 的预测帧不可放进此流。重放已确认历史使用同一 scope 和事件号，撤销预览不写该流。回合切换清理临时效果，只有新比赛可重用第一回合身份。
