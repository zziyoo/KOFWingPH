# F59C3B2：按原始 AIR 和 SFF 绘制屏幕左上前景特效

**交付范围**：在已经具备 F59C3A 时钟及 B1 归属计数的隔离人物中，根或 helper 创建的特效可以固定在战斗屏幕左上，不跟随角色转身、移动或镜头缩放。两轴缩放分别读取源配置。例如横向 500、纵向 10，不改变碰撞、特效时钟、同 ID 计数、角色贴图或应用菜单。这里不是特瑞整人验收；不包含私有原包／图像，不更改正式运行包。

## 源依据与门禁

运行 `tools/R19F/reference_screen_explods.py --source <固定参考源码> --go <编译器>`。工具核对指定版本的四个公开源文件，再编译原生 Explod 放置、scale/ontop、入队和绘制顺序的相关代码。几何验证区别 screen 与 world、中立朝向及非等比缩放；同一前景队列旧帧先画、同帧按席、同席按生成顺序。不是整场参考引擎或硬件渲染基准。

本段只翻译明确的旧式 `postype=left, ontop=1, bindtime=-1, ownpal=1`，省略位置、正向、静态非零且可用 1/1024 精确表示的两个缩放轴（至 2048）。没有放开任意层、显式位移、动态表达式及未证明的 helper 自身受击停顿时创建。沿用导入器的 MUGEN 1.0、320×240 源基准。只认含五个实际整数的 AIR 元素，尾部空字段允许；翻转、混合、插值、LoopStart、空白帧等不在此受限域。不更改旧人物的世界特效。没有显式 LoopStart 的有限屏幕动画可按源存活并从首元素重复；中间元素不是新的默认起点。原始 AIR 或显示清单显式标在首元素也拒绝；类型化运行数据中的 0 是“从起点重复”的编码，非零起点一律拒绝。已有世界空间有限动画的合法非零循环不受影响。根控制器与生成的特效从同一源 ignorehitpause 字段取得：显式 0 是 0/0，省略为 0/1，显式 1 为 1/1；没有 1/0 这种来源。前景与应用层是 NewKOF 的层级约定，并非宣称原参考引擎每个 HUD 元素都在前景上方。

导入时从选中的实际 AIR、SFF 读取每帧精灵编号、偏移、时长、原点和图像尺寸；复用实际写 PNG 的同一按源顺序装箱算法，从原 SFF 顺序导出页、x、y、宽、高，含真实链接帧共用图块，并纳入所选 SFF/ACT 身份。随后保留一个紧凑的一致性摘要；没有以固定素材或时长替代。渲染校验本席实际 binding、manifest 与源布局，拒绝错配。摘要用于发现生成文件混搭，不是私有素材或修改者的签名。快照仅在有新实例时提高格式标识，并按本席实际生成位点复核锚点与投影；普通快照不变。

## 复演

1. `python tools/R19F/root_palette_bootstrap_acceptance.py --out <新目录> --case input-preintro-config-global-bars-retained-count-screen-wide`；再以 `screen-root-and-helper` 后缀生成第二份。过程先制作原创 ZIP 再通过统一整人物入口，不手改输出。每个阳性配置解析并成功链接两个动作和五个所需对象状态，不代表真实角色已链接。
2. 专项：Python `test_r19f59_screen_explods`、核心 `R19F59ScreenExplodTests`；包含真实同 ID 多实例、根/对象归属、两席、不同缩放、按拍快照恢复和错误装配拒绝。
3. 以 `-p:NewKofHudAcceptance=true` 构建后执行 `godot --headless --path . tests/GodotHudAcceptance/F59ScreenEffectProbe.tscn -- <wide/generated> <root-and-helper/generated>`。使用真实加载的 Godot Atlas/Sprite2D 与变换，在宽、4:3 和竖向视口切换双方、相机及世界原点；检查有限以及末帧保持，世界对照、逐拍叠放、菜单不卡层、快照切换/rebind 和清理。`check_screen_projection_mismatches.py` 另做真实错误绑定和清单对照。云端 Godot 场景的节点与变换实测，其中 `tools/R19F/check_screen_source_pixels.py` 单独用 Pillow 解码原创包的 PCX 和选中的 ACT，对照真实 PNG 的像素；同尺寸邻图的 RGBA 不同，错填矩形在实际 Godot 拒绝。无显卡读回，不声称 Windows/Vulkan 或像素截图验收，也不是对任意磁盘篡改的认证。

**还差什么**：原始角色回合/胜利状态的实际动作与入口、完整根槽取“或”的其余条件（胜负、其他变量、敌方和所有者关系）、以及后续声音等仍需闭合；即使一个真实生产地点的属性在本阶段已有通用能力，也不能据此把整个地点、根变量或整人物报告为已链接。
