# R19-C 任务 A：特瑞原包 SFF/AIR 独立完整性审计（严格门禁版）

本轮只读取授权原包 ZIP 并输出元数据：不修改、不导入 `tools/MugenImporter`、战斗核心、正式包、名册或设置，不把原包或任何解码后的像素/调色板/音频写入仓库。审计脚本完全独立实现 SFF v1、PCX、DEF、AIR 的读取与校验，不引用共享解析器。

- 审计对象：授权 Terry ZIP，SHA-256 `299203338248952735fd33b4951aba84b39580123290abd8ac70387580ff4698`，DEF `Terry-KOF98.def`。
- 脚本：`tools/R19C_SourceAudit/source_audit.py`
- 测试：`tools/R19C_SourceAudit/test_source_audit.py`
- 本次实际输出的聚合元数据：`docs/r19c/source-integrity-audit.json`（含逐动作状态表，无任何素材字节）

```sh
R19C_TERRY_ZIP="$AUTHORIZED_TERRY_ZIP" python -X utf8 -m unittest discover -s tools/R19C_SourceAudit -p 'test_*.py' -v
python -X utf8 tools/R19C_SourceAudit/source_audit.py --archive "$AUTHORIZED_TERRY_ZIP" \
  --def-file Terry-KOF98.def --out docs/r19c/source-integrity-audit.json --summary
```

## 0. 严格门禁与碰撞声明校验

一个动作只有同时满足以下条件才允许进入 `convertible`：

1. 每个非空帧引用的精灵键存在，且该精灵的 PCX 与调色板/银行通过严格解码（无 `invalidSprites` / `damage`）；
2. 动作至少包含 1 帧（空动画拒绝）；
3. 每个 `Clsn1:`/`Clsn2:`/`Clsn1Default:`/`Clsn2Default:` 头部声明的框数量、框索引范围与坐标，都与紧随其后的实际 `Clsn..[i] = x1,y1,x2,y2` 行一致；数量不符、孤立框行、越界索引、非 4 个整数坐标或跨类型框均记为 `malformedClsnDeclaration`；
4. 至少有一帧按参考引擎作用域规则（Ikemen GO `anim.go` 的 `readAction`/`readClsn`）实际获得 ≥1 个有效的 Clsn2 受击框：
   - `Clsn2Default` 同时设置当前块与动作级默认回落；此后第一帧使用该块，随后未再声明块的帧回落到默认；
   - 显式 `Clsn2:N` 只作用于下一帧，并覆盖默认；`Clsn2:0` 是合法的“该帧无框”声明；
5. 不存在混合、插值/未知指令、重复动作编号、非法 LoopStart、`time=-1` 保持帧、AIR 诊断等需扩展原因。

**无框动作单列（`noCollisionBox`）**：没有任何有效 Clsn2 受击框、且声明本身无语法错误、也无其它拒绝原因的动作（纯视觉或有意不可碰撞）列入独立分类 `classifications.noCollisionBox`，动作状态为 `noCollisionBox`。它们不再被计入损坏/无法证明资源，也不进入严格 `convertible`。仅当声明与真实框不符时才是 `malformedClsnDeclaration`（`unprovable`）。

违反 1、2、3 记入 `unprovable` 并记录 `strictFailures`；违反 5 记入 `needsExtension` 并记录 `extensionReasons`。旧口径保留为 `preliminaryStatus` / `preliminaryActionStatus` 与 `preliminaryCandidates`，仅代表**初步资源候选数**。

反例回归（合成夹具，无原包素材，共 9 个动作）：
- 有效动作 10 / 作用域相关动作 17、18 → `convertible`（3 个）
- 损坏 PCX 引用（11）、0 帧空动作（12）、`Clsn2Default:2` 却 0 个实际框（13）、`Clsn2Default:3` 只有 2 个框（16）→ `unprovable`（4 个，带 `damagedSprite`/`emptyAction`/`malformedClsnDeclaration`）
- 无任何 Clsn 声明的纯视觉动作（14）、显式 `Clsn2:0` 动作（15）→ `noCollisionBox`（2 个）
- `preliminaryCandidates=9`，其中 4 个被严格门禁拒绝、2 个被单列为无框；`strictFailureCounts = {damagedSprite:1, emptyAction:1, malformedClsnDeclaration:2}`。

## 1. 四类清单口径

