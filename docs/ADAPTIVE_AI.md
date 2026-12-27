# 本地 AI 挑战与离线训练

本轮从 `a296c9d` 继续。普通启动保持原来的标题页、输入和对战流程。仅使用 `--nkai` 系列启动参数进入本地挑战。游戏不引用离线训练程序，实验训练默认关闭。正式角色、BattleCore、联机代码及正式包均未改动。

- [M6 跟进决策与防守僵局](ADAPTIVE_FOLLOW.md) 比较延迟观察下的后续输入、实发数量与超时。冻结 M4 和 TIM5 保留为单独对照。
- [M4 续轮实测和主线接入检查](ADAPTIVE_TIMING.md) 对照 M1 至 M4 与 TIM5 的地面空挥、对空、指令和超时。TIM5 只能手动加载与评估。
- [M4 等预算对照](ADAPTIVE_M4.md) 记录近身决策、误按、对空、低防和超时。SPC4 仅供手动挑战与评估，M1 活动权重与节拍保持不变。
- [M3 实测与复现](ADAPTIVE_M3.md) 包含长短按、攻击序列、多个训练种子、独立对手与门禁结果。
- [M2 实测与复现](ADAPTIVE_M2.md) 记录训练对比、独立替换评估、模型互打和 Godot 实拍。
- [M1 历史报告](ADAPTIVE_EXPERIMENT.md) 对应 `f1fb980` 的双头基线。
- [模型协议](ADAPTIVE_NKAI.md) 说明如何交换、验证、解析和拒绝模型。

## 准备 D 盘工作区

在 Windows PowerShell 中执行。以下命令假定已有本分支的 D 盘工作树、.NET 8 目标框架、Godot 4.7.2 Mono、原工程本机合法安装的正式角色贴图和动画资源。纯训练可使用提交的正式规则，缺少本机 manifest 时沿用游戏的空中受身后备时长。复现实验应让双方机器使用相同的资源、规则和 .NET 版本。

```powershell
Set-Location D:\KOF-M\src
$base = 'D:\KOF-M'
$env:TMP = $env:TEMP = "$base\tmp"
$env:DOTNET_CLI_HOME = "$base\dotnet"
$env:NUGET_PACKAGES = "$base\packages"
$env:NUGET_HTTP_CACHE_PATH = "$base\http"
$env:APPDATA = "$base\appdata"
$env:LOCALAPPDATA = "$base\local"
$env:PIP_CACHE_DIR = "$base\pip"
$env:PYTHONPYCACHEPREFIX = "$base\pycache"
$env:PYTHONDONTWRITEBYTECODE = '1'
New-Item -ItemType Directory -Force $env:TEMP,"$base\logs" | Out-Null
$gd = "$HOME\Desktop\Godot_v4.7.2-stable_mono_win64\Godot_v4.7.2-stable_mono_win64_console.exe"
$lab = 'tools/AdaptiveLab/bin/Release/net8.0/AdaptiveLab.dll'
dotnet build tools/AdaptiveLab -c Release
dotnet build NewKOF.sln
& $gd --headless --path . --import --log-file "$base\logs\import.log"
& $gd --path . --log-file "$base\logs\play.log" -- --nkai
```

## 玩家录制和镜面对战

1. 在选择页选角色形态。P1 和 P2 可选玩家或本机 `.nkai`，P2 还可选既有规则 AI。双方都选模型即可观看自动比赛。战后按再战累计本组胜率，重选时重新读包。
2. 录制默认关闭。先得到对应玩家明确允许，再在“模仿学习”选择这一个玩家席。也可在本人明确选择录制后运行下方第一条命令。禁止选择模型席或规则 AI 席录制。F7 暂停和恢复已授权的录制，HUD 显示状态。返回主菜单或重选后授权失效。
3. 每场有独立随机 ID，同一场的多个回合共用文件。每条记录有逻辑帧、观察、该席绝对按键和分段标记。文件头有角色、形态、席位、对手角色、对战状态版本和观察/动作协议指纹。停录期间不写帧，恢复时清除前一按键。只有已关闭的记录可用于训练。
4. 完成至少 3 场兼容对战，建议多种对手和场景。用独立实验目录输出模型，避免覆盖早期文件。再次对战时可将 `clone.nkai` 作为同形态对手。挑战开始时加载并固定权重，局内没有梯度计算、文件轮询或自动下载。

```powershell
& $gd --path . -- --nkai-p2=rule --nkai-record=p1
$mine = 'D:\KOF-M\personal'
dotnet $lab sequence --lab $mine --records D:\KOF-M\lab\records --epochs 18
& $gd --path . -- "--nkai-p2=$mine\clone.nkai"
```

