# Q66 · 角色自带公共状态与全局调度

基线为 Q65 `5c883fefeadaf2c054ff000c54a216c21ca12421`。本候选限云端隔离验证。正式角色可见性与五包整包闭合数 0/5 保持原状。

## 私有输入与源产品

`ARCHIVES` 指授权 ZIP 目录，`IKEMEN` 指固定 Ikemen 源码树 `5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0`。`PRIVATE_OUT` 指工作树外尚不存在的私有目录。以下命令在仓库根目录运行，使用 Python 3.12 和 .NET SDK 8.0.428。不要提交输出。

```sh
umask 077
export PYTHONPATH="$PWD/tools/MugenImporter"
PYTHONHASHSEED=0 python3 tools/Q66/owned_root.py --archives "$ARCHIVES" --engine "$IKEMEN" --out "$PRIVATE_OUT"
PYTHONHASHSEED=123 python3 tools/Q66/owned_root.py --archives "$ARCHIVES" --engine "$IKEMEN" --out "$PRIVATE_OUT/repeat"
cmp "$PRIVATE_OUT/root.json" "$PRIVATE_OUT/repeat/root.json"
cmp "$PRIVATE_OUT/motion.json" "$PRIVATE_OUT/repeat/motion.json"
python3 tools/Q66/check_source.py --archives "$ARCHIVES" --engine "$IKEMEN"
```

CloneZero2000 的 DEF 显式指定本包公共文件。原公共走路入口拒绝该输入。新入口对已加载库的 −3、−2、−1、0、20、8000 逐个要求唯一，不推断重复文件次序。三个全局各 117、88、42 个控制器，98 行命令。8000 为无键控的显示助手，有 69 个控制器及 37 个无碰撞 AIR。所有触发字段均编译，未链接的效果保留显式空值，运行时若触发必须拒绝。

| 私有产品 | SHA-256 |
|---|---|
| 0/20 | `923b50bad8ee0109aa17b8f3c6d9e54019a94a8f96319bbedd9713a2fb426ca4` |
| 全局与显示助手 | `2f5610133a1d2c04889b7d1be5a9225ac9f9b3fc21c7ff8cfb20cb373d1b0f9a` |

Q66 两次生成字节相同。旧适配器在假零的私有公共状态上如期拒绝。新编译入口另拒绝 7 种破坏，包括新增 −4、重复或缺失全局、缺失助手、缺少前走指令、助手获得键控、公共库所有者被替换。247 个全局位点中有 2,719 条触发字段。55 个位点有编译后的效果对象，其中 2 个是 Null。其余 192 个位点保留触发条件，一旦命中即中止。运行时还会检查具体参数和已证明的变量范围。

### Q64 序列化及 Q65 兼容

原生成器遍历集合时会改变 JSON 字节。现在只对控制器的效果键排序，保留原触发组、控制器和状态顺序。继续使用 Q65 既有 format 1 的三份字节指纹和 C# 准入校验。特瑞的指纹仍为 `8163d9a00cff010c3a34383b9a7f575b9e61783b5022f15fd67d84fbe0510509`。如按键排序后产生不同摘要，生成器在写入该文件之前报错，列出新旧值。需要另行审查版本、验证语义和兼容旧格式后才可接纳，当前没有增加第二个指纹或新格式。

完整门禁默认要求三个唯一原包。每个种子（0、1、123）各启动独立 Python 进程，检查全部产物逐字节相同、效果键顺序和旧指纹，另拒绝只改变 JSON 键顺序的输入。三包齐备时运行以下命令。

```sh
python3 tools/Q66/verify_motion.py --archives "$ARCHIVES" --engine "$IKEMEN" --out "$PRIVATE_OUT/q65" &&
python3 tools/Q64/test_owned_motion.py --archives "$ARCHIVES" --engine "$IKEMEN" &&
dotnet run -c Release --project tools/Q65/OwnedMotionCheck -- "$PRIVATE_OUT/q65"
```

