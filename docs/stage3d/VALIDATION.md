# 3D 舞台首版实机验收

本页记录 `ff8925a` 首版管线。精修后的实战对照、长局性能和导出验收见 [H2 报告](H2.md)。

在同一台 i7-12700H、RTX 3060 Laptop 6 GiB、驱动 610.91 的 Windows 机器上，使用 Godot 4.7.2 stable Mono ed1daf0bf、Vulkan 1.4.341、Forward+。桌面为 2560×1440，游戏原设置是 1280×720 窗口。统一 P1 特瑞默认模式、P2 特瑞模式 2，满血 1000、一格气 1000、99 秒、两胜。所有图共用原有输入和模拟，测试使用 Dummy 音频驱动。下文把实战正确性和性能分开测量。[复现命令](../../tests/Stage3D/README.md)

## 实战画面

| 雨夜暗巷 | 翠径石坪 |
| --- | --- |
| ![暗巷中央](evidence/alley/center.png) | ![石坪中央](evidence/forest/center.png) |
| [选图](evidence/alley/selection.webp) · [左墙](evidence/alley/left-wall.png) · [右墙](evidence/alley/right-wall.png) · [最大间距](evidence/alley/spread.webp) | [选图](evidence/forest/selection.webp) · [左墙](evidence/forest/left-wall.png) · [右墙](evidence/forest/right-wall.png) · [最大间距](evidence/forest/spread.webp) |
| [跳跃顶点](evidence/alley/apex.png) · [拉远](evidence/alley/zoom-out.png) · [推近](evidence/alley/zoom-in.png) | [跳跃顶点](evidence/forest/apex.png) · [拉远](evidence/forest/zoom-out.png) · [推近](evidence/forest/zoom-in.png) |
| [向右越头](evidence/alley/cross-right.webp) · [向左越头](evidence/alley/cross-left.webp) · [小影跳](evidence/alley/hyper-hop.webp) · [双席跑动](evidence/alley/run.webp) | [向右越头](evidence/forest/cross-right.webp) · [向左越头](evidence/forest/cross-left.webp) · [小影跳](evidence/forest/hyper-hop.webp) · [双席跑动](evidence/forest/run.webp) |
| [超必杀暂停](evidence/alley/super-pause.webp) · [命中](evidence/alley/projectile-damage.webp) · [KO](evidence/alley/ko-1.webp) · [第二回合](evidence/alley/next-round.webp) · [结算](evidence/alley/results.webp) | [超必杀暂停](evidence/forest/super-pause.webp) · [命中](evidence/forest/projectile-damage.webp) · [KO](evidence/forest/ko-1.webp) · [第二回合](evidence/forest/next-round.webp) · [结算](evidence/forest/results.webp) |
| [训练判定框](evidence/alley/training-boxes.webp) · [受击](evidence/alley/training-hit.webp) · [低画质](evidence/alley/low.webp) · [4∶3](evidence/alley/4x3.json) · [超宽](evidence/alley/wide.json) | [训练判定框](evidence/forest/training-boxes.webp) · [受击](evidence/forest/training-hit.webp) · [低画质](evidence/forest/low.webp) · [4∶3](evidence/forest/4x3.json) · [超宽](evidence/forest/wide.json) |

以下为每图第一回合逻辑帧 96 至 103 的连续读回，顺序从左向右。每帧都能在 [暗巷报告](evidence/alley/report.json) 与 [石坪报告](evidence/forest/report.json) 中查到角色坐标、动作和镜头。PNG 为原生窗口渲染读回，其余抓帧经 Godot 按原尺寸转为 WebP，质量 0.92。逐点 RGB 验证只用 PNG。

| 地图 | F96 | F97 | F98 | F99 | F100 | F101 | F102 | F103 |
| --- | --- | --- | --- | --- | --- | --- | --- | --- |
| 暗巷 | ![96](evidence/alley/jump-084.webp) | ![97](evidence/alley/jump-085.webp) | ![98](evidence/alley/jump-086.webp) | ![99](evidence/alley/jump-087.webp) | ![100](evidence/alley/jump-088.webp) | ![101](evidence/alley/jump-089.webp) | ![102](evidence/alley/jump-090.webp) | ![103](evidence/alley/jump-091.webp) |
| 石坪 | ![96](evidence/forest/jump-084.webp) | ![97](evidence/forest/jump-085.webp) | ![98](evidence/forest/jump-086.webp) | ![99](evidence/forest/jump-087.webp) | ![100](evidence/forest/jump-088.webp) | ![101](evidence/forest/jump-089.webp) | ![102](evidence/forest/jump-090.webp) | ![103](evidence/forest/jump-091.webp) |

## 对局与回放

