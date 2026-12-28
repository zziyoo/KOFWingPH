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

## 可选的前滚换边

在新的私有输出目录运行下列命令。基础 16 组的观测和摘要保持原样。额外双席输出分别位于 `turn/full` 和 `turn/noextra`，各有两个 `roll-{0,1}-turn.log` 文件。

```sh
python3 tools/Q74/native/check.py --roll --engine "$CLEAN_IKEMEN" --archives "$AUTHORIZED_ZIPS" --out "$PRIVATE_FRESH"
```

A 固定表示 Krizalid，编号是 A 的席位，D 表示假零。初始间距 34。t209 A 同拍按 A 和 X，物理掩码 144。t255 D 按 X，掩码 128。其余拍输入均为空。记录至 t290，每局 291 拍。追加的 `facing`、`elem` 和 `draw` 分别是双方朝向、当前逻辑元素和本拍绘制元素。后两项按 1 起算，分别读取 `CurrentFrame` 使用的 `curelem` 和 `drawFrame` 使用的 `drawidx`。在 `globalTick` 推进后两者可能不同。这里未实际渲染。

两席均在 t222 穿过对方位置。假零 t223 转向，AIR 5 持续四拍，t227 返回 AIR 0。Krizalid t241 恢复可控待机，t242 转向，t246 返回 AIR 0。假零随后出拳，Krizalid t258 进入 5000，t259 扣除 56 生命。最终双方恢复可控待机。两种配置各 582 行，按同一规则单独计算 SHA-256 均为 `427409c37b8c7c09bf98d08d1e0577b867baf0c13aaf85f6d95ab9dc538b69cd`。

## 可选的换边长局

同一条 `--roll` 命令还会生成 `combined/full` 和 `combined/noextra`。每个目录有两个 `long-{0,1}-cross.log` 文件，编号改回长局的假零席位。A 固定是假零，D 固定是 Krizalid。场地边界和种子沿用原长局，起点改为 −24 和 25。t209 由 D 同拍按 A 和 X，t210 至 t248 双方空按。确认双方已经换边并恢复可控待机后，t249 开始执行原长局的连打、走近、站防和下防。按键方向来自当时朝向，走近时长由现场距离决定。

本例两席各 507 拍。t224 刚穿过时仅相差 0.5。固定版本的 `char.go` 在 `rdDistX` 中将旧版角色的距离向零截断为整数，因此假零在 t225 仍保持旧朝向，t226 才转向。Krizalid 在 t242 转向。五次命中发生在 t252、260、268、310、329，三次防御发生在 t380、418、469。t506 双方均恢复可控待机，生命 1440 和 1032，能量 302 和 142。两种配置各 1,014 拍，独立 SHA-256 均为 `197765406799a4699ebed6f90b77c404bae28fd377c645ed7afddf1266ba9e2c`。

Core 对照需要额外的私有 `roll.json`。在已有六份会话文件且尚未生成该文件的目录执行下列命令。换边长局同时核对双方朝向和物理按键，并逐拍从快照复算。换边长局的 `elem` 和 `draw` 仅用于排查动画时序。双席短局另由 CrossingCheck 核对 850 和 5 的实际显示元素。

```sh
export PYTHONPATH="$PWD/tools/MugenImporter"
python3 tools/Q74/peer_roll.py --engine "$CLEAN_IKEMEN" --archives "$AUTHORIZED_ZIPS" --out "$PRIVATE_SESSION/roll.json"
dotnet run -c Release --project tools/Q74/CrossingCheck -- "$PRIVATE_SESSION" "$PRIVATE_FRESH/turn/full"
dotnet run -c Release --project tools/Q74/CrossingCheck -- "$PRIVATE_SESSION" "$PRIVATE_FRESH/turn/noextra"
dotnet run -c Release --project tools/Q74/NativeCompare -- "$PRIVATE_SESSION" "$PRIVATE_FRESH/combined/full" --cross
dotnet run -c Release --project tools/Q74/NativeCompare -- "$PRIVATE_SESSION" "$PRIVATE_FRESH/combined/noextra" --cross
```
