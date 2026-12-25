# R19-F6：真实源对象的统一入口与依赖链接

F6 的 Python 入口仍是 `mugen_importer.combat.compile_character`，不增加第二条人物转换 CLI。角色级域可选 `sourceObjects` 版本 1，声明一个有明确源语义的 `nativeRoundStartState`；不是固定角色、固定动作号或外部槽值表。其余未选择此域的 E5/E3 调用保持原行为。只有整份隔离配置闭合才产生 `source-object-plan.json`，不修改正式名册、不授予公开素材权限。

## 从源语法到运行配置

- 源 IR 分开收集普通状态、CMD 入口、全局控制器、受证明的原生初始化器、Helper 创建点与对象状态。对象不能被当作需要一个 CMD 的根动作。初始化器必须在源 `time=0` 明确创建后回到原生站立；根招创建必须由提交动作的入场触发一次；支持有确切父实例、在父非终止生存期内的字面父时钟创建。动态或歧义 ID、无法证明的全局行为、动态目标、未知字段、未闭合父链或丢失的 DEF 依赖不能出侧车。
- 原创 F3 夹具从规范的一帧物理 CMD、真实朝向及源锁存写入/递减，生成运行时独立输入绑定和对应根的正值槽替代入口。直接分支与锁存按键资格必须一致；无法对应的命令不兜底。F1 的取证/离线投影不参与链接成功判定。
- 根攻击 HitDef 在声明的伤害/削血及攻守双方停顿字段可读取有来源的整型对象变量（或已知对象状态/数量）。源选择语法降成 F4 已有安全 AST，槽区间从保守可证明的源写入导出。未声明属性仍走原有 HitDef 转换；已声明动态属性的数值只由 F4 激活时决定，不能用静态描述符的结构零或对象缺失来结算。裸 ParentVar 不写根变量银行；有父对象的写入必须目标明确、已声明且非物理输入槽，无法重新证明的读值范围保留阻塞。
- 原创战斗对象从同一份人物源码生成独立 F5 状态：字面生出点、位移和生命，AIR 的常量受击框及确实生效的攻击窗，明确销毁时序，源动画产生 `sourceObject_<AIR>` 绑定。其中运动 y 按源向下坐标转换到 NewKOF 的向上坐标。首版仅一段有限的地面类型/无重力的战斗对象，拒绝变动受击框、多态迁移、动态对象攻击、未知暂停、非完整子集、无来源健康或碰撞数据，不用其它人物素材补洞。

## 验收与计数

| 原创样本 | 根解析／局部生成／最终链接 | 对象解析／局部生成／依赖闭合 | 证据 |
|---|---:|---:|---|
| `objects.cns/.air` | 2／2／2 | 2／2／2 | 一个独立输入对象、根召唤普通逻辑对象、实际动态攻击配置 |
| `combat.cns/.air` | 2／2／2 | 2／2／2 | 同一个输入对象、动态根攻击、由同一人物按键创建的独立战斗对象 |

根计数不包括全局 CMD 和已被原生适配的初始化器。图中记录文件、位置、哈希、源字段、所有者和读写相位；缺项保留源码位置。别把覆盖数与实机场次数相加。生成报告的 `coreVerified`、`windowsVerified` 和 `runtimeVerified` 不由 Python 猜填；以匹配生成配置与构建指纹的运行回执为准。上述范围不声明任何原版人物已经移植，完整真实人物的重新审计须在原始资料授权时另跑，同样不能拿单动作 CLI 计为全角色链接。

```powershell
$env:PYTHONPATH="tools/MugenImporter"
python -m unittest discover -s tools/MugenImporter/tests -p test_r19f6_object_link.py
python -m mugen_importer.combat --source tests/fixtures/r19-f6/combat.cns --air tests/fixtures/r19-f6/combat.air --policy tests/fixtures/generic-import/policy.json --fighter-id F6Owned --visual-id f6-owned --source-domain tests/fixtures/r19-f6/domain.json --output build/r19f6-source-new
```

源码、输出加载、直接与对象分支、实战伤害、运行与表现验证应各自保留证据；不向主线或正式包发布实验对象。
