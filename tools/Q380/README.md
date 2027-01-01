# Q380 – 原生反波 Helper 命中、发波和普通恢复

基线 Q379。克隆零的原始 Helper 反波不是把同一 Projectile 改归属：
原飞行道具与反波 Helper 的受击框相交并按 HitOverride 选中状态，原道具作为命中消耗掉，下一逻辑帧执行原包中的独立反波 Projectile。
不提交任何原包、图像或音频。

## 范围

- 同一根归属、站立、未受击、无按键权限的 legacy normal Helper，有限 SCA,AP 槽，明确的原生投射物碰撞；
  仅支持通常未暂停、未改归属、尚未被抵消的单个 S,SP 道具、单个捕捉者、显式非负 getpower。
  根角色本体或其他 Helper 有竞争接触时拒绝，不改变快照。
- Native `hitResultCheck` 设置 hoverIdx 后提前返回；不加入普通目标、不产生普通受创、无 helper hitpause / 根角色掉血。
  原发波者的 power 延迟到下一动作更新，以原始 getpower 结算。
  `Projectile.tick` 消耗一次 hits 并切换 ProjHit（非 ProjCancel）。
- 原生 `tick` 的 stateChange1 在碰撞后缓冲状态，次帧进入原始状态并执行其真实 controller；
  坐标为 Helper 自身，非根角色，父级变量参与表达式，未改动的 Helper 默认攻击倍率为 1。
  Legacy normal Helper 的新 Projectile 默认属于根角色。新旧实例 ID 不同。
- 记录真实原波、入射动画时钟、Helper 出生与 HitOverride 来源、接触坐标和待执行入口；
  重建原波轨迹与 AIR，校验几何、来源、待执行状态、发波原点和归属。
  可回滚重建，来源/位置被篡改时拒绝。
- 卢卡尔原包 `ProjHit = 1` 会触发一帧白色背景闪光，负状态编译并返回有限的 EnvColor 渲染请求；
  实际客户端尚未绘制该请求。其他 EnvColor 形态保持拒绝。
- 目前限定无既有普通受击链的实测入口，未覆盖重复反射、并发道具、跨暂停反波或其他角色特殊反射。
  不引入空中防御。原生源代码语义核对，不声称新做了原生引擎实机对照。

## 实际私有原包验证

先从 Q379 数据重编译原包负状态（其余产物保持原有身份），带入当前解释器版本：
```sh
PYTHONPATH=tools/MugenImporter python tools/Q380/compile.py <zip-dir> <pinned-engine> <q379-private-data> <q380-private-data>
dotnet run --project tools/Q380/Check -- <q380-private-data> --full
```

输入使用卢卡尔真实 QCF X、克隆零真实 QCF X，相对差 -16，左右换边。
原波于测试第 44 帧触及 Helper 并消费；下一帧执行反波 9001，按父级寄存器求值的原始伤害 166。
卢卡尔原波 getpower 100 仅支付一次；反波按卢卡尔防御实际扣 83，两个根角色回到站立控制。
两侧均推进至世界第 190 帧（各 189 次连续推进），逐帧快照恢复和重演一致，反波 Helper 正常退场。