`sequence --records` 仅输出 v3 克隆。玩家日志不含权威终局奖励，因此这一路径不会生成强化候选。要复现 M2 的 v2 玩家训练和在线课程，请另开实验目录，使用以下命令。

```powershell
$mine = 'D:\KOF-M\personal-v2'
dotnet $lab imitate --lab $mine --records D:\KOF-M\lab\records --epochs 8
dotnet $lab curriculum --lab $mine --from clone.nkai --history clone.nkai --algorithm clip --batches 18 --batch-size 20
& $gd --path . -- "--nkai-p1=$mine\clone.nkai" "--nkai-p2=$mine\clip-18x20.nkai"
```

`--nkai-record-dir=D:\...` 可单独指定记录目录。训练器的相对文件名按 `--lab` 解析，缺省为 `D:\KOF-M\lab`。模型与样本目录分离。下列命令分别显式导出和清空该目录内各形态的玩家记录。清空前请确认目录，退出录制。清空不删除模型、导出副本、其他目录或已交换文件。自定义导出请使用新的本地文件名。

```powershell
dotnet $lab export --records records --out private-recordings.zip
dotnet $lab clear --records records --confirm DELETE-RECORDINGS
```

**只交换自己选定的 `.nkai`。** `.nklog`、ZIP、回放和日志保留在本地。训练器和游戏没有上传路径。脚本样本存入 `synthetic`，默认不会与玩家记录混合。

## M2 和 M3 时序策略

训练、评估和 Godot 共用 `TemporalController`。角色文件仅决定指令能否生效，模型只能输出方向、单键、组合键或有限的按键序列。用游戏 AI 难度设置切换，验收也可在 `--` 后追加 `--ui-ai=0` 到 `--ui-ai=3`。同一席的一次 Prepare 只消费一次确定性随机数序列，重试返回同一份输入。

| 难度 | 观察延迟 | 反应下限 | 决策间隔 | 失误率 |
|---|---:|---:|---:|---:|
| Easy | 4 | 18 | 8 | 22% |
| Normal | 3 | 12 | 6 | 13% |
| Hard | 2 | 7 | 4 | 6.5% |
| Expert | 1 | 4 | 2 | 2.5% |

1. 感知队列先等观察延迟，再等反应延迟。首次获得对手信息之前保持空输入。用当前自身位置和历史对手位置重算距离，敌方动作、飞行物和血气走同一延迟。自身可见状态和按键历史即时更新。
2. 在原有四帧速度特征上，额外保留 6 和 12 帧前的距离、双方受压与出招、敌方跳跃、飞行物及自身部分输入，共 90 维。不读取敌方键位、待执行命令或未来帧。每回合重建记忆。
3. 决策节拍抖动为正负一帧。按难度给距离增加至多 14、8、4、1 个单位的误差。失误时短暂停顿或左右走位。按键序列执行完才能开始下一个决策。普通攻击 v2 按住两帧，v3 学习按住 1、2 或 5 帧，至少释放一帧。连段可能打空、被防住、被打断或搓出其他招式。M3 恢复 v1 的原四帧观察队列和逐帧采样，只有复现 M2 及迁移门禁时额外测试重定时的 v1。
4. 玩家模仿先按整场切分。仅在训练场次统计新增按键间隔和敌方可见起招到首次新增按键的时间。节拍取 3–48 帧有效间隔中位数并限至 24 帧。反应估计扣除 Normal 的观察延迟，保留 4–30 帧样本，取中位数，实战不低于当前档位下限。样本不足时回落为 Normal 参数。它是操作节奏的估计，无法确认操作动机。停录、换局和断帧重建上下文。236/214/623 拆分和合并只用于同段标签，特征截止于首个按键。

5. v3 另保留最近两次己方攻击上升沿的组合、距今时间和实际已按住时长，最多回看 48 帧。额外的距离和速度特征只来自延迟后的视野。对真人片段只在标签提取时读取后续按键，按 1 帧、2–3 帧、4 帧以上分档。完整衔接需匹配按下、间隔和释放，无法匹配时保留单次按键。

复现 M2 请按[历史实验说明](ADAPTIVE_M2.md)运行。下方为保留的 M1 研究接口，旧版包限于固定规则，原始教师和训练请用 M1 提交复现。

