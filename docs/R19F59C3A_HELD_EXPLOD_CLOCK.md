# F59C3A：Explod 独立实例的有限动画与末帧保持

仅扩展隔离导入人物；不是特瑞整角验收。实验基线为 F59C2。

**时间契约。** 普通有限 AIR 使用已有时钟。没有显式 LoopStart、所有前缀元素时间为正，且末元素为 -1 的 AIR，可以作为源 Explod；单元素 -1 也可用。导入保留真实 -1，不用大整数、循环素材或写死的角色时间代替。编译参数 length 仅表示可寻址的逻辑画面（前缀之和 + 末帧的首个样本），不是强制寿命。默认 removetime=-2 的效果在有限 AIR 首次播放完后才移除；角色控制器在下一次效果更新前仍可读取其实例。具有无限末帧的 AIR 不自行产生动画结束，不因 age 到达 length 而移除；显式非负 removetime、明确 RemoveExplod 及回合清理仍有效。indefinite 实例仍占容量，停顿不补帧。零时长、中间出现 -1、其他负数、过大前缀，以及末帧保持与显式 LoopStart 的组合继续拒绝。

**实例与恢复。** 保留已有创建者身份（席位、根、可选 helper 实例），不合并同源 ID。非活动实例不计数，同席 helper 的删除不能清除根实例。激活终端保持才写入新的可选检查点字段和格式偏移；有限实例旧格式、旧 AIR 绑定不变，读回校验必须与装配的创建控制器相符。新保持型实例记录最后一次真正推进的世界帧及之前未推进的帧数，冻结时这份见证不变。恢复时独立重算年龄，上界为显式寿命（0 寿命允许出生帧的首样本）或有限 AIR 的自然结束。旧有限实例没有这份历史，保持原有线格式。检查点是可信的本机回放，不对协调改写多个一致字段的文件提供认证。Godot 画面从原 AIR、原图集和已提交 tick 投影，不反向决定存活。原生参考取固定公开 Ikemen GO 5dac5caf 的 char.go/anim.go，可运行 `python tools/R19F/reference_held_explod_clock.py --source <upstream-src> --go <go>`，14 项时钟片段通过；不是原角色实机证据。

**原创验收。** 用真实整人物 CLI：
`python tools/R19F/component_acceptance.py --out <empty-path> --held-explods`（目标目录不可已存在）。原始 ZIP 在导入前即声明两个根动作、三个 helper 状态、两个同源 ID 的有限/保持效果、清除及自有 AIR/SFF，无生成后补丁；实际最终链接两根状态及三对象状态。用 Godot 4.7.2 Mono 构建 Debug（`-p:NewKofHudAcceptance=true`），启动 `res://tests/GodotHudAcceptance/F59HeldExplodProbe.tscn -- <out>/generated`。两席实际发招、效果实例并存、先后因动画和根动作被删除；按独立 manifest 的区域核对实际 Sprite2D。云端 headless 结果：402 个检查，282 个实例画面、90 个恢复后继续运行的逻辑帧、4 次陈旧表示拒绝。另用 `tools/R19F/held_explod_presentation_acceptance.py` 复验视觉清单：保留源 LoopStart 是否显式声明的事实；保持尾帧不能把显式 0 或越界修正后的 0 当成未声明，既有有限 AIR 的显式 0 不受影响。不是 Windows / Vulkan 验收。回归记录应区分云端历史私有夹具缺失与新增失败。

**仍阻塞。** 本段没有实现根 -2 的完整复合条件、屏幕左锚点、置顶和独立二维缩放，也未接入胜利/回合转换的全部真实创建点、删除点、根局部写入或后续音效条件。将一条已证明的子条件冒充全条件、把未知数量当零、以人物坐标代替屏幕锚点均不允许。未触碰正式包、隐藏名册、玩家设置或私有来源文件。
