# Q301 通用负状态根宿主受击、队伍与 KO 事实

固定 Ikemen GO 5dac5ca 的 `OC_ex_gethitvar_damage` 读取 Char.ghv.damage，并非本轮累积伤害；`OC_teamside` 返回实际 teamside + 1，0 为中立；`OC_alive` 读取 !SCF_ko，不由体力推断。本阶段把三个有明确来源的可空事实接入有序负状态与选招，支持已知根和对方根重定向。不提供则拒绝读取，已有正状态 Alive 事实与新根事实矛盾时拒绝；正负阶段共享同一个 Alive 值。

复跑：`python tools/Q297/fixtures.py "$PRIVATE/q301" "$ENGINE" --rootfacts`，然后 `dotnet run --project tools/Q296/UnifiedCheck -- "$PRIVATE/q301/products" rootfacts`。验证实际受击值 23（累计伤害仍为 0）、受击值缺失、队伍编号缺失、中立队伍编号、KO 与体力独立以及矛盾状态。原先共享随机、断言、音频请求、回退序列化测试也通过。固定原生源码重新编译五原包，全部 25 份 source 产品逐字节不变，519 个正状态仍只属于候选产品，不为可玩准入。

## 原包控制入口
35 个受控首帧（原包状态0入口，同源双方），7 个推进（古利查力度，其中5个正常选招），28个拒绝：草薙京 -2 第13行 Explod；卢卡尔从第642行推进到第679行（Helper 重复字段）；克隆零从第309行推进到第488行（对方 BackEdgeBodyDist）；特瑞从 -3 第1984行推进到第2113行（对方 NumExplod）。这些是受控源执行而非独立原生对局差分，也不代表任何角色正式可玩。根部宿主必须提供真值；未将上述受控宿主中的初始值作为正式对局默认值。

构建0错误、1历史 nullable 警告；Python action 16通过，ordered 14通过1跳过。未接通完整的 Explod 宿主时钟、真实双根对局、音频渲染或全部角色。私有原包和生成产物不纳入仓库。
