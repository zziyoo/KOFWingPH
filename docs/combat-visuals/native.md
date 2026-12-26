# 角色 PalFX 的来源、时钟和批量导入

## 已复核的范围

在本地读取 `codex/r19d-palfx-audit` 的 `ac33c505864e73e00436ac9b79ede85ddf25e318`，对照 `docs/R19C_PALFX_EVIDENCE.md`，用该提交的 `tools/R19C_PalFxAudit/palfx_reference_probe.py` 复跑。参考引擎固定在 Ikemen GO `5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0`。取固定 Git 对象，避免混用参考引擎当前工作树。这里记录的是该兼容实现的行为，无法由它证明商业游戏的内部参数。

- 校验 9 个源文件的 blob，16/16 锚点及 35/35 用例通过。20 项直接执行 PalFX 函数，15 项用静态锚点与模型验证归属、暂停、重置。结果与历史 JSON 内容相同，统一为 LF 后 SHA-256 为 `4b98f6c0f7c27ffb1c0e08ff33f87dd315cadc9bccc35894c1d4e1e1022e162c`。
- 以下 HitDef 生效条件、碰撞顺序和着色顺序为本次对同一固定提交的源码复核。Go 探针没有运行整个引擎或渲染链。额外核对了 `src/shaders/sprite.frag.glsl` 的 blob `d07e26f552d54a8316fb1f5ec7e73f3578354284`。
- `compiler_functions.go:1460–1569,2202,2510` 与 `bytecode.go:6501–6568,8599` 对应同一参数处理函数。独立 PalFX 无前缀，HitDef 和 Projectile 用 `palfx.` 前缀。

| 来源 | 作用对象和写入条件 | 缺省乘色 | 首次可见的时机 |
|---|---|---|---|
| 独立 PalFX | 可写自己调色板的角色，整组替换。正数按 tick 计，0 取消，负数持续到替换或重置 | 每通道 256 | 动作执行后紧接着的本帧角色步进 |
| HitDef | 已设置受击信息、未被 HitOverride 截走、`abs(hitResult)==1`、目标有调色板且 `time>0`。防御及非正时间均不写入，保留原有局部效果 | 每通道 255 | 碰撞发生在本帧角色步进之后，下一次允许步进时 |

依据为 `char.go:879–881,12102–12168,12689–12696,14025`、`bytecode.go:6571–6601`、`system.go:2902–2925`。导入只映射已确认普通命中与飞行道具命中。特殊反击、投技等没有从该条件扩展推断。

`image.go:78–103,189–220,285–356` 将定义和可见样本分开。写入重置正弦相位，不会立即抹去本帧已有样本。允许步进时先按当前时间和相位求样本，然后推进相位并递减正剩余时间。因此 `time=1` 仍显示一次。重复命中从新定义相位 0 开始。HitPause 不阻止角色调色板步进，系统暂停和 SuperPause 按角色的移动豁免冻结。全局与 Explod 自身的时钟不同，本入口不绑定它们。

普通直通 alpha 的角色先应用 J 的配色替换。按固定 shader 第 115–123 行，先按 `invertall` 反相，再按 `color / 256` 从三通道算术均值插值到彩色，然后加上 `(add + 波动) / 255` 并乘 `mul / 256`，保持 alpha。整数 `invertall` 非零为真，参见 `bytecode.go:1337–1349,4909–4910`。省略 `color` 等效于 256，省略加色和正弦均为零。

`sinadd` 三个振幅后可跟带符号周期。设绝对周期为 n，n 小于 2 时没有波动。其他情况的增量按通道向零截断，负周期取反振幅。n 为 2 时先给分子加 π/2。例如振幅 100、周期 2、相位 0 和 1 的增量依次为 +70 和 −70。

```text
delta = trunc(amplitude * sign(cycle) * sin((2π * (age mod n) + offset) / n))
offset = π/2 if n == 2 else 0
```

## 旁表生成

在仓库根目录执行以下命令。示例 CNS 为原创测试夹具，借用已存在的事件 ID 方便验收。参数仅用于本地预览。

```powershell
python -X utf8 tools/CombatVisuals/import_palfx.py tools/CombatVisuals/sample.json D:/KOF-N/preview-batch
python -X utf8 -m unittest discover -s tools/CombatVisuals -p test_import_palfx.py -v
```

输入为 [绑定清单](../../tools/CombatVisuals/sample.json)。每项给出 `fighter`、`move`、`event`、`state`、`file`。文件相对清单解析。ZIP 另给 `member` 精确指定包内路径，由内存只读解析。可选 `sha256` 核对所读 CNS 字节，ZIP 场景指包内成员。输出目录必须尚未存在。整批校验后输出运行时 `imported.json` 和核查用 `evidence.json`。证据表记录状态号、控制器及字段行号、源摘要、反相原值和忽略的非正时长参数，不含原始文本、私有路径或图像。

- `Hit` 对应单个 HitDef。`ProjectileHit` 对应单个 Projectile 或已证实由飞行道具承载的 HitDef，此时 `move` 填事件中的投射物类型 ID。HitDef 的触发时机由已提交的事件给出，导入器不运行原状态机。
- `MoveStarted` 只支持唯一独立 PalFX 且仅有 `trigger1 = Time = 0` 或 `!Time`。绑定方必须证明状态和事件一一对应，不能根据控制器标题或状态号自动猜测招式。
- 同键冲突、同一状态多个候选、动态颜色表达式、扩展 PalFX 参数、重定向及全局状态均拒绝导入。只接收该子集的字面值。没有覆盖 Helper 所有权、全局混合、动态触发和整包的可达性分析，R19 的相关门禁继续有效。角色配色、血量和战斗数据均不由此入口写入。

## 本地授权样本

启用可选测试时，令 `PALFX_R17` 指向已授权 R17 ZIP 目录，`PALFX_TERRY` 指向已授权 Terry ZIP。两套本地测试先核对归档摘要。此轮 7/7 通过，缺少本地归档时只跳过两项。测试不导出素材。

| 记录 | 已核对项 |
|---|---|
| [R17 来源](../r17/sources/kyo-orochi.json) 的状态 1105 | HitDef 类型行 277，参数行 301–306。时长 50，显式灰度和反相 |
| [R17 来源](../r17/sources/krizalid.json) 的状态 3510 | HitDef 类型行 1835，参数行 1862–1866。时长 100，原反相值 3 取真，缺省彩色 |
| R19 的 Terry 独立控制器 | 状态 189、5120、5201 的中性一帧仍执行替换。5210 为三帧。5616 触发于时间 3，拒绝绑定为开招。状态 189 的类型行是 747，不能据此推断开场 5900 也触发 |

当前 R17 两名角色的正式普通技表没有上述两个状态。这些档案仅用条件预览标识验证参数与时钟，未自动映射到其他动作。