- **可转换（严格）**：通过第 0 节全部门禁，且当前导入/表现契约能完整表达。
- **需扩展**：源包存在且语法合法，超出当前导入契约，或当前解析器会静默忽略/无法给出有限运行期语义，需要新增受控实现后才能转换。
- **无法证明**：源包缺少引用资源、字节损坏、空动作或碰撞声明与真实框不符；不得用占位、借用或猜测补全。
- **无框（`noCollisionBox`，单列）**：声明合法、其它门禁均通过，但按作用域规则没有任何有效 Clsn2 受击框的动作；可能与纯视觉/不可碰撞意图一致，故不计入损坏资源。

动作级状态归并顺序：`无法证明 > 需扩展 > 无框 > 可转换`：

| 口径 | 可转换 | 需扩展 | 无框（单列） | 无法证明 |
|---|---:|---:|---:|---:|
| 初步资源候选（旧口径，仅作参考） | 434 | 309 | — | 113 |
| **严格门禁（当前 `actionStatus`）** | **165** | **309** | **269** | **113** |

- 严格门禁失效原因（按动作计）：仅 `missingSprite` 113；本包无损坏 PCX、无空动作、无畸形 Clsn 声明（226 个有受击框的动作全部通过数量/作用域/坐标校验）。
- 需要扩展的原因：`heldFrame` 307、`duplicateActionId` 4、`blend` 1。309 个 `needsExtension` 中有 248 个同时没有有效 Clsn2 框，61 个有框。
- 全包 `hasHurtbox=true` 的动作 226 个（165 可转换 + 61 需扩展）；`hasHurtbox=false` 的动作 630 个 = 269 个单列无框 + 248 个需扩展无框 + 113 个缺精灵无法证明。
- 旧口径 434 个“初步候选”中，165 个通过严格门禁，其余 269 个因无有效 Clsn2 受击框被单列为 `noCollisionBox`。

## 2. 总量

| 项目 | 实测结果 | 说明 |
|---|---:|---|
| SFF v1 精灵记录 | 2276 | 611 组；链表从 512 起按 32 字节子头遍历，无重叠，覆盖 5,295,539 字节全文件；0 条严格解码失败 |
| 有像素数据 PCX | 2208 | 231 个自有调色板 + 1977 个共享调色板；全部 PCX 头、RLE、调色板解析通过（0 解码错误、0 无效精灵） |
| 链接精灵 | 68 | 全部指向更早的非链接有效载荷精灵，继承其调色板银行；无链式链接 |
| 调色板银行 | 231 | 194 个不同 RGB 调色板（按内容哈希）；角色银行（含 `9000,0` 与 `(0,0)`）为银行 0，覆盖 788 个精灵 |
| DEF PAL 槽 | 12 | 全部解析到 ZIP 内存在的 768 字节 ACT；`Pal.Defaults = 4` 有效；另有 7 个 ACT 文件未在 DEF 中声明（保留可读，不属于缺陷） |
| AIR 区块 / 唯一编号 | 856 / 854 | 3788 帧，3295 行 Clsn 文本（1272 个头 + 2023 个框）；重复编号 5061、5910 各 2 段 |
| 碰撞声明校验 | 226 个有框动作 | 所有 Clsn 头数量与框行一致（`malformedClsnActions = 0`）；作用域按 Default/显式逐帧模拟 |
| 有效帧引用 | 3658 | 非空帧 `(group,image)` 在 SFF 中存在且对应精灵严格解码有效；`damaged` 0 |
| 空白帧 | 4 | 负数 `group/image`，属于有意空白（动作 1071、6030、6046、7503） |
| 翻转帧 | 42（13 个动作） | H 31、V 2、HV 9；`air.py` 已解析、Manifest 保留、`MugenSpriteVisual` 支持呈现。受限状态转换如 `root_neutral`/`object_gethit`/`screen_explods` 另行要求未翻转帧，不属于资源层缺口 |
| 显式循环 | 15 个动作 | `LoopStart` 位置全部在帧列表范围内（`0 <= loop_start < frames`），可被现有 Manifest 保留 |
| 有受击框 / 无受击框动作 | 226 / 630 | 无受击框 630 = 单列无框 269 + 需扩展无框 248 + 缺精灵无法证明 113 |
| 空动画 | 0 | — |
| 未被 AIR 引用的精灵 | 211 条记录 / 210 个键 | 保留原样，不算缺失 |

## 3. 需扩展项（源包存在，现有契约不覆盖；动作仍需先过严格门禁）