M3 的 `gate` 要求已有 `active.nkai`，并指定 `--series 1 --seconds 30`。v3 默认仅评估、归档，不激活。迁移旧版还要同时超过原时钟与重定时对照。在另一个独立目录中显式加 `--check-only 0` 才允许通过门禁后替换并备份。M3 复验脚本使用只检查模式。

M4 的 `spacing`、`audit` 和 `diagnose` 默认工作目录为 `D:\KOF-M4\lab`。建议使用复现脚本指定独立新目录。v4 继续使用相同门槛，只能评估和手动加载挑战，不能作为 `gate` 或 `rollback` 的激活目标。

续轮的 `timing` 和 `trial` 同样使用 D 盘。前者只接受脚本生成的对局，需提供 M1 的本地活动副本。后者在独立种子上进行双席测试。v5 沿用 v4 的激活限制。使用 [CompareTiming.ps1](../tools/AdaptiveLab/CompareTiming.ps1) 可以隔离实验输出与原活动目录。

M6 的 `follow` 只从本地合成实战采样，`pressure` 负责换席独立评测，两个命令都不接受录像目录。使用 [CompareFollow.ps1](../tools/AdaptiveLab/CompareFollow.ps1) 可复现两组训练、历史包对照、旧门禁及回放。v6 只能手动挑战和评估。

## M1 研究接口

从项目根目录运行，`--lab` 为新的 D 盘目录。原始日志或重定向输出也应放在 D 盘。`generate` 用固定 ID 和独占新建保护现有数据，重复整组实验时换一个目录。

```powershell
$run = @('--lab','D:\KOF-M\repeat-A','--series','0','--seconds','15','--workers','4')
dotnet $lab generate @run --games 30
dotnet $lab clone @run --records synthetic --epochs 8 --attack-weight 1
dotnet $lab rl @run --opponent mixed --batches 6 --batch-size 12
dotnet $lab gate @run --candidate clone.nkai
dotnet $lab gate @run --candidate candidate.nkai
dotnet $lab eval @run --pairs 6
dotnet $lab league @run --a clone.nkai --b candidate.nkai --pairs 8 --replay league.nkreplay
dotnet $lab replay @run --file league.nkreplay
```

第二组用新目录、`--series 1 --seconds 30`、`--attack-weight 6`，其他设置相同。对照实验只重跑 `clone`，在另一个新目录使用第二组的 `--records D:\KOF-M\repeat-B\synthetic` 与 `--attack-weight 1`。`league` 接受两个同形态模型路径或 `rule`，轮换两席，JSON 输出双方胜率以及 A 的伤害、承伤、风格和招式频率。可选回放只保存首场的实际双席输入、种子、版本、角色、限时与结局校验数据。`replay` 不加载模型，重新执行真实输入并核对最终血量、胜者和终局。普通玩家的单席模仿样本不具备完整对局回放信息。

### 训练和替换

- 克隆将整场记录分组，排序后按固定种子打乱。验证与测试各取至少 1 场、通常为 20%，其余训练。不同回合、暂停片段、相邻帧不会跨组。只用验证集挑选轮次，指标为整帧准确率加 0.25 倍攻击帧准确率。测试集只在选完后计分。模型以 60 Hz 学习每帧方向和按键组合，连续相同按键形成按住，释放再按产生边沿。4 帧前观察与当前标签对齐，段首不足 4 帧、互斥方向与挑衅键不作训练标签。
- 模型有 32 个 tanh 隐藏单元，方向与按钮分别做分类，推理按分布采样。两头独立会丢失方向和按钮的部分相关性。`--attack-weight` 只提高含攻击键样本在行为克隆损失中的权重。`initial.nkai` 是固定初始化，`clone.nkai` 为选出的克隆，`candidate.nkai` 为强化候选。
- `rl` 以 `--from` 的冻结快照开局。`--opponent rule|history|self|mixed` 分别对既有 AI、`--history` 固定历史包、自身批次快照或三者轮换。采用离散双头 REINFORCE 与 Adam。在相同首批样本上试算整局回报和从该步起的剩余回报，再用单独的调参对战选一种，平分选后者。以同批其他局平均回报为基线，不折扣终局胜负，每批全部打完才更新一次。可以让玩家克隆作为起点或对手。
- `gate` 使用独立固定对手与种子进行 10 对换席试验。胜记 1 分，平 0.5 分。平均分至少高 0.05 且总净伤害不下降才更新 `active.nkai`。首次用 `initial.nkai` 作比较基准，两者均未通过时不创建活动包。旧版留在 `previous.nkai`，参与评估的版本按校验值存入 `versions`。`dotnet $lab rollback --lab D:\KOF-M\repeat-B` 在候选通过评估并备份前版后可回退。需要更早的模型可从历史目录选择挑战或重新评估。游戏按玩家选择加载模型，发布和回退只作用于本地文件。对同一实验目录应顺序运行发布与回退。
- 设定 `--series S` 后，以下种子编号统一加 `200000 × S`。脚本数据自 1000 起，强化训练从 10000 起每批间隔 100，调参从 70000 起，替换从 80000 起，最终评估分别从 90000 和 91000 起，自动对战从 120000 起。固定模型、种子、顺序、平台和运行时可复跑。不同浮点后端不保证同一采样序列，可保存实际输入作为回放依据。

