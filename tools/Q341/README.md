# Q341A：源 Pause 控制器与双根角色暂停时钟

源 -3/-2 的 Pause（time 1～600，默认 movetime=0、pausebg=1、endcmdbuftime=0）先生成有来源的请求；发起帧完整执行，下一帧才冻结双方根角色。全局世界帧和物理指令采样继续，动作时间、AIR、局部寄存器、随机数及位移保持不变，到期恢复；存档保留请求、来源、发起帧和剩余时长，伪造时长拒绝。未接入这个调度的其他根入口不会默默吞掉 Pause。

当前只接纳无独立助手、活动效果、道具、受击交换或眩晕锁的双根零移动预算范围；非默认参数、同帧多个请求及活动对象/反应流程明确拒绝。尚未完成真实特瑞额外助手移动预算和实际受击反应暂停时钟，不代表特瑞能量波完整命中路线。禁止空中防御的设置不变。

用固定引擎源码生成两个合成角色银行（并非真实特瑞素材）：

```
PYTHONPATH=tools/MugenImporter python tools/Q341/make_fixture.py <fixture> <pinned-engine> 1
dotnet run --project tools/Q341/Check -- <fixture> 1
PYTHONPATH=tools/MugenImporter python tools/Q341/make_fixture.py <fixture> <pinned-engine> 2
dotnet run --project tools/Q341/Check -- <fixture> 2
```
