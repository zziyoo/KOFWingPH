# R19-F46 独立审核修正与交接

本轮基于 F45 `c1b70a0e86460c6bc8dc9ad14fb069e243107ace` 与私有 F46 四个提交（原 F46 源码树 `0a4e272d7ad25baba821e01f42ebf1d9a5e9eccc`）。只修 F46 已确认的问题；没有实现 F47，没有改主线、PR、正式包、设置或隐藏名册。所有夹具为项目原创，无原包或第三方素材。

## 修正

1. **归还后读取接收方的碰撞时间轴。** 统一导入器把启用了 F46 配对的接收方原始 AIR `Clsn2` 按元素保存在受控 sidecar。运行时用实际 StateDef 的动画和本地时钟计算受击框；实际碰撞和调试位姿共用此结果。空元素不会借用出生框。借入中的体仍只准使用已证明的空碰撞 AIR。非配对 F45 仍用原路径。已准入的非空元素需要可验证、未翻转的 Clsn2，不放宽 Clsn1、借入攻击或不同坐标缩放等限制。
2. **分离脚本可见编号与待初始化状态体。** `Target,StateNo` 和 `Helper,StateNo` 共用同一个实际实例的待处理逻辑编号，直到状态体可以执行。pre-CMD 全局控制器仍只读取上一提交的对象状态，不能提前看到本帧尚未执行的命令。命中停顿不会提前启动借入体；合法的新命中仍能取代待执行请求。配对的单包静态分析不再把对手状态号错误地限制在本方库的范围内；数值载荷仍需独立证明范围。
3. **非法 DEF 仍拒绝，但保留可用报告。** 缺少明确的 `localcoord`（或没有证实 1.0 源方言）时，真实 CLI 以非零退出，写 `import-report.json` 的 DEF 阻塞项和零动作配置，不生成战斗 sidecar 或视觉资源。未补假坐标，没有降低配对条件。其他既有不完整报告的 CLI 行为不改。

## 回归入口及确定性

- `PYTHONPATH=tools/MugenImporter python -m unittest discover -s tools/MugenImporter/tests -p 'test_r19f46*'`
- `dotnet test tests/BattleCore.Tests -c Release --filter 'FullyQualifiedName~R19F45|FullyQualifiedName~R19F46'`
- 新增双席空框二次攻击不命中、下一实际 AIR 元素有 Clsn2 时 13 点二击成立、停顿期间本方从真实 helper 读到借入号且状态体不提前执行；6 条新增实战型测试逐帧从保存的检查点恢复比较，另有配对 AIR 配置缺失和元素数不符的拒绝用例。停顿打断用例采用明确可被打中的旧 AIR 与明确空框的借入 AIR，保留原断言。
- F46 配对 sidecar 需重新由统一 CLI 生成。旧 F46 配对快照的旧计划指纹不会伪装成新几何计划；没有改变快照字段/格式，非配对历史配置及检查点路径不变。

## 验收范围

云端 Linux 只覆盖统一导入和 BattleCore；未在本轮运行 Windows/Vulkan、商业原包或整角色导入，不得据此合并、发包或宣称完整兼容。

本轮验证：F45/F46 BattleCore 专项从原 78 项增至 **86/86**；F46 Python **9/9**。同一 Linux 环境的 Python 全量为原 F46 357 通过、修正后 358 通过，两者均有 47 跳过及同一个 Windows URI 断言失败（`test_preview_contains_frames_and_uses_manifest_atlas`）。云端 BattleCore 原 F46 全量有 100 项历史资源缺失，专项通过不能替代原素材或 Windows 验收。
