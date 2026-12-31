# Q302：根角色重定向、边界宽度和 KO 胜利事实

固定原生 Ikemen GO 的 `Char.backEdgeBodyDist/frontEdgeBodyDist` 使用当前舞台边缘、实际 widthEdge 而非 Clsn3 身体宽度，并按 native local scale 转换后截断。旧 MUGEN A/L 状态需要额外减 0.5/localscl、1/localscl；未确定旧版模式时不猜测空中/倒地偏移。新增显式 KO 胜利事实，与生存和血量不同。对方根的 NumExplod 等计数通过所属根的已知对象库存查询；未知不假定为零。CNS 编译器默认 ignoreMostErrors 时保留第一条重复参数；这里仅允许完全相同的字面 ignorehitpause 重复，保留不一致参数拒绝，避免误认其他控制器。

复跑 `python tools/Q297/fixtures.py "$PRIVATE/q302" "$ENGINE" --redirects`，`dotnet run --project tools/Q296/UnifiedCheck -- "$PRIVATE/q302/products" redirects`。实际边距 90、宽度调节 11.75 后截断 78、未知宽度/对方库存/KO 胜利旗标及已胜利分支的事务正确。Q301 rootfacts 继续通过。固定五个原包重编 25 份产品，仅卢卡尔负状态第679行相同 ignorehitpause 重复 gap 清除（其余字段一致），对应 unified manifest 更新，其余23产品逐字节一致；519个正状态不变。

五个原包35种受控首帧：古利查力度7次推进，其中5次选招，无退化。京仍停 Explod 第13行；卢卡尔前进至 -2 第876行 RemoveExplod；克隆零前进至 -2 第743行 Helper；特瑞前进至 -2 第8行 Explod。均需要真实对象事务，尚无完整对局或原生差分准入。构建0错误、1历史 nullable 警告；Python ordered 16通过（包括实际京普通导入）、action 16通过。原包与生成产物保持私有，main 不改。
