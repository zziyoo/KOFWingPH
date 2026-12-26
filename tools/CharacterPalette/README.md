# 从 SFF/ACT 生成配色描述

在项目根目录运行，依赖 Python 3.10+、Pillow 和仓库自带的 MugenImporter。源目录放已解包的本地 SFF v1 与 ACT。工具按 SHA-256 找文件，不要求特定文件名或角色名。无源包也能运行原创反例测试。

~~~powershell
python -m unittest discover -s tools/CharacterPalette -v
python tools/CharacterPalette/discover.py D:\KOF-J\source --write
python tools/CharacterPalette/discover.py D:\KOF-J\source
~~~

默认从 roster.json 选择公开形态并按 visualId 去重。可重复传入 --visual 指定已导入的视觉资源。加 --write 时只在所有选中资源通过校验后写入 data/palettes/ 下的文本描述。省略时重新计算并比对现有描述。工具只读角色包，运行游戏无需源 SFF 或 Python。

## 索引恢复

1. 核对 manifest 的源指纹、精灵键、链接目标和图集区域。按运行时读取的首个有效 AIR 动作、精灵键首定义及绑定识别身体、投射物、消散段与角色特效。没有可渲染帧的动作不贡献索引。
2. 用恒等调色板解码 PCX，保留原始字节索引。按导入策略选择内置色表或按 MUGEN 逆序读取的 ACT。解析链接后，以实际源索引重建每一帧并逐像素核对 RGBA。只允许完全透明像素的隐藏 RGB 不同，alpha 必须相等。
3. 在每个独立作用域内双向核对源索引与可见 RGB。一色多索引或一索引多色都锁定，显式声明试图开启歧义索引会使生成失败。判定包括所有可见索引，不能用排除其中一个索引的方式隐藏冲突。透明索引 0 永远不可编辑。
4. 每个可编辑域记录精确的 sprite_index 白名单和源索引颜色表。运行时按身体或特效、精灵编号以及实例选择查找表。因此，同色的特效与身体、指向同一区域的链接和双方队员可以分别取色。描述中没有图像、源包或逐像素掩码。

## 扩展

首次导入可以不写语义声明。工具按身体和各特效 SFF 组发现唯一可逆的源索引，按亮度降序排列。对无法验证的资源保留原画，勿用最近色或整图染色代替。新增正式角色建议审核实际可编辑范围，并在 profiles/ 中按 SFF 的小写 SHA-256 命名 JSON。

- body 按显示顺序声明 label、labelZh 与 indices，索引顺序由高光至阴影。无法从源索引拆分的共用部位应标为同一组。
- effects 是可编辑特效白名单。每项用 id、groups、label、labelZh 声明逻辑名称、源精灵组和双语标签。可用 locked 锁定特殊索引。预览从实际绑定中选择覆盖最多本组精灵的剪辑。
- effectActSha256 仅在正式图集用了另一个已经审核的特效 ACT 时提供。缺少该文件会拒绝生成。

## 版本 1 的运行时描述

data/palettes/ 下每个 visualId 对应一份 JSON。manifestSha256 是清单原始字节摘要。计算 bindingSha256 前会将 CRLF 规范化为 LF，兼容不同系统检出同一份绑定文件。atlasSha256 的键为涉及的页号，值为该页按行排列的完整 RGBA8 摘要，计算前将透明像素 RGB 清零，以兼容 Godot 的边缘处理。banks 的每一项含 id、effect、clip、sprites、colors 和 groups。colors 以十进制原始索引为键，值为 #RRGGBB。groups 标注双语名称和按高光至阴影排列的可编辑索引。当多个形态共用视觉包时，生成器从 roster 的 fighterPath 读取各自 moves，按 moveId 对应的特效和 projectileTypeId 对应的投射物、消散剪辑计算实际可用范围。仅部分形态拥有的 bank 会带 fighterIds 白名单。没有招式引用的 bank 不导出。同一形态仅覆盖部分精灵的 bank 必须拆分后再生成。描述固定 LF 换行，资源版本随描述字节改变。

本轮特瑞两套视觉资源共享同一份 SFF。身体用 ACT01，角色招式特效沿用 R19-P 已审核的 ACT03。背心与帽鞋共用 10、11，头发与饰品共用 13，浅色高光共用 14、12。默认模式开放 5 组特效。模式 2 与 RB2 共用视觉包，各自开放 6 组。两者都有能量波、火焰冲拳、灌篮冲击与波动消散。模式 2 另有能量喷泉和饿狼爆破，RB2 另有双拳气劲和灌篮喷泉。共用视觉包的部分身体帧中 15、243、255 映为同一黑色，轮廓锁定。波动消散的源黑索引 94 保持不变。混合色表的闪光、扬尘及通用击打资源未开放。
