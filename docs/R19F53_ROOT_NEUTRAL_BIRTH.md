# F53：源站立出生 AIR 的证据与范围

## A. 无 anim 头的隔离出生

- `AnimationResolver.ResolveClipName` 取得 NewKOF 站立动画组的 `idle`（正式特瑞三个表现组 `Standing` 均映射到 `idle`；隔离默认组也如此）；`FighterVisual.SpriteClip` 将该角色交给 `MugenSpriteVisual.StateClip`。`SpriteBinding.ResolveStateClip` 使用明确 `states.Standing` 或沿用传入角色。本阶段统一入口按相同优先级读取实际 `clips`，支持旧整数和对象两种表示。显式无效映射不降级；不选择第一项、可视 fallback、角色名或写死 AIR 号，不生成补丁式 states 映射。
- 表现入口必须是自己的完整 AIR，不接纳时间偏移、片段裁切、帧表、循环关闭或表现偏移来冒充源出生。输出报告分别记录 `standingBirth.origin`、`clip` 与 `action`；最后仍要拥有实际 AIR、碰撞、资源引用和依赖闭合。显式 StateDef `anim` 不依赖其出生角色绑定。
- 这证明**隔离 NewKOF 的原生出生交接**，不是说原版所有开场都用该 AIR。[固定 Ikemen system.go](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/system.go#L2558-L2579) 的首段初始化与之后真实开场状态不同；[StateDef 动画赋值](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/bytecode.go#L5438-L5444) 没有要执行的赋值时不重设当前 AIR。已有源招式结束仍继承实际上一 AIR 与时相；对手同拍新超停保存待执行的 Time=0，而非回到出生画面。普通原生走路、碰撞与快照旧格式仍走已验证路径。

## 验证方法

```sh
PYTHONPATH=tools/MugenImporter python -m unittest discover -s tools/MugenImporter/tests -p 'test_r19f53_root_neutral_birth.py'
dotnet test tests/BattleCore.Tests --filter FullyQualifiedName~R19F53RootNeutralBirthTests
```

原创 ZIP 走统一入口，使用真正的 AIR/CNS/SFF 和战斗核心。不会由资源生成推断真实特瑞可玩，也未执行 Windows 实机。本项目仍保留未知自动入口、全局条件和站立控制器的门禁。
