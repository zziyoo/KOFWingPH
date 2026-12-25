# R19-F24：同源覆盖与兼容性复核

**结论：原创 LanternPilot 的一个完整对象组件可以生成并实际运行；同一私有特瑞原包仍无完整对象组件。** F21 的动作内创建和 F22 的精度支持没有自动让特瑞的两处真实创建点通过。F24 修复三个旧导入契约回归和一处误导性的缺失状态诊断，没有新增可发布角色或放宽闭合门禁。

对照为 [F20](R19F20_REAL_DEPENDENCY_AUDIT.md)（`c34ae09`）与 [F21 创建](R19F21_ACTION_CREATION.md)／[F22 精度](R19F22_SOURCE_PRECISION.md)／[F23 原创组件](R19F23_COMPLETE_COMPONENT.md)（`3499de4`）的累计代码。分支为 `codex/r19-c-real-action`；本轮只在 Linux 云端复验。

## 1. 两类样本，分开计数

| 验收项 | F20 授权特瑞 | F24 同一授权特瑞 | F24 仓库原创 LanternPilot |
|---|---:|---:|---:|
| 解析：根状态／对象状态 | 228／30 | 228／30 | 2／3 |
| 局部语义通过；局部产物（根／对象） | 各 0／1 | 各 0／1 | 各 2／3 |
| 依赖闭合；最终链接（根／对象） | 各 0／0 | 各 0／0 | 各 2／3 |
| 依赖闭合的对象图／对象图总数 | 0／23 | 0／23 | 1／1 |
| 对象 AIR **非空帧引用**匹配同包 SFF；引用完整的对象 AIR 动作 | 34／35；5 | 34／35；5 | 4／4；2 |
| 真正生成含该组件的隔离配置 | 0 | 0 | 1 |
| 来自统一导入器的图集解码回执 | 无 | 无 | 1 页 |
| 该样本有实际核心运行证据的根／对象 | 0／0 | 0／0 | 2／3（4 个对局场景） |
| 新 Windows 实跑 | — | 未跑 | 未跑；F23 历史 2／2 |
| 正式角色发布 | 0 | 0 | 0 |

特瑞 ZIP 的 SHA-256 为 `299203338248952735fd33b4951aba84b39580123290abd8ac70387580ff4698`；DEF 为 `Terry-KOF98.def`；原组合策略 SHA-256 为 `5e87a5dfa07a92119ecf7cff6a8574dce6fe4806ebc9a72b0fa25ef89d091216`。两次审计的 DEF 和纳入比较的源成员指纹一致。F24 授权样本的原口径上游阻塞 **133 根／24 对象**；另一口径中，创建依赖影响 29 个图内状态，2 个对象有独立失败。这些集合不是互斥分桶。

原创组件的三个创建位点属于两个根动作；两个不同对象前驱转入同一个后继。完整隔离资源包合计 **7 个不同精灵、8 个动作、15 个非空帧引用**，与表中的**对象子集 4 个帧引用**不是同一个分母。实际解出的页内容 SHA-256 为 `238ed15b25923c381847b8bb73dcb37281b3b036f62c26faaa0f7ec85c40937a`。导入器不会将源索引、图片解码、引擎实际加载和 Windows 呈现互相代填；没有解码回执时页数为未知，不是测得零页。

## 2. 185／186／187：现在究竟卡在哪里

- 对象 187 仍是唯一真实的局部程序，不能单独安装为角色。两个前驱合计两个 AIR 动作、9／9 个源帧引用能匹配到原 SFF。F20 对前驱 185／186 各报一项速度精度缺口；F24 在同源图内该项为 **2 → 0**。这不是特瑞已获得实际核心轨迹或加载了图集的证明。
- 首个可直接复现的创建阻塞：根动作 **181、183** 的 Helper 位点（`Terry.cns:170、443`）包含当前未获支持的 `name` 与 `ownpal`。仅把确有定义的对象 185／186 报为“找不到源状态”会指向错误修复。F24 改为区分“对象状态存在，但其创建点未转换”和真正不存在的目标；保留逐位点的原始诊断以及最终否决。
- 这不是唯一剩项：两根动作属于有限长度非攻击动作；上述位点通过之后，还需证明此类根动作的真实入口、按动作中途原顺序创建、生命周期／退出，以及原角色和对象的调色板与资源。F21 验收过的循环运动／攻击程序不能替代该证明。共用源 ID 本身也不代表两次创建是同一实例。
- 配置对象的表现／保护旗标（`Config.cns:105`）、输入对象的指令锁存（`Helper.cns:1955`）仍是独立阻塞。全局 -2 依赖与 State 300 的 CMD 资格及动态攻击属性没有闭合。特瑞源中真实 State 0 继续保留；原创样本显式采用的原生 Standing 终端不能搬到这里。

