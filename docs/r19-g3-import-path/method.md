# 如何追到原包与冻结证据

[结论](README.md) · [五角分表](fighters.md) · [验收顺序](path.md)

## 快速定位

所有 CSV 为 UTF-8，首行为表头。表内列表用竖线分隔，行号从 1 数，AIR 块号和帧号从 0 数。下列范围包含起止行。

| 角色 | [states](states.csv) | [sites](sites.csv) | [prefix](prefix.csv) | [objects](objects.csv) | [air](air.csv) | [frames](frames.csv) |
|---|---:|---:|---:|---:|---:|---:|
| T Terry98 | 2–264 | 2–1271 | 2–445 | 2–24 | 2–857 | 2–37 |
| K KyoOrochiType | 398–516 | 1971–2450 | 693–838 | 32–40 | 1058–1292 | 64–94 |
| R Rugal2002 | 517–732 | 2451–3564 | 839–1310 | 41–54 | 1293–1593 | 95–114 |
| D Krizalid | 733–885 | 3565–4303 | 1311–1430 | 55–60 | 1594–1853 | 115–140 |
| Z CloneZero2000 | 265–397 | 1272–1970 | 446–692 | 25–31 | 858–1057 | 38–63 |

**示例。** 查 Z 的 236A，prefix 第 453 行给出 −1 #8、CMD@653、命令定义 @259、5 条全局触发约束和 15 组候选。H 的 order 第 658 行没有选中。states 第 310 行给出 ST@3175 和 AIR 块 105，sites 第 1427–1431 行分开列出三个借态、Helper 出生和回 0。第 1430 行把 ST@3525 的创建器定位到字段行 3531。再看 states 第 335–336 行及 [proof 中的 E5](proof.csv)，后来的限定实战有正例。H 的零、E5 的真执行、Q2 ordered 的整包未链接可以同时成立。

## 索引与口径

- [scope.csv](scope.csv) 每行限于一个版本和证据域，route 中的数字串标识相关状态、动作或对象集合，不保证串行发生。whole 行汇总三域中已有的角色行，none 和 no 指该域无产物或未通过，not-proven 指无充分证据，not-assessed 指本次没有评定，na 指该观察不回答这个问题。H 只代表原生。proof 各项对照 proof.csv，firstUnproved 是优先复测点。

- [inventory.json](inventory.json) 固定五个提交、H 原生记录、引擎、外部 BASE、输入和旧矩阵摘要。`cases[代号].slots` 将 DEF 槽位映到 DEF 行号和解压后原始成员 SHA-256，DEF 自身用 ZIP 内定义散列定位。古力查力度的 CNS、ST、ST1 指向相同内容，合并引用取 ST，其他同成员的 CNS/ST 也取 ST。ST2 可以指到文本成员。物理行只按 CR、LF 或 CRLF 分隔，避免旧编码字节被当作 Unicode 换行。
- [proof.csv](proof.csv) 的 revision 键查 revisions，H 查 priorEvidence。在相应历史对象库读取 `git show <完整提交>:<path>` 的原始字节。first 到 last 含两端，保留原行尾后计算 SHA-256。Git 工具显示时的路径、文本换行转换、行号前缀不计入。原包用上一条定位，不提交成员名、源码、绝对路径、原始输入流或图像。
- [states.csv](states.csv) 一行对应一个原始定义，以 case、state、header 联合定位。共 884 行，包含 15 个负状态头，保留所有重号。readback 为 cache 表示 G2 解析缓存也有该成员和头行，ZIP 表示本轮直接从已校验成员定位。四包缓存共对上 619 个头，另从原包读取 Z、R 的 −3 及 T 的 263 个头。所有控制器按 Q2 的 DEF 读取器和 IR 定位。
- definition 的 single、multiple、suppressed 分别表示单一候选、尚有同号定义、被 Q2 的跨文件规则抑制。orderedRole、seeds、onePath、incoming、observedRoot、helperAccessLine 及 diagnosticFields 按**状态号**关联。对 multiple 或 suppressed 行，它们不能证明执行了这个文件的正文。controllers 按此头统计类型和次数。expressionTags 仅列关键运算、时钟、接触、槽和重定向词的词法命中，省略字符串与常量。未命中不等于无条件，出现也不代表已能求值。inventory 中 irTriggerIssues 给出 Q2 的触发解析问题，未把一般参数的 AST 缺失混进这个数。
- [sites.csv](sites.csv) 记录 4,302 条状态边与重点控制器位点。ordinal 在各定义内从 1 排列，controller 是控制器头，fieldLine 为该目标键首次赋值的物理行。key 为 `-` 表示控制器本身；同一个 HitDef、Projectile 可以另有 p1stateno、p2stateno 两行。按 case、header、ordinal 去重才能数控制器。objectId 与状态号分开，animFields 保留动画字段类型。负动画哨兵、动态值 `?` 和没有字段分别保留。ChangeAnim2 使用的库须另核。声音、运动等其他控制器见 states 类型统计。
- [prefix.csv](prefix.csv) 收录 −3/−2/−1 的 1,429 个控制器，包括写变量、暂停和非选态操作。按 global 和 ordinal 重放，文件排列不代表调度顺序。commandDefLines 为直接命令比较对应的一组 CMD 定义行，同名多输入全保留。它不包含 Helper 间接转发。nativePassed 与 nativeSelected 分别为 H 触发通过与实际选态次数。orderLine 直指 H 的 `docs/r19-root-scheduling/evidence/order.csv`。没有按“命令名称出现”推断入口。
- [frames.csv](frames.csv) 对 H 的每个角色、状态号，在 frames 和 intro 两表分别保存第一条 owner=0 的 state 观测。f 是整局拍，t 是本回合活动相对拍。用 evidence 的表名及行号回读 H 同目录 CSV。它只保留首见位置，同拍瞬时转移可能遗漏。外库接管样本另外查 H 的 changes、witness。helperAccessLine 指向 H 的 access.csv，取子体执行者的非负状态第一次出现的行，只证明访问。F7、D10、E5 等独立专题用 scopeRefs 回查，不计入 H 次数。
- [objects.csv](objects.csv) 按 ordered 的对象组件逐组列出创建者、未生成位点、程序不完整数、缺失动作和精灵引用。只含编译器建组的状态。HitOverride 进入的 Z 9001 必须从 sites 继续追，不能只查组件表。localObject 是旧矩阵局部对象，closedWhole 和 linkedWhole 描述整包域，不能替代某场测试的证据。diagnosticFields 仅汇总报告中带 state 的缺口，空白不能推定成功。
- [air.csv](air.csv) 按物理动作块索引全 1,852 块、12,256 帧。blank 为负精灵键、missing 为非负键无 SFF 记录、multiKey 为同键多条 SFF，三者分开。D 的 ANIM@5574 动作 7510 第 0 帧，键 7510,0 有索引 1055、1056，缓存依首条选 1055。此项不算缺图，也没有证明所有引擎的同键选择。精确缺帧键见 [G2 同一 Git 对象](../r19-binding-integration/gaps.json)。states 中 entryAnim 为 inherit 表示省略入口，`?` 表示表达式。airBlock 的 absent 指显式动作号无同号块，blank 或 missing 是块内风险。它们都不等于这个动作在本局可见。

