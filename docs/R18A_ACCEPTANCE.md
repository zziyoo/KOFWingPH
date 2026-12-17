# R18-A：特瑞强能量波候选验收

**修订说明：** 初版 `aa4a297` 的模式 2 强波存在近身/板边空判，已由 [板边修复记录](R18A_CORNER_FIX.md) 对应的修正版替代。下文是初版历史记录；当时的版边测试只覆盖向外发射及出界清理，没有覆盖压住对手后的板边命中，不能作为该场景通过的证据。

本轮交付为独立 R18-A 候选。仅新增默认模式 1010、模式 2 的 1060，以及它们需要的通用发动回气和道具结束表现接口。R18-B/C 未实施。正式目录 `build/windows` 保持原状，四名预览角色继续隐藏。

## 基线与资源

- 开始时通过指定代理 `http://127.0.0.1:7897` 查询 GitHub HEAD，结果为 `dbc5b45237cbb14646c1c246d5bb8111638feb61`。工作区初始干净，本地 `02699fe` 与远端有不同历史，战斗、脚本及测试内容一致。分支 `codex/r18-a-terry-projectiles` 用合并提交保留本地历史，唯一冲突是旧包记录的绝对/相对路径，采用远端相对路径。
- 在 Windows 10.0.26300 x64、SDK 10.0.403、.NET 8.0.18 上实跑纯 BattleCore Release 基线：**3742 通过、0 失败、0 跳过**。本机正式两模式及历史测试所需的生成配置均存在，指纹见 [包与配置清单](r18a/package-fingerprint.json)。没有沿用云端缺资源或条件早退的通过结论。
- Terry ZIP SHA-256 为 `299203338248952735fd33b4951aba84b39580123290abd8ac70387580ff4698`，与既有研究一致。两模式 DEF/SFF/AIR/ACT 来源完全相同，调色板均为 `act/act01.act`；图集、现有绑定、原始 SND 采样及新动作所需 AIR 均可读。来源、控制器行号、公式和导出指纹见 [源审计](r18a/source-audit.json)。原始第三方包、图集和采样不加入 Git。
- `build/windows` 的 EXE、PCK、两 DLL 实际哈希全部仍等于 [12 月 17 日正式包记录](r17q/DEC17_FORMAL_PACKAGE.md)。候选 PCK 内名册、两份 fighter/binding/manifest 已逐字节核对；四个 hidden 条目未改，测试使用隔离 APPDATA，不修改玩家设置。

## 两个独立强波

下表 t 从 0 开始；出招表 F 从 1 开始。根动作没有近战 Clsn1，发射帧不等于道具完整有效期。

| 项目 | 默认 1010 | 模式 2：1060 |
| --- | --- | --- |
| 玩家指令 | 236+C，原 CMD 16 tick，Helper 99999 的 var(11) 为 12 / 持键减 1 / 松键减 4 | 同一强指令，按根 var(10)=2 隔离 |
| AIR / 根总长 | Action 1010，58 tick | Action 1060，57 tick |
| 发射 | E7+1，t19 / F20 | E7，t17 / F18 |
| 自动显示起手/有效/收招 | **19 / 1 / 38** | **17 / 1 / 39** |
| 根位移 | E5 至 E6：8 每 tick 乘 0.85，四步合计约 21.66905；E7 停速 | 不前冲 |
| 道具 | Helper ID **1010** → State 1020，速度 **5**；E7 停速，保留完整尾段 | Helper ID **1010** → State 1070，速度 **7**，出生前方 64；真实 Projectile / Action 1071 |
| 判定 | 共享 Action 1020 的逐元素原框；age 1–8 击飞，9–12 地面滑退，共用一次接触 | 原 1071 框 `[-12,-56,11,-1]`；单次接触，地面滑退、空中击飞 |
| 普通/反击伤害基数 | **14 / 16** | **13 / 15** |
| 本次普通命中 / 削血实测 | **107 / 9** | **99 / 9** |
| 防御/命中硬直显示 | **18 / 至落地→19**，按道具早晚段区分 | **18 / 19**；空中击飞另示 |
| HitStop：命中/格挡 | 0/13、0/11 | 0/13、0/11 |
| ADV 能量 | 发动 +78；命中或防住再 +109；受方 +15 | 同左 |
| SND | 10,20 于 t0；12,2 于 t18 | 10,40 于 t0；12,3 于 t17 |
| 结束表现 | 沿用 1020 自身完整时间线 | 接触/相杀后播放原 Action 1075，21 tick；自然出界不补播 |
| 占用/取消 | 不增加 `!NumProj`；入边复用原 var(1) 窗口，不新增出边 | 保留 `!NumProj`，包括弱波占用；入边复用同模式原许可 |
| 动作预输入 | 显式 **11** | 显式 **11** |

