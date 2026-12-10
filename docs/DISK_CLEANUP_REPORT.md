# NewKOF 磁盘空间清理报告

日期：2026-12-10
范围：`C:\Users\32360\Desktop\NewKOF` 及此前 NewKOF 开发产生的独立测试副本、Git bundle、导出包与临时产物。
原则：只清理已确认无引用、可重新生成或完全重复的副本；原版证据、冻结归档、当前配置与唯一备份全部保留。

## 1. 清理前后磁盘剩余空间

| 磁盘 | 清理前 | 清理后 | 变化 |
| --- | --- | --- | --- |
| C: | 18.03 GB | 20.45 GB | **+2.42 GB** |
| D: | 2.56 GB | 2.68 GB | **+0.12 GB** |

删除操作不经回收站。实际删除字节合计约 **3.43 GB**（项目内 + 桌面测试副本），
另有 D: 的 129 MB Go 临时目录。C: 剩余空间的净增量低于删除字节数，
差额来自验证阶段的 `dotnet build/test` 重建（`bin/obj` 约 120 MB）、
`.godot` 缓存刷新及同期系统写入；未再用新备份抵消释放空间。

## 2. 清理前主要目录占用

| 目录 | 清理前 | 清理后 | 说明 |
| --- | --- | --- | --- |
| 项目合计 | 14.51 GB | 11.34 GB | -3.17 GB |
| `local-mugen/` | 9.58 GB | 9.14 GB | 仅删 2 个被替代 bundle + 1 个冗余 pilot |
| `build/` | 3.30 GB | 0.93 GB | 旧导出包、旧 bundle、探针输出 |
| `.godot/` | 0.61 GB | 0.61 GB | 当前缓存，保留 |
| `data/` | 0.36 GB | 0.36 GB | 正式角色/地图/BGM，保留 |
| `shots/` | 0.22 GB | 已删除 | 2026-11 阶段历史调试截图 |
| `.git/` | 0.22 GB | 0.22 GB | 提交历史，保留 |
| `.screenshots/` | 0.12 GB | 已删除 | 2026-12 调试截图 |
| `docs/` | 0.06 GB | 0.06 GB | 文档与正式证据，保留 |

项目外相关目录：`Desktop\NewKOF_backups` 0.98 GB（保留）、
`Desktop\NewKOF-mvp-b-export-test` 0.19 GB（删除）、
`Desktop\Ikemen-GO` 4.39 GB（保留）。

## 3. 实际释放空间分类

| 类别 | 释放 |
| --- | --- |
| 历史 Windows 导出包 | 1,261.5 MB |
| 旧 Git bundle（4 个项目内 + 2 个 `local-mugen/git-bundles`） | 1,175.6 MB |
| 独立运行测试副本 `NewKOF-mvp-b-export-test` | 190.7 MB |
| Wing SWF 提取中间产物（`build/wing-assets|scan|readme`） | 221.5 MB |
| 历史验证截图（`shots/`、`.screenshots/`） | 353.5 MB |
| 旧探针/验证输出目录 | 98.6 MB |
| 旧构建日志（保留 `d9-*.log`） | 19.0 MB |
| Python `__pycache__` | 3.1 MB |
| 冗余 native 路由 pilot（精确子集） | 108.0 MB |
| D: `kof-go-tmp` 临时目录 | 129.0 MB |

## 4. 已删除的主要目录及文件

### 4.1 历史 Windows 导出包

- `build/windows`（190.7 MB）
- `build/windows-mvp-c`（209.6 MB）
- `build/mvp-c-package-run`（209.6 MB）
- `build/windows-mvp-d`（325.8 MB）
- `build/mvp-d-package-run`（325.8 MB）

删除前确认均为旧导出包的完整副本，无独有配置；`data/characters/**` 等被 Git 忽略的
资源来自项目目录本身，不在这些包内独占。

### 4.2 旧 Git bundle

- `build/NewKOF-mvp-d.bundle`（204.0 MB）
- `build/NewKOF-mvp-d-patch1.bundle`（205.4 MB）
- `build/NewKOF-mvp-d-patch2-checkpoint.bundle`（205.4 MB）
- `build/NewKOF-mvp-d-patch2-wip.bundle`（217.6 MB）
- `local-mugen/git-bundles/newkof-mvp-d-6334c57.bundle`、`...-e0de917.bundle`（343.2 MB）

删除前逐项 `git bundle list-heads`：各 bundle 的 `main`/`HEAD` 分别为
`f749679`、`f768ac8`、`7be47bf`、`c084478`、`6334c57`、`e0de917`，
均通过 `git merge-base --is-ancestor <head> 3fdf080` 验证为最新历史祖先；
`codex/stage32-hitdef-wip`、`wip/stage31-recovery`、`stage-13c` 标签等引用
在保留 bundle 中同样存在。

