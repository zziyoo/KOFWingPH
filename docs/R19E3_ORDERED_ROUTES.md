# R19-E3：来源可追溯的 CMD 顺序、距离及动作依赖

在 E5 的同一个整人物入口使用 `source_domain.routeModel = "E3"`。这是隔离的窄语义域，不是正式名册/整人物完成声明。默认适配器与既有原生命令表不变。来源为 `tests/fixtures/r19-e3/` 原创 CNS/AIR，没有原版角色素材。

- **实时身体距离**：中立和取消真正读取消费当帧的 `p2bodydist x`，复用 BattleSimulation 的实际双方朝向和地/空体宽。阈值 `<` 下调 1 个 Q16 最小单位保留严格边界；`<=` 保留原值。以源 CMD 先近后远顺序输出同一命令的变体，不拿固定测试距离判定。不同顺序、缺常量或缺任一竞争体都不能偷偷装剩余分支。
- **角色常量**：只从提供的源码 `[Size]` / `[Velocity]` 读取支持的键。报告记录具体文件/行、键、原始字面量、源文件指纹。原生体宽由原始 Size 提供，E1 循环动作直接读取 `const(velocity.run.fwd.x)`。无手设整人物替代值、无特瑞 State ID 分派。
- **CMD**：一次识别继续用原生优先级、方向读取及缓冲。这个孤立角色的源优先级在生成的命令数据上设置，复用既有识别器，不改正式角色的优先级。支持同一按钮的定向/裸按只有可证明的定向先于完整近远组；交叠无法证明明确拒绝。`buffer.time=3` 按源包容区间映射为按键年龄 0..2。只有被证明的那一条取消路线可以消费仅后续状态的命令；待机不能发动中段或自动末段。
- **取消/派生**：支持地面受控中立、源状态/真实动作时钟、源姿态、命中/防御/接触条件及有无距离门禁。动态前置条件用实际取消窗口检查，后续状态从原始 CNS/AIR 独立启动并结算；从 CMD 到中段后，可通过无输入的 `ChangeState + movecontact` 进入真实末段，空挥不会假派生。闭合前记录实际引用；未生成/未闭合传播到上游，再检查同一物理键的竞争路线及从中立的可达性。原生正式防御规则由原创 `native-policy.json` 显式选用，未改防御语义。
- **明确阻塞**：对象 `helper(...), var(...)`、NumHelper/NumProj 等留 R19-F。未知外部常量、任意动态 CMD 表达式、角色 Y/屏幕坐标、可变状态姿态、启动帧取消、负距离、竞争性自动分支、多状态循环图都不能假装有通用适配。原版特瑞的 205/300 及所有依赖完整角色源的实机结论不以此样本推断。

## 循环长度验收

AIR 的 4 帧是视觉周期，不是动作总长。E3 循环必须声明观察上限，且在该上限之前，时间与真实持向条件必须存在至少一条可退出路径。原创 770 使用 60 帧观察上限、CNS 最早第 8 tick 释放。未持前的两席实测必须完整覆盖 0–7 并在下一 tick 正常退役，每帧位移恰为源常量 2.5（两向镜像）；核心还覆盖持续持前跨过第 8 tick 后，松开当帧退出。旧转换器兼容配置不变。

## 可复跑验收

原创样本 6 个状态分别代表近/远、方向同键、仅取消中段、仅接触自动末段、角色常量驱动的地面循环。核心按场景核验双方、朝向、地/空宽、实时边界、先按/到期、命中/防御/空挥、连续扣血及动作退役。

```powershell
$env:PYTHONPATH = "tools/MugenImporter"
python -m unittest discover -s tools/MugenImporter/tests -p test_r19e3_routes.py
dotnet test tests/BattleCore.Tests/BattleCore.Tests.csproj --filter FullyQualifiedName~R19E3OrderedRoutesTests
python tools/R19E/windows_e3_acceptance.py --godot <Windows-Mono-console.exe> --visual <原已授权的预览图集> --output <新建的小型日志目录>
```

Windows 脚本与 E2 使用同一个允许的预览图集目录（通常为 `data/characters/terry98-mvp-d-mode2`），只投影现有像素，不占同一正式运行包或读取玩家设置；每场隔离 APPDATA/LOCALAPPDATA。两席共 18 场，实际验证由 Windows 回执登记，不从核心结果冒充。