## 环境与角色接入

`core/Adaptive` 单向引用 `core/BattleCore`。`TrainingArena.Load(root, p1, p2)` 从公开名册解析角色、正式规则和受身时长。`new TrainingArena(roster, seconds, stage)` 每个工作线程独立创建实例。`Reset(uint seed)` 重置全局计时与短历史，`Step(p1, p2)` 只接受绝对屏幕方向的合法 `InputBits`，推进真实 `BattleSimulation.Step` 一帧，返回 P1 奖励，P2 取反。`Done`、`Winner`、`Events`、`Inputs` 和 `Replay()` 供宿主判定、统计和重跑。`Winner = -1` 必须结合 `Done` 区分进行中与平局。无画面以单回合为样本，省略 KO 后的演出和跨回合气量继承。

`Vision.Read` 输出 66 维可见量，按席位镜像，不随换边改变坐标约定。它包含双方位置、距离、面向、血气、可见姿态与当前动作、动作已过帧、投射物、计时、4 帧位移及自身上一帧按键。实战的 `TemporalMemory` 分别处理即时自身和延迟对手。没有命令缓存、未来输入、对手按键、判定框、剩余硬直、随机种子或私有状态。启动等待帧数取决于难度和玩家反应估计。`Vision.Legal` 的 144 个组合来自 9 个方向和 16 种按键掩码，能按键不保证招式能发动。输入缓冲、识别、取消、伤害、KO 和超时均由正式内核裁决。

终局奖励为胜负 ±1，超时胜负 ±0.95，平局为 0。另加双方实扣血比例差的 0.25 倍。近战出现有效攻击阶段但既未命中也未被格挡，每次扣 0.001，每席最多 20 次。不累计每帧生存分、出招分或命中事件次数，避免投技与多段重复计伤。该限制无法排除所有模拟漏洞，需持续复查高分对局。

新增角色时在正式 `data/roster.json` 注册独立 `fighterId`、`mode`、规则路径、视觉资源并设为可选。先通过正式指令与恢复验收。用 `--fighter 新ID` 及独立 `--lab` 运行同一套生成、训练、评估命令，在游戏中指定 `--nkai-fighter=新ID`。测试一种新形态也需对应的模型。没有按角色分发的策略引擎。新增物理按键或观测量时应同步更新 `Vision.Schema`、`PolicyActions.Schema`、协议、测试和模型。旧权重不能直接更换标签冒充兼容。

## Python 与测试

`nk_gym.py` 按 [Gymnasium 自定义环境接口](https://gymnasium.farama.org/introduction/create_custom_env/) 封装子进程，训练器通过本地标准输入输出与真实模拟器相连。每个 `BattleEnv` 独占一个进程，可交给向量化采样器。`reset(seed=...)` 返回观察和信息，`step(action)` 返回观察、奖励、终止、截断和信息。超时属于正式终局。动作索引查 `env.action_bits` 取得镜像按键，前 `env.delay` 帧观察为空（Normal 为 15 帧），`info["ready"]` 为假时输入固定中立。模型分发不涉及 Python 对象。

```powershell
python -B -m pip install --target D:\KOF-M\py gymnasium==1.1.1
$env:PYTHONPATH = 'D:\KOF-M\py'
python -B tools/AdaptiveLab/nk_gym.py
python -B tools/AdaptiveLab/test_lab.py -v
dotnet test tests/BattleCore.Tests -c Release --filter "FullyQualifiedName~Adaptive"
& .\tests\AdaptiveGodot\Smoke.ps1 -Godot $gd -PlayerOpponent D:\KOF-M\m2\clone.nkai -SecondModel D:\KOF-M\m2\candidate.nkai
```

```python
from nk_gym import BattleEnv  # 在 tools/AdaptiveLab 下运行
with BattleEnv(seat=1) as env:
    observation, info = env.reset(seed=417)
    observation, reward, terminated, truncated, info = env.step(env.action_bits.index(0))
```
