# R19-F23 完整原创对象组件

本阶段完成 1 个原创组件。输入为仓库原创 LanternPilot 的完整 DEF、两条 CMD 根动作、三个对象状态、AIR 和同包 SFF。根动作 410 的两个创建点进入 701，根动作 411 的创建点进入 702，三个创建点共享源 ID 76。701 和 702 按实际高精度轨迹进入 703，绑定两个真实对象动画后销毁。

两个源入口分别生成独立定义，共同后续状态保留在各自所属状态图中。图审计按状态集合合并，计为一个组件和三个不同状态。运行期实例 ID 独立分配，源 ID 没有被当作唯一实例。创建规则与实际源控制器双向关联。v2 现在允许真实 RootController 创建器满足入口要求，无须额外添加全局对象。

资源由同一统一整人物 CLI 的 `--load-resources` 参数解码。DEF 引用的源 SFF、AIR、每个绑定动作及实际精灵键均核对，输出带来源 SHA-256 的图集与资源回执。新增中立对象呈现能力读取同一权威实例的实际状态、动画时钟和位置，换态与销毁会更新和撤销 Sprite2D。没有新增专用对象转换器。

合规来源详见[原创包说明](../tests/fixtures/r19-f23/README.md)。美术是本项目已有原创 SVG 对应的快递员和翼灯，生成源 SFF 时显式做 255 色索引与透明阈值处理。资源没有来自私有参考人物。原创源中没有 State 0，Standing 是该样本显式声明的原生终端。私有参考数据的实际 State 0 仍完整保留。

验收输入命令如下，输出目录必须全新。

```sh
python tools/R19F/component_acceptance.py --out "$EVIDENCE/original"
dotnet run --project tools/R19F/ComponentReplay -- "$EVIDENCE/original/generated"
python tools/R19F/windows_component_acceptance.py --godot "$GODOT_MONO" --out "$EVIDENCE/windows"
```

核心为 4/4 个实际 MatchSession 场景。两席均先后执行两个原始根动作，五次真实创建覆盖两个前驱与共同后续状态。另两场在创建条件到达前由对手真实攻击打断，未来对象未创建。四场分别恢复 89 帧，总计 356 帧逐字节一致，镜像轨迹一致。

Windows Godot 4.7.2 Mono / Vulkan Forward+ 为 2/2。每席观察到 108 条对象呈现记录，701、702、703 和 2201、2202 均实际执行，实际图集 page 0 成功加载，最终对象集合为空。每席保存 55 张活动阶段像素截图。图集 SHA-256 为 `238ed15b25923c381847b8bb73dcb37281b3b036f62c26faaa0f7ec85c40937a`。导入专项为 59/59，现有对象与 E2 核心为 145/145。

此结果证明原创组件闭合、隔离配置、最终资源链接、核心运行和 Windows/Vulkan 运行。正式角色发布验收仍为 0。私有参考包的变化由 F24 同源审计单独记录。
