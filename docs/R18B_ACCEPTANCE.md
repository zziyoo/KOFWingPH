# R18-B 突进型特殊技与空中运动候选验收

本轮基于 `fce73a2d6aa429993c49ddc05ca1352d9a3169f4`，在 `codex/r18-b-terry-rush-air` 开发。开始时通过 `http://127.0.0.1:7897` 查询远端，主分支与 HEAD 为 `dbc5b45237cbb14646c1c246d5bb8111638feb61`，R18-A 分支仍为上述修复提交。初始工作区干净，R18-A 尚未合入主分支。

R18-A Release 基线在本机实际复跑为 **3794 通过、0 失败、0 跳过**。两种玩家模式及历史回归所需生成配置均存在。候选保留已有强弱波、模式 2 近身和板边补偿，正式 `build/windows` 的四个主文件与名册保持原指纹。上一稳定候选 `build/windows-r18a-cornerfix` 保留，本轮只保留一个最新 R18-B 构建目录和一个 ZIP。未改玩家设置、四名隐藏角色、R18-C 或开场性能实验。

使用本机已有的获授权 Terry ZIP，SHA-256 为 `299203338248952735fd33b4951aba84b39580123290abd8ac70387580ff4698`。DEF、CNS、CMD、AIR、SFF、ACT、SND 与既有研究同指纹，两模式图集覆盖新动作及落地动作，没有补用其他版本素材。源行、控制器、命令、碰撞框、公式和采样指纹见 [源审计](r18b/source-audit.json)。原始包和生成素材仍不加入 Git。

四条源 CMD 路由没有根 `var(10)` 模式门。逐条检查 CNS 后确认两模式的四个状态共用动作和基础攻击合同，语音通过根模式选择。弱强版本分别解析动作、速度及伤害，未把弱版直接提伤害作为强版。

表中 t 从 0 开始，速度为每有效逻辑 tick 的前向或向上位移。起手、有效、收招均由当前 `MoveFrameData` 及正式配置生成。

| 模式 | State | 实际输入 | 起手 / 有效 / 收招 | 起飞 t | 落地 t | 前速 | 初始上速 | 重力 |
| --- | ---: | --- | --- | ---: | ---: | ---: | ---: | ---: |
| 默认 | 1100 | 214+A | 13 / 10 / 18 | 13 | 23 | 7.5 | 0.8 | 0.2 |
| 默认 | 1110 | 214+C | 17 / 19 / 20 | 17 | 36 | 9.5 | 1.8 | 0.2 |
| 默认 | 1300 | 214+B | 5 / 12 / 21 | 7 | 25 | 3.5 | 6 | 0.6 |
| 默认 | 1310 | 214+D | 9 / 20 / 19 | 11 | 35 | 5 | 7.5 | 0.6 |
| 模式 2 | 1100 | 214+A | 13 / 10 / 18 | 13 | 23 | 7.5 | 0.8 | 0.2 |
| 模式 2 | 1110 | 214+C | 17 / 19 / 20 | 17 | 36 | 9.5 | 1.8 | 0.2 |
| 模式 2 | 1300 | 214+B | 5 / 12 / 21 | 7 | 25 | 3.5 | 6 | 0.6 |
| 模式 2 | 1310 | 214+D | 9 / 20 / 19 | 11 | 35 | 5 | 7.5 | 0.6 |

四招原始方向识别窗口均为 16 tick，Helper 输入锁存为 12、持键减 1、松键减 4。候选继承既有玩家键盘方向容错，分别显式配置 11 帧动作预输入。未填写该属性的招式仍关闭预输入。正常取消入口复用同模式已核实的 `var(1)` 普通特殊技窗口，四招没有新增中途出边或超杀取消。测试分别验证自然收招队列和非法提前取消。

突进拳的本地攻击框为 `[8,-84,71,-61]`，在有效段共享一次接触资格。根状态结束后分别进入 1105、1115，前速在该落地 tick 归零。无接触时总前移为 75、180.5。火焰使用原 Action 1101，语音默认 10,21、模式 2 为 10,41，动作声 12,4，落地 4,0。