| 项目 | 数量 | 证据与影响 |
|---|---:|---|
| AIR 混合（第 7 列） | 14 帧 / 动作 8210 | 全部为 `AS<src>D<dst>` 渐变加法混合（步长 17）。`air.py` 只读取前 5 列与第 6 列翻转，混合列被静默丢弃；当前格式无法还原渲染效果 |
| 无限保持帧 `time=-1` | 307 帧 / 306 个动作 | Manifest 能保留 `-1`，但通用有限状态转换要求正时长（现有 gap：`state needs finite positive AIR durations`），没有终止契约就不能转成可运行状态 |
| 重复 `[Begin Action]` 编号 | 2 个编号（5061、5910，各 2 段，共 4 个动作块） | 两段均被解析并保留，但按编号查找/转换存在歧义；需要明确的合并/优先规则与诊断 |
| 重复精灵键 | 1 个键：`30583,0`（索引 2186、2187） | 尺寸与原点相同；现有导入器文档约定“首条生效并诊断”，当前 AIR 未引用该键；若未来引用需固定选择契约 |
| AIR 插值指令 | 0 | 本包不存在 `Interpolate Offset/Scale`；但当前解析器对所有非帧行静默忽略，属于能力缺口。合成夹具已覆盖该检测（`air.interpolate` 计数 1） |
| 其他未知指令 / 超出列 | 0 / 0 | 同上，当前会静默忽略；审计已独立记录 |
| 非法 LoopStart / 非法翻转值 | 0 / 0 | 本包无；合成夹具覆盖异常计数 |

## 4. 无法证明项

| 类型 | 数量 | 说明 |
|---|---:|---|
| 缺失精灵引用 | 126 帧 / 10 键 / 113 动作 | 原 SFF 无对应键，不得替换为相近贴图 |
| 损坏精灵/PCX | 0 帧 / 0 精灵 | 本包无；合成反例覆盖（损坏 PCX 引用 → `damagedSprite` + `invalidSprites`） |
| 空动画 | 0 动作 | 本包无；合成反例覆盖（0 帧动作 → `emptyAction`） |
| 畸形 Clsn 声明 | 0 动作 | 本包无；合成反例覆盖（`Clsn2Default:2` 无框、声明 3 框只有 2 框 → `malformedClsnDeclaration`） |

缺失精灵键明细：

| 缺失精灵键 | 引用帧数 | 涉及动作（去重计数） |
|---|---:|---:|
| `8300,99` | 104 | 104（8300–8351、8400–8451） |
| `198,3` / `198,4` | 5 / 5 | 1（177） |
| `8220,99` | 5 | 5（8220–8224） |
| `198,0` / `198,1` / `198,2` | 1 / 1 / 2 | 1（177） |
| `8210,30` | 1 | 1（8210） |
| `8240,99` | 1 | 1（8240） |
| `9999,0` | 1 | 1（9999） |
| **合计** | **126（10 键）** | **113 个动作** |

DEF 声明的其它成员（SFF/AIR/ACT 及引用文件）均存在，没有额外缺失项。

## 5. 无框动作单列（`noCollisionBox`）

`classifications.noCollisionBox` 列出 269 个通过严格门禁其余条件、但没有有效 Clsn2 受击框的动作：

- 269 个全部为“从未声明任何 Clsn2/Clsn2Default 块”（`withoutClsn2Block` 269 个；本包无显式 `Clsn2:0` 的 `explicitZeroClsn2`）；`withoutClsn2Block` 与 `explicitZeroClsn2` 仅统计本桶（合计等于 269）。
- 另 248 个无框动作带有扩展原因（`heldFrame`/`duplicateActionId`/`blend`），留在 `needsExtension`；113 个缺精灵的无框动作留在 `unprovable`。全包无受击框动作合计 630，不按损坏资源计。

## 6. 边界与复跑结果

- 独立脚本不依赖 `mugen_importer`，测试用手工构造的最小 SFF v1 / PCX / AIR / ZIP 覆盖：四类分桶、共享/自有调色板、链接精灵、重复键、重复动作、`time=-1`、翻转、混合、`Interpolate` 指令、非法 SFF 链路、缺 DEF 成员、物理换行不被遗留字节 `0x85` 截断、输出确定性且不含素材字节，以及严格门禁反例（损坏 PCX、空动画、`Clsn2Default:2` 无实际框、声明数多于实际框、显式零框、无声明纯视觉动作、Default/显式作用域切换）。
- 本机 Windows 实跑：`Ran 9 tests in 0.564s`，**9/9 通过**（含对授权原包的 2 项集成断言；未提供原包环境时这 2 项自动跳过，其余 7 项仍全绿）。
- 未上传原包，未提交任何提取出的精灵、调色板或图集；仓库只新增元数据报告、独立审计脚本与测试。
