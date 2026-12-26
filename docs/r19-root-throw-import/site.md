# F5 单个真实源位点的转换证明

[数值片段](site.json) 来自 CloneZero2000 原包中 1501 的一个 TargetBind。它只描述施方在初始化拍对唯一已持有的根受方执行的绑定。片段没有获得目标的权限，不能凭状态号建立借库关系，也不能作为可发布的招式或角色。输出保留 `runtimeComplete=false`。

## 来源与封闭条件

1. [提取器](../../tools/R19RootThrowImport/Site/extract.py) 先锁定 [E20 回执](../r19-e20-five-case/standard-receipt.json) 中的 ZIP 和 DEF 指纹。调用 [archive_inputs](../../tools/MugenImporter/mugen_importer/combat.py) 读取 DEF 引用闭包，再用 [build_ir](../../tools/MugenImporter/mugen_importer/source_ir.py) 解析 133 个状态。所有操作均在本地完成，不解包到仓库。
2. DEF 同时列出 st、st0，不能据此确定二者的原生优先顺序。因此在任何重复定义抑制前检查所有编译候选成员。只接受唯一的 1501、明确的 S/A/S 状态轴、其下唯一的绑定控制器，以及指纹匹配的 st 成员。[早期清单](../r19-throw-targetstate/sites.csv) 的成员 2、行 5442、第 4 个控制器，对应本次 `sourceMember=2`、`stateLine=5418`、`line=5442`、从零计数的 `ordinal=3`。
3. [窄转换](../../tools/MugenImporter/mugen_importer/root_throw_site.py) 校验有序字段、单一触发 AST 和两个位置轴。施方自身状态时间必须等于 0。位置按控制器语法分轴，再分别解析整数字面量，结果是局部 (85,0)。不把通用表达式中的逗号当作本次控制器的重定向。持久性为 1，不忽略命中停顿。额外触发、重复字段、显式选择器或时长、动态表达式、重定向及第三轴均拒绝。
4. 固定 Ikemen `5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0` 的 `src/bytecode.go` 中，`targetBind.Run` 第 10415–10416 行给省略参数赋 ID −1、index −1、时长 1，第 10437 行取目标。`src/char.go` 的 `getTarget` 第 8584 行在两个选择器均为负值时返回持有集合。这里不能套用 Target 读取表达式的默认索引 0。本次只证明集合中恰有一个已结算的根受方，未放行多目标。
5. 同一真实位点在旧 IR 中标为 unresolved。直接复查 F48 的根对 Helper 转换，启用其绑定能力后仍因缺少显式 ID、index、time 而拒绝。F5 的单点证明不改变旧入口、正式包或常规批量导入准入条件。

## 数值交叉检查

使用 [F4 的原生记录](../r19-root-throw-contracts/native/receipt.json) 做独立复核，未在此步骤运行新原生对局。固定引擎、原包和 DEF 指纹，逐条验证 38 个轨迹文件摘要。四个空挥样本没有绑定。其余样本共出现 58 组取得、绑定和受方绑定记录，覆盖双席、换手及重复取得。

- 接触必须是根施方 1500 的真实结算，属性 1025（S,ST），HitID 1500。两席先进入 1501、1502 的待初始化状态，受方借用施方状态库。
- 下一拍施方初始化完成才执行绑定。此时受方尚待初始化，ID、席、库和双向关系必须一致。原生绑定事件记录时长 1，方向作用于 X。按帧末的实际施方位置检查偏移，包含墙边施方先受限的情形。
- 当拍结束时绑定者仍可见，剩余时间为 0。再下一拍清绑定，双向目标关系仍在。校验浮点位置容差小于 0.0001，其余位点字段精确匹配。

这一步没有转换 HitDef、p2stateno、其他 1501 控制器、受方主动分支、扣血、Pause 或归还。原生记录可用于证明观察到的顺序，不能替代宿主在运行时核对唯一持有者、真实接触与状态库。完整真实路由和整包仍未获准。

## 片段链接

[C# 验证器](../../tools/R19RootThrowImport/Replay/Program.cs)重算片段摘要，拒绝对坐标的单字段修改。它只将这条已验证的局部时间、时长和坐标转换为 `ThrowBindOp`，替换原创施方库中原有绑定操作。两套脚本分别链接到本地施方状态 205 和 19。重定位依据是该操作只读本地 Time 和唯一根关系，坐标为常量。源状态号与控制器序号保留在链接记录里。取得、借库状态体和付款均由原创输入图提供。

[绑定结果](sessions.json)中，首席第 2 拍取得，第 3 拍从 −31 绑定到 54。反席第 4 拍取得，第 5 拍从 31 绑定到 −54。两次均为 85 的前向偏移，零高度，下一拍解除。两组远距离空挥均没有目标、绑定和付款。对照组保留原创的 36 和 42 偏移。两席都做了跨进程逐拍恢复。

## 摘要与复验

`sourceSha256` 对应原始状态成员字节。原生清单和轨迹统一 CRLF 到 LF 后计算 SHA-256。`siteSha256` 对应去掉该字段后的完整对象，按键名递归升序、紧凑 JSON、UTF-8 无 BOM 无换行编码。清单只含数值、布尔值、类别和摘要，不含原包文本、成员路径、资源或二进制。

从仓库根目录运行以下命令，`$archive` 指向本机私有原包。提取命令默认只复核，显式加 `--write` 才会重生成本页的 JSON。无原包时可单独执行单测，核对已发布摘要、F4 轨迹与原创输入变体，不能据此声称重新解析了真实 ZIP。

```powershell
python tools/R19RootThrowImport/Site/extract.py $archive
python -m unittest discover -s tools/MugenImporter/tests -p test_root_throw_site.py -v
```
