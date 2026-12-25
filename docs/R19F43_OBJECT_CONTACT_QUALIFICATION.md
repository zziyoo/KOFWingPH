# R19-F43：独立战斗对象的入射打击资格

**已实现的是特定范围内的 NotHitBy，不是“对方就是 Target”。** 此阶段仅在云端实验线运行，精确父提交为 `4b8b132b0a67ccd836d0b5cae97c6fe00227efc9`。没有访问本地原包，也没有重新统计特瑞、发布正式角色或更新安装包。

## 固定参考与准入范围

固定 Ikemen GO [5dac5ca](https://github.com/ikemen-engine/Ikemen-GO/tree/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0)，不是对所有商业版本或其他引擎作断言。

- [原属性编译](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/compiler.go#L734-L824)、[旧 value/槽 0](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/compiler_functions.go#L77-L100)、[槽初始化和写入](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/bytecode.go#L5464-L5520)：只接纳已支持的 MUGEN 1.0/1.1 源角色，单一有界战斗对象状态，一处自有 NotHitBy。`trigger1=time=k`，旧式 `value` 的 S/C/A 姿态集合、可选 NA/SA/HA 打击类别集合，正整数持续时间（省略为 1）。起点/持续时间必须在本状态寿命内。留下有来源的图节点、创建该槽的所属状态与使用阶段。
- [实际命中槽检查](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/char.go#L10970-L11034)、[MUGEN 作者的姿态选择](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/char.go#L11123-L11142)：NotHitBy 的姿态 **或** 打击类别任一匹配就排除，不是两者都必须命中。取进攻根角色本拍真实源状态姿态；类别来自该载荷的原始 HitDef.attr，不用输入键、攻击高度、角色名或受击对象姿态猜测。
- [原生命中停顿与计时](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/char.go#L12286-L12310)：开启拍有效，最后有效拍是 k+time−1。本阶段无重新写入、跨状态或单独的暂停特权；已有战斗体本地 Tick 足以表达这一个窗口。暂停不消耗、恢复不补发。保存/恢复继续使用原有对象身份、时钟和接触账本，无新快照字段；新增窗口计入对象计划指纹，旧配置不输出空属性。
- 固定源探针实际执行 attrMask、runSub、checkHitByAllSlots 和计时器代码，以受控输入提供局部阶段和冻结；**18,144/18,144**。这是参考方法测试，不是跑了一场参考引擎原版比赛。

## 真实结算

整人物统一入口直接产生资格窗及根攻击的属性。对象获得的入射根打击先检查资格，再触碰扣血、命中停顿、接触历史与可视回执。排除一拍不会消费这次攻击；对象自己的出手、根角色防御及其他实例不继承这个保护。没有证明的入射根攻击（缺源控制器或缺属性）在绑定名单时直接拒绝，不能看似联机成功却给对象捏造无限无敌。

**原创同源 A/B（除保护槽外两组角色源与物理输入相同，双席镜像）：**

| 对该对象的同一进攻 | 没有保护 | 有保护 `C,NA`，本地第 0–3 拍 |
|---|---|---|
| 站姿普通攻击 | 全局第 7 拍扣 11 | 不扣血、没有入射回执 |
| 同一普通攻击晚一拍输入 | 第 8 拍扣 11 | 第 11 拍窗口到期后扣 11 |
| 站姿特殊攻击（S,SA），相同站位 | 第 7 拍扣 13 | 第 7 拍仍扣 13 |
| 同一跨窗场景中插入三拍冻结 | 第 11 拍扣 11 | 第 14 拍扣 11 |
| 双方远离 | 0 | 0 |

两组 20/20 场，快照恢复后各 39 帧状态和接触回执一致（共 780）。近身对象仍自行造成 22 伤害，远距没有伪造接触。另跑原 36/36 战斗、8/8 KO 和 F42 的 6 组按键时钟。Linux Godot 4.7.2 Mono headless **16/16**：包括两席仅变动一拍按键产生的真实入射 0/11、出射均为 22；无几何回退。编辑器导入仍有已知 file_access_memory.cpp:101 seek 诊断，场景没有相应报错。不是像素、GPU 或 Windows/Vulkan 验收。

原创配置：4 个根动作、10 个对象状态（7 个对象图），解析、局部生成、依赖闭合、最终链接各为 4/10；真正核心对战及回合结算观察到 4 个根动作、10 个对象状态。Windows 本轮 0。真实原包本轮未读取；历史 258 个解析、1 个局部产物、0/23 个完整对象图不变更，本轮不新增真实链接或运行数。

## 边界与下一项

未实现持续重写/多槽覆盖、HitBy、重定向或逐框过滤、投/飞行道具/其他对象对对象的资格、新增状态间延续、主动取得/转移 Target 或反制。缺项保留阻塞，不从可观察到的对手反填 target。下一步优先证明实际命中/防御/反制分别在哪一拍获得或解除目标，以及取得者到底是根还是具体对象实例；再接多实例失效/销毁、TargetState 和借用的状态库。真实图 2/9 指的是既有审计中编号 2 和 9 两张图，**不是**有 2/9 张图已经闭合。

复跑：
```sh
export PYTHONPATH=tools/MugenImporter
python tools/R19F/reference_f43_object_filter.py "$REF" --go "$GO"
python -m unittest discover -s tools/MugenImporter/tests -p 'test_r19f43*'
dotnet test tests/BattleCore.Tests -c Release --filter FullyQualifiedName~R19F43
# --filter-control 是同源无保护对照；两组不得后改已生成的 JSON。
for v in object-filter filter-control; do
  python tools/R19F/runtime_acceptance.py --phase-exit --full-combat --object-hitdef --root-clock --"$v" --out "$OUT/$v"
  dotnet run --project tools/R19F/RuntimeReplay -c Release -- "$OUT/$v/generated" --contact-qualification
done
dotnet run --project tools/R19F/RuntimeReplay -c Release -- "$OUT/object-filter/generated" --full-combat
dotnet build NewKOF.csproj
python tools/R19F/cloud_runtime_presentation.py --object-hitdef --root-clock --object-filter --godot "$GODOT" --out "$OUT/scene"
```

## 同一云机累计回归

| 验证 | F42 精确父提交 | F43 |
|---|---:|---:|
| BattleCore 通过/执行 | 4602/4702 | 4617/4717 |
| Python 导入通过/发现 | 339/387 | 341/389 |
| 历史核心失败 | 100 | 100 |
| 私有夹具跳过 / Linux 文件 URI 失败 | 47 / 1 | 47 / 1 |

不是全绿。逐项比较失败名称、标准化错误、跳过项，没有新增失败。对象专项 302/302；新增核心 15/15，新增导入 2/2（含五类拒绝）；E 工具 7/7、F 工具 6/6。首次导入失败于旧适配器拒绝新控制器，没有下调阈值。
