# R19-F27：静态外部 ACT 选色与出生 remap 证据

**统一入口能按两席的已选色槽生成不同的真实素材和隔离配置。本轮不支持运行中动态选色、PalFX 写入或 NewKOF 的出生后动态 remap。** 正式包、设置、名册及战斗核心保持不变。

## 支持的输入

- `--act-selection <1..12>` 是调用者已经解析出的最终色槽，不是假定的按键槽。 `--act-selection def-default` 依唯一、实际声明的 `Pal.Defaults` 顺序选择第一个未占用项；`--act-occupied` 可为同一角色的默认选择明确传入已占用槽。无合格项、DEF 引用缺失／歧义、无效格式时拒绝，不随机回退或擅自选第一份素材。
- 只读取同包、由 DEF 精确相对路径引用的 256 色 ACT；另一个目录里的同名后缀不能冒领。SFF v1 按索引银行、图片共享及链接来选色，而不是用 RGB 内容相等来判断共享。来源回执记录实际槽、来源、ACT SHA-256 与图集内容，并明确 `runtimeRemap=false`。
- 只开放**静态已选择 ACT** 的 Helper 子域：有未证明的动态调色、颜色观察、名称观察、PalFX 或其他可变 remap 时仍拒绝。可以保留字面 `ownpal=1` 及静态选色证据，但不会在运行中的战斗或渲染器为它生成可修改的 remap 表。

## 固定参考证据

固定 Ikemen GO 为 `5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0`：

- [选择层的默认顺序和占用](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/external/script/start.lua#L525-L632)与[实际提交角色色槽](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/system.go#L6329-L6338)是不同环节。F27 支持调用者最终指定与可证明的确定性默认，不复刻随机、键位映射或完整选人流程。
- [ACT 原始读取](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/image.go#L598-L644)将第一个 RGB 三元组写到索引 255，索引 0 透明。[SFF v1 读取](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/image.go#L1086-L1109)共享实际银行，[RemapPal 的 v1 处理](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/char.go#L9685-L9712)补充处理角色及头像键。提取固定 Go 源片段实跑 ACT **4／4**。
- [Helper 出生](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/char.go#L7228-L7248)：`ownpal=1` 分配新 PalFX，复制出生时父 remap，不复制父的当前活跃效果；0 则共享。出生后父写入在前者不可见，后者可见。固定原版源码片段微测 **10／10** 重新证明两者。该动态证据属于参考引擎，不能算 NewKOF 已实现。

## 本轮验收

- 同一原创包 P1 从 DEF 默认实际选择 4，P2 在已占用 4 后实际选择 2，另验证调用者明确选择 2。真实 PNG 图集的角色／头像、共享与链接精灵分别得到蓝／红像素；索引 0 仍透明；RGB 字节恰与底图相同的独立效果银行未被替换。另一个目录的同名 ACT 没有误选。
- 两席读取各自生成的配置，在实际 `MatchSession` 中完成 KO→胜利对象→结算／下一回合 **2／2**。图集解码和像素核对是素材验收；核心回放未运行 Godot 渲染器或 Windows。
- 导入全量 **292／340** 对照 F26 **290／338**；同一项 Linux Windows 文件 URI 失败和 47 项旧私有夹具跳过保留。F 系 **76／76**，R19E **7／7**。仅重放工具改动 C#；F26 内核全量 **4453／4553** 是历史同核心证据，不算新验收。
- 同一授权原包、DEF 和组合策略：12 个所声明 ACT 均可读取，全部为 768 字节；实际 `Pal.Defaults` 只列第 4 色，所以默认选择 4，第 4 色已占用时明确拒绝，不随机补色。选中第 4 色后，两个真实 `ownpal` 位点都不再卡在未选色，而是遇到同一语料中的 **PalFX 写入**。这证明动态调色门禁仍有效，**不证明该写入在每条胜利路径都可达或可观察**。真实闭合仍 **0／23**，仅 187 是局部对象程序，没有产出私有可运行配置或图集。

```sh
export PYTHONPATH=tools/MugenImporter
python tools/R19F/reference_act_decode.py "$PINNED_IKEMEN_CHECKOUT"
python tools/R19F/reference_helper_presentation.py "$PINNED_IKEMEN_CHECKOUT"
python tools/R19F/act_selection_acceptance.py --out "$EVIDENCE/two-seats"
dotnet run --project tools/R19F/WinnerOutroReplay -- "$EVIDENCE/two-seats/p1" "$EVIDENCE/two-seats/p2"
```

**F28 优先**：沿原胜利入口、同帧顺序和当前活体作用域分开证明 PalFX 的可达性及对该对象的实际观察，而不是把“源码存在写入”推断成每条路径都受影响。仅为已经证明可观察的受限行为引入可快照的父写入、出生捕获／共享、回放与实际显示，并保留未证路径的拒绝门禁。私有 ACT、角色资源、完整报告和产物不上传。
