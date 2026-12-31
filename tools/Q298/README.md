# Q298：根角色来源身份与调试控制器

统一清单从同一选定 DEF 的已验证非本地化 [Info] 引入原始 name、author。旧清单无标签仍可读，但遇到身份判断必须拒绝，不把显示别名、路径或角色 ID 当作 name。记录绑定归档与动作银行所有者，宿主必须提供从对应统一程序读取的标签；自己标签必须和清单相同，错误的敌方标签归属拒绝。按固定源 OC_const_name / OC_const_authorname / OC_const_p2name 的语义支持已证明的两根身份，P2 标签仅在实时 P2 指向实际另一根时提供；身份字面量限定可验证 ASCII 比较，未知主体不能伪造。单人与 Turns 模式已证明 numPartner=0，未提供队伍模式或 Simul/Tag 数量时不猜伙伴数。

DisplayToClipboard / AppendToClipboard 为原生游戏内部调试显示，固定源码 bytecode.go 先执行 params，再修改 clipboardText，后者用于 UI 而非攻击结算。新增有序诊断请求（控制器、源行、原格式文本、每个求值后的类型参数），不是操作系统剪贴板或直接输出日志。参数中的 legacy enemynear,vel X 逗号按重定向处理；不支持的求值和目标重定向继续拒绝。保留实际随机流消费，后续阶段拒绝时整帧不返回诊断请求或部分副作用；调试呈现仍需宿主接入。角色表与 BattleSimulation 未改。

## 验证

```sh
python tools/Q297/fixtures.py "$PRIVATE/labels" "$PINNED_ENGINE" --labels
dotnet run --project tools/Q296/UnifiedCheck -- "$PRIVATE/labels/products" labels
```

五份真实原包标签均可读取，CMD、正状态产品逐字节不变；负状态仅两条源调试写入由 unsupported 变为诊断产品，其余控制器不变。自建 fixture 验证大小写不同的敌方/P2身份、队伍模式与已知伙伴数、浮点值与重定向速度参数、共享随机数顺序、错误标签所有权与缺失敌方标签拒绝、浮点写入及正状态 barrier 回滚和序列化恢复。保留 Q295/Q296/Q297 回归；实际五包的受控入口仍不代表完整原生对局准入。

实际受控首轮验证：古利查力度 7/7 保持一致；京推进至 Explod，卢卡尔完整通过 -3 并推进至 -2 的 ID，克隆零仍至 AssertSpecial、特瑞仍至正状态 AfterImage。拒绝路径完整恢复一致。实际原生调试呈现、对象、特殊标志和残影尚未闭合。
