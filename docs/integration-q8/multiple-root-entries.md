# 多个受控根动作共享真实公共状态 0

基于 Q8 冻结代码 `dfd1a6f` 和独立复验收据，新增显式 `commonRootHost: controlled-standing-set-v1`。原 `controlled-standing-v1` 单入口和未启用该选项的导入器保持原协议。本次为通用能力扩展，不是给真实角色补造招式。

## 范围

- 2–4 个不同的单键、一拍、带 `StateType=S` 和 Ctrl 守卫的真实 CMD 路由，各自指向不同的本地根动作。每个动作仍经原编译器证明，只接受受控地面攻击及实际 AIR 终止后回到同一个外部 0。
- 生成物保存完整、按状态号排序的 `commonEntries`；运行时核对角色所有权、全部动作与指令的一一绑定、确切按键、独立 AIR、回归入口。禁止重号、同键、缺失或未授权入口、额外状态、旧格式混用及篡改快照。不允许通过多键或收招缓冲提前偷走下一招。
- 沿用原始 52 落地路径，但本轮新增多入口夹具只证明地面路径；外部 50、AI、特殊操作、真实整包仍不因此开放。

## 本机云端实跑

| 项目 | 结果 |
| --- | --- |
| Python Q8 + 多入口 | 12/12 通过，含多种拒绝子例 |
| 旧版 4 份原创 ZIP 的生成 JSON | 32/32 字节不变 |
| 原 Q8 独立 RootCheck | 464 帧/464 恢复，16 次进入/返回、10 拒绝、4 次落地与返站 |
| 新两入口两包 | 每包实际生成并链接 2 招及根 0，480 帧/480 恢复，16 次进入/返回、8 次实际扣血、8 种损坏文档拒绝 |
| 新四入口两包 | 每包实际生成并链接 4 招及根 0，800 帧/800 恢复，32 次进入/返回、16 次实际扣血 |
| Core build | 成功，保留旧 CS8602 警告 |

原测试先在未新增 host 的实现上拒载，再在完整实现上通过；新编译产物不是预录轨迹，C# 驱动真实 `BattleSimulation.Step`。

```bash
export Q8_IKEMEN=/path/to/pinned-ikemen-source
export PYTHONPATH=tools/MugenImporter:tools/Q8
python3 -B -m unittest discover -s tools/Q8 -p 'test_*.py' -v
python3 -B tools/Q8/set_archive.py --out ./q8-set-fixtures --ikemen-root "$Q8_IKEMEN"
dotnet run --project tools/Q8/SetCheck/SetCheck.csproj -c Release -- ./q8-set-fixtures
```

已证范围限定于原创实际 ZIP 与固定公共 ZSS；真实授权五包仍为 0/5 完整导入。全量公开回归的独立对照正在执行，当前冻结点是可独立复现的局部候选，不建议直接合主线。未上传素材或构建物。
