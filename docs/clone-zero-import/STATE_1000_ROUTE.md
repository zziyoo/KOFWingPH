# State 1000 路由审计

起点 `47ee86434eaf22098b4e28bdd9bfe242e064f4bb`，独立分支 `audit/clone-zero-state1000-route`。先读 [18 场逐拍证据](STATE_1000.md)。只在 [xUnit 夹具](../../tools/CloneZero/State1000Route/RouteFixture.cs) 中显式使用 `Load(enabled: true)`。默认仍读原角色。夹具只在内存装载 [测试配置](../../tools/CloneZero/State1000Route/route.json)，招式没有攻击框、弹体或 Helper。角色保持 `hidden=true`。

## 真实指令竞争

运行 `dotnet test tools/CloneZero/State1000Route`。测试从原始窗口向 BattleSimulation.Step 送双席物理按键，水平镜像时反转朝向。rel12 同时识别 236A 和 6A，沿用角色的 useCommandPriority 选择优先级 11 的 236A，6A 仍为 6。原生 `~D` 从松开下开始计时，记录的方向帧为 10、10、12。rel13 首见 1000，初始 0 气变 208，持续按键不重复加气。16 场单方、2 场双方共 20 个视角，另在单方样本中去掉 2、3 后独测两席两向的 6A，均为 260、0 气。

[补充原生对照](state1000-route.json) 共 18 场。每行包含输入、原始摘要、场地和从 rel0 至选招的变化点，changes 各列为 rel、状态、气量、MoveContact、MoveHit、MoveGuarded。按 [原生环境](STATE_1000.md) 准备隔离副本，运行下列命令。去掉 --capture 复核本地缓存。要求引擎、插桩、可执行文件和原包指纹均与原 18 场一致。

```powershell
python tools/CloneZero/state1000_route.py --runtime build/ik --raw ../../../local-mugen/r17/raw/clone-zero-2000 --capture
```

| 条件 | Ikemen-GO | 夹具 |
| --- | --- | --- |
| 6A、26A、36A | rel13 进 260 | 一致 |
| 下从 rel8 按住，rel10 下前，rel12 前，延迟 1、6、7、8、9 拍按 A | 前四例 1000，最后一例 260 | 一致 |
| 23A | rel13 进 400 | 开关两侧均无招式，原有斜下识别差异 |
| 623A、236C、236B、236D | 1200、1100、1400、1400 | 未接入，仅核对开启前后结果相同且未误入 1000 |
| 210、250 空挥转 236A | rel21、17 进 1000，208 气 | 一致 |
| 215 命中、防御转 236A | rel56、44 进 1000，333 气 | rel57、45，333 气 |
| 215 命中转 6A | rel56 进 265，125 气 | rel57，125 气 |

215 的一拍差异在关闭夹具时也存在。测试分别钉住原生选招拍、本地停顿归零拍和首个可取消拍。不能将这三条记为原生逐拍一致。原有 `dotnet run --project tools/CloneZero/State1000Red` 继续返回 1，验证未注入时 236A 仍进 260。

## 门控与阻塞

- CMD L653–675 的 14 个来源逐一覆盖。配置三列是最大接触年龄、空挥首拍、空挥末拍，后两者含端点。测试用真实识别结果交给 FighterStateMachine.Tick，覆盖命中和防御年龄 0、1、上界、上界外，空挥两端内外，以及有自身弹体时拒绝。仅 250 缺少原角色到 265 的对照。站、蹲、奔跑、收步、空中和硬直也独测。弹体数量作为 Tick 参数传入。
- 实测限定 RoundState 2 和玩家直接输入。CMD 还要求 !var(59)，并允许 var(2)=8 代替命令。Helper 源 L1373–1378 在根无控权、var(2) 空、根不在 1000 且命令成立时写入 8。尚无隔离该分支的原生观测，不注入变量或模拟共享 Helper。上位超杀竞争、特殊模式、已有真实弹体以及更多输入宽容边界仍待独测。
- E2 的 9001 弹反和 F2 的根对根借库都须独立验收及验证组合兼容性。保留 215 时钟与 23A 差异，尚未达到正式接入条件。禁止用夹具开放 1000。