伤害基数通过固定源的强分支表达式独立解析；强/弱 HitDef 的其余字段逐项比较后才复用共同合同。1010 的根位移、两招 AIR 时长、发射时刻、速度、Helper 身份与声音均独立取证。1060 没有复制 1050 的首帧近身补偿框，也没有把 MUGEN `projpriority=10` 直接当作另一套公共优先级数值。

对比修改前的四份本地正式 fighter/binding：原有 **44 + 42** 个动作、全部原指令和已有绑定保持一致；来源动作只增加平行的强波取消目的地。1000、1050、1070 的既有参数与行为保留。现有输入容错继续作为玩家配置策略，未冒充原版 CMD 的额外窗口。

## 原版动态对照

隔离复制固定的 Stage33 取证引擎及同指纹原角色文件。原引擎 SHA-256 为 `e90a5f60…`；仅扩展两处只读日志：纳入强 Helper ID 1010，记录根角色 power。完整补丁为 [strong_helper_trace.patch](../tools/R18A/strong_helper_trace.patch)，审计二进制及逐场 trace 哈希见 [原版结果](r18a/reference-summary.json)。构建复用本机缓存，`GOPROXY=off`，未改战斗规则或原角色脚本。

**8/8**：两模式 × 两席 × 命中/防御。实际 236+C 到达 1010/1060，强 Helper ID、有效时长 58/57、发射 t19/t17、速度 5/7、前冲约 21.66905/0、107/99 伤害、9 削血和 78/109/15 回气均通过。原版距离为 120，NewKOF 托管默认开局为 140；这里比较状态及参数，不宣称两场几何接触帧或画面逐像素一致。

**ADV/EX 与角色模式分开验证。** 默认使用原版调色板 4；模式 2 使用调色板 10，经真实 Grant 开场进入 var(10)=2，同时保持 ADV。早期调色板 7 同样能进入模式 2，但选择 EX，原版 var(9)=1 每 tick 清空 power。这是独立系统条件，未据此给正式模式 2 添加 EX 清气或第三角色分支。

## 公共机制、编辑器和验证结果

复用现有反射、归属、耐久、普通攻击消波、相杀优先级、不可反射/不可相杀、受身、万能追加和强制倒地接口。新增公共回归固定了同帧相杀先于角色接触、双席镜像、反射后定义归属与已消耗耐久，以及快照复放。现有专项继续覆盖冻结、独立配置和多实体相杀。新正式招式的 `interaction` 仍省略，万能追加和强制倒地仍缺省 false；没有明确设计的正式等级、倍率、耐久不配置。

`powerGainOnStart` 通过正式加载器及 `FighterAuthoringView.Resource` 暴露，缺省 0，仅在真正动作入口授予一次。1075 通过 binding 中可选 `projectileEnd_<TypeId>` 和逐提交帧表现观察接线；相杀锚点提供两实体 ID，未改变权威快照或旧事件文本。所有帧数及硬直继续由 `MoveFrameData` 计算，未在 UI 中加入招式表。

| 最终执行 | 通过 | 失败 | 跳过 |
| --- | ---: | ---: | ---: |
| BattleCore Release 全量 | **3778** | 0 | 0 |
| MugenImporter（设置真实 `NEWKOF_TERRY_AUDIT`） | 143 | 0 | 0 |
| R18-A 源导入专项 | 6 | 0 | 0 |
| Stage31 / Stage32 验证器 | 8 / 13 | 0 | 0 |
| R17 工具 / 预输入迁移 | 15 / 3 | 0 | 0 |
| 原版 IKEMEN 双席强波 | 8 | 0 | 0 |
| 同指纹 Windows Vulkan 战斗样本 | 12 | 0 | 0 |
| 同指纹 Vulkan 双席出招表 | 2 | 0 | 0 |

