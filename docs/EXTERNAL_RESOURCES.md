# NewKOF 外置资源包

普通版启动时读取外置 BGM、角色和 2D 地图。已安装包只影响本次进程。正式角色和地图继续留在游戏内，外置条目使用自己的 ID。比赛使用单独构建并经主办方校验的赛事包。

## 玩家安装

1. 在主菜单按左或右，打开「资源包」。这里显示本机目录、启用数量、拒绝原因和 SHA-256。用方向键翻页，确认或返回键关闭。
2. 退出游戏，把每个包解压成独立的子目录，例如 `mods/signal-demo/pack.json`。没有 `mods` 时可手动创建。避免多套一层目录。
3. 重新启动。新增角色排在原有角色后面，选人时有 MOD 标记。地图出现在对应模式的选图列表。要移除某包，退出后把整个包移出扫描目录。

| 位置 | 扫描目录 |
| --- | --- |
| Windows 用户目录 | `%APPDATA%\Godot\app_userdata\NewKOF\mods\` |
| Linux 用户目录 | `$XDG_DATA_HOME/godot/app_userdata/NewKOF/mods/`，未设置时通常在 `~/.local/share/` 下 |
| 通过可执行文件启动的导出版 | 还会扫描程序旁的 `mods/` |
| Godot 编辑器或工程启动 | 只扫描 `user://mods/`，实际绝对路径见游戏内资源页 |

两个位置适用相同规则。同一包放两份时双方都会被拒绝。请只安装来源可信、拥有使用权限的数据。不要运行随包附带的程序。主程序、PCK、运行库和原存档都不需要替换。

遇到 `Missing or linked directory` 时，检查安装路径的各级目录。运行时会拒绝符号链接、目录联接和 Windows 重解析点，包括上级目录和盘符根目录。实测 Wine 的 `Z:\` 映射被标记为重解析点，程序放在这里时请把资源包解压到游戏显示的用户目录。Wine 的普通 `C:\Games\NewKOF\mods\` 目录也通过了加载测试。

临时恢复原版可运行 `NewKOF.exe -- --no-mods`。命令中的第一个 `--` 用来分隔 Godot 参数和游戏参数。无包时原有名册、选图及统一战斗曲保持不变。输入设置沿用原有迁移逻辑，音量、按键和存档不需要为资源包另行转换。调试时显式指定旧的 `--ui-roster=...` 也会关闭外置包。

## 五分钟做一个包

在仓库根目录用 Python 3.11 或更新版本运行 [制作工具](../tools/external_resources.py)。只有制作者需要 Python。以下 PowerShell 命令会在当前用户目录生成一个新包。

```powershell
$Mods = Join-Path $env:APPDATA 'Godot\app_userdata\NewKOF\mods'
python tools/external_resources.py example "$Mods\signal-demo"
```

启动普通版后，在训练选人界面从第一个位置向左选到「信标」，选择 Signal Lab。示例使用合成战斗数据、两帧原创几何图集、带动画图层的地图和静音 WAV。按轻拳可检查出拳动作和采样触发，暂停菜单中可查看出招表。示例音轨有意保持静音。

**只换音乐**时，先把占用同一槽位的示例包移出扫描目录。下例会复制一首自己的曲目，不会改动音频原文件。

```powershell
python tools/external_resources.py music "$Mods\my-battle" battle "D:\MyAudio\track.wav"
python tools/external_resources.py music "$Mods\my-stage" stage:wing-twin-dragon-tower "D:\MyAudio\stage.mp3"
```

**做一个战斗数值变体**时，从 [正式名册](../data/roster.json) 挑选可见的 `fighterId`，指定新 ID 和显示名。工具仅复制战斗 JSON。图片、动作和声音继续使用所选内置角色的表现。

```powershell
python tools/external_resources.py variant "$Mods\practice-lab" TerryStrongRisingTackle PracticeLab "练习改版"
```

**每次修改完成后**更新包内版本并重算资源哈希。例如编辑 `practice-lab/fighter.json` 后执行以下命令。

```powershell
python tools/external_resources.py seal "$Mods\practice-lab"
```

`seal` 原子替换 `pack.json` 中的文件清单，不能代替游戏校验。请勿对来源不明的下载包直接重新封装来消除哈希错误。实际验证可从游戏目录运行以下命令。

```powershell
$Check = Start-Process .\NewKOF.exe -ArgumentList '--headless','--','--check-packs' -Wait -PassThru
$Check.ExitCode
```

工程版也可运行 `godot --headless --path . -- --check-packs`。至少加载一个包且全部通过时返回 0，有拒绝或没有可用包时返回 1。普通启动会隔离坏包并继续游戏。详细原因见资源页及 `user://logs/godot.log` 中的 `[Resources]` 行。

