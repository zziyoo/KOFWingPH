# Q74 原生无界面复验

在独立私有目录用 Ikemen GO 提交 `5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0` 构建。先编译原程序，再加入同包 Go 测试。测试直接调用该提交的角色读取、编译、回合初始化、输入缓冲、动作队列、碰撞、受击与时钟代码。各用例独占一个进程。探针从两名角色的 5900 开始，输入来自 Go 测试自身。Core 另行产生按键和状态，比较阶段才使用原生观测。

这次验证限于无界面路径。测试提供固定舞台、无时限回合、开场等待与控制各两拍，跳过回合显示，公共特效前缀使用空表。未启动完整游戏、选人、Lua 模组、渲染或声音输出。这里的原生观测无法证明声画、全招式、整包或其他角色的兼容性。

## 复验

本次平台为 Linux amd64、Go 1.27.0、Python 3。需 Python 3.9 以上、C/C++ 工具链、pkg-config、Go 模块及该版引擎要求的开发库。Debian trixie 上使用 SDL2、GTK3、ALSA、OpenGL、Vulkan、FFmpeg 7 与相应依赖。仅提供本地干净源码和用户授权的 CloneZero2000、Krizalid 原始 ZIP。脚本按内容摘要识别这两份 ZIP，忽略其他包。输出目录的父目录须已存在，输出目录本身须全新且位于仓库、引擎和原包目录之外。所有原包、展开内容、可执行文件、日志与生成产品均留在私有目录。

```sh
python3 tools/Q74/native/check.py --engine "$CLEAN_IKEMEN" --archives "$AUTHORIZED_ZIPS" --out "$PRIVATE_FRESH"
dotnet run --project tools/Q74/NativeCompare -- "$PRIVATE_SESSION" "$PRIVATE_FRESH/full"
dotnet run --project tools/Q74/NativeCompare -- "$PRIVATE_SESSION" "$PRIVATE_FRESH/noextra"
```

`PRIVATE_SESSION` 是已生成的 Q74 私有会话目录，含 battle、root、motion、mixed、peer 和 session 六份 JSON。Go 单独运行无需这些文件。脚本核对引擎 98 个输入文件的清单摘要，清单按相对路径排序，每行是小写 SHA-256、两个空格、斜线分隔的相对路径及 LF。任一输入字节变化都会触发拒绝。

两种配置各 16 个文件。两者都使用默认常量和角色自己的公共状态选择。`full` 保留默认 9 个公共 ZSS、公共 AIR 和 CMD。`noextra` 清空这三个配置列表。加载时两者分别得到假零 145 和 131 个状态、Krizalid 209 和 195 个状态。原包编译仍有重复键和未知参数等警告，单局通常 124 条，Krizalid 普通命中以及长局还报告 7000 动作缺少精灵 7000,11。警告保留在私有日志。

## 输入与核对范围

- 短局双席各 250 拍。t209 攻方按一次 X，Krizalid 间距 70 测命中、站防、下防，假零间距 80 测命中。站防和下防从 t209 按后至 t232，下防从 t210 同按下。
- 边界双席各 250 拍，间距均为 70。`late` 从 t210 按后、t211 同按下。Krizalid 攻时保持至 t232，假零攻时至 t215。后者在低姿态下空挥。`switch` 由假零进攻，守方 t209 至 t216 按后，t213 起同按下，从站防受击转下防滑退。
- 长局双席各 467 拍，起点 −22 和 23，边界 ±600。A 固定是假零，D 固定是 Krizalid。按实时距离走近，先双方连打，再三次防御，累计八次接触。最终双方均回到可控待机，生命 1440 和 1032，能量 302 和 142。长局额外记录双侧物理键与 D 方攻击停顿，按键位掩码为下 2、左 4、右 8、X 128。
- `NativeCompare` 核对回合、辅助体数量、双方状态与时间、AIR 编号、控制、姿态、横向位置和速度、生命、能量及攻击停顿。短局仅核对攻方停顿，长局同时核对双方物理键。原生日志中额外的受击时钟与威胁标志不计入这些逐字段断言。

每套配置按文件名序读取，仅取以 `Q74 ` 开头的行，统一每行末尾为一个 LF 后拼接并计算 SHA-256。脚本同时检查逐拍连续性、每组和全部摘要，断言值见 `check.py`。两套配置的 4,434 拍各自得到 `f918a22673b85c6c0ab7b723c0f36d13adb3505a91c3c4e1248d82ea5f0a4ff4`。

```sh
LC_ALL=C awk '/^Q74 / { print }' "$PRIVATE_FRESH"/full/*.log | sha256sum
```