核心新增 36 项：32 个强弱波/双席/取消/占用/空挥/版边/冻结/快照及配置样本，4 个公共道具样本。原版动态与 NewKOF 实机通过数分别列出。出招表强波行实际自动显示默认 19/1/38/11/18/至落地→19，模式 2 为 17/1/39/11/18/19，文字尺寸与边界已检查。88 个动作完成 8842 个有效状态链采样、16126 个真实模拟 tick 的帧数审计。Godot ExportRelease 构建 0 错误、0 警告，最终导出进程退出码 0。

详细汇总、环境、日志 SHA 及未测项见 [验证清单](r18a/validation-summary.json)；[Vulkan 战斗](r18a/native-summary.json)、[出招表](r18a/menu-summary.json)、[包指纹](r18a/package-fingerprint.json)。本机完整日志、TRX、参数、截图和原版 trace 位于 `build/r18a/`。导出时保留了旧导入缓存的 UID duplicate 警告，没有清理其他任务资源来隐藏警告。

## 首次失败和未测边界

保留的首次失败包括：8 个把防御硬直事件值误当削血的测试、2 个在强制版边夹具入口被自动转向的样本、1 个旧出招表固定 18 条缓冲动作的断言，以及 1 个把可选 null 取消表当数组的 Python 夹具。分别修正验证器或随新增招式更新断言后重跑。导入器首次 41 项环境跳过没有计作通过，配置原包路径后 143 项全部执行。

旧原版日志遗漏强 Helper，以及误把墙钟停顿当动作时长的 8 个失败样本、EX 配置造成的 4 个能量对照失败均保留。只读日志补齐、按 StateTime 取有效时长并选择真实 ADV 配置后，最终 8 场通过。开发期间的编译错误未算入测试通过数。

历史全量 E5 生成器 dry run 仍提出 50 处与本轮无关的重写；未执行其 write。新增明确的 `--r18-a-only` 入口，只导入已核实强波，单独重复生成指纹稳定，避免覆盖正式基线的其他招式。

未测试人工对战手感、真实音频设备试听及逐像素原版渲染对照；SND 原样本身份、实际播放调用和绑定贴图已验证。R17 性能门槛、冷启动 FPS 未重验，不因本轮固定逻辑步长验收而升级。此候选不覆盖正式包。

## 复跑与候选位置

已有同版本地素材及正式基线配置时：

```powershell
python tools/MvpEValidation/apply_e5_player_controls.py --r18-a-only --write
python tools/R18A/build_strong_waves.py --report build/r18a-new/source-audit.json
dotnet test tests/BattleCore.Tests/BattleCore.Tests.csproj -c Release
$env:PYTHONPATH = 'tools/MugenImporter'
$env:NEWKOF_TERRY_AUDIT = (Get-Location).Path
python -m unittest discover -s tools/MugenImporter/tests -v
python -m unittest discover -s tools/R18A -v
python tools/R18A/native_acceptance.py --package-dir build/windows-r18a-candidate --output build/r18a-new/native
python tools/R18A/native_acceptance.py --package-dir build/windows-r18a-candidate --output build/r18a-new/menu --menu-only
```

原版验证需要本地固定取证引擎副本，应用上述只读补丁并构建，再运行 `tools/R18A/reference_probe.py --engine <隔离引擎目录> --output <新结果目录>`；不要将原版 ZIP、引擎或生成角色素材加入 Git。

候选目录：`build/windows-r18a-candidate/`。启动其中 `NewKOF.exe`；包内包含正式名册、两模式新配置、图集及引用的音效，不依赖研究引擎目录。

独立压缩包：`build/NewKOF-R18-A-candidate-20261217.zip`（226300773 字节）。SHA-256 为 `49fbdf908f34a74e8dd9c0883f7b5a334fa9ccace2ec716449aa0cd723c6d8bd`；CRC 全量检查通过，归档内四个主文件与已测包一致，见 [归档校验](r18a/candidate-archive.json)。
