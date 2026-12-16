# R17 接入工具

本目录复用正式 JSON 与现有 MUGEN 图集导入器，不执行原包脚本，不生成新的角色数据格式。原始素材在忽略目录保存，代码、配置、来源哈希和验收记录随 Git 保存。

按顺序在项目根目录运行以下命令。需要现有 Python 环境中的 Pillow，资源观察另用 psutil。

```powershell
python tools/R17/import_characters.py
python tools/R17/build_profiles.py --preview-roster build/r17-preview-roster.json
python tools/R17/audit_contracts.py
python -m unittest discover -s tools/R17 -p 'test_*.py'
dotnet test tests/BattleCore.Tests/BattleCore.Tests.csproj -c Debug
```

`--downloads` 可指定四个 ZIP 的所在目录。每个包有独立目录，解包拒绝目录逃逸、重复覆盖及已经被修改的原始文件。重新导入核对 ZIP 身份，调色板策略变动只重建临时生成文件，完成后验证目录并清理。正式角色和 binding 生成器重复执行幂等。

输出 `data/fighters/r17`、`data/presentation`、`tools/R17/profiles`、`data/characters/<visualId>` 和 `docs/r17`。四名角色目前都是隐藏的资源/动作预览，完整攻击数据与招式验收尚未完成。`build/r17-preview-roster.json` 仅供测试，改变其 hidden 不会完成角色战斗配置。

正式包验收与有界资源观察使用以下命令，输出必须为新目录。

```powershell
python tools/R17/package_acceptance.py --package-dir build/windows --output build/r17-package-new
python tools/R17/resource_soak.py --package-dir build/windows --output build/r17-soak-new --seconds 150
```

包内动作测试通过 Godot 的真实键盘事件与正常菜单发招，未强制写入 MoveId。它仍属于自动化按键，不能冒充人工手感、完整角色招式或最终平衡验收。资源观察不使用固定时间步，按 60 FPS 实时运行并记录进程内存、缓存角色、每次进战耗时、卡顿和逻辑积压。`--ui-cycle-roster` 是通用验收驱动，沿正常选人菜单切换角色。

完整流程、AI、练习模式、菜单与性能回归沿用 R13–R16 工具。权威机制及待确认规则见 `docs/r17/MECHANISM_DESIGN.md`，外部编辑器对接 `docs/CHARACTER_AUTHORING.md`，验收状态以 `docs/R17_ACCEPTANCE.md` 为准。
