# NewKOF 角色编辑器验证数据

这是基于 `4ce50fd8ea3a0a61c2b1af3d64550efe1fbf6f77` 的真实配置快照，不是完整素材包，也不包含开发中的 R18-C/D/E 或 RB2。

- 特瑞默认及模式 2：各自目录内有可直接交给 BattleCore 正式加载器的 `*.fighter.json`，以及 `binding.json`。
- 四名隐藏预览角色：这里提供其 `binding.json`；战斗 JSON 已在 [data/fighters/r17](../fighters/r17)，名册仍保持隐藏。
- 从 [data/roster.json](../roster.json) 的 `fighterPath` 和 `visualId` 查找角色文件；不要由显示名猜目录。
- 这里明确未提交 manifest 素材索引、图集、立绘、音频、原 MUGEN ZIP、游戏运行包或用户设置。编辑器可以验证 JSON、命令、帧数、判定和表现引用；实际动画渲染仍需要已授权素材及其本地导入生成的资源。只克隆本目录不等于拿到可运行资源包。

## 快速验证

```sh
dotnet test tests/BattleCore.Tests/BattleCore.Tests.csproj --filter FullyQualifiedName~MoveListPageTests
```

该专项用正式加载器读取两份真实特瑞配置并生成暂停出招表。编辑器保存自己的配置时，用 `FighterDataLoader.TryLoadDocument(json, sourceName, ...)` 校验战斗 JSON，用 `SpriteBinding.Parse(json, visualId)` 校验表现；参考[编辑器接口](../../docs/CHARACTER_AUTHORING.md)、[字段定义](../../core/BattleCore/Data/FighterDataDtos.cs)及[不依赖素材的合成样例](../../docs/examples/R17EditorExample.fighter.json)。`actionBufferFrames` 以每个招式的实际配置为准，省略代表关闭，不按分类推断。

配置值与该版本的本地发布配置相同（仅重排 JSON 空白）；导入脚本仍是生成来源。本目录其他未跟踪的路径继续忽略，避免提交第三方或中间资源。更新快照应显式核对数据版本与发布范围，不要整体强制添加目录。