- [双龙之塔对照图](evidence/tower/center.png) 和两张新图均从选图页进入双席对局，按原游戏事件接口送键。每张打到两次 KO 和 Results。双方共同跑动、正反越头、SuperJump 顶点 Y≈94.32、HyperHop、±235 板边与 366.26 最大间距均已观察。第一回合超必杀暂停记录 28 帧，下一回合从 1000 生命重新开局。
- 每局取开场后的第一帧作为重放起点，再用每帧实际生效输入驱动独立 BattleSimulation。每张两回合合计重放 2,455 步，加两次起点共 2,457 份输入和状态。每步检查完整公开状态序列化结果与双方 FighterState。最终三张图生效按键偏差均为 0，逐帧记录的压缩文件亦逐字节相同。[摘要](evidence/hashes.json) 中的重放 SHA-256 为 `7157605791a4ba5b6435bce8f5dfec2ac93f28a0c661ca2dab4439f08ca18f8a`。这是本版本状态和输入 JSON 的测试摘要。
- 早期暗巷一次未开启逐帧保存的汇总为 `b289924f66fb41b8f92340f6a3f85bcbcf24cb27eeac38df20edd8176ce439f3`，当次独立重放和关键帧正常。因未保存原始输入，无法追溯首个差异。随后加入每帧有效输入核对和可选 trace，连续三组跨图复跑都得到上面的相同摘要。最后一组若遇到按键偏差会立即判失败。原始报告在本机 D 盘 checks/alley，最终逐帧文件在 checks/verified-*。
- [比较结果](evidence/comparison.json) 检查了每个对照截图的逻辑帧、角色、镜头、停顿，以及各中心截图 45,545 个高饱和角色像素与气血条实色像素。两图与对照的差异均为 0。半透明效果与未抽样轮廓由截图复查。另用普通构建走 Boot → Game → 选图 → Battle，两图 F32 的 PNG 分别与测试构建的 center.png 字节相同。
- 逐帧检查战斗线 -2、0、+2 米处投影。暗巷最大误差 0.000123、石坪 0.000137 个逻辑像素以内。正式镜头只横移，0.72× 和 1.18× 为测试场景各注入一帧的缩放。实测 960×720、1280×540 两个窗口，均按原项目等比显示 960×540 有效画布，视口读回不含窗口留边。低画质中心、缩放检查也通过。
- 两张新图的 [训练一](evidence/alley/training.json)、[训练二](evidence/forest/training.json) 均重放 180 步，木桩从 1000 降至 908，调试框和 HUD 可见。[旧互动训练](evidence/interactive-training.json) 也通过。未覆盖每个隐藏角色、团队组合和每种招式。
- [场景契约测试](evidence/contracts.log) 通过，包含正交文本 glTF、缺主场景、空网格、非法物理节点、比例及路径回退。警告由负例触发。首次核心测试因四组未入库的历史配置缺失而失败 58 项，补齐已有本地夹具后 [4,487 项通过](evidence/core.log)，无跳过。普通及测试构建均为零警告、零错误。
- 源项目部分历史音频首次导入有 `seek` 诊断。自动退出时偶有 ObjectDB 及音频资源仍占用的警告或错误，基线也出现。详细日志指向 menu.mp3、ko.wav 或 confirm.wav，未观察到 3D 场景残留。保留原音频路径与逻辑。见 [旧图](evidence/tower/run.log)、[暗巷](evidence/alley/run.log)、[石坪](evidence/forest/run.log) 节选。

## 实时性能

以相同输入按逻辑帧循环横移、跑跳和出拳。每行单独启动一次，窗口与 2D 画布都是 1280×720。关闭 VSync 与渲染上限，保持正常 60 Hz 战斗时钟。性能场景不抓图、不做第二套模拟、不使用固定渲染步长。通过第 120 个逻辑帧预热后，测至第 840 帧，每行约 12 秒。未丢逻辑帧。帧率为进程渲染吞吐量，显示器不会显示每一帧。

| 地图 | 平均 FPS | 1% low | P95 毫秒 | 最慢毫秒 | 超 16.67 ms / 总帧数 | 显存 MiB |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| 双龙之塔 | 711.38 | 137.39 | 2.990 | 46.44 | 4 / 8541 | 253.31 |
| 雨夜暗巷 | 606.96 | 147.43 | 2.490 | 26.45 | 2 / 7283 | 293.72 |
| 翠径石坪 | 504.55 | 121.92 | 3.837 | 28.15 | 6 / 6061 | 285.99 |
| 暗巷低画质 | 560.72 | 109.31 | 3.347 | 61.75 | 5 / 6725 | 276.79 |
| 石坪低画质 | 595.77 | 143.17 | 2.469 | 28.99 | 4 / 7144 | 269.06 |

| 地图 | 舞台构建 ms | 进入对局 ms | 全帧 draw calls | 3D 舞台 draw calls | 3D 三角面 |
| --- | ---: | ---: | ---: | ---: | ---: |
| 双龙之塔 | 40.68 | 1126.97 | 30 | 0 | 0 |
| 雨夜暗巷 | 422.22 | 1268.49 | 52 | 21 | 83,284 |
| 翠径石坪 | 221.96 | 1044.86 | 37 | 6 | 78,300 |
| 暗巷低画质 | 505.62 | 1491.11 | 52 | 21 | 80,584 |
| 石坪低画质 | 245.44 | 1125.56 | 37 | 6 | 78,300 |

[汇总及原始时间序列](evidence/perf/summary.json) 与 [统计脚本](../../tests/Stage3D/benchmark.py) 可复算。平均 FPS 取总帧数除以区间总耗时，1% low 取最慢 1% 帧平均耗时的倒数，P95 用向上取整的最近秩。计时段之后每隔 10 个逻辑帧另采集 24 次渲染计数器，显存为 Godot VideoMemUsed 的样本峰值，全帧绘制和舞台可见通道取中位数。2D 对照的 3D 三角面为零，仍有画布绘制。GLB 各批次均为三角形。

对照测量统一加 `--no-preload`，避免选图经过不同背景造成预热偏差。舞台构建取 stage-visual-build，对局入口取 battle-entry-total，均包含同步资源工作，未清除操作系统文件缓存，不含 VS 等待和编辑器首次导入。另在普通 Boot 构建启用默认预取时，暗巷与石坪的舞台构建分别为 133.32 和 40.67 ms，对局入口为 459.81 和 281.67 ms。

两图平均值、1% low 和 P95 均有 60 FPS 余量，但都有少量长帧，不能保证全程每帧都低于 16.67 ms。机器有并行后台任务，单次结果会波动。低画质各省约 17 MiB，暗巷这次低画质吞吐量反而下降，不宜据此推定所有设备都会提速。
