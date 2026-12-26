# E20 复审修复与 C2 集成验收

独立分支 `audit/r19-e20-c2-integration`。取证时远端 `codex/r19-c-real-action` 的 HEAD 为 `4e3d684e58e17c00830f6599ea54c7892ab9f1e8`。基线工作树直接检出此提交。以下验收覆盖 [代码差异](https://github.com/zziyoo/KOFWingPH/compare/4e3d684e58e17c00830f6599ea54c7892ab9f1e8...5dc3fc799e47c9e14ef86249fa3c33b09e3f1bde)，之后仅加入脱敏证据。

| 顺序 | 输入 | 集成提交 | 人工核对 |
| --- | --- | --- | --- |
| 1 | [A](../R19E20_INDEPENDENT_REVIEW.md) `3a8e2c8052c8559f0203a5879acc3e683f142be6` | `89a10ea96d018b7db08e2141e6d06735e988e7e3` | 负编号 AIR、两类暂停的累计额度、常驻实例缺失 |
| 2 | [C2](../R19_HELPER_EXPLICIT_ANIMATION_RESTART.md) `a5ab5c554e6e9e7084d6c13b1a5fe89f76578291` | `6441664870fb97d7e18e3fe171c820e249b83b85` | 手工合并 ValidateSingleTransition 和 E20 测试。复核自动合并的 source_objects.py，保留 A 的源动作非负检查和 C2 的独立正编号检查 |
| 3 | 混席反例 | `5dc3fc799e47c9e14ef86249fa3c33b09e3f1bde` | 拒绝单边显式负动作、静止对象带速度、入口回退到未执行和不可能的实例缺口 |

## 动画与时钟

源状态 781 在 Time=4 取边，目的状态 782 的 Time=0 当帧执行。下表为从原创夹具编译得到的核心视觉姿态。三种写法都保留实例和局部变量，跳转前写 5，跳过后置的 99，目的当帧写 17，目的 Time=4 再写 11。

| 目的头 | 单边域上的附加标记 | 动作 | 入口 tick | 再推进 4 tick |
| --- | --- | ---: | ---: | ---: |
| E19 显式不同动作 | 无 | 2202 | 0 | 4 |
| E20 省略 anim | repeatOwnedLocalInheritedAnimation | 2201 | 4 | 8 |
| C2 显式同动作 | repeatOwnedLocalExplicitAnimationRestart | 2201 | 0 | 4 |

- 只有继承使用 CompletedTicks − 1。两个显式分支均使用 StateTicks − 1。E20 保留可解析的 0 号动作，拒绝 −1、−2。C2 要求两个动作相同且为正编号，两个状态均为正编号，且与本席根中立和根招式状态隔离。
- C2 的目的头字面量、两份程序的动作、总长、元素起点、循环点必须相符。拒绝双标记、伪布尔、缺依赖、只换 E20 标记、伪造目的值、根状态冲突、额外边、控制器改动作和不匹配的时间轴。原始 AIR 是否存在由编译阶段查证。Core 侧栏的一致性检查不认证外部素材来源。
- C2 分别与 E19、E20 互换席位，边前和目的中途读回检查点并逐帧比较字节。叠加 SuperPause 与普通 Pause，重复入停，超停余额耗尽时仍屏蔽普通额度。六步生命周期为 4、4、5、5、6、6，普通余额为 2、2、1、1、0、0。跨边只重启一次。另测根 HitPause 独立、双席重拳 KO、演出中晚取边、帧 15 结算、换回合清空再建。
- [111 个检查点摘要](checkpoints.sha256) 逐行相等。按 PriorE20CheckpointCorpusRemainsExact 的场景 0、1、2 顺序各 37 帧输出小写 SHA-256，每行含一个 LF，整体 SHA-256 为 `93511bff5ea520fa94d9bb1075bab97c65b6c196baebaee1b9104ce0891887dd`。两份只读探针分别引用对应 BattleCore 与各自的 Python 夹具，只在断言前导出 rows。未改快照字段或版本。

## 反例和对照

[21 条 Core 红绿明细](red-green.tsv) 中的每条失败都按测试名匹配到最终全量通过记录。E20 与 C2 两个类单独复跑 **88/88**，Python 两个模块分别 **4/4、6/6**。

| 复现场景 | 修复前观察 | 集成结果 |
| --- | --- | --- |
| red，基线生产代码配合 A 的测试 | 载入两个 −1 程序、两席首 tick 超支、两席删实例共 5 项未抛错。Python 在真实夹具内附同号负动作，−1 和 −2 均零缺口 | 加载器拒绝，超支和缺失在模拟及表现入口拒绝。Python 有缺口且不发计划 |
| clock-red，临时把 C2 的姿态计算接入继承时钟 | 基线不识别新域。放行 C2 后仅改变姿态分支，4 种混席均得到 782 / 2201 / 4 | 4 种均为 782 / 2201 / 0，邻席语义不变 |
| all-red，两个择取完成后的生产代码与最终测试 | 88 项中 12 项未抛错。E19 两端分别设 −1 共 2 项。双席静止体带速度、入口时钟和局部变量回退到未初始化共 4 项。与 E18 同场、与 E16 同场退休前和再生后删除 C2 共 6 项 | 12 项均拒绝。E19 的两条 Python 同号负动作反例也从零缺口变为不发布计划 |
| 合法退休 | E16 的 DestroySelf 在 Time=16 生效，第 21 帧退休，第 22 帧再生 | 两种席位各连续恢复 36 步，覆盖三次退休和再生。C2 实例与时钟不断，E16 取得新 ID |

含单边计划且两席均不可退休时，已分配 ID 必须全部在场。若另一席可退休，该席的 NumHelper 门禁要求前一个实例退休后才能再生成，每个缺口至少需要 terminal Time + 1 帧，截止于该席当前实例的出生帧或当前世界帧。既有快照未记录已退休 ID 的历史归属，混合计划只拒绝能证明不可能的缺口。

## 同机对照

| 干净工作树 | 基线通过 | 基线失败 | 基线跳过 | 基线总数 | 集成通过 | 集成失败 | 集成跳过 | 集成总数 |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| BattleCore Release | 6001 | 100 | 0 | 6101 | 6069 | 100 | 0 | 6169 |
| 其中 R19E 前缀 | 450 | 0 | 0 | 450 | 518 | 0 | 0 | 518 |
| MugenImporter | 650 | 0 | 47 | 697 | 657 | 0 | 47 | 704 |

导入器两版分别完成 158、159 个模块。实际运行 ID 的多重集与对应的全量发现清单完全相同，新增 7 个测试方法均通过，原有 47 个跳过 ID 及原因逐项相同。

[Core 失败清单](core-failures.tsv) 按测试名列出两版结果、缺失输入、消息和项目栈的联合摘要。对全部测试按名称与结果的多重集比对，保留重复显示名。原有 6101 项不变，新增 E20 6 项、C2 及组合 62 项全部通过。100 个失败均相同，含文件缺失 42、目录缺失 23、缺生成配置 35。按 tools/R19F/acceptance_suite.py 替换工作树根和行号后，消息、项目栈和完整栈分别相同。摘要对 UTF-8 的规范化消息、单个 LF、project_stack 输出依次拼接计算 SHA-256。

[Python 跳过明细](python-skips.tsv) 按测试 ID 和原因对照。[其他 23 个目录](other-python.tsv) 另含 [首次阻塞明细](other-python-errors.tsv)。两版各发现 211 项，干净环境运行 190 项，161 通过、2 个 Stage31 回放参数错误、27 跳过。另有 6 个类缺少 Terry ZIP，初始化失败使 21 项未执行。工具测试中 R19E 为 7/7，R19F 为 16 通过、1 跳过。

### 独立补料复验

- 另建两份本地副本，复制各自测试产物及同版的受控输入，仅补缺失文件。7 个历史失败类每版 183/183，通过集覆盖原先全部 100 个失败名。5 个 Python 目录每版 35/35，覆盖未初始化的 21 项和报错的 2 项。上述计数与干净全量有重叠，分别报告。
- R18A–D 使用原始 Terry ZIP，按现有脚本核对指纹，Stage31 使用既有 duel.log 和配套参数。正式包未改动。早期一次临时副本误用了其他版本的本地配置，含本基线不支持的 keyboardWing426，也未备齐工具依赖。该副本两版均出现 121 个 Core 失败，已排除出验收对照。最终副本核对受控输入逐字节一致，并只补缺失项。
- 另对 Python 的历史跳过项逐名补测。两版的导入器 47/47、Stage32 13/13、R19C 原包项 8/8 均通过。余下 6 项仍跳过，4 项要求固定参考引擎源码与 Go 工具链，1 项要求特定历史导入器、策略与域，1 项缺少建立目录符号链接的权限。干净环境中的跳过数保持原样。
- 补测仅在独立临时副本设置 `NEWKOF_TERRY_AUDIT` 和 `R19C_TERRY_ZIP`。使用已有原包、清单、图集、原生导入映射及目标、声音、历史配置、探针记录和原始完成日志。预检曾因副本缺少部分文件和换行差异失败。真实动作夹具的三个输入都按收据核验。Windows 检出的 `tools/R19C/human-active-round-neutral.json` 为 CRLF，只有同版 Git 原始 LF 字节符合指纹，因此只在补测副本中取该 Git 对象，未改仓内配置或期望值。
- 两版 Godot.NET.Sdk 4.7.2 Debug 构建成功，均 0 错误、1 条相同的 CS8602，位于 BattleSimulation.SourceObjects.cs 第 152 行。未进行原生引擎复跑或 Godot 画面采样。
- [五包逐行矩阵、三层缺口与复跑命令](matrix.md) 中两版均为标准 5 行 3109 个缺口，有序 5 行 4493 个，中立 4 行 2728 个。14 行全部 incomplete，完整自动链接、整角运行时验证、发布验收均为 0。未接入其他实验路线，未改正式角色或发布包。

## 复跑方法

在 D 盘分别检出上述基线和集成代码。工作树、临时目录、日志、NuGet、.NET CLI 与 Python 缓存均放在 D 盘。使用 Windows、.NET SDK 10.0.403、net8.0、Python 3.11.9。以下为两份工作树的等价复跑命令，`$out` 指向各自独立的 D 盘输出目录。

```powershell
$env:DOTNET_TieredCompilation = '0'
$env:PYTHONUTF8 = '1'
$env:PYTHONDONTWRITEBYTECODE = '1'
dotnet test tests/BattleCore.Tests -c Release -p:NuGetAudit=false -p:UseSharedCompilation=false --logger 'trx;LogFileName=core.trx' --results-directory $out
dotnet build NewKOF.csproj -c Debug -p:NewKofPaletteAcceptance=true -p:NuGetAudit=false -p:UseSharedCompilation=false
python -B tools/R19F/capture_python_tests.py --root . --out "$out/python.json"
```

本次将上述串行 Python 任务替换为分模块全量执行。用同一 unittest 发现规则列出测试 ID，每个模块以独立进程执行，两版共用最多 14 个工作进程。以 startTest 记录实际 ID，逐版校验多重集与完整发现结果相同，再对比失败和跳过。其他目录按 Git 跟踪的 `test_*.py` 所在目录分别发现。集成版的定向测试可用以下命令复现。

```powershell
$env:PYTHONPATH = (Resolve-Path tools/MugenImporter).Path
python -B -m unittest discover -s tools/MugenImporter/tests -p 'test_r19_explicit_animation_restart.py' -v
python -B -m unittest discover -s tools/MugenImporter/tests -p 'test_r19e20_inherited_animation.py' -v
dotnet test tests/BattleCore.Tests -c Release --no-build --filter 'FullyQualifiedName~R19ExplicitAnimationRestartTests|FullyQualifiedName~R19E20InheritedAnimationTests'
```

要复现失败，在隔离目录仅把最终测试文件带回表中指定的生产版本。clock-red 只在 VisualPoses 的继承条件中并入显式同动作标记，保持其余逻辑不动。临时修改、原始日志、原包、私有清单、编译产物和本地素材均未加入提交。