## 清单版本 1

每个包的根文件固定为 UTF-8 编码的 `pack.json`。以下为可交给 `seal` 的最小音乐包草稿。同目录放入自己的 `track.wav`，封装后 `files` 会包含其实际 SHA-256。

```json
{
  "schemaVersion": 1,
  "id": "my-menu",
  "version": "1.0.0",
  "bgm": { "menu": "track.wav" },
  "files": {}
}
```

| 字段 | 要求 |
| --- | --- |
| `schemaVersion` | 整数 1，独立于角色、表现和绑定各自的版本 |
| `id`、`version` | 包 ID 唯一。版本为不带前导零的十进制 `主.次.修订`，例如 `1.2.0`。多个版本不能共存 |
| `characters` | 可选，最多 16 个角色对象 |
| `stages` | 可选，最多 32 个地图 JSON 的相对路径 |
| `bgm` | 可选，从槽位到包内曲目路径的映射 |
| `files` | 除根清单外每个文件的相对路径映射到 64 位十六进制 SHA-256。必须非空并与引用的文件集合完全一致 |

所有引用从**包根目录**开始，大小写完全匹配，用正斜线。即使引用出现在子目录的地图或绑定中也遵循此规则。不能使用绝对路径、盘符、反斜线、`..`、符号链接、目录联接、`res://`、`user://`、其他包的路径或网络地址。日志里的 `pack://` 只用于内部查找，不能写进清单。运行时只从已检查的目录索引取得文件，校验后从同一份字节解析或解码。进入对战后不再读取包内文件。

- 包、角色、表现和地图 ID 最长 80 个字符，以 ASCII 字母或数字开头，后续可用字母、数字、下划线和连字符。文件和文件夹名还可使用单个点，单段最长 96 个字符，总相对路径最长 180 个字符。禁止 Windows 保留设备名。
- 每个扫描根最多 64 个包目录。每包最多 6 层子目录、512 个有效载荷文件，连同目录和清单共最多 576 项。单包上限 192 MiB，清单 256 KiB，其他 JSON 合计 16 MiB。所有候选包累计限制 512 MiB 文件读取、96 × 1024² 个解码像素，失败的尝试也计入预算。
- 只接受小写扩展名 `.json`、`.png`、`.wav`、`.mp3`。PNG 单边最多 8192 像素，单图最多 16 × 1024² 像素、32 MiB。不加载脚本、DLL、压缩包、PCK、Godot 场景、外部着色器或模型。README、原始工程和附加文件请留在包目录外。
- 重复 JSON 键、大小写歧义、未声明、未引用、缺失、哈希不匹配及不支持的数据会使该包整体失败。正式和隐藏条目的 ID、表现 ID、角色显示名与模式组合、地图 ID 和显示名均受保护。不同有效候选包声明相同标识或同一个音乐槽时，拒绝冲突各方。目录顺序和版本号不会决定胜负。

### 音乐与音效

`menu` 为标题与主菜单循环曲，`select` 在选人时只播一次，`battle` 为通用战斗循环曲，`stage:<内置地图ID>` 单独指定现有地图的音乐。地图 ID 见 [地图 JSON](../data/stages)。外置地图可在自己的文件里写 `bgm`。自带曲目或内置地图专用槽优先于 `battle`，未指定时落回原有统一战斗曲。菜单和选人各自保留原曲回退。

