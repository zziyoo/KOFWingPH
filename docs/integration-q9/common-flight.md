# Q9：真实公共 State 50 的受限宿主跳跃链

父提交 `bb75b73202f2779411fa1b61fdea0ea3b65bd70e`。小月在独立云端继续工作。新增显式 `commonRootHost=controlled-standing-air-v1`，原 v1、set-v1 和未选择公共源的默认路径不改变。此阶段限定 NewKOF 自身可控起跳宿主，并未声称已接通原生 40 或完整 Krizalid。

## 来源和实装

- 依照固定摘要的公开 Ikemen 公共 `common1.cns.zss` 第 145 行 50 与原角色实际 AIR 41/42/43 编译，禁止用缺失的下落 44/45/46 假补。两份原创 ZIP 从自己的 DEF/CMD/CNS/AIR/SFF 真实生成，不借助预录轨迹。
- 在真正的 BattleSimulation 自由跳跃接入 50：由原生控制器按相对水平速度选择 AIR，执行自身 Time 与无限持有帧时钟。NewKOF 仍负责起跳控制、世界碰撞与落地；该 opt-in 跳跃物理按照固定 `char.go` posUpdate 先用速度移动、再重力的语义顺序。启动时必须通过公共源与宿主重力位元相等门禁，飞行中比较公共程序推得的速度与真实宿主结果；任何未证明的操作、异动画、额外属性拒绝。
- 触地进入角色自己 authored 52，完整执行原 AIR 47 时钟，再进入真实公共 0。无输入时钟偷跑；对手命中或失去控制不继续保留自由跳跃的控制器。checkpoint 的状态 50 只允许空中、有有效已执行时钟、自己的 AIR；版本格式保留原字段和指纹域。明确拒绝缺 52、缺公共程序、错误重力、伪造 AIR/存档。
- 仅这条显式宿主路径闭合 50。源 40、其他原生姿态、空中连段、下降 AIR、整包及正式角色仍拒绝。未将宿主原有输入或位置逻辑冒充完整 Ikemen 原生行为。

## 实跑

| 项目 | 结果 |
|---|---|
| Q8/Q9 聚焦 Python | 15/15 |
| 原 Q8 多组单入口/多入口的生成 JSON | 64/64 字节一致 |
| 原 Q8 RootCheck | 464 Step/464 恢复；16 入招/返回、4 次落地 |
| 原 Q8 SetCheck | 480 + 800 Step、同数快照恢复；48 入招/返回 |
| Q9 AirCheck | 2 套不同原创角色；交换双方席位，分别测试垂直、前向、后向。720 个真实 Step、720 次 checkpoint 后重演字节一致；12 次 State 50 飞行、288 拍飞行时钟、12 次落地及返站、12 次落地后出招；4 个坏定义、3 个篡改飞行 checkpoint 拒绝 |
| 构建 | 成功，既有 CS8602 警告 |

先观察缺 host 的红线，后观察宿主真实加载拒绝，修复后按同一命令复测。独立对照落地帧、AIR 最后 held 元、坐标推进及速度更新，未重建原生录像。源文件的 SHA-256 和编译边界仍由既有 Q7/Q8 PIN 检查。

```bash
export Q8_IKEMEN=/path/to/pinned-ikemen-source
export PYTHONPATH=tools/MugenImporter:tools/Q8
python3 -B -m unittest discover -s tools/Q8 -p 'test_*.py' -v
python3 -B tools/Q8/air_archive.py --out q9-air-fixtures --ikemen-root "$Q8_IKEMEN"
dotnet run --project tools/Q8/AirCheck/AirCheck.csproj -c Release -- q9-air-fixtures
```

未重跑完整 7,058 项 Core、O2 全历史和真实五包；保持独立候选，不合主线、不开放角色。真实授权五包完整导入仍为 0/5，下一阶段是缩小 40→50 的原始输入和宿主起跳控制边界。