跃进踢在 E2、E3 各前移 8，再按独立初速度及重力积分。E3–E6 使用各自真实 AIR 框，包含最初朝身后的框与强版源文件的反向矩形端点，导入时规范端点顺序。1300 的四段有效窗口为 t5–8、9–11、12–14、15–16，1310 为 t9–16、17–23、24–26、27–28；各段可重新接触，使用原伤害除数递增合同。根动作 t25 / t35 切换 1305 / 1315，再有 13 帧落地收招。无接触时总前移为 79、136。语音默认 10,23、模式 2 为 10,43，动作声 12,6，默认模式另在 t20 播 10,24，落地 4,0。

| 攻击合同 | 1100 | 1110 | 1300 | 1310 |
| --- | ---: | ---: | ---: | ---: |
| 普通 / 反击伤害基数 | 18 / 23 | 22 / 30 | 10 / 10 | 11 / 11 |
| 当前玩家首击伤害 / 反击 | 138 / 177 | 169 / 230 | 77 / 77 | 84 / 84 |
| 发动回气 | 109 | 109 | 93 | 93 |
| 每次命中或防住回气 | 109 | 109 | 31 | 31 |
| 受方回气 | 15 | 15 | 15 | 15 |
| 命中打停，攻方 / 受方 | 11 / 13 | 11 / 13 | 8 / 10 | 8 / 10 |
| 防御打停，攻方 / 受方 | 11 / 11 | 11 / 11 | 8 / 8 | 8 / 8 |
| 防御硬直 | 18 | 18 | 18 | 18 |
| 命中硬直 | 击飞至落地 | 击飞至落地 | 地面 19，空中击飞 | 地面 19，空中击飞 |

伤害继续使用既有玩家 `damageRules`，包括固定波动 0 和受击中的既有防御系数。原版 trace 中 `var(21)` 会变化，因此原版实测伤害与候选数值分别保留，未声称每场伤害相同，也未改写 R18-A 的全局伤害配置。正式攻击没有新增万能追加或强制倒地标记。MAX 本轮验证为既有冻结合同，未将原版所有 MAX 条件攻防增幅作为额外版本重新配置。

本轮公共修改保持在实际发现的问题范围内。

- `airMotion.clampAtGround` 为显式可选字段，缺省 false。原版弱突进拳 t22 脚底约低于地面 1 单位，t23 才转换落地。候选 t22 高度钳到 0，同时保留空中资格、下降速度和末帧攻击，t23 才清速度。测试先因缺少字段失败，再验证该帧、下一帧及旧默认拒绝提前穿地的合同。此处是明确的地面适配差异。
- 普通跳跃的低空穿身高度门此前也限制了 `airMotion` 攻击。新增双席失败样本显示强跃进踢持续推走蹲姿目标，原版能从上方越过。修复让脚本攻击运动交给已有 Clsn3 / Clsn2 求解器，普通小跳限制保留。原版和候选双模式、双席均验证真实越身及下一次反向输入。
- 该贴边样本还存在浮点与定点的数值边界差异。t16 原版高度约 36.000004，浮点矩形运算仍算接触；候选为 36.000137，真实框提前一 tick 分离。右向原版最终坐标为攻击者 100、目标 36，候选为 102.5、33.5，左向为镜像。两者均完成穿身。保留源 0.6 重力及公共固定点规则，没有调招式参数来追平此 2.5 单位位置差异。
- `effects[].followOwner` 为 binding v2 的可选字段，缺省 false。突进火焰原来停在生成坐标，现跟随同一动作实例的权威位置、朝向和动作时钟，冻结同步停止，受击或动作结束时移除。解析测试先失败，纯采样及 Vulkan 的逐帧角色坐标对照随后通过。表现层没有角色名或 State 编号战斗分支。

新招式直接进入现有配置加载器、编辑器只读视图、`MoveFrameData` 和出招表。自动显示真实攻击区间、起手、有效、收招、命中 / 防御硬直及预输入，界面没有手填表。新增地面钳制属性也经正式加载器和作者接口暴露。

## 最终验收

