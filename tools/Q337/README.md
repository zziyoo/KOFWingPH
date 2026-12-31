# Q337：原包反制后续特效及倒地边界

- 五个原包重新生成有序选择、负状态、动作库及联合清单。
- 支持受控 P2 Explod：保留创建者、锚定对手和源 AIR；使用共享随机流的两次浮点 RandF，保留精确位置；一帧绑定在最终角色更新后投影，解除后固定位置。
- 正状态 Name/AuthorName 使用已验证的角色 DEF 身份，拒绝缺失身份，不代入假值。
- 京对卢卡尔的真实输入反制，严格回滚运行至第 72 帧，首次命中实际扣血一次。第 35、52、53 帧原包负状态第 223 行的特效验证通过。下一阻塞为卢卡尔 5100 的 GameMakeAnim（第 2068 行）。不宣称完整反制恢复、原生实机一致或整个角色可玩。

私有银行路径由使用者传入：

`dotnet run --project tools/Q337/Check -- <banks> 0 30 --strict --counter-boundary`

旧消波回归：

`dotnet run --project tools/Q337/Check -- <banks> 14 110 --wave --strict`
