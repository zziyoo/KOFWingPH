# 任务 I · 实机验收

分支 `codex/movelist-training-ui`，基线 `28363a10e8f2c4ada817bf06c8a4b8b26b5dbd2e`。使用 Windows、Godot 4.7.2 Mono、.NET 8 和隔离的用户目录。截图来自运行中的 Godot 视口，输入由验收脚本通过 Godot 键鼠事件注入。未导出或替换正式包。参见[按键、课程格式与复测命令](../MOVELIST_TRAINING_UI.md)。

## 测试结论

| 范围 | 结果 | 证据 |
| --- | --- | --- |
| 构建和 BattleCore | 构建 0 警告、0 错误。基线 4,487 项通过。分支 4,502 项通过，0 失败、0 跳过。按测试名和重复次数核对，无删除，新增 15 项。 | [测试差异](results/core.json) |
| 出招表 | 双席 1,750 次、RB2 918 次可见标签尺寸检查。验证固定九列表头、长名换行、五次发射、派生数据、折叠、滚动、切席保留状态及窗口缩放。 | [窗口与标签](results/move_table.json) |
| 训练设置 | 21 个稳定 ID，34 个流程检查点，覆盖滚动偏移 0–7、首尾循环、调整、确认、恢复、录制和返回。 | [设置与检查点](results/training_menu.json) |
| 单步与连续 | Vulkan 和无窗口各跑四组。每组比较 185 对提交，其中 130 次手动单步。两种渲染方式的同一批 740 对快照、双席有效输入和事件类型顺序完全一致。 | [事件摘要](results/frame_step.json) · [逐帧哈希与输入](results/snapshot-pairs.csv) |
| 录制 | 36 个检查点及换边测试。实际换边后相对方向由左变右，世界方向保持左。覆盖重录、清除、延时、选帧、暂停续播、单次与循环。 | [录制结果](results/recording_slots.json) |
| 录制中单步 | 冻结后推进三次，录制从 30 到 33 帧。回放推进三次，游标从 0 到 3，继续后完成一轮。另验证鼠标换栏、隐藏、缩放、位置和正负帧差。 | [时间序列](results/training_transport.json) |
| 指令教学 | 默认特瑞近身 A、能量波、近身 C 接能量波。错误招式和断连均失败，重试与示范成功。独立输入走到逻辑帧 53 得到 2 连击。RB2 无课程安全返回。 | [课程事件](results/lessons.json) |
| 既有流程 | R15 练习 15/15，R17 暂停与出招表 6/6，R18F 的 RB2 四个分类及返回通过。R15 用源码和程序集指纹代替导出包，R17 依据现有九列核对数据。 | [R15](results/r15.json) · [R17](results/r17.json) · [R18F](results/rb2.json) |

快照比较从开场输入预热后的第一次真实提交开始，逐行比较逻辑帧号、双方输入、事件类型序列和 `StateAfter` 序列化后的 SHA-256。四组场景包括近身重拳命中后取消接飞行道具、蹲防、超必杀、六段命中。另有实际 HitDef 生效与消耗、HitPause、SuperPause 分席冻结、无敌以及帧差的单元测试。CSV 中的 manualStep 区分单步和暂停前后连续运行的对照帧。

## 实拍对照

打开图片可查看原始像素。[截图清单](results/screenshots.csv)列出尺寸、采集帧、下一逻辑帧及每张图的 SHA-256。逐帧界面显示刚提交的帧号，比下一逻辑帧小 1。

| 场景 | 基线 | 当前分支 |
| --- | --- | --- |
| P1 出招表 | ![原 P1](screenshots/before-p1.png) | ![P1 紧凑表](screenshots/p1.png) |
| 假人出招表 | ![原假人](screenshots/before-dummy.png) | ![假人紧凑表](screenshots/dummy.png) |
| 训练设置顶部 | ![原顶部](screenshots/before-top.png) | ![顶部](screenshots/settings-top.png) |
| 训练设置底部 | ![原底部](screenshots/before-bottom.png) | ![底部](screenshots/settings-bottom.png) |

| 招式和缩放 | 详情 |
| --- | --- |
| ![P1 展开](screenshots/p1-open.png) | ![假人展开](screenshots/dummy-open.png) |
| ![RB2 长名称](screenshots/rb2-long.png) | ![派生技五次发射](screenshots/rb2-five.png) |
| ![分类折叠](screenshots/group-closed.png) | ![派生状态时间](screenshots/rb2-chain.png) |
| ![1920×1080](screenshots/special-1080.png) | ![960×540](screenshots/settings-540.png) |

| 训练实测 | 输入及判定 |
| --- | --- |
| ![近身命中后帧差](screenshots/advantage.png) | ![上置放大](screenshots/meter-top.png) |
| ![录制栏位](screenshots/recordings.png) | ![单步停顿及判定框](screenshots/hitpause.png) |
| ![防御与取消窗口](screenshots/guard.png) | ![能量波命中后的全局暂停记录](screenshots/superpause.png) |
| ![多段](screenshots/multi.png) | ![教学列表](screenshots/lessons.png) |
| ![示范暂停](screenshots/demo.png) | ![识别错误](screenshots/mistake.png) |
| ![手动完成](screenshots/success.png) | ![暂无课程](screenshots/empty.png) |

## 环境与复测说明

- 两份干净检出都缺少部分被 Git 忽略的导入资产。首次缺少依赖的测试未通过。将已有本地资源中的同一组 10 份 JSON 放入两份隔离目录后完成基线和分支全测。实拍沿用本地特瑞图集及音效，未提交角色文件。基线截图采集时未补全图集，菜单背后的角色可能为占位画面。
- 旧版 R17 脚本在基线上仍按早期列数校验。当前脚本核对起手、生效、收招、预输入、取消及两列硬直。首次 Vulkan 回归偶发 Godot 报告一个资源未释放，详细日志在原基线和分支均定位到退出时的背景音乐播放对象。自动验收退出时增加音频线程清理时间，保留错误检查，随后原 Vulkan 流程六项通过。
- 无窗口运行曾在选场时报告虚拟渲染器纹理初始化错误。该模式的快照脚本使用已有 `--no-preload` 关闭异步预热，Vulkan 保留正常加载路径。两轮复测的四组结果逐行一致。
- 录制保存在当前训练会话。只提供向前单步和录制输入预览。教学仅有已验证的特瑞默认形态三课。未收到单独的 Wing 参考图，出招表按任务文字描述和 NewKOF 既有视觉样式实现。