- BattleCore Release 新鲜全量 **4,049 / 4,049** 通过，0 失败、0 跳过；其中 R18-B 专项 255 项，包括 8 项独立反击伤害用例。Astra 云端复跑专项 255 / 255，并独立重放两模式、双席的 40 组持后与松键边界，未发现可复现的战斗逻辑异常。
- 同指纹 Windows Vulkan **112 / 112 个独立场景**通过：中央 32、板边 32、空挥 16、出招表 2、穿身 4、R18-A 既有招式 20、暂停/受身/镜头回归 6。4 场定向复跑另计；原版对照 36 个独立场景通过，其中旧引擎 4 场防御用例经定向复跑完成。出招表审计 96 招、9,208 状态采样、17,472 个逻辑 tick。
- 首轮中央矩阵 31 / 32。模式 2、P1 强跃进踢防御用例，受方 F58 曾显示防御，F59 至 F76 回到待机，F77/F91 实际吃到 84/37 伤害，并非没碰到。全矩阵同包重跑 32 / 32，该场 F77/F91 均防住，各扣 7；同用例另两次重跑均防住。旧日志没有焦点或持续键态，不能断言为何只防了一帧。本轮未为这次偏差改动招式、判定或运行时代码；只让验收脚本明确区分未接触、命中和防御，并加 4 项测试。
- 原始日志、TRX、逐场参数与截图保留在 `build/r18b/`；结果与证据 SHA 见 [验证清单](r18b/validation-summary.json)。官方安装目标为 `build/windows`，上一正式版位于 `build/windows-rollback`。本轮不涉及 R18-C、性能验收或玩家设置。

实测候选在提升前位于 `build/windows-r18b-candidate/NewKOF.exe`。ZIP 为 `build/NewKOF-R18-B-candidate-20261217.zip`，226363067 字节，SHA-256 为 `f3a4296142186b1de77e339568a339f1a4ef6b8c7b2e7c8113a91b142c6eeb70`。191 个归档文件的 CRC 检查及四个主文件字节校验通过，详见 [归档校验](r18b/candidate-archive.json) 和 [包指纹](r18b/package-fingerprint.json)。

在已有同指纹原包、图集及 R18-A 玩家基线配置的环境复跑以下命令。生成器默认 dry run，追加 `--write` 才写入本轮四招；两种模式全部校验完成后才开始写文件。

```powershell
python tools/R18B/build_specials.py --report build/r18b-new/source-audit.json --write
dotnet test tests/BattleCore.Tests/BattleCore.Tests.csproj -c Release
$env:PYTHONPATH = 'tools/MugenImporter'
$env:NEWKOF_TERRY_AUDIT = (Get-Location).Path
python -m unittest discover -s tools/MugenImporter/tests -v
python -m unittest discover -s tools/R18B -v
dotnet run --project tools/MoveFrameAudit -c Release -- . build/r18b-new/frames
python tools/R18B/native_acceptance.py --package-dir build/windows-r18b-candidate --output build/r18b-new/native
python tools/R18B/native_acceptance.py --package-dir build/windows-r18b-candidate --output build/r18b-new/corners --corner-only
python tools/R18B/native_acceptance.py --package-dir build/windows-r18b-candidate --output build/r18b-new/whiffs --whiff-only
python tools/R18B/native_acceptance.py --package-dir build/windows-r18b-candidate --output build/r18b-new/menu --menu-only
python tools/R18B/native_acceptance.py --package-dir build/windows-r18b-candidate --output build/r18b-new/cross --cross-only
python tools/R18B/baseline_native.py --package-dir build/windows-r18b-candidate --output build/r18b-new/baseline
```

原版对照复用 R18-A 已固定的只读取证引擎，`tools/R18B/reference_probe.py --engine <引擎目录> --output <新目录>` 执行双模式、双席样本，`--cross-only` 另验蹲姿越身。该引擎没有本轮战斗规则补丁。

未测试人工对战手感、真实音频设备试听和逐像素原版渲染。声音验证覆盖原 SND 样本身份和实际播放调用。实机使用 Windows、Vulkan Forward+ 和 NVIDIA RTX 3060 Laptop GPU，固定逻辑步长用于功能验收，开场性能及冷启动 FPS 未重验。导出过程保留旧导入缓存的 UID duplicate 警告；Godot ExportRelease C# 构建为 0 错误、0 警告，测试编译仍有既有 CS8600 与 xUnit2029 警告。
