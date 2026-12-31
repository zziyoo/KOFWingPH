# Q304：双根候选对象时钟、末帧保持与原生读值

`SourceUnifiedRootPairProgram` 在同一宿主边界按明确的左、右根顺序执行，传递同一对象库存、实例分配器、当帧移除回执和共享 RNG；第二根拒绝则整帧回到原始双根状态，不暴露第一根的未提交对象。两次控制器扫描后，`SourceRootExplodClock` 才推进一次对象寿命和坐标绑定；既有正式 SourceExplodFrame 与候选复用原历史的期限、冻结、年龄计算。跨帧旧回执不复用，同帧两根删除回执保留。候选只接受明确所有者/原包/动作身份、原生根及可证明坐标；既有正式 BattleState 仍拒绝 RootVisual 类型。并未建立完整人物交互、所有正状态作用、全局暂停的角色控制、真实渲染、原生对局双方排序或正式准入。

AIR 末元素 -1 通过 TerminalHold/HeldProgress 将最终姿势保持，先前有限帧累计后另保留末帧；真实 Rugal 4530 为单个 -1。严格候选 checkpoint 使用定点原始整数，不依赖默认 JSON 的只读属性反序列化，保存双方指令/动作/共享 RNG/对象及所有者。原生 RoundNo 是独立系统事实，非 RoundsExisted；const(data.life) 取原包已认证基础体力。已知越界直接 AnimElemTime 返回独立的 Undefined，固定原生数值关系比较才转换为零，区间仍为 Undefined，未知 AIR 不猜；旧式 AnimElem 跳过比较的语义保持。

验证 `python tools/Q304/fixtures.py "$PRIVATE/q304" "$ENGINE"` 后 `dotnet run --project tools/Q304/PairCheck -- "$PRIVATE/q304/products"`。18个连续控制帧、双根分配器、对方可见创建、两根移除回执、第二根拒绝整帧回退、有限AIR退休、末帧保持、暂停/所属根命中停顿、双根 RNG 顺序、原始定点回存逐字节一致。缺失 AIR 或 RoundNo 的事务拒绝。Q303 effects、Q302 redirects、Q301 rootfacts 均通过；Python ordered17、action16 通过。五个真实原包重编25份 source产品逐字节一致，519 正状态不变。

35个实际源受控首帧仍为古利查力度7推进/5选招；京前进至 -2 行560 AttackMulSet，卢卡尔前进至 -2 行1155 ModifyExplod，特瑞前进至 -2 行150 Helper，克隆零仍在 -2 行743 Helper。不是原生双端实机差分；候选双根对象阶段不能替代完整通用角色。

历史 Core 专项执行 89 项，36 通过，53 项在生成测试资源时均因未纳入仓库的 `tools/R19F/art/atlas-000.png` 缺失而失败（父提交树同样不存在该文件）。不称历史全套通过，不生成替代图片冒充原证据。构建完成，现有 nullable/xUnit 警告留存。
