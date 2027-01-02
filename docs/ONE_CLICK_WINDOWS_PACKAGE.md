# WingPH Windows 一键候选打包

GitHub 仓库的 Actions → **一键打包 WingPH Windows 候选版** → Run workflow，分支选择 `main`，输入 `source` 可选：

- `main`：工作流对应的最新主分支提交；
- `Q430`：`integration/q430-unified-acceptance` Q430 联合候选已并入 main，此选项用于复验该候选分支，仍不等于完整六角色正式名册或联机版。

Windows x64 runner 安装 Godot 4.7.2 .NET、对应导出模板与 .NET 8 SDK，从代码仓库独立取已转换角色素材分支 `assets/converted-runtime-v1`，仅允许明确角色目录的 atlas、manifest、头像和招式 WAV、三张授权闪光纹理，不覆盖已有源码，不获取原始素材包。独立校验 62 个六角色转换后的银行、图集、名册及 SHA-256，一并复制至导出程序旁的 `wingph-imports/`，不写入 PCK。
地图沿用被源码跟踪的正式地图版本、内置 BGM 原样保留。现有普通版仍然使用正式资源 PCK，并允许程序同目录 `mods/` 安装外置角色、2D 地图、BGM（每包独立目录且包含 `pack.json`）。素材分支是开发期独立归档，不是直接可安装的 MOD；将全部正式内置角色/地图迁至运行时外置目录需要另行调整资源加载结构。参见 [外置资源协议](EXTERNAL_RESOURCES.md)。

成功后下载 Artifacts → `WingPH-Windows-candidate-<源码提交>`，完整解压，双击 `NewKOF.exe`；不要只复制 EXE，保留同目录 `wingph-imports/`。主菜单「导入对战」可选择六位导入角色；普通选人及官方联网范围未改变。验证报告记录实际源码及素材提交、PCK 条目校验、内置音乐和资源数量、文件哈希。若严格正式资源校验因未获授权的私有资源（例如超杀闪光）失败，报告明确标记，不视为正式发行；严格赛事验证原样保留。候选包未替代正式版本。

此工作流只在手动运行或打包代码首次/后续变更时执行；不自动建 Release、不更改 main 的游戏代码、不上传私有源包、不读取用户目录、不使用任何额外密钥。测试/日志产物 7 天，游戏产物 14 天。构建、完整性验证、真实 Windows EXE 六角色菜单冒烟或无模组隔离验证失败时只留下诊断，不上传不完整的候选包。

外置素材不应放入 PCK；工作流验证 PCK 中不存在 mods、开发测试目录或外置 pack.json。