本轮特瑞 ZIP 的 Library 下载返回 HTTP 401。默认门禁已验证会因缺少 Terry98 失败，且不创建输出。下列局部复验明确打印 `PARTIAL ONLY`，假零、卢卡尔跨三个种子通过，6 次字节漂移拒绝。另在仓库外用 Q65 测试仅移除缺件的输入元组复算两包，3,680 步与恢复、68 条请求、12 个拒绝。仓库的 Q65 测试文件原样保留。特瑞规范化结果以及三包完整回归均待补验。

```sh
python3 tools/Q66/verify_motion.py --archives "$ARCHIVES" --engine "$IKEMEN" --out "$PRIVATE_OUT/two" \
  --owner CloneZero2000 --owner Rugal2002
```

## BattleSimulation 实际入口

`SourceActualNeutralProgram.ParseOwned(rootBytes, motionBytes)` 校验两个独立原包编译产物，随后使用已有 `BattleSimulation.ForActualNeutral` 或 `ForActualMixedNeutral`、`CreateActualNeutralStart` 和物理输入 `Step`。镜像从双方已获控制的空助手表开始，最小中心距 80，最多 600 帧。与 Q58 的两个不同所有者互换席位时最小中心距 240，最多 112 帧。超界、近身、接触、攻击、AI、无证明的模式或辅助对象、双击窗口内再次按下均拒绝。

```sh
python3 tools/Q50/product.py --archives "$ARCHIVES" --engine "$IKEMEN" --out "$PRIVATE_OUT/kyo.json" --walk
python3 tools/Q40/product.py --archives "$ARCHIVES" --engine "$IKEMEN" --out "$PRIVATE_OUT/kriz.json"
dotnet run -c Release --project tools/Q66/OwnedRootCheck -- "$PRIVATE_OUT" "$PRIVATE_OUT/kyo.json" "$PRIVATE_OUT/kriz.json"
```

四个种子，镜像四局，混合十六局。共 4,192 步，在新建宿主上通过 4,192 次快照逐字节与事件比对。假零实际座席帧 6,592，其中行走 1,496、待机 5,096，120 次松开归零、8 次直接反向。首拍两根先执行，24 次 8000 出生对应 48 条首拍 Explod 请求，每个助手在首拍和其后每拍都发出一次有效 ModifyExplod。请求层保留停止声音、显示标志和效果，未绘制或播放。运行时拒绝例涵盖输入、速度、全局变量、显示归属、随机游标、年龄、边界、旧快照和错配产品。

### 队列与复算证据

固定版 `src/char.go` 的 `updateRunOrder`、`CharList.action`、`newHelper`、`helperInit` 与 `actionRun` 是调度依据。仅接纳双方活动、无暂停、无攻击、单人队、初始 0 能量和全零假零变量、普通无键控显示助手。游戏时钟从受控入口的第 0 拍起计。旧的两个真实对手保留各自 Q58 的变量、命令和请求边界。

* 先按优先级整理现有队列，待机玩家为 4，待机助手为 2，同级按本域已证明的创建顺序。所有已有动作先 prepare。两个根依次执行 −3、−2、−1，再应用入口头及 0/20 正体。释放拍的负状态读到原速度，随后 0 的入口速度清零。原地反向只重选 AIR，不重置状态时间。
* −2 创建子对象时追加动作并单独 prepare。按实时队列长度取下一项。零基动作槽 0、1 为根，助手在 2 或 3 执行。出生前助手表为空，首拍后助手时间为 1。先断言不可见与无阴影，再发出 P1 的 4000、4002 或 P2 的 4100、4102 两条 Explod 请求，随后每拍修改对应的第二个 ID。无匹配对象的修改和删除无有效输出。两席分别拥有各自的 ID 集合。
* 镜像 2,400 步、混合 1,792 步。按席位检查负状态访问数、触发字段读取数、随机位点及实际值、入口时间与速度、助手槽和执行次数。`BattleStepResult.OwnedSchedule` 仅为当步观测数据，无需写入快照。全局共访问 1,628,224 个控制器，求值 2,781,728 条触发字段，应用 46,168 个非 Null 效果。双方共享随机流共取值 32,040 次，假零每席每拍在 −2 的 713 行取一次。助手访问 454,848 个控制器，命中 191,216 次，每次出生拍命中 31 个，其后每拍 29 个。
* 复算在出生前一份快照和出生后第一份快照上重新解析产品，此后逐步重建宿主。每步比对快照字节、事件与调度记录，并检查输入快照未变化。新快照标识为 `Q66/C/ActualOwnedRoot` 和 `Q66/C/ActualOwnedMixed`。72 个运行时拒绝包含预置或回退助手、跨席借用显示 ID、篡改已采样方向、非法双击和越界。

