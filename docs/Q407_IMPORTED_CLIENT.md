# Q407 外置角色接入正式客户端（实验入口）
在 Godot 入口 Boot → Game 中增加可选的“导入角色测试对战”。只有用户外置目录具有有效索引时显示，不改变原有正式角色名单、对局/训练、网络或旧回放。双方分别选择并确认，调用真实计量 SourceImportedRoundProgram，而非将原包冒充为旧 FighterDefinition。Esc 返回，R 重开，Ctrl/F1 判定框。暂保留独立实验工程原始键位和简易 HUD/舞台，不代表正式赛制、音效、键位设置、手柄或混合旧角色已经验收。

## 外部文件
用户可在 Godot 用户数据目录下创建 wingph-imports，或启动时传入 -- --ui-imported-data=<绝对路径>。索引为 imported-roster.json，同级 banks/<id> 与 art/<id>。先用 python tools/ImportedRoster/prepare_catalog.py <数据目录> <角色标签JSON> 创建索引；标签数组每项包含 id、displayName、displayNameZh。程序校验统一 bank manifest、四种程序产品 SHA-256、同一原包与 DEF 身份、图集 PNG 页与 SHA-256、每一 sprite 取图矩形；不允许目录跳转或符号链接，不复制至公开仓库。真实角色包和编译产品须保持私有。空目录或索引不可读取时保留旧主菜单。

## 验收
- C# 加载真实五角色，22 页图集、6,222 个去重后的 sprite 条目，8 个篡改反例拒绝；Python 索引测试五项通过。
- Godot 4.7.2 .NET 真实主客户端场景，无头菜单双席选择五对不同角色入场，真实键盘 D 输入各推进 18 帧（位移 47.60、44.20、41.04、52.39、53.86），每次 Esc 回到原主菜单。无外置包仍是原菜单。此为独立候选，未做可见窗口及手柄手感验收。
- 旧实验工程保留独立工程入口与 smoke 参数。未将 Iori 加入已验证外置名单。
- 独立实验工程重新构建并通过真实输入：五角色切换、普通命中后恢复（16帧）、重QCF捕获（207帧回滚）、保留动作GP触发崩防（99帧回滚）。
