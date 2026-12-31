# Q334 — 通用空中连续命中与独立对战 KO 边界

使用五原包重新编译角色 CNS 的 data.airjuggle（未写明时使用固定原生默认 15）。连续命中按来源根当前 StateDef juggle 与接收方目标历史判定，进入或保持倒地轨迹时扣除；nojugglecheck 不扣除，攻击者的本次 juggle 值在倒地下次恢复前清零。空中连击保持先前的 Fall（除来源显式 forcenofall），每个真实 HitDef 激活仅支付一次，并在支付回执保留点数前后值。新银行的回执由对应来源最大值绑定。仍保守拒绝多攻击者、同时交换、Helper 和重叠飞行道具追加命中等未验证路线。空中按后不防御，站防蹲防保留。

真实原包特瑞 1300 连续三段打中跳起的古利查力度（5/10/15 帧不同起跳差），均进入 5020、保持 Fall、回到双方可操作站姿。原包京 1200→1205 的首次普通地面命中不扣 juggle，后续击飞真实扣 8（15→7）。原先在第二次空中接触停止的路径现在以逐帧还原重放验证。

独立源对战支持正常命中与磨血到达 KO：支付仍由次帧受击状态执行，然后按已支付零体力产生获胜座位，并阻止进一步帧推进和重复支付。原生 guard KO 的接触变成普通受击（包括普通击中功率与结算），另保留 GuardKo 记录；未声明的多方面同时 KO、禁 KO 标志、死亡动画、回合计时及完整原生胜利/下一局状态均未宣称接通。独立 Godot 实验室显示 KO 胜者、R 重开；正式游戏主菜单及正式发布不受影响。

## 复跑（私人编译来源目录，不提交人物素材）

```
dotnet run --project tools/Q334/Check -- "$PRIVATE/products" --air
dotnet run --project tools/Q334/Check -- "$PRIVATE/products" --debit
dotnet run --project tools/Q334/Check -- "$PRIVATE/products" --strict
dotnet run --project tools/Q334/Check -- "$PRIVATE/products" --mirror --guard-final
godot --headless --path tools/ImportedRoundLab --fixed-fps 60 -- --data "$PRIVATE/data" --ko-smoke --left 2 --right 0 --spacing 90
```
原包的再次击中与 KO 测试从真实按键驱动，不设置角色变量或主状态，不改初始体力。