## 可达性边界

1. 以负状态 −1、−2、−3 分别起步，再以包内存在的引擎候选 5900、0、10、11、12、20、40、50、52、120、130、131、140、150、152、154、170、180、190、5000、5010、5020、5050、5100、5150、5200 补查，记作 host?。最后加入 H 的实际根帧与 Helper 访问。**种子是审计入口，不是原生可达结论。** 未作为入口的引擎状态仍可能由落地、倒计时、起身或场景选择触发。
2. 按源顺序广度遍历，保存首个种子给出的一个结构路径，seeds 保留所有来源。`>` 是字面，`~` 是条件候选。arms 仅取 IfElse 的数值分支，domain? 枚举特定的姿态、布尔或余数可能值，不断言触发条件成立。unknown 保留 T、Z 的 180 动态出口，Z 可从 @87 人工缩到 181/182，仍待随机与状态写入顺序实测。没有用最低编号或默认 0 补齐。
3. 同一状态号按角色库内的根 R、子体 H、借入者 B 分开传播。incoming 为扫描到的接收角色，P 是借入者的 SelfState 还库边，在这里停止沿施方库展开。对镜像也必须重新核受方库。current 为当前执行库，issuer 为施方，borrow 标记请求对方使用施方库，spawn 创建子体，override 需等待命中，own 为回自身库。借库、目标存在与帧末提交另需运行见证。扫描不求解触发真值、目标寿命、条件互斥或全部引擎隐式边。
4. [external.csv](external.csv) 列出非负目标引用或 H 观测在包内没有同号头的并集。callers 以 `状态号/控制器` 定位。external? 只表示该包另有 stcommon 缺项；不能推论外库一定提供这个目标。SelfState 尤其要检查实际受方。R 2550 仅见 −3 静态引用。inventory 的 notReachedByScan 表示本轮遍历未接通，不能作为删除依据。例如 Z 5120 已有 F7 起身证据，却不能靠借库的 SelfState 继续沿原库推断。

## 复核步骤与本次范围

1. 从 Q2 的 [三域收据](../r19-e20-five-case/standard-receipt.json)及同目录 ordered、neutral 逐行关联 caseId 与 mode。对照旧 CSV 的解析、生成、闭合、链接、缺口和 Core/Windows 标记，检查 [Q2 固定摘要](../integration-q2/python.json)。旧表共 14 行，读取 Git 原字节 SHA-256 为 `8da38c3128185c9f8ade281eefb70007cbb92ec4268b7f87f409a93bf33df346`。
2. 用本地已授权 ZIP 对照 inventory 的散列与 H 的 sources。用 Q2 的 `archive_inputs`、`build_ir`、`select_archive_positive_states` 重新定位。比对缓存、DEF 槽位、物理行与 H 的 case/global/ordinal/site/type。按 nativeTables 的表散列和行数复核 H，排除 F 测试对手。按原成员动作序与 G2 manifest 逐块核对应帧精灵键，再同 G2 的显式空帧和缺失帧完整序列比对。
3. 复查 Q2 `tools/R19E/batch_blocker_matrix.py` 的 verify_compilers。每包只在内存中用 `policy_for(label,current=True)`、`domain_for('ordered')` 调用 compile_character，再 apply_archive_gaps、measure、project。逐字段比原 ordered 行，含原表成员数输入。其余九行用冻结收据核对。本次没有执行整套双策略重导。若后续确需重算原门禁，可用该工具的 `--archives` 传入五个授权 ZIP，省略 `--output` 只核对旧表。
4. 需要复跑专题时，分别按各自提交的 proof 行段使用相同的私有输入。F7 用 `--root-throw-1500 --hidden` 生成真实程序并设置 `R19_REAL_PROGRAM`，F9 的普通投入参为 `--root-throw-800 --hidden`。E5 用该分支生成器并设置 `NEWKOF_HIDDEN_SEQUENCE`，禁止用 offline 夹具替代。D12 使用双席 parent 及禁用对照，保留 t59/t61 拒绝。任何跳过、未授权、外部环境不齐或未复跑均单列，不改变本表。