BGM 接受标准 MP3 或 16 位 PCM WAV，单曲最多 64 MiB、20 分钟。WAV 支持 8–96 kHz、单声道或双声道。招式和特效采样只接受该类 WAV，最多 8 MiB、30 秒。多槽共用同一文件时，选人单次播放与循环音乐互相独立。

### 角色

下面两个对象分别展示在 `characters` 数组中的独立角色与复用内置表现的变体。完整可跑的目录结构由 `example` 生成。

```json
[
  {
    "fighterId": "SignalPilot",
    "displayName": "PILOT",
    "displayNameZh": "信标",
    "mode": "MOD",
    "fighterPath": "pilot/fighter.json",
    "visualId": "signal-pilot",
    "presentation": "pilot/presentation.json",
    "portrait": "pilot/portrait.png",
    "fullBody": "pilot/body.png",
    "spriteDirectory": "pilot"
  },
  {
    "fighterId": "PracticeLab",
    "displayName": "练习改版",
    "fighterPath": "practice/fighter.json",
    "useVisualsFrom": "TerryStrongRisingTackle"
  }
]
```

- `fighterPath` 由正式 `FighterDataLoader` 按现有战斗 schema 1/2 加载。新建时推荐 v2。内部 `fighterId` 必须一致。最多 512 个招式和 512 条指令。支持可选的 `displayNameZh`、`subtitle`、`subtitleZh`、`mode`。编辑字段见 [角色编辑器接口](CHARACTER_AUTHORING.md)。
- `useVisualsFrom` 只能引用名册中可选的内置角色。不能与自定义图片、表现、图集并用。沿用原有招式 ID 及其飞行道具类型，新招式或新道具请制作独立表现。正式图集缺失的开发副本沿用原有几何回退。
- 独立角色使用表现 schema 1，`fighterId` 和 `visualId` 与声明一致。提供头像、立绘和表现 JSON。不填 `spriteDirectory` 时只使用表现文件里的几何动画。
- 填写 `spriteDirectory` 时该目录包含转换后的 `manifest.json`、`binding.json` 和按页编号的 `atlas-000.png` 等图集。清单使用现有 `localcoord`、`sprites`、`actions` 格式。绑定使用现有 schema 1/2，含 `idle` 和每招 `Startup`、`Active`、`Recovery` 的映射。道具需要 `projectile_<projectileTypeId>`。图集区域、动作编号、帧索引、时序及依赖必须有效。把 `moveSounds` 和 `effects` 中的 `sound` 改为包根相对路径，如 `audio/sample.wav`。
- 这里只接入已经转换且符合 NewKOF 数据约束的角色。不能直接放入 MUGEN 的 ZIP、DEF、CNS、AIR、SFF 或 SND。研究用程序、控制器和对象计划也不属于资源包格式。能加载并不代表角色平衡性、全部招式语义或素材授权已经过审核。

### 地图

`stages` 可以写成 `["lab/stage.json"]`。参考工具生成的该文件。地图使用现有 schema 1 的声明式 2D 图层，填写唯一 `stageId`、`displayName`、`author`、`thumbnail`、`localCoord`、`worldScale`、`zOffset`、`camera`、`player`、`playBounds` 和 `layers`。可选 `bgm` 使用包内路径。

- `category` 默认 `competitive`，可供本地双人、CPU 与组队选择。另设 `training: true` 可同时在训练中使用。`category: "training"` 只加入训练地图列表。
- 每图 1–64 个图层，`normal` 或 `parallax` 使用单个 `sprite`，`anim` 使用非空 `frames` 数组，合计最多 2048 帧。每帧填写 `sprite`、`x`、`y`、`time` 和 `flip`。时长以 60 Hz 计，取 1–36000，水平翻转为 0 或 1。
- 镜头、出生位置和边界使用内置地图的解析及战斗场地规则。画面边界由镜头范围和本地宽度计算。外置地图不接受 `stage3d`，内置 3D 地图保持原有加载流程。

