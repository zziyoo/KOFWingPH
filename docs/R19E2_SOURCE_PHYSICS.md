# R19-E2 / E1 剩余运动：源物理和原生落地

基于实验分支 `c38d7f1`，不修改正式运行包、设置、正式名册、性能方案，未使用 Terry 私有素材或修改草稿 PR。三个原创状态（73、813、827）使用 E5 统一入口生成、闭合；这些编号仅属于夹具。

## 本轮语义与边界

- 受控空中入口 `type=A / movetype=A / physics=A`：空气动作进入时没有 `velset` 就接续当前世界速度；显式零覆盖两轴。运动控制器仍按原顺序执行，再走现有确定性空中积分、场地墙体、推挤、格挡和被击飞结算。按 [Ikemen-GO 运动更新](https://github.com/ikemen-engine/Ikemen-GO/blob/f39d863d725229e803cf52daa84a8250d4ac3700/src/char.go#L10426-L10466) 的顺序先用当前速度位移再施重力；重力读角色实际 NewKOF 公共配置，不调整现有跳跃。
- 末帧仍有符合 HitDef 的 AIR 框时不补造收招。经过动画末端之后攻击框结束，人在空中时继续走共享物理。支持精确的下降触地条件 `pos y>=0 && vel y>=0`，可拆为同组触发，通过身份显式声明的 `Landing` 适配进入已有 5 帧空中攻击落地状态；不等到下一动作帧穿地。标记任何不同目标或动态条件为缺口。被打断时原生成熟的受击轨迹优先，退役源动作及速度独立清理。普通原生空中攻击行为不变。
- `PosSet y` 是**相对地面原点的绝对竖坐标**，不是 `PosAdd`；绝对设置覆盖先前同轴位移，后续相对操作仍生效。原规则的 `PosSet x` 取相机锚点，[Ikemen-GO 控制器](https://github.com/ikemen-engine/Ikemen-GO/blob/f39d863d725229e803cf52daa84a8250d4ac3700/src/bytecode.go#L6407-L6431)；本轮明确拒绝 X，而非硬编码为世界 X。平台、坡面、重定向仍不支持。
- `physics=S`：可声明证据支持的 `sourceStandFriction.retention` / `stopBelow`，先按当前水平速度移动，再乘留速并将阈值内的残速归零。旧地面生成配置未声明摩擦时维持原兼容口径。原始常量的提取/比例解析、未在定点网格精确表示的配置、独立 `physics=C` 摩擦不冒充已完成。
- `AssertSpecial NoAutoTurn` 仅作用于当帧原生自动转向，不抑制显式 FaceP2，也不在动作结束后泄漏；依据 [原引擎的自动转向门禁](https://github.com/ikemen-engine/Ikemen-GO/blob/f39d863d725229e803cf52daa84a8250d4ac3700/src/char.go#L7098-L7110)。NoWalk、NoShadow、Intro 和其他无已接入等价公共接口的标志明确拒绝。
- 仅在空中源攻击使用已有原生取消配置（两种指令顺序皆可），只允许空中目标且换招当帧旧动作不得继续位移或攻击。未导入源 CMD 取消链、动态距离或 `StateTypeSet` 切换物理姿态。源空中移动、地面转换起跳、任意原始落地状态脚本仍是独立能力，不能从此夹具推断真实角色已经可转换。

## 复跑与验收

```powershell
dotnet test tests/BattleCore.Tests/BattleCore.Tests.csproj --filter FullyQualifiedName~R19E2SourcePhysicsTests
$env:PYTHONPATH = "tools/MugenImporter"
python -m unittest discover -s tools/MugenImporter/tests -p test_r19e2_source_physics.py
python tools/R19E/windows_e2_acceptance.py --godot <Windows-Mono-console.exe> --visual <授权预览绑定及图集目录> --output <新建的小型日志目录>
```

需要先在当前实验代码上构建 Godot Mono 客户端。Windows 脚本重新转换并核对 JSON，只硬链接现有允许的预览资源，隔离 APPDATA/LOCALAPPDATA；不导出包。两席的继承、显式零/归位、命中、防御、空挥、受击中断、地面摩擦共 14 场；逐项确认源动作和画面、实际体力变化、停顿与落地。墙体、取消、快照续跑由核心专项覆盖。真实角色和 Windows 实机是否通过以各自运行回执为准，不从云端核心结果推断。