### 4.3 其他

- `Desktop/NewKOF-mvp-b-export-test/`（旧 MVP-B 独立运行副本，190.7 MB）
- `build/wing-assets/`、`build/wing-scan/`、`build/wing-readme/`（SWF 提取中间产物；
  仓库内无脚本/文档引用，正式素材已导入 `data/ui` 与 `data/stages`）
- `shots/`（7,965 个 2026-11 调试截图，229.7 MB）
- `.screenshots/`（527 个 2026-12 调试截图，123.8 MB）
- `build/mvp-d0-{air,jump,ab,shortcuts,stages}`、`d0-stagecheck`、
  `mvp-d4-power-{half,full}`、`mvp-d5-throw`、`mvp-d6-gc`、`mvp-d7`、
  `mvp-d-package-run-shots`、`probe-*`、`patch2-probe-*`（历史探针输出）
- `build/*.log/.err/.out` 中除 `d9-*.log` 外的 129 个旧日志（19 MB）
- 项目内 40 个 `__pycache__`（3.1 MB）
- `local-mugen/stage26-native-routes-pilot/`（108 MB）：145 个文件与
  `stage26-native-routes/` 逐文件 SHA-256 相同（后者 301 个文件为严格超集），
  仅聚合 metadata 不同，仓库内无引用