## 3. 修复及回归

F21 的循环时间轴曾无条件写入所有运动程序，导致三个没有对象创建器的旧 E1／E2／E3 合同输出改变。包括多出 `animationLoop`、有前缀 AIR 改变了旧元素起点；按时间轴计算的默认预算也可能变化。F24 只对真正由源 Helper 创建控制器选择该通道的动作保留 F21 的首轮前缀与后续循环；其他程序恢复冻结的原有合同。旧断言和已检入的角色配置未重写。原创正反例分别证明不含创建器的旧合同、含创建器的 F21 时钟继续成立。

覆盖工具新增读取现成统一导入器报告的 `--count-report`，不反向修改导入器回执。它检查运行集合不超出最终链接、最终链接不超出依赖闭合、图是否还有已知缺项，以及解码回执是否来自同一包并覆盖相应动作。合法的无可视帧组件不假造图集；实际可视组件缺图集会拒绝。

| Linux 同环境 | F20 | F23 未修 | F24 |
|---|---:|---:|---:|
| Python 导入（通过／发现） | 268／316 | 272／323 | **279／327** |
| 失败／跳过 | 1／47 | 4／47 | **1／47** |
| F 系导入专项 | — | 59／59（F23 记录） | **63／63** |
| R19E 工具 | 7／7 | — | **7／7** |

F20 与 F24 剩余失败同属 Linux 上期望 Windows `file:///C:/assets/` 的旧预览断言，归一化工作区路径后断言内容相同；47 项历史夹具跳过的名称和原因一致。F23 另外三项旧金样差异在 F24 全部恢复。源码行为、回放、图集加载和 Windows 实测分开记录。

**核心同机对照（Linux，.NET 8.0.419）**：F20 为 **4440／4540**；F23 与 F24 的 C# 源码完全相同，实跑 **4445／4545**。两边各有 100 个历史 Terry 配置／清单缺失失败，0 跳过；逐个 TRX 比对，用例名及完整归一化错误新增／消失／变化均为 0。F 系对象与 E2 核心专项从 140／140 至 **145／145**，新增 3 项 F21、2 项 F22 均通过。全量不是全绿。

**对最终 F24 导入器新生成产物的独立实跑**：原创 LanternPilot 两席、两入口及真实打断 **4／4**，中途快照续跑 **356／356 帧**逐字节一致；F10 旧依赖链 **26／26**（12+10+4），快照续跑 **554／554 帧**。两项运行结果也分别与同机 F23 字节一致。它们是实际战斗核心凭据，均不是特瑞或 Windows 的成绩。

## 4. 复跑

在仓库根目录、安装项目要求的 Python 依赖与 .NET 8 后运行。使用新的输出目录；私有报告仅供获授权人员本地复核。

```sh
export PYTHONPATH="tools/MugenImporter"
python tools/R19E/compare_whole_coverage.py --archive "$AUTHORIZED_TERRY_ZIP" \
  --def-file Terry-KOF98.def --continuous-objects --output "$PRIVATE/summary.json" \
  --full-report "$PRIVATE/import-report.json" --local-object-products "$PRIVATE/programs"
python tools/R19E/compare_whole_coverage.py --count-report "$PRIVATE/import-report.json" \
  --output "$PRIVATE/counts.json"

python tools/R19F/component_acceptance.py --out "$EVIDENCE/lantern"
python tools/R19E/compare_whole_coverage.py --count-report "$EVIDENCE/lantern/generated/import-report.json" \
  --output "$EVIDENCE/lantern-counts.json"
dotnet run --project tools/R19F/ComponentReplay -- "$EVIDENCE/lantern/generated"
python tools/R19F/global_chain_acceptance.py --object-clock --out "$EVIDENCE/f10"
python -m unittest discover -s tools/MugenImporter/tests
python -m unittest discover -s tools/R19E
```

没有新增 Windows 或正式角色验收。原 ZIP、私有图集、派生程序、详细源报告和完整候选包均不入库；未更改 main、正式包、设置、隐藏名册或性能专项。