### 版本核对

单包摘要是原始 `pack.json` 的 SHA-256。载荷哈希已写入清单，改动素材后必须重新封装。总摘要按包 ID 的 ordinal 顺序，将每行 `id 空格 version 空格 单包摘要 LF` 拼接，使用 UTF-8 对整体计算 SHA-256。它不包含绝对安装路径或目录名。仅调整清单排版也会改变摘要。

总摘要只覆盖启用的外置包。它方便复现本地配置，不提供作者身份或正式版本保证。本基线没有可玩的联机入口。未来加入联网时，应在进入对局前同时核对正式构建和资源包摘要，正式赛事继续禁用外置包。

## 比赛和正式打包

**日常自检**可以用 `NewKOF.exe -- --tournament`。启动策略在主菜单之前确定，跳过两个外置目录，不载入自定义配色，不使用旧的导入素材回退目录，禁止自定义名册、角色文件、研究计划、模拟输入等游戏参数，拒绝直接进入未托管的战斗场景。仅允许 `--tournament`、`--no-mods` 两个游戏参数，拒绝启动时返回 2。单靠普通版的启动开关无法证明程序来源。

**正式比赛**由主办方在隔离、干净的指定提交上构建，恢复有权使用的角色图集、清单、音效、闪光等正式资源，安装 Godot 4.7.2 .NET 与对应导出模板、.NET 8 SDK、Git 和 Python 3.11+。使用一个全新的暂存目录。

```powershell
.\tools\export_windows_candidate.ps1 -Godot 'D:\Godot\Godot_4.7.2_mono.exe' -OutputDirectory 'D:\Staging\cup-01' -Tournament
```

- 省略 `-Tournament` 仍走原来的 Windows Desktop 候选包流程。两个预设都排除开发目录和 `mods`。仓库根目录的 `mods/.gdignore` 也会阻止编辑器扫描其中的数据。
- `-Tournament` 选择 Windows Tournament 预设并设置 `NewKofTournamentBuild=true`。PCK 中的 `newkof_tournament` 特性与程序集中的 `NEWKOF_TOURNAMENT` 编译开关均能独立锁定赛事模式。正式验收要求两者同时存在。赛事预设还排除独立的 MUGEN 预览工具。
- [候选包检查](../tools/check_windows_package.py) 继续执行原有的授权资源闭合、PCK 条目、角色动画和程序集校验，额外检查正式音乐、地图、表现、语言文件、受控目录、提交状态和 Windows 运行时文件。缺私有素材的公开开发副本不能获得正式校验清单。
- 检查通过后，`package/` 是比赛程序目录。`resource-verification.json`、`tournament.json` 和导出日志留在目录外。`tournament.json` 记录来源提交、策略和整个程序目录内每个文件的 SHA-256，覆盖 EXE、PCK、游戏 DLL、.NET 运行库和配置。主办方应在独立可信渠道公布该清单的 SHA-256，并保留对应发布包。
- 比赛机使用可信来源的 [独立校验器](../tools/verify_tournament.py)，传入主办方**另行提供**的 SHA-256。不要使用待检查目录内的校验器，也不要根据参赛者提交的文件自行计算预期摘要。

```powershell
python tools/verify_tournament.py 'D:\Cup\package' 'D:\Cup\tournament.json' --sha256 $OrganizerDigest
if ($LASTEXITCODE -ne 0) { throw '比赛文件校验失败' }
Start-Process 'D:\Cup\package\NewKOF.exe' -WorkingDirectory 'D:\Cup\package'
```