## 旧契约及剩余范围

```sh
dotnet run -c Release --project tools/Q58/ActualMixedNeutralCheck -- "$PRIVATE_OUT/kyo.json" "$PRIVATE_OUT/kriz.json"
python3 tools/Q50/product.py --archives "$ARCHIVES" --engine "$IKEMEN" --out "$PRIVATE_OUT/kyo-session.json" --mixed-session
python3 tools/Q40/product.py --archives "$ARCHIVES" --engine "$IKEMEN" --out "$PRIVATE_OUT/kriz-session.json" --session200
dotnet run -c Release --project tools/Q63/ActualMixedSessionCheck -- "$PRIVATE_OUT/kyo-session.json" "$PRIVATE_OUT/kriz-session.json"
python3 tools/Q66/compare_legacy.py "$PRIVATE_OUT/kyo-session.json" "$PRIVATE_OUT/kriz-session.json"
Q8_IKEMEN="$IKEMEN" python3 -B -m unittest discover -s tools/Q8
```

Q58 通过 896 步、72 个拒绝。Q63 的 16 局共 5,880 步、64 次结算与回归、80 个拒绝（含 16 次第五次接触拒绝）。`compare_legacy.py` 从本地 Git 提取上述 Q65 基线的 Core 和 Q63 测试，在原断言之外按步记录快照字节、事件 JSON 字节，各以小端 int32 长度为前缀。原版与本候选的整段 SHA-256 均为 `245C1DA1589732FB8D22111E294FBD7016BBBC23BC893F1D6AFDFA4FF300A1C4`。Q8 Python 82/82。Release 构建保留既有 `BattleSimulation.SourceObjects.cs:152` 的 CS8602 警告。

| 原包 | 本轮实际验证 | 仍缺 |
|---|---|---|
| CloneZero2000 | 全局、0/20、8000 显示请求、真实 Core 镜像和两种异主互换席位 | 实际入场初始化、接触攻击、其他助手与对象、全包链接 |
| Kyo | Q58 走动、Q63 异主接触会话、与假零互换席位 | 与假零接触、全包链接 |
| Krizalid | Q58 走动、Q63 异主接触会话、与假零互换席位 | 与假零接触、全包链接 |
| Rugal2002 | 0/20 三种子及 Q65 局部动作测试 | 全局与对象运行、全包链接 |
| Terry98 | 旧 Q65 指纹保留，本轮下载受阻 | 三种子及 Q65 完整复验、全局与对象运行、全包链接 |

本轮使用授权原包、固定版引擎源码和真实 BattleCore。未运行 Ikemen 原生二进制、Godot、Windows 或全量 Core 套件。没有合入并行的动态 ID 分支。新产品 `dependencyClosed` 与 `finalLinked` 均为 false。

### 保留的历史门禁

* [Q6](../integration-q6/README.md) 的隐藏链和 O2 历史 324,755 帧、七文件基线，以及 [Q7](../integration-q7/README.md) 未提供 ACT 或外部引擎时的 14 行、13 站点仍按原报告对照。本次没有修改 Q6、Q7 或通用导入器目录。相关私有历史读档、渲染环境和特瑞原包未齐，未复跑这些门禁。
* [旧云端稀疏输入报告](../integration-q8/multiple-root-entries.md) 的全量 Core、Python 失败和缺件证据仍有缺口，特别是 Core 原始 TRX 无法逐项核对。本轮的 Q8 82 项与 Q63 逐帧摘要各自独立，不能替代全量逐项对照。