- `D:\kof-go-tmp\`（129 MB，Go cgo 编译临时文件）

未使用无范围递归删除；每个目标均以绝对路径逐项校验后再删除。

## 5. 保留的 Windows 运行包

| 包 | 用途 |
| --- | --- |
| `build/windows-mvp-d-patch2` | 当前正式运行包（`NewKOF.exe` 109,386,752 B `3536F30B…`，`NewKOF.pck` 151,058,220 B `A99561D4…`） |
| `build/windows-mvp-d-patch1` | 上一稳定版本，用于回退 |

两个包均保留完整目录（含 `data_NewKOF_windows_x86_64`），未做任何裁剪。

## 6. 保留的 Git bundle

- `build/NewKOF-mvp-d-patch2.bundle`：complete history，`git bundle verify` = okay，
  229,962,977 B，SHA-256
  `09E933E63C2ACC6FC9EBD67F0CC3672E9100F8C9C5BF776B1D2C57CE7970FC3B`。
- 该 bundle 覆盖到交付提交 `3fdf080`；其后仅有一个文档记录提交 `6e09c32`
  （只改文档与清理报告），已推送 `origin/main`，未包含在 bundle 内。
  为避免再生成一个同等体积的备份，本轮不重建 bundle。
- 未删除 `.git/objects`，未改写历史，未强推。

## 7. 保留的历史冻结归档（逐项存在性已核对）

| 路径 | 状态 |
| --- | --- |
| `local-mugen/terry.zip`（4.7 MB） | 保留 |
| `local-mugen/terry98-source/` | 保留 |
| `local-mugen/mvp-a-frozen-archive/` | 保留（2,418 文件） |
| `local-mugen/mvp-c-frozen-542-final4A/` | 保留（1,017 文件） |
| `local-mugen/mvp-c-frozen-542-final4B/` | 保留（1,009 文件） |
| `local-mugen/mvp-c-frozen-542-final4C/` | 保留（145 文件） |
| `local-mugen/stage26-freeze/`（Stage13C、14–18 输入） | 保留 |
| `local-mugen/releases/stage-13c-dbf000e/evidence.zip` | 保留（243.57 MB） |
| `local-mugen/stage32-frozen-542-r1/` | 保留 |
| `local-mugen/stage33-frozen-542-r3/`、`-r5/` | 保留（r5 为超集，但 892 个文件字节不同，未删 r3） |
| `local-mugen/stage31-recovery-frozen-r1/`、`mirror-replay-r1/`、`-r2/` | 保留（Stage31 交接要求两个续跑来源都保留） |
| `local-mugen/stage27-native-canonical/` | 保留 |
| `local-mugen/stage27-native-permissions/` 与 `-complete/` | 都保留（前者有 3 个独有 case 文件） |
| `local-mugen/stage33-native-engine/`、`dual-engine/`、`stage27-d5-audit-engine/` 等只读审计引擎 | 保留 |
| `build/d9-*.log`（13 个，MVP-D 门禁日志） | 保留 |
| `build/mvp-d-patch2/`（Patch2 24 场景原始运行日志） | 保留 |
| `Desktop/NewKOF_backups/` | 保留（Stage31 仓库外独立备份，0.98 GB） |
| `Desktop/Ikemen-GO/` | 保留（固定参考引擎，4.39 GB） |
| `D:\kof-gomodcache`（406 MB）、`D:\kof-go-cache-33`（119.9 MB） | 保留（离线 Go 模块/构建缓存） |

## 8. 未删除的大型目录及原因

| 目录 | 占用 | 保留原因 |
| --- | --- | --- |
| `local-mugen/`（其余子目录） | 9.14 GB | Stage13C–33 冻结归档、原版轨迹、签名输入、审计引擎与断点续跑依赖；大量目录被历史验证工具以固定路径引用，无法逐项证明可弃 |
| `.godot/` | 0.61 GB | 当前导入/着色器缓存，删除会导致下次启动全量重新导入 |
| `data/` | 0.36 GB | 正式角色配置、视觉 binding、20 张 Wing 地图与 BGM |
| `.git/` | 0.22 GB | 提交历史与远端同步依据 |
| `bin/obj`（6 处） | 0.12 GB | 当前 Debug 构建产物（IDE/OmniSharp 正在使用） |
| `Desktop/NewKOF_backups/` | 0.98 GB | Stage31 仓库外独立备份与哈希索引，属唯一备份 |
| `Desktop/Ikemen-GO/` | 4.39 GB | 固定参考引擎与源码，禁止清理 |
| `Desktop/wingEX1.2前瞻版_拆分版/` | 30.36 GB | 用户原始拳皇 Wing 项目与 SWF 素材，不在清理范围 |
| `Desktop/kof-wing-ai-recordings/` | 21.14 GB | 既有 AI 录制资料，非本任务可确认的生成物，未触碰 |
| `D:\YUANSHEN`、`D:\SteamLibrary` 等 | — | 与 NewKOF 无关的私人/游戏数据，未扫描未删除 |

## 9. 清理后可用性验证

| 项 | 结果 |
| --- | --- |
| Git 仓库 | HEAD 仍为 `6e09c32`，与 `origin/main` 一致 |
| `git status` | 仅 12 个 Patch2 期间生成的未跟踪 `docs/mvp-d/screenshots/patch1-jcd/*.png`（非本轮产物，保留未动） |
| bundle | `git bundle verify` = okay，complete history |
| C# 构建 | `dotnet build NewKOF.csproj` 0 警告 0 错误 |
| 单元测试 | 1775/1775 PASS（0 失败/0 跳过） |
| Godot 启动 | 开发树 headless 走完 Title→MainMenu→CharacterSelect→StageSelect→Versus→Battle，`errors=0` |
| 导出包 | `build/windows-mvp-d-patch2/NewKOF.exe` 真实 Vulkan 完整流程到 Battle，`errors=0` |
| 地图 | `data/stages` 26 个 JSON 与 Git 完全一致：19 competitive + 4 classic + 3 training；Wing 地图计 19 张竞技 + 练习加大版 1 张 = 20 |
| 玩家设置 | `input_bindings.json` schema 5，P1 轻拳 U / 重拳 J / 轻脚 I / 重脚 K / AB O / CD Space 未变；`settings.json` 中文、80/65/80 音量、3 胜、99 秒、1280×720 未变 |
| 冻结归档 | 第 7 节全部路径存在；`stage26-freeze` 的 Stage14/15/16/17 用例文件数分别为 16/52/116/90 |
| Ikemen GO | `Desktop/Ikemen-GO` 4.39 GB 完整；`local-mugen` 内各审计引擎目录保留 |

## 10. 本轮之前已缺失的归档（非本次清理造成）

- `D:/NewKOF-stage26-*` 在本轮开始前即不存在（Patch2 报告已记录 Stage18–26 的 542
  完整归档缺失），本轮未删除 D: 上任何 NewKOF 归档。
- 历史文档提到的 `local-mugen/stage14-validation`、`stage17-validation` 等目录在本机
  从未存在；Stage14–17 的冻结输入实际位于 `local-mugen/stage26-freeze/stage14–17`，
  该目录完整保留。
- 以上均单独记录，不与本轮删除混淆。

## 11. 未能确认用途、因此保留的文件

- `local-mugen` 下各 Stage 的 `native-audit`、`native-input`、`native-probe*`、
  `recovery-matrix-*`、`frozen-*` 目录：无法逐个证明与当前工具链解耦，全部保留。
- `local-mugen/stage28-frozen-b`、`stage28-frozen-g2`：只被 Stage28 文档的日志链接间接
  使用，内容未做重复性证明，保留。
- `build/mvp-d-patch1-jcd`、`build/patch1-keyui`、`build/mvp-d-patch2`、
  `build/patch2-package-*`：当前/上一版本的验收证据，体积小，保留。
- `docs/mvp-d/screenshots/patch1-jcd/` 中 12 张未跟踪 PNG：Patch2 回归复跑产生，
  不属本轮清理目标，保留为本地证据，未提交。