校验失败或文件发生变化时应重新取得可信比赛包。校验通过后由主办方在受控环境直接启动，不添加引擎级替代包、脚本或调试参数。SHA-256 需要可信发布渠道，不能阻止有人同时替换程序、校验器和预期摘要。应用内策略在 Godot 初始化后生效，不能代替比赛机权限控制或防作弊。旧的音量、按键和对局设置仍然有效，比赛规则如局数和时间需由主办方另行统一。

## 给维护者的回归入口

下列命令在仓库根目录执行。常规 Python 测试使用合成清单、几何图形和静音，覆盖工具、冲突、缺失依赖及赛事清单的生成和独立校验。

```sh
python3 -m unittest discover -s tools -p 'test_external_resources.py'
python3 -m unittest discover -s tools -p 'test_check_windows*.py'
```

Linux 入口测试需要 Python 3.11+、Git、ffmpeg、.NET SDK 8 和 Godot 4.7.2 .NET。下面的 [临时工程测试](../tests/ExternalResources/run_smoke.py) 从 Git 跟踪的文件建立副本，不读取原音频，使用静音替代，并为每次启动建立隔离的用户目录。

```sh
python3 tests/ExternalResources/run_smoke.py "$GODOT"
python3 tests/ExternalResources/run_smoke.py "$GODOT" --release --windows
```

第二条需要对应的 Linux 与 Windows 导出模板。它运行普通和赛事 Linux 导出，检查两个 Windows PCK 及程序集的策略标记。临时 Linux 预设仅为复测生成，不产生正式发行包。若已有独立、干净的 Linux 导出，也可直接执行下列命令。

```sh
NEWKOF_GAME=/path/to/local/NewKOF.x86_64 \
NEWKOF_TOURNAMENT=/path/to/event/NewKOF.x86_64 \
python3 -m unittest discover -s tests/ExternalResources -v
```

测试从 `Boot` 进入实际游戏界面，检查资源页、旧设置、选人、选图、训练出招表、双人、CPU、组队、音效、歌曲优先级、同名冲突与赛事拒绝路径。运行示例或静音测试通过都不能作为正式发布包的验收结果。

### 首次接入的基线和验收范围

开发起点为 2026-12-31 06:30:46 UTC 记录的 `origin/main`，提交为 `2899adfc1c8d65d650cfbfb76583beedf6853039`。该版本包含 3 个可选角色、28 张地图。只安装工具生成的 `signal-demo` 后应为 4 个可选角色、29 张地图，赛事版保持 3 个和 28 张。

- 实测环境为 Linux、Godot 4.7.2 .NET 和 .NET SDK 8.0.428。Windows x64 使用导出模板交叉构建，并在 Wine 下启动。没有在原生 Windows 或真实音响设备上验收。
- 代码提交 `9919439e13ce5e4cf2c0400b384b725bdbb33eb1` 的 18 项 Linux 导出入口测试、7 项资源制作工具测试和 20 项 Windows 包检查测试通过。编辑器运行了其中 16 项入口测试，另两项需要导出程序。单独启用 PCK 特性、单独启用编译开关的两份 Linux 测试包都能自动锁定赛事模式。
- Windows 普通版和赛事版分别有 448 和 444 个 PCK 条目，均未带上故意放在工程 `mods` 目录里的测试清单。赛事版 189 个运行时文件与编译产物的 SHA-256 一致。在 Wine 下验证了四种游戏模式、用户和程序双目录、重复包隔离、地图专用 BGM 优先级、禁用外置包，以及赛事自动锁定和调试参数拒绝。
- 角色绑定、时间轴、角色数据、出招表、地图表现相关的 194 项核心回归及 28 项调色板测试通过。完整 BattleCore 套件在同一份开发材料上，改动前后均为 6026 项通过、1006 项失败、26 项跳过，失败用例名称集合一致。许多用例依赖当前副本没有的角色清单或图集。
- 复测副本把音频替换为合成静音，未恢复授权的私有角色、闪光等美术资源。赛事打包脚本和校验器均拒绝了这份不完整的发行材料，没有签发赛事清单。正式发行仍需使用授权资源重新打包、校验并在比赛平台验收。
