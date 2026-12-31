# Q336 — 原包根反制与消波

固定原生 `char.go` 实现中，ReversalDef 先于普通 HitDef 检测，并比较攻击框对攻击框，而非受击框。当前 bounded 范围只编译零伤害、numhits=0、无 p1/p2 状态转移的根反制，保留来源属性掩码、停顿和火花/声音参数。匹配时原 HitDef 失效，反制者 MoveHit、被反制者 MoveReversed，真实双方停顿、来源状态时钟、接触来源和回滚记录。来源后续仍按原始控制器推进；被反制后已失效攻击的根，可承接确证的后续命中。对源自 StateTypeSet 的 A/physics S 的落地，只有明确来源下降条件和落地清零控制器时支持一帧穿越地面的接续。其他反制伤害、自定义交接、同时多目标、普通攻击交易与完整 GetHitVar 特殊写入仍未证明，不开放。

正常 HitDef 的 hitflag P 与敌方飞行道具 Clsn2 发生接触时，按原生 flagProjCancel 消除飞行道具，源所有者取得 PC_Cancel/history，消波方不增加 MoveContact，不扣双方生命、不授气。不是把飞行道具转移到消波方名下的反射机制。攻击方仍执行原始动作与收招；当前特殊 p1stateno 转移和复杂道具反射保持拒绝。空中防御仍关闭。

实际测试输入：
```
dotnet run --project tools/Q336/Check -- "$PRIVATE/products" 0 30 --strict --counter-boundary
dotnet run --project tools/Q336/Check -- "$PRIVATE/products" 14 110 --wave --strict
godot --headless --path tools/ImportedRoundLab --fixed-fps 60 -- --data "$PRIVATE/data" --reversal-smoke --left 1 --right 2
godot --headless --path tools/ImportedRoundLab --fixed-fps 60 -- --data "$PRIVATE/data" --antiwave-smoke --left 2 --right 1 --spacing 110
```
原包京与卢卡尔普通近身反制：第 6 帧实际红框相交触发反制，双方停顿后继续京1105击中卢卡尔，真实次帧支付；第 35 帧仍因京原包负状态 -2 的 Explod 不支持而原子停止。--counter-boundary 验证这一明确边界，原完整 --reversal-smoke 仍会报该拒绝，不能宣称双方已回到中立。下一步实现该来源负状态视觉控制器，保留真实随机和坐标。卢卡尔1100飞行道具对京1600→1605的消波路径完整 65 帧、零伤害、双方返回站立，实际 Godot 键盘和回滚通过。没有指定隐藏变量或直接设招状态。仅独立候选，主线不动。
