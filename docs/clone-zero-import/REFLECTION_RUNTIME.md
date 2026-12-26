# 弹反 Helper 的独立运行时验证

基线为 `973d5c9`。测试读取 [12 条固定 Ikemen 轨迹](state9001-native.json)，用合成招式隔离弹体和受击结算。原生与 Core 都从首个可战斗帧计时。测试在 rel12 启动合成招式，rel25 创建独立判定框。这里不验证角色命令、State 1000 六段攻击或完整落地轨迹。

## 双席差分

改动前 4 条非弹对照通过，8 条来弹样本在 rel32 首次偏离，Core 仍保留首发来弹。改动后逐帧核对两席各 6 例，每例 107 拍。

| 场景 | 验证点 |
| --- | --- |
| hit | rel31 来弹被消耗。rel32 Helper 已进入返回态且时间为 0。rel33 首见新 ID，归属及定义来源均为本体，水平速度从朝向本体的 10 变为远离本体的 12。rel35 移除 Helper，rel43 回弹碰撞，rel44 目标进入三拍受击震动，rel45 结算 111 伤害和 20 气。本体维持 208 气。 |
| repeat | 第二发晚两拍到达，穿过已触发的 Helper，在 rel38 命中本体。第一发产生的回弹仍命中对手。 |
| pause | rel34 起暂停四拍。Helper 和回弹均无暂停可动预算，rel39 移除 Helper，rel47 命中。 |
| miss | 对手免疫弹体，回弹越界后 rel56 已消失，双方没有接触收益。 |
| strike / strike_late | 两次普通攻击均未触发反射。rel31 攻击未命中，Helper 自然到期。rel37 攻击命中本体并使监听结束。 |

对照按原生字段区分受击和扣血。既有近战和普通来弹在 Core 立即扣血，比较本体时使用原生生命减待扣伤害。回弹单独比对待扣伤害、实际生命和气量。原生弹体横坐标相对镜头，连续来弹的最后两拍按观测到的半单位偏移还原。四拍暂停用现有全局冻结及发起席可动预算重放。

## 配置与边界

`projectiles[].reflectionHelper` 通过 `sensor`、`listeningFrames` 和 `returnFrames` 启用。该槽只创建监听实体。来弹必须显式允许反射，且为未反射的水平普通弹。命中后锁定来弹 ID，在返回态的首个可执行拍使用本体的发射位置偏移、速度、伤害规则和命中载荷。Helper 位置、朝向从创建时锁存。回弹只支持单段、首次接触消失、暂停冻结的时间线。配置示例和拒绝条件见 [运行时测试](../../tests/BattleCore.Tests/ReflectionHelperTests.cs)。

快照版本 32 保存监听或返回时钟、已消耗弹 ID、回弹身份及待结算伤害。每次比较均用新模拟器和重建的内存快照重放。KO、回合超时、换回合及无效快照属于本地约束。既有 var(9) 与 Projectile 共存限制保持不变。

```powershell
python tools/CloneZero/state9001/gate.py
dotnet test tests/BattleCore.Tests/BattleCore.Tests.csproj --filter FullyQualifiedName~ReflectionHelperTests
```
