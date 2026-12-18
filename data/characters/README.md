# NewKOF 角色编辑器验证数据

这是实际角色配置快照：覆盖默认与模式 2 的能量冲撞、Power Dunk、模式 2 CPU 派生，以及 R18-F 收尾恢复的第三套 RB2 和显式 426 指令别名。不是完整素材包，不含性能实验或新诊断补丁。收尾结果见 [R18-F 验收](../../docs/R18F_CLOSEOUT.md)。

- 特瑞默认及模式 2：各自目录内有可直接交给 BattleCore 正式加载器的 `*.fighter.json`，以及 `binding.json`。
- 第三套 RB2：`terry98-mvp-d-mode1/mode1.fighter.json`；名册按 `visualId` 复用模式 2 的同源图集和绑定，不复制第三份图集。默认/RB2/模式 2 分别为 54/53/56 招；默认与模式 2 的原 53/55 招逐项保持，仅增加挑衅和显式指令别名。
- 四名隐藏预览角色：这里提供其 `binding.json`；战斗 JSON 已在 [data/fighters/r17](../fighters/r17)，名册仍保持隐藏。
- 从 [data/roster.json](../roster.json) 的 `fighterPath` 和 `visualId` 查找角色文件；不要由显示名猜目录。
- 这里明确未提交 manifest 素材索引、图集、立绘、音频、原 MUGEN ZIP、游戏运行包或用户设置。编辑器可以验证 JSON、命令、帧数、判定和表现引用；实际动画渲染仍需要已授权素材及其本地导入生成的资源。只克隆本目录不等于拿到可运行资源包。

## 快速验证

```sh
dotnet test tests/BattleCore.Tests/BattleCore.Tests.csproj --filter FullyQualifiedName~MoveListPageTests
```

该专项用正式加载器读取两份真实特瑞配置并生成暂停出招表。编辑器保存自己的配置时，用 `FighterDataLoader.TryLoadDocument(json, sourceName, ...)` 校验战斗 JSON，用 `SpriteBinding.Parse(json, visualId)` 校验表现；参考[编辑器接口](../../docs/CHARACTER_AUTHORING.md)、[字段定义](../../core/BattleCore/Data/FighterDataDtos.cs)及[不依赖素材的合成样例](../../docs/examples/R17EditorExample.fighter.json)。`actionBufferFrames` 以每个招式的实际配置为准，省略代表关闭，不按分类推断。

配置值与该版本的本地发布配置相同（仅重排 JSON 空白）；导入脚本仍是生成来源。本目录其他未跟踪的路径继续忽略，避免提交第三方或中间资源。更新快照应显式核对数据版本与发布范围，不要整体强制添加目录。

## 同步生成配置（需要授权本地资源）

角色原 ZIP、导入基线、图集和声音等资源并不在这个数据目录里。已安装与项目对应的原始素材和导入基线时，按 C→D 顺序重建角色数据（E 的 CPU 提示由这些生成器一起写入）：

```sh
python tools/R18C/build_charges.py --write --report build/r18c-charge.json
python tools/R18C/build_mow.py --write --report build/r18c-mow.json
python tools/R18D/build_dunk.py --write --report build/r18d-dunk.json
python tools/R18F/build_rb2.py --write --report build/r18f-rb2.json
```

记载与证据入口：[能量冲撞](../../docs/R18C_CHARGE_CANDIDATE.md)、[模式 2 能量冲撞](../../docs/R18C_MOW_CANDIDATE.md)、[Power Dunk](../../docs/R18D_POWER_DUNK_CANDIDATE.md)、[CPU 派生及原版路由核对](../../docs/R18E_TERRY_ROUTE_AUDIT.md)。发布验证：Windows 全量 BattleCore 4,131/4,131；两模式玩家 Windows Vulkan 36/36（C+D 导出包），E 人机 Windows Vulkan 3/3（隔离工程）。未替换 Windows 正式包。
